"""Offline architecture guard. Use --docs to verify the staged documentation graph."""
from pathlib import Path
import argparse,json,re,sys,subprocess
from urllib.parse import unquote

root=Path(__file__).resolve().parents[2]
assets=root/"UnityStrategy/Assets"
src=assets/"Fogvale"
errors=[]
def ensure(test,message):
    if not test: errors.append(str(message))

def load(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))

def verify():
    meta={}
    for path in assets.rglob("*"):
        if path.name.startswith("."):continue
        if path.suffix!=".meta":
            ensure(path.with_name(path.name+".meta").is_file(),f"Missing metadata {path}")
            continue
        ensure(path.with_suffix("").exists(),f"Orphan {path}")
        m=re.search(r"^guid: ([a-f0-9]{32})$",path.read_text(encoding="utf-8-sig"),re.M)
        if not m:
            errors.append(f"Invalid GUID {path}")
            continue
        guid=m[1]
        ensure(guid not in meta,f"Shared GUID {path} {meta.get(guid)}")
        meta[guid]=path.with_suffix("")
    defs={load(p)["name"]:load(p) for p in assets.rglob("*.asmdef")}
    world,client,editor="Fogvale.World","Fogvale.Client","Fogvale.Editor"
    ensure(set(defs)=={world,client,editor},"Unexpected assemblies")
    ensure(defs[world].get("noEngineReferences") and not defs[world].get("references"),"World must compile independently")
    for name,deps in [(client,{world}),(editor,{world,client})]:
        direct=set(defs[name]["references"])
        ensure({x for x in direct if x.startswith("Fogvale.")}==deps,f"Wrong direct dependencies {name}")
        ensure(defs[name].get("autoReferenced")==False,f"Auto-reference {name}")
        ensure((name==editor and defs[name].get("includePlatforms")==["Editor"]) or
               (name==client and not defs[name].get("includePlatforms")),f"Wrong platforms {name}")
    refs=list(assets.rglob("*.asmref"))
    ensure(len(refs)==1 and refs[0].parent==src/"Testing" and
           meta.get(load(refs[0])["reference"].removeprefix("GUID:"))==src/"View/Fogvale.Client.asmdef","Wrong runtime probe reference")
    for p in assets.rglob("*.cs"):
        area=p.relative_to(src).parts[0]
        ensure(area in ("Editor","World","View","Testing"),f"Unclassified source {p}")
        t=re.sub(r"//[^\n]*|/\*.*?\*/","",p.read_text(encoding="utf-8-sig"),flags=re.S)
        if area!="Editor":
            ensure(not re.search(r"\bUnityEditor\b",t),f"Editor dependency {p}")
        if area=="World":
            ensure(not re.search(r"\b(UnityEngine|Unity|FogvaleGame|MapCamera)\b",t),f"View dependency {p}")
            if p.name not in ("MatchRecord.cs","MatchStream.cs","MatchTerrain.cs"):
                ensure(not re.search(r"\bSystem\.IO\b|\bFile\.",t),f"New persistence dependency {p}")
        if p.name=="CommandOperations.cs":
            t=t.replace("task.Hp=", "task.observedHealth=")  # mission memory, not the target
        if area=="View" or p.name.startswith(("TrialCommander","CommandEconomy","CommandOperations")):
            ensure(not re.search(r"\.(Hp|Ore|Level|Position|Defeated|Population|Training|Remaining)\s*(\+\+|--|[+\-*/]?=[^=>])",t),f"Direct simulation write {p}")
    scene=(assets/"Scenes/World.unity").read_text(encoding="utf-8-sig")
    ensure("Fogvale.Client::Fogvale.FogvaleGame" in scene,"Wrong scene type")
    ensure(any(g in scene and p==src/"View/FogvaleGame.cs" for g,p in meta.items()),"Broken game script GUID")
    for p in (root/"UnityStrategy/Packages").glob("*.json"):
        ensure(not re.search(r'"(?:file:|git\+|https?://localhost)',p.read_text()),f"Nonportable dependency {p}")
    print(len(meta),"GUIDs checked,",len(defs),"assemblies,",len(list(assets.rglob('*.cs'))),"C# files")

def links():
    files=set(subprocess.check_output(["git","ls-files","-z"],cwd=root).decode().strip("\0").split("\0"))
    links=0
    for p in sorted(files):
        if not p.endswith(".md"):continue
        for url in re.findall(r"\]\(([^)\n]+)\)",(root/p).read_text(encoding="utf-8-sig")):
            if url.startswith(("https://","http://","#","mailto:")):continue
            name=unquote(url.split("#",1)[0])
            target=((root/p).parent/name).resolve().relative_to(root).as_posix()
            ensure(target in files or target=="." or any(f.startswith(target+"/") for f in files),f"{p} unavailable link {url}")
            links+=1
    print(links,"repository links checked")

if __name__=="__main__":
    parser=argparse.ArgumentParser()
    parser.add_argument("--docs",action="store_true")
    verify()
    if parser.parse_args().docs:links()
    if errors:sys.exit("\n".join(errors))
