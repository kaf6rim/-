"""独立还原多阵营 FVR2 对局并校验数据，Python 3.10+ 标准库即可。

在项目根目录运行

    python -B tools/unity/strategy/fvr2.py match.fvr --report audit.json --metrics teams.csv
    python -B tools/unity/strategy/fvr2.py match.fvr --ledger ore.csv --decisions thinking.csv
    python -B tools/unity/strategy/fvr2_test.py

原始文件始终只读。正式旧版 FVR1 数据仍由 tools/unity/recording/fvr.py 验算。
原始档案及 SHA-256 清单见 reports/strategy/investigation/manifest.csv。
两种格式共用 recording/FORMAT.md 所述的坐标、压缩块、事件、视野和轨迹定义。

FVR2 头 H 在 tickSeconds 后保存 run、startOre、阵营数、各方控制身份和公共矿点列表。
S 是可选的初始焦土行，Z 行号后跟地图宽度个强度字节。缺少该行时按全零读取。
T 增加淘汰标记、应急补员倒计时和最后遭空袭时间。P 增加已填格数、额外矿石与工时、
各采集器的分数余款。N 以建筑 ID 保存按顺序施工的所有填筑格。方括号结束标志和 Z 尾部
两处余额均按阵营 0 至 N−1 的顺序保存。胜者编号为阵营索引加一，−1 同归于尽，0 未决。

帧、动作及地形按 seq 处理。Match.frames(path) 逐步还原全状态，Match.entries(path)
逐记录更新，耗尽迭代器才校验尾部。恢复只丢弃末尾未提交部分，完整块 CRC 错误仍拒绝。
团队统计中的 Tick 字段须乘以 header.tickSeconds。budgetTicks 与 decisionStateTicks
从该次决策持续到下次决策、被淘汰或记录结束。unitDeaths 与 postDeaths 包含淘汰时清场，
战斗击杀应按 damage 事件统计。deposits 按阵营和采集器 ID 分账，mineSources 仅计入
实际到账来源。命令可在同一步触发，ledger 必须保持原始 seq 顺序。storage 是记录文件
占用，decodeSeconds 是离线工具执行耗时，两者都不能代表游戏帧率。
"""
import argparse
from collections import Counter
from contextlib import ExitStack, nullcontext
import csv
import json
import math
import statistics
from pathlib import Path
import struct
import sys
import time
import zlib

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "recording"))
import fvr
from fvr import check, emit, Vision


class Reader(fvr.Reader):
    def parse(self, tag, size):
        if tag == "H":
            row = dict(format="FVR2", utc=self.string(), game=self.string(), engine=self.string(),
                       balance=self.string(), seed=self.one("q"), landscape=self.string())
            row.update(self.fields("7i2d", "size heightRange minXZ floorY maxY landscapeSeed layoutPass angle tickSeconds"))
            row.update(run=self.string(), startOre=self.one())
            self.sides = self.one()
            check(2 <= self.sides <= 64, "invalid faction count")
            row.update(sides=self.sides, identities=[self.string() for _ in range(self.sides)],
                       mines=[self.xyz() for _ in self.count()])
            return row
        if tag == "N":
            post, size = self.get("ii")
            start = self.pos
            steps = [self.get("3i") for _ in self.count()]
            check(self.pos-start == size, "bad foundation plan size")
            return dict(id=post, fillSteps=steps)
        if tag == "S":
            z = self.one()
            start = self.pos
            self.pos += size
            check(self.pos <= len(self.raw), "truncated scorch map")
            return dict(z=z, scorch=list(self.raw[start:self.pos]))
        if tag == "]":
            row = self.fields("5i", "tick result units posts jobs")
            row["ore"] = list(self.get(f"{self.sides}i"))
            row.update(self.fields("qqii", "revision waterRevision waterCount barriers"))
            return row
        if tag == "Z":
            return dict(tick=self.one(), time=self.one("d"), utc=self.string(), result=self.one(),
                        reason=self.string(), ore=list(self.get(f"{self.sides}i")))
        return super().parse(tag, size)

    def row(self, tag):
        row = super().row(tag)
        if tag == "T":
            row.update(self.fields("?dd", "defeated rescue lastAirHit"))
        elif tag == "P":
            row.update(self.fields("ii2d", "filled fillCost fillSeconds remainder"))
        return row


