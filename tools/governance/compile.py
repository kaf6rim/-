"""Build the engine-free asmdef graph or run one isolated test using Unity's SDK."""
import argparse
import csv
import hashlib
import json
from pathlib import Path
import subprocess
import sys
import tempfile

from assemblies import ROOT, FOGVALE, discover, load, require

STRATEGY = ROOT/"tools/unity/strategy"
RUN = {
    "Isolation":"System.Console.WriteLine(Isolation.Run());",
    "Contracts":"Contracts.Run(args[0]);", "Crisis":"Crisis.Run(args[0]);",
    "Duels":"Duels.Run(args[0]);", "MapChecks":"MapChecks.Run(args[0],bool.Parse(args[1]));",
    "IdTests":"IdTests.Run();",
    "DesignTables":"System.IO.File.WriteAllText(args[0],DesignTables.Generate(args[1]));"
}
FIXTURE = {"Duels":"Arena.cs", "Travel":"TravelSetup.cs"}


def command(*args):
    subprocess.run(args, cwd=ROOT, check=True)


def digest(files):
    return {p.relative_to(ROOT).as_posix(): hashlib.sha256(p.read_bytes()).hexdigest()
            for p in sorted(set(files))}


def build(editor, dest, test, options, module=None, domain=None):
    sdk = editor/"Data/DotNetSdk"
    dotnet = sdk/"dotnet.exe"
    compiler = sorted((sdk/"sdk").glob("*/Roslyn/bincore/csc.dll"))[-1]
    runtime = load(compiler.with_name("csc.runtimeconfig.json"))["runtimeOptions"]
    pack = sorted((sdk/"packs/Microsoft.NETCore.App.Ref").glob("*/ref/"+runtime["tfm"]))[-1]
    order = [unit for unit in discover() if unit["role"]=="simulation"]
    if module:
        names = {"Fogvale."+module}
        for unit in reversed(order):
            if unit["name"] in names:
                names.update(unit["references"])
        order = [u for u in order if u["name"] in names]
        require(len(names)==len(order), "Unknown engine-free module")
        if domain:
            test = module+"Checks"
    libraries = {}
    fixtures = []
    if test:
        program = (ROOT/"tools/parallel" if test=="IdTests" else STRATEGY)/(test+".cs")
        if test=="Isolation":
            program=ROOT/"tools/parallel/ai/Isolation.cs"
        if domain:
            require(domain in load(ROOT/"tools/parallel/owners.json")["domains"],"Unknown domain")
            program=ROOT/"tools/parallel/tests"/domain/(module+"Checks.cs")
        fixtures.append(program)
        if test in FIXTURE:
            fixtures.append(STRATEGY/FIXTURE[test])
    sources = [ROOT/FOGVALE/path for u in order for path in [u["path"], *u["aliases"], *u["files"]]]
    inputs = sources + fixtures + [Path(__file__), Path(__file__).with_name("layers.json"),
                                   Path(__file__).with_name("assemblies.py")]
    before = digest(inputs)
    with tempfile.TemporaryDirectory(prefix="fogvale-compile-") as tmp:
        scratch = Path(tmp)
        def compile_one(name, files, refs, *, main=False, defines=()):
            target = dest/(name+".dll")
            flags = ["/nostdlib+", "/optimize+", "/langversion:9", "/deterministic+",
                     "/target:"+("exe" if main else "library"), f'/out:"{target}"']
            flags.extend("/define:"+d for d in defines)
            flags.extend(f'/reference:"{lib}"' for lib in [*sorted(pack.glob("*.dll")), *refs])
            flags.extend(f'"{f}"' for f in files)
            rsp = scratch/"build.rsp"
            rsp.write_text("\n".join(flags)+"\n", encoding="utf-8-sig")
            command(dotnet,compiler,"/nologo","/noconfig","@"+str(rsp))
            return target

        # Friend access is granted only to this runner, never to game layers.
        if test and not domain:
            friend = scratch/"TestFriend.cs"
            friend.write_text(f'[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("{test}")]',
                              encoding="utf8")
        for unit in order:
            name = unit["name"]
            files = [ROOT/FOGVALE/p for p in unit["files"]]
            defines = []
            if test and not domain:
                files.append(friend)
            if name=="Fogvale.World" and test in FIXTURE:
                files.append(STRATEGY/FIXTURE[test])
                defines.append("STRATEGY")
            libraries[name] = compile_one(name, files, [libraries[r] for r in unit["references"]], defines=defines)
            print(name, "->", ", ".join(unit["references"]) or "(base library only)", flush=True)
        if test:
            files = [program]
            if test in RUN:
                runner = scratch/"Main.cs"
                runner.write_text("static class ProbeEntry { static void Main(string[] args) { "+
                                  RUN[test]+" } }",encoding="utf8")
                files.append(runner)
            app = compile_one(test,files,libraries.values(),main=True,
                              defines=["STRATEGY"] if test=="Duels" else [])
            (dest/(test+".runtimeconfig.json")).write_text(json.dumps({"runtimeOptions":{
                "tfm":runtime["tfm"],"framework":runtime["framework"]}}),encoding="utf8")
    with (dest/("inputs.csv" if test=="Duels" else "sources.csv")).open("w",encoding="utf8",newline="") as f:
        out=csv.writer(f)
        out.writerow(("Hash","Name"))
        out.writerows((h,p) for p,h in before.items())
    if test=="DesignTables":
        rules = [p for p in sources if p.name=="TrialRules.cs"]
        require(len(rules)==1, "Expected one TrialRules.cs for design tables")
        options = [*options, rules[0].relative_to(ROOT).as_posix()]
    if test and test!="League":
        command(dotnet,app,*options)
    require(before==digest(inputs), "Source changed during compilation or test")


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--editor",type=Path,required=True)
    parser.add_argument("--output",type=Path)
    parser.add_argument("--test",choices=[*RUN,"Travel","League"])
    parser.add_argument("--check",action="store_true")
    parser.add_argument("--sweep",action="store_true")
    parser.add_argument("--module",help="Compile this simulation layer and its direct/transitive prerequisites")
    parser.add_argument("--domain",help="Run a public API test for the selected module")
    a=parser.parse_args()
    require(not (a.module and a.test) and (not a.domain or a.module), "Conflicting probe options")
    if a.test=="DesignTables":
        target=ROOT/"docs/design/PARAMETERS.md"
        with tempfile.TemporaryDirectory(prefix="fogvale-tables-") as directory:
            file=Path(directory)/"PARAMETERS.md"
            build(a.editor,Path(directory),a.test,[file])
            result=file.read_text(encoding="utf8")
        if a.check:
            require(target.read_text(encoding="utf-8-sig")==result,
                    "PARAMETERS.md differs from World. Review and run tools/unity/strategy/tables.ps1")
            print("OK docs/design/PARAMETERS.md")
        else:
            target.parent.mkdir(parents=True,exist_ok=True)
            target.write_text(result,encoding="utf8",newline="\n")
            print("Wrote docs/design/PARAMETERS.md")
        return
    require(not a.check and a.output is not None, "A fresh --output is required")
    dest=(ROOT/a.output).resolve()
    dest.mkdir(parents=True,exist_ok=False)
    opts=[dest]
    if a.test=="MapChecks":
        opts.append(str(a.sweep))
    build(a.editor,dest,a.test,opts,a.module,a.domain)


if __name__=="__main__":
    try:
        main()
    except (ValueError, OSError, KeyError, IndexError, subprocess.CalledProcessError) as exc:
        sys.exit(f"Independent compile or probe failed: {exc}")
