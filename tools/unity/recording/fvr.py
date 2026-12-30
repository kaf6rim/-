"""FVR1 reader, independent state reconstruction and audit (Python 3.10+)."""
import argparse
from array import array
from collections import Counter, defaultdict
from contextlib import ExitStack, nullcontext
import csv
import json
import math
from pathlib import Path
import struct
import sys
import zlib


def check(ok, reason):
    if not ok:
        raise ValueError(reason)


def blocks(source, recover):
    check(source.read(4) == b"FVR1", "expected FVR1 signature")
    serial = 0
    while head := source.read(16):
        if recover and len(head) < 16:
            return
        check(len(head) == 16, "truncated block header")
        index, size, length, crc = struct.unpack("<4I", head)
        check(index == serial, f"block {serial} missing")
        check(0 < size <= 134217728 and 0 < length <= 135266304, f"block {index} oversize")
        payload = source.read(length)
        if recover and len(payload) < length:
            return
        check(len(payload) == length, f"truncated block {index}")
        codec = zlib.decompressobj(-15)
        raw = codec.decompress(payload, size + 1)
        check(codec.eof and not codec.unused_data and len(raw) == size
              and zlib.crc32(raw) == crc, f"block {index} length, deflate or CRC mismatch")
        yield index, raw
        serial += 1