def blocks(source, recover, storage):
    check(source.read(4) == b"FVR2", "expected FVR2, use recording/fvr.py for legacy FVR1")
    storage.update(bytes=4, rawBytes=0, blocks=0)
    while head := source.read(16):
        if recover and len(head) < 16:
            return
        check(len(head) == 16, "truncated header")
        index, size, length, crc = struct.unpack("<4I", head)
        check(index == storage["blocks"], "discontinuous blocks")
        check(0 < size <= 134217728 and 0 < length <= 135266304, f"block {index} oversize")
        packed = source.read(length)
        if recover and len(packed) < length:
            return
        check(len(packed) == length, f"truncated block {index}")
        codec = zlib.decompressobj(-15)
        raw = codec.decompress(packed, size+1)
        check(codec.eof and not codec.unused_data and len(raw) == size and zlib.crc32(raw) == crc,
              f"block {index} length, deflate or CRC mismatch")
        storage["bytes"] += length+16
        storage["rawBytes"] += size
        storage["blocks"] += 1
        yield index, raw


def records(source, recover, storage):
    sides = size = 0
    pending = []
    for index, raw in blocks(source, recover, storage):
        reader = Reader(raw)
        reader.sides = sides
        while reader.pos < len(raw):
            start = reader.pos
            tag = chr(reader.one("B"))
            try:
                row = reader.parse(tag, size)
                if tag == "H":
                    size, sides = row["size"], row["sides"]
            except (KeyError, IndexError, ValueError, struct.error) as exc:
                raise ValueError(f"block {index} offset {start} tag {tag!r}: {exc}") from exc
            if not recover:
                yield tag, row
            else:
                pending.append((tag, row))
                if tag in "]Z":
                    yield from pending
                    pending.clear()


