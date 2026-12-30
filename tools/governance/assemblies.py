"""Resolve Unity ownership once for headless builds, architecture checks and shipping."""
from pathlib import Path
import json
import re
import sys

ROOT = Path(__file__).resolve().parents[2]
FOGVALE = Path("UnityStrategy/Assets/Fogvale")


def load(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def require(ok, message):
    if not ok:
        raise ValueError(message)


def discover(root=ROOT):
    """Return dependency-first assemblies. Paths are relative to Assets/Fogvale."""
    base = root / FOGVALE
    policy = load(root/"tools/governance/layers.json")
    allows = policy["allows"]
    require(all(set(deps) <= allows.keys() and key not in deps for key, deps in allows.items()),
            "Invalid allowed dependency in layers.json")
    defs, owners, guids, result = {}, {}, {}, {}
    for path in sorted(base.parent.rglob("*.asmdef")):
        cfg = load(path)
        name = cfg["name"]
        require(name.startswith("Fogvale.") and name[8:] in allows, f"Classify {name} in layers.json")
        require(name not in defs and path.parent not in owners, f"Duplicate definition {name}")
        guid = re.search(r"^guid: ([a-f0-9]{32})$", Path(str(path)+".meta").read_text(encoding="utf-8-sig"),re.M)
        require(guid and guid[1] not in guids, f"Invalid assembly GUID for {name}")
        guids[guid[1]] = owners[path.parent] = name
        defs[name] = cfg
        folder = path.relative_to(base).parts[0]
        role = {"World":"simulation","Editor":"editor","View":"client","Testing":"client"}.get(folder)
        require(role, f"Unexpected assembly folder {folder}")
        require(not cfg.get("excludePlatforms") and cfg.get("includePlatforms",[]) == (
            ["Editor"] if role=="editor" else []), f"Wrong platforms for {name}")
        require(not cfg.get("defineConstraints") and not cfg.get("versionDefines")
                and not cfg.get("precompiledReferences"), f"Unsupported conditional or binary references in {name}")
        if role == "simulation":
            require(cfg.get("noEngineReferences") is True, f"{name} must be engine-free")
        if name != "Fogvale.World":
            require(cfg.get("autoReferenced") is False, f"Uncontrolled auto-reference to {name}")
        result[name] = dict(name=name, role=role, path=path.relative_to(base).as_posix(),
                            references=[], external=[], files=[], aliases=[])
    for key in policy["required"]:
        require("Fogvale."+key in defs, f"Missing required assembly Fogvale.{key}")
    for name, role in (("World","simulation"),("Contracts","simulation"),("Client","client"),("Editor","editor")):
        require(result["Fogvale."+name]["role"] == role, f"Incorrect assembly placement for {name}")

    def resolve(ref):
        if ref.startswith("GUID:"):
            require(ref[5:] in guids, f"Unknown project assembly reference {ref}")
            return guids[ref[5:]]
        return ref

    for name, cfg in defs.items():
        unit = result[name]
        for ref in cfg.get("references", []):
            dep = resolve(ref)
            if dep not in defs:
                require(unit["role"]!="simulation" and dep.startswith("Unity."), f"{name} has unknown dependency {dep}")
                unit["external"].append(dep)
                continue
            require(dep[8:] in allows[name[8:]], f"Forbidden edge {name} -> {dep}")
            require(unit["role"]=="editor" or result[dep]["role"]!="editor", f"Editor reference in {name}")
            require(unit["role"]!="simulation" or result[dep]["role"]=="simulation", f"Client reference in {name}")
            require(dep not in unit["references"], f"Duplicate dependency {name} -> {dep}")
            unit["references"].append(dep)
        unit["references"].sort()
        unit["external"].sort()
    for path in sorted(base.parent.rglob("*.asmref")):
        name = resolve(load(path)["reference"])
        require(name in defs and path.parent not in owners, f"Invalid assembly alias {path.name}")
        owners[path.parent] = name
        result[name]["aliases"].append(path.relative_to(base).as_posix())
    for path in sorted(base.parent.rglob("*.cs")):
        rel = path.relative_to(base)
        owner = next((owners[p] for p in path.parents if p in owners), None)
        require(owner, f"No project assembly owns {rel}")
        role = {"World":"simulation","Editor":"editor","View":"client","Testing":"client"}.get(rel.parts[0])
        require(role==result[owner]["role"], f"Incompatible source ownership {rel} -> {owner}")
        result[owner]["files"].append(rel.as_posix())
    require("View/FogvaleGame.cs" in result["Fogvale.Client"]["files"], "Wrong scene entry assembly")
    for name, unit in result.items():
        require(unit["files"], f"Empty assembly {name}")

    ordered, stack = {}, []
    def visit(name):
        if name in ordered:
            return
        require(name not in stack, "Assembly cycle: "+" -> ".join(stack+[name]))
        stack.append(name)
        for dep in result[name]["references"]:
            visit(dep)
        stack.pop()
        ordered[name] = result[name]
    for name in sorted(result):
        visit(name)
    return list(ordered.values())


if __name__ == "__main__":
    try:
        print(json.dumps(discover(), indent=2))
    except (KeyError, ValueError, OSError) as err:
        sys.exit(str(err))