class Reader:
    def __init__(self, raw):
        self.raw, self.pos = raw, 0

    def get(self, fmt):
        fmt = "<" + fmt
        value = struct.unpack_from(fmt, self.raw, self.pos)
        self.pos += struct.calcsize(fmt)
        return value

    def one(self, fmt="i"):
        return self.get(fmt)[0]

    def fields(self, fmt, keys):
        return dict(zip(keys.split(), self.get(fmt), strict=True))

    def count(self):
        size = self.one()
        check(0 <= size <= len(self.raw) - self.pos, "invalid list length")
        return range(size)

    def string(self):
        n = 0
        for shift in range(0, 35, 7):
            byte = self.one("B")
            n |= (byte & 127) << shift
            if byte < 128:
                start = self.pos
                self.pos += n
                check(self.pos <= len(self.raw), "short string")
                return self.raw[start:self.pos].decode()
        raise ValueError("invalid string length")

    def xyz(self):
        p = self.get("3d")
        check(all(map(math.isfinite, p)), "non-finite position")
        return p

    def optional(self):
        return self.xyz() if self.one("?") else None

    def box(self):
        b = self.get("6d")
        check(all(map(math.isfinite, b)) and min(b[3:]) >= 0, "invalid footprint")
        return b

    def piece(self):
        return self.fields("BB??3dBBBi",
                           "material shape alongX natural low high thickness grade kind role hp")

    def value(self):
        kind = chr(self.one("B"))
        if kind == 'n':
            return None
        if kind == 'p':
            return self.xyz()
        if kind == 's':
            return self.string()
        return self.one(dict(i='i', l='q', d='d', f='f', b='?')[kind])

    def row(self, tag):
        if tag == 'T':
            return dict(self.fields("idd4i", "ore fraction training income capacity population used"),
                        mine=self.xyz(), queue=[self.string() for _ in self.count()])
        if tag == 'U':
            unit = dict(side=self.one(), key=self.string(), at=self.xyz())
            unit.update(self.fields("9d4iqi??ii", "heading pitch bank speed acceleration yawRate travel "
                                    "vertical depth hp ammo job state command plans sheltered retreating transport focus"))
            unit.update(target=self.optional(), assault=self.optional(), landing=self.xyz())
            unit.update(self.fields("8d", "drop charge recharge reload boost cooldown secondary reorder"))
            unit.update(reason=self.string(), cargo=[self.one() for _ in self.count()])
            return unit
        if tag == 'P':
            post = self.fields("7i??", "side kind level hp maxHp grade cost building established")
            post.update(box=self.box(), turns=self.one(), gate=self.xyz(), link=self.xyz())
            post.update(self.fields("5d", "remaining duration cooldown charge recharge"))
            post.update(at=post["box"][:3], heading=post["turns"] * math.pi / 2)
            return post
        if tag == 'Y':
            return dict(legs=[dict(end=self.xyz(), cuts=[self.get("3i") for _ in self.count()])
                              for _ in self.count()])
        if tag == 'K':
            return dict(known=[dict(self.fields("3i", "post level hp"), box=self.box(), turns=self.one())
                               for _ in self.count()])
        if tag == 'J':
            return dict(self.fields("iidiid?", "side state created spent completed worked externalChange"),
                        reason=self.string(), progress=self.one("d"))
        if tag == 'R':
            rounds = []
            for _ in self.count():
                r = self.fields("qiii", "shot source target type")
                r.update(start=self.xyz(), to=self.xyz())
                r.update(self.fields("4d?", "time total damage radius air"))
                rounds.append(r)
            return dict(rounds=rounds)
        raise ValueError(f"unknown row {tag}")

    def parse(self, tag, size):
        if tag in 'TUPYKJR':
            rid, length = self.get("ii")
            end = self.pos + length
            row = self.row(tag)
            check(self.pos == end, f"wrong length of {tag} {rid}")
            return dict(id=rid, **row)
        if tag == 'H':
            h = dict(utc=self.string(), game=self.string(), engine=self.string(), balance=self.string(),
                     seed=self.one("q"), landscape=self.string())
            h.update(self.fields("7i2d", "size heightRange minXZ floorY maxY landscapeSeed layoutPass angle tickSeconds"))
            h.update(blue=self.string(), red=self.string(), run=self.string(), startOre=self.one())
            return h
        if tag == 'M':
            z = self.one()
            start = self.pos
            self.pos += size * 9
            check(self.pos <= len(self.raw), "short terrain row")
            return dict(z=z, cells=list(struct.iter_unpack("<hh5B", self.raw[start:self.pos])))
        if tag == 'L':
            obj = dict(model=self.string(), at=self.xyz(), turns=self.one(), scale=self.one("f"),
                       small=self.one("?"))
            obj["foot"] = self.box() if self.one("?") else None
            return obj
        if tag == 'B':
            return dict(add=self.one("?"), box=self.box(), order=self.one("q"), shot=self.one("q"))
        if tag == 'X':
            return dict(grid=self.get("3i"), piece=self.piece())
        if tag == 'D':
            return dict(grid=self.get("3i"), before=self.piece(), after=self.piece(),
                        shot=self.one("q"), order=self.one("q"))
        if tag == 'W':
            return dict(grid=self.get("3i"), **self.fields("iii??dd?q",
                        "level dx dz source falling bottom height designSource shot"))
        if tag == 'G':
            status = self.fields("iid", "x z waterTop")
            status["surfaces"] = []
            while self.one("?"):
                status["surfaces"].append(self.fields("d???", "y worker car tank"))
            return status
        if tag == 'A':
            return dict(root=self.xyz(), **self.fields("4d", "dx dz progress height"))
        if tag == 'F':
            return dict(shot=self.one("q"), cue=self.one("B"), at=self.xyz(),
                        material=self.one("B"), scale=self.one("f"))
        if tag == 'Q':
            plan = self.fields("11id", "id side crew kind material grade width thickness supportSpan cost excavated work")
            plan["actions"] = [dict(grid=self.get("3i"), expected=self.piece(), value=self.piece(),
                                    cost=self.one(), work=self.one("d")) for _ in self.count()]
            return plan
        if tag == 'I':
            sight = self.fields("ii?", "side revision full")
            cells = []
            while (index := self.one()) != -1:
                cells.append((index, *self.get("Bf?")))
            sight["cells"] = cells
            return sight
        if tag == '@':
            data = self.fields("7i", "side revision ore population used income capacity")
            data["objects"] = []
            while ref := self.one():
                data["objects"].append(dict(ref=ref, at=self.xyz(), hp=self.one(),
                                            heading=self.one("d"), key=self.string()))
            return data
        if tag == 'E':
            kind, side = self.string(), self.one()
            fields = {}
            for _ in self.count():
                key = self.string()
                check(key not in fields, f"duplicate {kind} field {key}")
                fields[key] = self.value()
            return dict(kind=kind, side=side, fields=fields)
        if tag == '[':
            return self.fields("id", "tick time")
        if tag == ']':
            return self.fields("7iqqii", "tick result units posts jobs blueOre redOre revision waterRevision waterCount barriers")
        if tag == '~':
            return dict(tick=self.one())
        if tag == '=':
            return {}
        if tag == 'Z':
            return dict(tick=self.one(), time=self.one("d"), utc=self.string(), result=self.one(),
                        reason=self.string(), blueOre=self.one(), redOre=self.one())
        raise ValueError(f"unknown record {tag!r}")