class Match(fvr.Match):
    """Use inherited frame iteration, terrain edits, vision, decision and combat checks."""
    def __init__(self, *args, ledger_file=None, decision_file=None, **kwargs):
        super().__init__(*args, **kwargs)
        self.rows["N"] = {}
        self.storage, self.eliminated, self.factions = {}, {}, []
        self.sides = range(0)
        self.mine_sources, self.last_source_tick = [], {}
        self.ledger_file, self.decision_file = ledger_file, decision_file
        self.states, self.budgets, self.window = [], [], {}
        self.order_types = {}
        self.rejections = []
        self.scorch = {}

    def apply(self, tag, row):
        if tag == "H":
            check(self.sequence == 1 and 0 < row["size"] <= 8192 and row["tickSeconds"] > 0,
                  "invalid header")
            self.tags[tag] += 1
            self.header = row
            self.sides = range(row["sides"])
            self.vision = [Vision(row["size"] ** 2) for _ in self.sides]
            self.ledger = [None for _ in self.sides]
            self.transactions = [Counter() for _ in self.sides]
            self.mine_sources = [Counter() for _ in self.sides]
            self.factions = [Counter() for _ in self.sides]
            self.states = [Counter() for _ in self.sides]
            self.budgets = [Counter() for _ in self.sides]
            self.rejections = [Counter() for _ in self.sides]
            for x, y, z in row["mines"]:
                self.index(math.floor(x+.5), math.floor(z+.5))
        elif tag == "S":
            check(self.tick < 0 and row["z"] in self.columns and row["z"] not in self.scorch, "invalid scorch row")
            self.scorch[row["z"]] = bytes(row["scorch"])
            self.tags[tag] += 1
        elif tag == "Z":
            check(self.end is None and not self.observation, "unexpected footer")
            self.tags[tag] += 1
            self.checkpoint()
            check(self.last and not self.inside and row["tick"] == self.tick and row["time"] == self.time
                  and row["result"] == self.last["result"] and self.ledger == row["ore"],
                  "footer mismatch")
            self.end = row
        else:
            if tag == "[" and row["tick"] > 0:
                # Count occupancy at the beginning of the interval, including
                # orders placed between ticks and the final step of a queue.
                for s, team in self.rows["T"].items():
                    if not team["defeated"]:
                        m = self.factions[s]
                        m["storageFullTicks"] += team["ore"] >= team["capacity"]
                        m["rescueTicks"] += team["rescue"] > 0
                        m["queueTicks"] += bool(team["queue"])
            if tag in ("I", "@", "Q"):
                check(row["side"] in self.sides, "invalid side")
            super().apply(tag, row)

    def update_row(self, tag, row):
        rid = row["id"]
        if tag not in "UPT":
            if tag == "K":
                check(rid in self.sides, "invalid side for remembered objects")
            super().update_row(tag, row)
            return
        if self.full is not None:
            check(rid not in self.full[tag], "duplicate checkpoint row")
            self.full[tag].add(rid)
        old = self.rows[tag].get(rid)
        if tag == "T":
            check(rid in self.sides, "bad team")
            if self.ledger[rid] is None:
                self.ledger[rid] = row["ore"]
            check(self.ledger[rid] == row["ore"], f"side {rid} ledger mismatch")
            check(not old or not old["defeated"] or row["defeated"], "elimination was reversed")
            check(math.isfinite(row["rescue"]), "invalid rescue timer")
        else:
            side = row["side"]
            check(rid > 0 and side in self.sides and math.isfinite(row["heading"]), "invalid object")
            stats = self.factions[side]
            if old:
                key = "key" if tag == "U" else "kind"
                check(old["side"] == side and old[key] == row[key], f"{tag}{rid} identity changed")
                if tag == "U" and old["at"] != row["at"]:
                    self.moved.add(rid)
                    self.stats["positionChanges"] += 1
                    stats["positionChanges"] += 1
                    if any(a != math.trunc(a) for a in row["at"]):
                        self.stats["fractionalPositions"] += 1
                if old["hp"] > 0 >= row["hp"]:
                    loss = "unitDeaths" if tag == "U" else "postDeaths"
                    self.stats[loss] += 1
                    stats[loss] += 1
            if tag == "P":
                check(row["filled"] >= 0 and row["fillCost"] >= 0 and math.isfinite(row["remainder"]),
                      "invalid post accounting")
        self.rows[tag][rid] = row

    def close_window(self, side):
        d = self.window.pop(side, None)
        if d is None:
            return
        duration = self.tick - d["tick"]
        self.states[side][d["state"]] += duration
        self.budgets[side][d["budget"]] += duration
        if self.decision_file:
            self.decision_file.writerow(dict(d, endTick=self.tick))

    def event(self, row):
        side, kind, f = row["side"], row["kind"], row["fields"]
        check(side in self.sides or side == -1, f"invalid event side {side}")
        if side in self.sides:
            m = self.factions[side]
            m["events"] += 1
            if kind == "think":
                self.close_window(side)
                m["decisions"] += 1
                m["lastThinkTick"] = self.tick
                if f.get("airAlarm"):
                    m.setdefault("firstAirAlarmTick", self.tick)
                self.window[side] = dict(side=side, tick=self.tick, decision=f["decision"], state=f["state"],
                                         budget="", ore=f["ore"], used=f["used"], population=f["population"],
                                         targets=f["targets"], knownHQ=f["knownHQ"], airAlarm=f["airAlarm"],
                                         accepted=0, rejected=0, actions=0)
            elif kind == "decided":
                self.window[side].update(budget=f["budget"], actions=f["actions"])
            elif kind == "order":
                m["orders"] += 1
                m["lastOrderTick"] = self.tick
                self.order_types[f["id"]] = (f.get("key"), f["actor"], f["action"])
            elif kind == "outcome":
                key, actor, action = self.order_types.pop(f["id"])
                result = "accepted" if f["ok"] else "rejected"
                m[result] += 1
                if actor == "ai":
                    self.window[side][result] += 1
                if f["ok"]:
                    m["lastAcceptedTick"] = self.tick
                    if key in ("aa", "Flak") and action in ("train", "build", "rebuild"):
                        m.setdefault("firstAAOrderTick", self.tick)
                else:
                    self.rejections[side][f"{action}/{key or '-'}/{f['reason']}"] += 1
            elif kind == "eliminated":
                check(side not in self.eliminated, "duplicate elimination")
                self.eliminated[side] = self.tick
                self.close_window(side)
            elif kind == "construction":
                m["site_" + f["state"]] += 1
                if f["state"] == "built" and f["key"] == "Flak":
                    m.setdefault("firstFlakTick", self.tick)
            elif kind == "damage":
                m["hpLost"] += f["loss"]
            elif kind == "pad":
                # Checkpoint snapshots also include old ruins. Each successful
                # foundation operation has one event, even when the post dies.
                m["filledVoxels"] += 1
            elif kind in ("shot", "explosion", "trained", "impact", "operation"):
                m[kind] += 1
                if kind == "shot":
                    m.setdefault("firstShotTick", self.tick)
                    m["lastShotTick"] = self.tick
        if kind != "ore":
            super().event(row)
            return
        check(side in self.sides and not self.observation, "invalid transaction")
        # Same-tick deposits from different mines are applied one by one in wire order.
        self.ledger[side] += f["delta"]
        check(self.ledger[side] == f["balance"] >= 0, f"side {side} transaction mismatch")
        self.transactions[side][f["reason"]] += f["delta"]
        m["transactions"] += 1
        m["inflow" if f["delta"] > 0 else "outflow"] += abs(f["delta"])
        if f["reason"] == "mine":
            post = self.posts[f["post"]]
            check(post["side"] == side and post["kind"] == 3, "wrong mine source")
            self.mine_sources[side][post["id"]] += f["delta"]
            if self.last_source_tick.get(side) == self.tick:
                m["extraDepositsSameTick"] += 1
            self.last_source_tick[side] = self.tick
        self.events[kind] += 1
        if self.ledger_file:
            self.ledger_file.writerow(dict(seq=self.sequence, tick=self.tick, side=side, **f))
        ev = dict(seq=self.sequence, tick=self.tick, time=self.time, phase="step" if self.inside else "between", **row)
        self.frame_events.append(ev)
        emit(self.event_file, ev)


    def checkpoint(self):
        if self.full is None:
            return
        for tag in self.rows:
            check(self.full[tag] == self.rows[tag].keys(), f"checkpoint omits {tag} rows")
        check(self.full["I"] == set(self.sides) == self.rows["T"].keys() == self.rows["K"].keys(),
              "checkpoint omits faction data")
        self.full = None

    def validate_events(self):
        for ev in self.frame_events:
            f, kind, side = ev["fields"], ev["kind"], ev["side"]
            if kind == "construction":
                check(self.posts[f["post"]]["at"] == f["at"], "construction location mismatch")
            elif kind == "trained":
                check(self.units[f["unit"]]["key"] == f["key"], "trained unit mismatch")
                if self.posts[f["post"]]["kind"] == 0 and f["key"] == "worker":
                    self.factions[side]["rescuedWorkers"] += 1
                if f["key"] == "aa":
                    self.factions[side].setdefault("firstMobileAATick", self.tick)
            elif kind == "foundation":
                post = self.posts[f["post"]]
                plan = self.rows["N"][post["id"]]["fillSteps"]
                check(post["side"] == side and len(plan) == f["count"] and post["fillCost"] == f["ore"]
                      and post["fillSeconds"] == f["work"], "foundation budget mismatch")
            elif kind == "pad":
                # A later blast in the same step may already have removed the filled block.
                post = self.posts[f["post"]]
                plan = self.rows["N"][post["id"]]["fillSteps"]
                check(0 < f["progress"] <= post["filled"] <= len(plan) and
                      plan[f["progress"]-1] == f["at"] and f["at"] in self.changed,
                      "foundation terrain mismatch")
            elif kind == "eliminated":
                check(any(p["kind"] == 0 and p["side"] == side and p["at"] == f["at"] and p["hp"] == 0
                          for p in self.posts.values()), "elimination without lost HQ")
                check(not any(obj["side"] == side and obj["hp"] > 0 for tag in "UP"
                              for obj in self.rows[tag].values()), "surviving asset after elimination")
            elif kind == "shot":
                source = self.entity(f["source"])
                if f["target"] == 0:
                    check(f["weapon"] == "HE" and f.get("mission", 0) > 0
                          and f.get("aim") == f["to"] and source["side"] == side
                          and f["source"] > 0, "invalid mission shot")
                    if ev["phase"] == "step":
                        check(f["from"][::2] == source["at"][::2], "mission origin mismatch")
                    continue
                target = self.entity(f["target"])
                check(source["side"] == side != target["side"], "invalid shot side")
                if ev["phase"] == "step":
                    check(f["from"][::2] == source["at"][::2] and f["to"][::2] == target["at"][::2],
                          "shot XZ mismatch")
                    if f["weapon"] == "HE":
                        check(f["to"] == target["at"], "HE aim mismatch")
            elif kind == "damage":
                target = self.entity(f["target"])
                check(target["side"] == side, "invalid damage side")
                if ev["phase"] == "step":
                    check(target["at"] == f["at"], "damage position mismatch")
        for target, damage in self.damage.items():
            obj = self.entity(target)
            cleared = self.eliminated.get(obj["side"]) == self.tick and obj["hp"] == 0
            check(obj["hp"] == damage["hp"] or cleared, "damage result mismatch")
        self.damage.clear()

    def commit(self, row):
        check(self.inside and self.tick == row["tick"], "frame mismatch")
        check(not self.affected, "changed voxels missing passage result")
        check(len(self.units) == row["units"] == len(self.rows["Y"])
              and len(self.posts) == row["posts"] == len(self.rows["N"])
              and len(self.jobs) == row["jobs"], "unit, post, path, foundation or job count mismatch")
        check(self.wet == row["waterCount"] and self.barriers.total() == row["barriers"],
              "water or barrier count mismatch")
        teams = self.rows["T"]
        check(self.ledger == row["ore"] == [teams[s]["ore"] for s in self.sides], "end of frame ore mismatch")
        if self.tick == 0:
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
            check(len(frame) == len(self.units)+len(self.posts), "probe count mismatch")
            for ref, expected in frame.items():
                obj = self.entity(ref)
                check((*obj["at"], obj["heading"], obj["hp"]) == expected, f"probe {ref} mismatch")
                self.stats["unitProbes" if ref > 0 else "postProbes"] += 1
            self.stats["probeTicks"] += 1
        self.validate_events()
        for s in self.sides:
            team = teams[s]
            check(team["defeated"] == (s in self.eliminated), f"side {s} elimination mismatch")
            m = self.factions[s]
            if not team["defeated"]:
                m["maxPopulationUsed"] = max(m["maxPopulationUsed"], team["used"])
        if self.track_file:
            for uid, u in self.units.items():
                if uid in self.tracked:
                    continue
                emit(self.track_file, dict(tick=self.tick, time=self.time, **u))
                if u["hp"] <= 0:
                    self.tracked.add(uid)
        self.last, self.inside = row, False
        self.changed.clear()

    def entries(self, path, recover=False):
        with (nullcontext(path) if hasattr(path, "read") else Path(path).open("rb")) as source:
            for self.sequence, (tag, row) in enumerate(records(source, recover, self.storage), 1):
                try:
                    self.apply(tag, row)
                except (ValueError, KeyError, IndexError, TypeError) as exc:
                    raise ValueError(f"record {self.sequence} tag {tag} tick {self.tick}: {exc}") from exc
                if self.delta_file:
                    emit(self.delta_file, dict(seq=self.sequence, tick=self.tick, tag=tag, data=row))
                yield tag, row
                if tag == "]":
                    self.frame_events.clear()
        check(self.last and (self.end or recover), "no complete frame or missing footer, try --recover")
        for s in self.sides:
            self.close_window(s)
        if self.end:
            check(not self.probes, "unmatched probe ticks")
            check(not self.decisions and not any(s is not None for s in self.orders.values()),
                  "unresolved decisions or orders")
            rounds = self.rows["R"][0]["rounds"]
            check(self.pending == {r["shot"] for r in rounds if self.shots[r["shot"]]["weapon"] != "Bullet"},
                  "unaccounted unresolved shots")
            result = self.end["result"]
            alive = {p["side"] for p in self.posts.values() if p["kind"] == 0 and p["hp"] > 0}
            check(alive == set(self.sides).difference(self.eliminated), "HQ status mismatch")
            check((not result and len(alive) > 1) or (result == -1 and not alive)
                  or (result > 0 and alive == {result-1}), "winner not supported by HQ state")

    def metrics(self):
        for s in self.sides:
            m = self.factions[s]
            team = self.rows["T"][s]
            row = dict(side=s, identity=self.header["identities"][s], defeated=team["defeated"],
                       eliminatedTick=self.eliminated.get(s), winner=self.end is not None and self.end["result"] == s+1,
                       balance=self.ledger[s], income=team["income"], population=team["population"], used=team["used"],
                       liveUnits=sum(u["side"] == s and u["hp"] > 0 for u in self.units.values()),
                       livePosts=sum(p["side"] == s and p["hp"] > 0 for p in self.posts.values()),
                       mineIncome=sum(self.mine_sources[s].values()), mineSources=len(self.mine_sources[s]),
                       exploredCells=len(self.vision[s].state)-self.vision[s].state.count(0))
            for key in ("decisions orders accepted rejected trained rescuedWorkers shot impact explosion hpLost "
                        "unitDeaths postDeaths transactions inflow outflow extraDepositsSameTick operation filledVoxels "
                        "site_build site_built site_rebuild site_destroyed site_interrupted "
                        "maxPopulationUsed queueTicks rescueTicks storageFullTicks").split():
                row[key] = m[key]
            for key in ("lastThinkTick lastOrderTick lastAcceptedTick firstShotTick lastShotTick firstAirAlarmTick "
                        "firstAAOrderTick firstMobileAATick firstFlakTick").split():
                row[key] = m.get(key)
            yield row

    def summary(self):
        report = super().summary()
        check(sum(m["filledVoxels"] for m in self.factions) == self.events["pad"], "fill totals differ")
        report.update(storage=self.storage, factions=list(self.metrics()), deposits=self.mine_sources,
                      decisionStateTicks=self.states, budgetTicks=self.budgets,
                      rejectedByActionAndReason=self.rejections)
        return report


