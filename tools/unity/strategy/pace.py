"""Per-second activity from actual FVR2 frames. No model replay, no input edits."""
from pathlib import Path
from collections import Counter, defaultdict
import csv, json, sys
from fvr2 import Match


def monitor(path):
    d = Path(path)
    source, = d.glob("*.fvr")
    m = Match()
    counts, peak, first, roles = Counter(), Counter(), {}, Counter()
    pairs, kills, levels, paid, army = Counter(), Counter(), {}, Counter(), Counter()
    claims = defaultdict(set)
    fighters, skirmishes = {}, {}
    last = defaultdict(lambda: -10000)
    teams = defaultdict(Counter)
    with (d/"seconds.csv").open("w", newline="") as f:
        w = csv.writer(f)
        w.writerow("sec alive moving building training participants fights shots scout rally orders starved".split())
        for frame in m.frames(source):
            t = frame.tick
            for ev in m.frame_events:
                fields, kind, s = ev["fields"], ev["kind"], ev["side"]
                if kind == "shot":
                    a, b = fields["source"], fields["target"]
                    target = m.entity(b)
                    pairs[f"{s}>{target['side']}"] += 1
                    last["shot"] = t
                    last["shots"] += 1
                    first.setdefault("shot",t)
                    if b < 0:
                        first.setdefault("post",t)
                    for u in (a,b):
                        if u > 0:
                            fighters[u] = t
                    x,_,z = target["at"]
                    skirmishes[x//64,z//64] = t
                    last["combat",s] = last["combat",target["side"]] = t
                elif kind == "sighted":
                    first.setdefault("sightedAI",t)
                elif kind == "task":
                    role = fields["role"]
                    roles[role] += 1
                    if role in ("Scout","Survey"):
                        last["scout"] = t
                    if role == "Rally":
                        last["rally"] = t
                elif kind == "ore" and fields["delta"] < 0:
                    paid[fields["reason"]] -= fields["delta"]
                elif kind == "trained":
                    army[str(s)+"/"+str(fields.get("key"))] += 1
                elif kind == "outcome" and fields["ok"]:
                    last["order",s] = last["order"] = t
                    last["orders"] += 1
                elif kind == "construction":
                    if fields["key"] in ("Command","Arsenal") and fields["state"] == "upgraded":
                        levels[f"{s}/{fields['key']}/{fields['level']}"] = round(t*.05,2)
                    if fields["key"] == "Extractor" and fields["state"] in ("build","rebuild","built"):
                        x,_,z = fields["at"]
                        claims[x,z].add(s)
            if t == 0:
                last["shots"] = last["orders"] = 0
            if t%20 or not t:
                continue
            alive = [u for u in m.units.values() if u["hp"]>0]
            moving = Counter(u["side"] for u in alive if u["speed"]>.1)
            build = {p["side"] for p in m.posts.values() if p["remaining"]>0 and p["hp"]>0}
            build.update(j["side"] for j in m.jobs.values() if j["state"]<4)
            train = {s for s,team in m.rows["T"].items() if team["queue"] or team["rescue"]>0}
            part = sum(t-v<100 for v in fighters.values())
            cells = sum(t-v<100 for v in skirmishes.values())
            poor = set()
            for s,team in m.rows["T"].items():
                if team["defeated"]:
                    continue
                a=teams[s]
                a["seconds"]+=1
                a["moving"]+=bool(moving[s])
                a["training"]+=s in train
                a["building"]+=s in build
                a["active"]+=t-last["combat",s]<100
                a["full"]+=team["ore"]>=team["capacity"]
                if team["ore"]<32 and s not in train:
                    poor.add(s)
                    a["starved"]+=1
                if not moving[s] and s not in build and s not in train and t-max(last["order",s],last["combat",s])>=100:
                    a["idle"]+=1
                    a["idlePoor"]+=s in poor
            row=dict(seconds=1, moving=bool(moving),building=bool(build),training=bool(train),
                     scout=t-last["scout"]<200,rally=t-last["rally"]<200,active=t-last["shot"]<100,
                     idle=not (moving or build or train) and t-max(last["order"],last["shot"])>=100,
                     starved=bool(poor),multiZone=cells>1,participants=part,orderWindow=t-last["order"]<100)
            counts.update(row)
            for k,v in dict(live=len(alive),fighters=part,zones=cells).items():
                peak[k]=max(peak[k],v)
            w.writerow((t//20,len(alive),sum(moving.values()),len(build),len(train),part,cells,last["shots"],
                        int(row["scout"]),int(row["rally"]),last["orders"],len(poor)))
            last["shots"]=last["orders"]=0
    r=dict(firstSeconds={k:round(v*.05,2) for k,v in first.items()},seconds=counts,peak=peak,
           avgFighters=round(counts["participants"]/max(1,counts["active"]),2),teams=teams,
           upgrades=levels,ordersByRole=roles,shots=pairs,trained=army,paid=paid,
           claimedBySeveral={str(x):sorted(v) for x,v in claims.items() if len(v)>1})
    (d/"pace.json").write_text(json.dumps(r,ensure_ascii=False,indent=2),encoding="utf8")
    print(d, r["firstSeconds"],counts,peak,flush=True)


if __name__ == "__main__":
    for arg in sys.argv[1:]:
        monitor(arg)