def records(source, recover=False):
    """Return every record in wire order. In recovery only commit complete frames."""
    size = 0
    pending = []
    for index, raw in blocks(source, recover):
        r = Reader(raw)
        while r.pos < len(raw):
            start = r.pos
            tag = chr(r.one("B"))
            try:
                row = r.parse(tag, size)
                if tag == 'H':
                    size = row["size"]
            except (KeyError, IndexError, ValueError, struct.error) as ex:
                raise ValueError(f"block {index} offset {start} tag {tag!r}: {ex}") from ex
            if not recover:
                yield tag, row
            else:
                pending.append((tag, row))
                if tag in ']Z':
                    yield from pending
                    pending.clear()


def read_probes(path):
    probes = defaultdict(dict)
    if path:
        with path.open(encoding="utf-8-sig", newline="") as f:
            for p in csv.DictReader(f):
                frame, ref = int(p["tick"]), int(p["id"])
                value = tuple(float(p[k]) for k in ("x", "y", "z", "heading")) + (int(p["hp"]),)
                check(ref and probes[frame].get(ref, value) == value, "conflicting probe sample")
                probes[frame][ref] = value
        check(probes, "empty probe file")
    return probes


class Vision:
    def __init__(self, count):
        self.revision = -1
        self.state = bytearray(count)
        self.surface = array('f', [0]) * count
        self.water = bytearray(count)

    def patch(self, row):
        check(row["revision"] >= self.revision, "vision revision went backwards")
        if row["full"]:
            self.__init__(len(self.state))
        self.revision = row["revision"]
        for i, v, y, wet in row["cells"]:
            if not 0 <= i < len(self.state) or v > 2 or not math.isfinite(y):
                raise ValueError("bad visibility data")
            self.state[i], self.surface[i], self.water[i] = v, y, wet


def top(grid, p):
    x, y, z = grid
    return x, (y + 1 if not p["shape"] else p["low"] + (p["high"] - p["low"]) * .5), z


def emit(stream, data):
    if stream:
        stream.write(json.dumps(data, ensure_ascii=False, allow_nan=False, separators=(',', ':')) + '\n')


