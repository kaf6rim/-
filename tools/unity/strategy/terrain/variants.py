"""Rebuild the ore comparisons in an isolated copy. Never patch a running Unity project."""
import argparse
from pathlib import Path
import shutil
import subprocess
import sys
import os

here = Path(__file__).resolve().parent
world = here.parents[3] / "UnityStrategy/Assets/Fogvale/World"

def replace(path, old, new):
    text = path.read_text(encoding="utf-8")
    if text.count(old) != 1:
        raise ValueError(f"Source changed, review the fixture in {path.name}")
    path.write_text(text.replace(old, new), encoding="utf-8", newline="\n")

def run(mode, dest, jobs, count):
    tree = dest / "World"
    dest.mkdir(parents=True, exist_ok=False)
    shutil.copytree(world, tree)
    ore = tree / "Environment/FieldTerrain.cs"
    if mode != "default":
        replace(tree / "Generation/CampAtlas.cs", "if(OriginalMap)return ordered;", "if(ordered.Any())return ordered;")
    if mode in ("uniform", "distance", "profile", "reserved", "cost36"):
        # Only modify the survey order. The legal pad and dry spur checks remain in force.
        ordering = {
            "uniform": "Pads().OrderBy(p=>H(p.at.I,p.at.J,901))",
            "distance": "Pads().OrderBy(p=>Abs(p.at.Distance(center)-(frontier?20:65)))"
        }.get(mode)
        if ordering is None:
            fill = "36" if mode == "cost36" else "12"
            head = ""
            if mode == "profile":
                head = """double tpi=0;int points=0;
                for(int u=-80;u<=80;u+=16)for(int v=-80;v<=80;v+=16){
                    if(u*u+v*v>6400||!w.Inside(center.I+u,center.J+v))continue;
                    tpi+=center.Y-w.Top(center.I+u,center.J+v);points++;
                }
                int target=frontier?12:Max(0,Min(36,12+(int)(tpi/points)));
                """
                fill = "target"
            prefix = "frontier?valid.AsEnumerable():" if mode == "reserved" else ""
            ordering = f"""{head}var valid=Pads().ToList();
                var ordered={prefix}valid.Take(64).OrderBy(p=>Abs(p.fill-{fill})*
                    (TrialRules.FoundationSeconds/2+60.0*TrialRules.FoundationOre/TrialRules.FrontIncome[0])
                    +Abs(center.Distance(p.at)-(frontier?20:65))/Roster.worker.Speed).Concat(valid.Skip(64))"""
        else:
            ordering = "var ordered=" + ordering
        replace(ore, "var ordered=plan.OriginalMap?Pads():RankPads(Pads(),center,frontier)", ordering)
    build = dest / "build"
    subprocess.run([sys.executable, "-B", here / "probe.py", tree, build, here / "AtlasStudy.cs"], check=True)
    dotnet = Path(os.environ["FOGVALE_EDITOR"]) / "Data/DotNetSdk/dotnet.exe"
    args = [dotnet, build / "probe.dll", dest / "sample", str(count), str(jobs)]
    if mode == "original":
        args += ["0", "original"]
    subprocess.run(args, check=True)
    subprocess.run([sys.executable, "-B", here / "assess.py", dest / "sample"], check=True)

if __name__ == "__main__":
    modes = ("original", "uniform", "distance", "profile", "reserved", "cost36", "path", "default")
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("destination", type=Path)
    cli.add_argument("modes", nargs="+", choices=modes)
    cli.add_argument("--jobs", type=int, default=3)
    cli.add_argument("--count", type=int, default=20)
    opts = cli.parse_args()
    if world.resolve() in opts.destination.resolve().parents:
        cli.error("Output must be outside the world source tree")
    for name in opts.modes:
        run(name, opts.destination / name, opts.jobs, opts.count)