class FrameLog:
    """Independent EXE frame probes mapped to the last completed simulation tick."""
    def __init__(self, path):
        with path.open(encoding="utf-8-sig", newline="") as source:
            self.rows = list(csv.DictReader(source))
        check(self.rows, "empty player frame log")
        self.cursor, self.ticks = 0, 0

    def compare(self, match):
        advanced = False
        while self.cursor < len(self.rows):
            row = self.rows[self.cursor]
            second = float(row["sec"])
            if second > match.time+.0001:
                break
            check(int(row["frame"]) == self.cursor and abs(second-match.time) < .0001,
                  f"player frame {self.cursor} not aligned with tick {match.tick}")
            if not advanced:
                live = sum(u["hp"] > 0 for u in match.units.values())
                rounds = len(match.rows["R"][0]["rounds"])
                self.ticks += 1
                advanced = True
            check(int(row["live"]) == live and int(row["shots"]) == rounds
                  and int(row["result"]) == match.last["result"], f"player frame mismatch at tick {match.tick}")
            self.cursor += 1

    def summary(self, match):
        check(not match.end or self.cursor == len(self.rows), "player frames past end")
        rows = self.rows[:self.cursor]
        check(rows, "no completed frame probes")
        def samples(key):
            return [float(r[key]) for r in rows if r[key]]
        def timings(key):
            values = sorted(samples(key))
            return dict(mean=round(statistics.fmean(values),3), median=statistics.median(values),
                        p95=values[math.ceil(.95*len(values))-1], max=values[-1])
        result = dict(frames=self.cursor, distinctTicks=self.ticks, wallMs=timings("wallMs"),
                      logicMs=timings("logicMs"), peakLive=max(samples("live")),
                      peakInFlight=max(samples("shots")), cpuMs=max(samples("cpuMs"),default=None),
                      peakWorkingMiB=max(samples("workingMiB"),default=0) or None,
                      peakManagedMiB=max(samples("managedMiB"),default=None))
        result["fps"] = round(1000*self.cursor / max(.001,sum(samples("wallMs"))),2)
        return result


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("file", type=Path)
    parser.add_argument("--recover", action="store_true", help="accept a torn tail only up to complete ticks")
    for name, desc in (("report", "write JSON audit"), ("probes", "compare original poses CSV"),
                       ("events", "write event and decision JSONL"), ("deltas", "write all records as JSONL"),
                       ("tracks", "write per-tick unit states as JSONL"), ("metrics", "write per-side CSV"),
                       ("ledger", "write ordered ore transactions CSV"), ("decisions", "write decision windows CSV"),
                       ("frames", "cross-check StrategyCheck frames.csv and summarize sampled timings")):
        parser.add_argument("--"+name, type=Path, help=desc)
    args = parser.parse_args()
    paths = [p.resolve() for p in vars(args).values() if isinstance(p,Path)]
    check(len(paths) == len(set(paths)), "input and output paths must differ")
    start = time.perf_counter()
    with ExitStack() as stack:
        def output(path):
            return stack.enter_context(path.open("w", encoding="utf8", newline="")) if path else None
        def table(path, names):
            if not path:
                return None
            writer = csv.DictWriter(output(path), fieldnames=names.split())
            writer.writeheader()
            return writer
        match = Match(args.probes, events=output(args.events), deltas=output(args.deltas), tracks=output(args.tracks),
                      ledger_file=table(args.ledger, "seq tick side post unit job key order shot reason delta balance"),
                      decision_file=table(args.decisions, "side tick endTick decision state budget ore used population "
                                          "targets knownHQ airAlarm accepted rejected actions"))
        frames = FrameLog(args.frames) if args.frames else None
        for _ in match.frames(args.file, args.recover):
            if frames:
                frames.compare(match)
        result = match.summary()
        if frames:
            result["playerFrames"] = frames.summary(match)
        if args.metrics:
            writer = csv.DictWriter(output(args.metrics), fieldnames=list(result["factions"][0]))
            writer.writeheader()
            writer.writerows(result["factions"])
        result["decodeSeconds"] = round(time.perf_counter()-start, 3)
        text = json.dumps(result, ensure_ascii=False, allow_nan=False, indent=2)
        if args.report:
            args.report.write_text(text+"\n", encoding="utf8")
        print(text)


if __name__ == "__main__":
    try:
        main()
    except (ValueError, KeyError, OSError, zlib.error, struct.error) as error:
        sys.exit(f"FVR2 audit failed: {error}")