class Match:
    """Mutable observer. Use frames() once and copy any state that must outlive the frame."""

    def __init__(self, probes=None, *, events=None, deltas=None, tracks=None):
        self.probes = read_probes(probes)
        self.event_file, self.delta_file, self.track_file = events, deltas, tracks
        self.header = self.end = self.last = None
        self.active = 0
        self.tick, self.time, self.inside, self.sequence = -1, 0, False, 0
        self.columns, self.edits, self.water, self.passages = {}, {}, {}, {}
        self.wet = 0
        self.objects, self.barriers = [], Counter()
        self.falling, self.affected, self.changed = {}, set(), {}
        self.rows = {tag: {} for tag in "TUPYKJR"}
        self.units, self.posts, self.jobs = (self.rows[t] for t in "UPJ")
        self.plans, self.spend, self.steps = {}, Counter(), Counter()
        self.ledger = [None, None]
        self.transactions = [Counter(), Counter()]
        self.orders, self.decisions, self.shots, self.pending = {}, {}, {}, set()
        self.impact_targets, self.blasts = defaultdict(list), {}
        self.blast_cues, self.damage = set(), {}
        self.observation = None
        self.events, self.tags, self.stats = Counter(), Counter(), Counter()
        self.weapons, self.strategies, self.actions = Counter(), [], Counter()
        self.moved, self.tracked = set(), set()
        self.full = None
        self.frame_events = []

    def index(self, x, z):
        a, n = self.header["minXZ"], self.header["size"]
        check(a <= x < a+n and a <= z < a+n, f"outside map {x},{z}")
        return (z-a)*n+x-a

    def piece(self, grid):
        if grid in self.edits:
            return self.edits[grid]
        x, y, z = grid
        h, _, skin, *_ = self.columns[z][x-self.header["minXZ"]]
        rock = self.header["floorY"] <= y < h
        mat = 255 if not rock else 8 if skin == 8 else {1: 0, 2: 1, 3: 6, 4: 7}.get(h-y, 8)
        return dict(material=mat, shape=0, alongX=True, natural=rock, low=0., high=0.,
                    thickness=0., grade=1, kind=0, role=0, hp=0)

    def entity(self, ref):
        return self.units[ref] if ref > 0 else self.posts[-ref]

    def terrain(self, tag, r):
        if tag == 'M':
            check(self.tick < 0 and r["z"] == self.header["minXZ"] + len(self.columns), "invalid map row order")
            self.columns[r["z"]] = r["cells"]
        elif tag == 'L':
            self.objects.append(r)
        elif tag == 'A':
            self.falling[r["root"]] = r
        elif tag == 'B':
            box = r["box"]
            self.barriers[box] += 1 if r["add"] else -1
            check(self.barriers[box] >= 0, "unknown barrier removed")
            if not self.barriers[box]:
                del self.barriers[box]
                if self.falling.pop(box[:3], None):
                    self.objects[:] = [o for o in self.objects if o["foot"] != box]
        elif tag in 'XDW':
            grid = r["grid"]
            x, y, z = grid
            self.index(x, z)
            check(self.header["floorY"] <= y < self.header["maxY"], "terrain row outside vertical range")
            if tag == 'X':
                check(self.tick < 0 and grid not in self.edits, "duplicate initial edit")
                self.edits[grid] = r["piece"]
            elif tag == 'D':
                check(self.piece(grid) == r["before"], f"voxel before mismatch at {grid}")
                if r["after"]["material"] == 255 and y >= self.columns[z][x-self.header["minXZ"]][0]:
                    self.edits.pop(grid, None)
                else:
                    self.edits[grid] = r["after"]
                self.changed[grid] = r
                self.affected.add((x, z))
            else:
                wet = r["height"] - r["bottom"] > .01
                old = self.water.get(grid)
                self.wet += int(wet) - int(old is not None and old["height"] - old["bottom"] > .01)
                if wet or r["designSource"]:
                    self.water[grid] = r
                else:
                    self.water.pop(grid, None)
                if self.tick >= 0:
                    self.stats["waterChanges"] += 1
        elif tag == 'G':
            self.index(r["x"], r["z"])
            column = (r["x"], r["z"])
            self.passages[column] = r
            self.affected.discard(column)
        else:
            raise ValueError(f"unexpected terrain record {tag}")

    def update_row(self, tag, r):
        rid = r["id"]
        old = self.rows[tag].get(rid)
        if self.full is not None:
            check(rid not in self.full[tag], "duplicate row in checkpoint")
            self.full[tag].add(rid)
        if tag in 'UP':
            key = "key" if tag == 'U' else "kind"
            check(rid > 0 and r["side"] in (0, 1) and math.isfinite(r["heading"]), "invalid object")
            if old:
                check(old["side"] == r["side"] and old[key] == r[key], f"{tag}{rid} identity changed")
                if tag == 'U' and old["at"] != r["at"]:
                    self.moved.add(rid)
                    self.stats["positionChanges"] += 1
                    if any(a != math.trunc(a) for a in r["at"]):
                        self.stats["fractionalPositions"] += 1
                if old["hp"] > 0 and r["hp"] <= 0:
                    self.stats["unitDeaths" if tag == 'U' else "postDeaths"] += 1
        elif tag == 'T':
            check(rid in (0, 1), "bad team")
            if self.ledger[rid] is None:
                self.ledger[rid] = r["ore"]
            check(self.ledger[rid] == r["ore"], f"team {rid} ore mismatch")
        elif tag == 'J':
            check(self.plans[rid]["side"] == r["side"] and self.spend[rid] == r["spent"]
                  and self.steps[rid] == r["completed"], f"job {rid} progress mismatch")
        elif tag == 'R':
            check(rid == 0, "invalid projectile row")
            for shot in r["rounds"]:
                original = self.shots[shot["shot"]]
                check(shot["source"] == original["source"] and shot["target"] == original["target"]
                      and shot["start"] == original["from"], "active projectile mismatch")
        self.rows[tag][rid] = r

    def check_observation(self, r, observation):
        side, data = r["side"], r["fields"]
        view = self.vision[side]
        check(observation and observation["side"] == side and observation["revision"] == data["vision"]
              and view.revision == data["vision"] and observation["ore"] == data["ore"] == self.ledger[side],
              "observation does not match decision or ledger")
        unique = set()
        for obj in observation["objects"]:
            ref = obj["ref"]
            check(ref not in unique, "duplicate observation")
            unique.add(ref)
            seen = self.entity(ref)
            if seen["side"] != side:
                x, _, z = obj["at"]
                i = self.index(math.floor(x+.5), math.floor(z+.5))
                check(view.state[i] == 2 and obj["hp"] > 0, f"hidden object {ref} in side {side} observation")
                self.stats["visibleEnemySamples"] += 1
            if not self.inside:
                check((seen["at"], seen["heading"], seen["hp"]) == (obj["at"], obj["heading"], obj["hp"]),
                      f"observation pose mismatch {ref}")
        if not self.inside:
            for tag in "UP":
                for rid, obj in self.rows[tag].items():
                    if tag == 'U' and obj["hp"] <= 0:
                        continue
                    if obj["side"] != side:
                        if obj["hp"] <= 0 or (tag == 'U' and (obj["sheltered"] or obj["transport"] or obj["drop"] > 0)):
                            continue
                        x, _, z = obj["at"]
                        a, n = self.header["minXZ"], self.header["size"]
                        i, j = math.floor(x+.5)-a, math.floor(z+.5)-a
                        if not (0 <= i < n and 0 <= j < n and view.state[j*n+i] == 2):
                            continue
                    check((rid if tag == 'U' else -rid) in unique, f"missing observable {tag}{rid}")
        self.stats["observations"] += 1


    def event(self, row):
        kind, side, f = row["kind"], row["side"], row["fields"]
        self.events[kind] += 1
        data = dict(seq=self.sequence, tick=self.tick, time=self.time, phase="step" if self.inside else "between", **row)
        if kind in ("order", "think"):
            self.check_observation(row, self.observation)
            data["observation"] = self.observation
            self.observation = None
        else:
            check(self.observation is None, "observation without order or decision")
        if kind == "switch":
            self.active = f["to"]
        elif kind == "order":
            oid = f["id"]
            check(oid not in self.orders and oid > 0, "duplicate order")
            if f["actor"] == "ai":
                check(self.decisions[side]["id"] == f["decision"], "AI order outside decision")
            else:
                check(f["actor"] == "player" and f["decision"] == 0, "invalid order actor")
            self.actions[f["actor"] + "/" + f["action"]] += 1
            self.orders[oid] = side
        elif kind == "outcome":
            check(self.orders[f["id"]] == side, "unmatched outcome")
            self.orders[f["id"]] = None
            self.stats["acceptedOrders" if f["ok"] else "rejectedOrders"] += 1
        elif kind == "doctrine":
            self.strategies.append(dict(side=side, tick=self.tick, **f))
        elif kind == "think":
            check(side not in self.decisions, "nested decision")
            self.decisions[side] = dict(id=f["decision"], targets=f["targets"], actions=0,
                                        visible={o["ref"]: o for o in data["observation"]["objects"]})
        elif kind in ("sighted", "decided", "intent"):
            decision = self.decisions[side]
            check(f["decision"] == decision["id"], "unmatched decision detail")
            if kind == "sighted":
                obs = decision["visible"][f["target"]]
                check(self.entity(f["target"])["side"] != side and obs["at"] == f["at"]
                      and obs["hp"] == f["hp"], "AI target not in observation")
                decision["targets"] -= 1
            elif kind == "intent":
                decision["actions"] += 1
            else:
                check(not decision["targets"] and decision["actions"] == f["actions"], "incomplete decision")
                del self.decisions[side]
        elif kind == "ore":
            check(side in (0, 1), "invalid transaction side")
            self.ledger[side] += f["delta"]
            check(self.ledger[side] == f["balance"] >= 0, "ore transaction mismatch")
            self.transactions[side][f["reason"]] += f["delta"]
        elif kind == "shot":
            sid = f["id"]
            check(sid not in self.shots and sid > 0, "duplicate shot")
            self.shots[sid] = f
            self.pending.add(sid)
            self.weapons[f["weapon"]] += 1
        elif kind == "damage":
            sid = f["shot"]
            if sid:
                check(sid in self.pending and self.shots[sid]["source"] == f["source"]
                      and self.shots[sid]["weapon"] == f["weapon"], "damage without matching shot")
                self.impact_targets[sid].append(f["target"])
            check(f["loss"] >= 0 and f["hp"] >= 0, "invalid damage")
            if self.inside:
                if f["target"] in self.damage:
                    check(self.damage[f["target"]]["hp"] == f["hp"] + f["loss"], "damage chain mismatch")
                self.damage[f["target"]] = f
        elif kind == "explosion":
            sid = f["shot"]
            if sid:
                shot = self.shots[sid]
                check(sid in self.pending and shot["weapon"] == "HE" and f["at"] == shot["to"]
                      and f["radius"] == shot["radius"] and sid not in self.blasts,
                      "explosion not at shell destination or radius mismatch")
                self.blasts[sid] = f["at"]
                self.stats["verifiedBlasts"] += 1
        elif kind == "impact":
            sid = f["id"]
            shot = self.shots[sid]
            check(sid in self.pending and shot["source"] == f["source"] and shot["target"] == f["target"],
                  "unmatched impact")
            victims = self.impact_targets.pop(sid, [])
            check(len(victims) == f["affected"] and (f["target"] in victims) == f["hit"],
                  "impact damage list mismatch")
            check(shot["weapon"] == "AP" or shot["to"] == f["at"], "impact coordinate mismatch")
            if shot["weapon"] == "HE" and f["reason"] != "intercepted":
                check(self.blasts[sid] == f["at"] and sid in self.blast_cues, "missing HE blast or feedback")
            self.pending.remove(sid)
            self.stats["hits" if f["hit"] else "misses"] += 1
        elif kind == "terrainHit":
            grid = f["voxel"]
            d = self.changed[grid]
            check(f["shot"] == d["shot"] and f["before"] == d["before"]["hp"]
                  and f["after"] == d["after"]["hp"] and f["at"] == top(grid, d["before"])
                  and f["destroyed"] == (d["after"]["material"] == 255), "terrain impact mismatch")
            if f["structure"] == "Bridge":
                self.stats["bridgeHits"] += 1
                self.stats["bridgeDestroyedCells"] += int(f["destroyed"])
        elif kind == "operation":
            job, grid = f["job"], f["voxel"]
            op = self.plans[job]["actions"][f["index"]]
            d = self.changed[grid]
            piece = d["before"] if f["removed"] else d["after"]
            check(f["index"] == self.steps[job] and grid == op["grid"] and d["after"] == op["value"]
                  and f["at"] == top(grid, piece) and f["cost"] == op["cost"], "job edit mismatch")
            self.steps[job] += 1
            self.spend[job] += f["cost"]
            check(f["done"] == self.steps[job] and f["spent"] == self.spend[job], "job expense mismatch")
        elif kind == "construction":
            self.stats["construction/" + f["state"]] += 1
        self.frame_events.append(data)
        emit(self.event_file, data)

    def checkpoint(self):
        if self.full is not None:
            for tag in self.rows:
                check(self.full[tag] == self.rows[tag].keys(), f"checkpoint omits {tag} rows")
            check(self.full["I"] == {0, 1}, "checkpoint omits visibility")
            self.full = None

    def commit(self, row):
        check(self.inside and self.tick == row["tick"], "frame mismatch")
        check(not self.affected, "changed voxels missing passage result")
        check(len(self.units) == row["units"] and len(self.posts) == row["posts"]
              and len(self.jobs) == row["jobs"] and len(self.rows["Y"]) == len(self.units),
              "unit, path, post or job count mismatch")
        check(self.wet == row["waterCount"] and self.barriers.total() == row["barriers"],
              "water or barrier count mismatch")
        check(self.ledger == [row["blueOre"], row["redOre"]] ==
              [self.rows["T"][s]["ore"] for s in (0, 1)], "end of frame ore mismatch")
        if not self.tick:
            check(len(self.columns) == self.header["size"], "incomplete map")
            self.initial = dict(ore=list(self.ledger), edits=len(self.edits), water=self.wet,
                                objects=len(self.objects), barriers=row["barriers"])
        if self.last:
            check(self.last["revision"] <= row["revision"] and self.last["waterRevision"] <= row["waterRevision"],
                  "world revision went backwards")
        if self.tick % 600 == 0 or row["result"]:
            check(self.full is not None, "missing checkpoint")
        self.checkpoint()
        if self.tick in self.probes:
            frame = self.probes.pop(self.tick)
            check(len(frame) == len(self.units) + len(self.posts), "probe count mismatch")
            for ref, expected in frame.items():
                obj = self.entity(ref)
                actual = (*obj["at"], obj["heading"], obj["hp"])
                check(actual == expected, f"probe {ref} expected {expected}, got {actual}")
                self.stats["unitProbes" if ref > 0 else "postProbes"] += 1
            self.stats["probeTicks"] += 1
        for ev in self.frame_events:
            f, kind = ev["fields"], ev["kind"]
            if kind == "construction":
                check(self.posts[f["post"]]["at"] == f["at"], "construction location mismatch")
            elif kind == "trained":
                check(self.units[f["unit"]]["key"] == f["key"], "trained unit mismatch")
            elif kind == "shot":
                # Production precedes fire control. A newly trained soldier can
                # fire or be hit before the first full unit record arrives.
                source, target = self.entity(f["source"]), self.entity(f["target"])
                check(source["side"] == ev["side"] != target["side"], "invalid firing side or target")
                if ev["phase"] == "step":
                    check(f["from"][::2] == source["at"][::2] and f["to"][::2] == target["at"][::2],
                          "shot XZ mismatch")
                    if f["weapon"] == "HE":
                        check(f["to"] == target["at"], "HE aim mismatch")
            elif kind == "damage":
                target = self.entity(f["target"])
                check(target["side"] == ev["side"], "invalid damage side")
                if ev["phase"] == "step":
                    check(target["at"] == f["at"], "damage position mismatch")
        for target, damage in self.damage.items():
            check(self.entity(target)["hp"] == damage["hp"], "damage result mismatch")
        self.damage.clear()
        if self.track_file:
            for uid, u in self.units.items():
                if uid in self.tracked:
                    continue
                emit(self.track_file, dict(tick=self.tick, time=self.time, **u))
                if u["hp"] <= 0:
                    self.tracked.add(uid)
        self.last = row
        self.inside = False
        self.changed.clear()


    def apply(self, tag, r):
        check(self.end is None, "records follow match footer")
        check(self.observation is None or tag == "E", "observation not followed by event")
        self.tags[tag] += 1
        if tag == 'H':
            check(self.sequence == 1 and 0 < r["size"] <= 8192 and r["tickSeconds"] > 0,
                  "invalid header")
            self.header = r
            self.vision = [Vision(r["size"] ** 2) for _ in range(2)]
        elif tag == '[':
            check(not self.inside and r["tick"] == self.tick+1, "non-contiguous tick")
            self.tick, self.time, self.inside = r["tick"], r["time"], True
            check(math.isclose(self.tick*self.header["tickSeconds"], self.time, abs_tol=1e-7),
                  "simulation time drift")
        elif tag == ']':
            self.commit(r)
        elif tag == '~':
            check(not self.inside and r["tick"] == self.tick, "incorrect between-tick update")
        elif tag == '=':
            check(self.full is None, "nested checkpoint")
            self.full = defaultdict(set)
        elif tag == 'Z':
            self.checkpoint()
            check(self.last and not self.inside and r["tick"] == self.tick and r["time"] == self.time and
                  self.ledger == [r["blueOre"], r["redOre"]] and r["result"] == self.last["result"],
                  "footer mismatch")
            self.end = r
        elif tag in self.rows:
            self.update_row(tag, r)
        elif tag == 'I':
            self.vision[r["side"]].patch(r)
            if self.full is not None and r["full"]:
                self.full["I"].add(r["side"])
        elif tag == '@':
            self.observation = r
        elif tag == 'E':
            self.event(r)
        elif tag == 'Q':
            check(r["id"] not in self.plans and sum(o["cost"] for o in r["actions"]) == r["cost"]
                  and math.isclose(sum(o["work"] for o in r["actions"]), r["work"]), "invalid project plan")
            self.plans[r["id"]] = r
        elif tag == 'F':
            if r["shot"] and r["cue"] == 1:
                check(self.blasts[r["shot"]] == r["at"], "blast feedback position mismatch")
                self.blast_cues.add(r["shot"])
        else:
            self.terrain(tag, r)

    def entries(self, path, recover=False):
        """Consume the stream in order, yielding each entry after applying it."""
        with (nullcontext(path) if hasattr(path, "read") else Path(path).open("rb")) as source:
            for self.sequence, (tag, row) in enumerate(records(source, recover), 1):
                try:
                    self.apply(tag, row)
                except (ValueError, KeyError, IndexError, TypeError) as ex:
                    raise ValueError(f"record {self.sequence} tag {tag} tick {self.tick}: {ex}") from ex
                if self.delta_file:
                    emit(self.delta_file, dict(seq=self.sequence, tick=self.tick, tag=tag, data=row))
                yield tag, row
                if tag == ']':
                    self.frame_events.clear()
        check(self.last and (self.end or recover), "no complete frame or missing footer, try --recover")
        if self.end:
            check(not self.probes, "unmatched probe ticks")
            check(not self.decisions and not any(s is not None for s in self.orders.values()),
                  "unresolved decisions or orders")
            rounds = self.rows["R"][0]["rounds"]
            check(self.pending == {r["shot"] for r in rounds if self.shots[r["shot"]]["weapon"] != "Bullet"},
                  "unaccounted unresolved shots")
            result = self.end["result"]
            if result:
                alive = {p["side"] for p in self.posts.values() if p["kind"] == 0 and p["hp"] > 0}
                check(alive == {1: {0}, 2: {1}, 3: set()}[result], "winner not supported by HQ state")

    def frames(self, path, recover=False):
        """Yield self at every completed tick. Exhaust the iterator to verify the footer."""
        for tag, _ in self.entries(path, recover):
            if tag == ']':
                yield self

    def summary(self):
        audit = dict(header=self.header, initial=self.initial, lastTick=self.last, end=self.end,
                     status="sealed" if self.end else "recovered", records=self.sequence,
                     tags=self.tags, events=self.events, stats=self.stats, weapons=self.weapons, orders=self.actions,
                     strategies=self.strategies, unresolvedShots=sorted(self.pending), movedUnits=len(self.moved),
                     ledger=self.transactions, balance=self.ledger, unusedProbeTicks=len(self.probes))
        return audit

    def require_pve(self):
        check(self.end and self.end["result"] and self.end["reason"] == "victory", "victory required")
        check(self.initial["ore"] == [self.header["startOre"]] * 2, "unusual starting resources")
        for kind in ("order", "doctrine", "think", "route", "motionEnd", "shot", "impact", "damage",
                     "explosion", "construction", "operation", "ore"):
            check(self.events[kind], f"missing {kind} coverage")
        check(self.stats["construction/built"], "missing completed building")
        for actor in ("player", "ai"):
            check(any(action.startswith(actor + "/") for action in self.actions), f"no orders from {actor}")
        check(self.stats["verifiedBlasts"] and self.stats["fractionalPositions"] and self.tags["G"],
              "expected projectile explosion, subcell movement and engineering evidence")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("file", type=Path)
    parser.add_argument("--recover", action="store_true", help="accept torn tail, keep only committed ticks")
    parser.add_argument("--require-pve", action="store_true", help="require complete battle and scenario coverage")
    for name, desc in (("report", "write JSON audit"), ("probes", "compare original poses CSV"),
                       ("events", "write event and decision JSONL"), ("deltas", "write all records as JSONL"),
                       ("tracks", "write per-tick unit states as JSONL")):
        parser.add_argument("--" + name, type=Path, help=desc)
    args = parser.parse_args()
    paths = [p.resolve() for p in (args.file, args.probes, args.report, args.events, args.deltas, args.tracks) if p]
    check(len(set(paths)) == len(paths), "input and output paths must differ")
    with ExitStack() as stack:
        def output(path):
            return stack.enter_context(path.open("w", encoding="utf-8", newline="\n")) if path else None
        match = Match(args.probes, events=output(args.events), deltas=output(args.deltas), tracks=output(args.tracks))
        for _ in match.frames(args.file, args.recover):
            pass
        if args.require_pve:
            match.require_pve()
        summary = json.dumps(match.summary(), ensure_ascii=False, allow_nan=False, indent=2)
        if args.report:
            args.report.write_text(summary + "\n", encoding="utf-8")
        print(summary)


if __name__ == "__main__":
    try:
        main()
    except (ValueError, KeyError, OSError, zlib.error, struct.error) as error:
        sys.exit(f"FVR audit failed: {error}")

