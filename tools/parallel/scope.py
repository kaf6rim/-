"""Check committed, staged and local agent changes against the base ownership policy.

Run python -B tools/parallel/scope.py [--domain terrain] [--base <commit>].
The default base is the branch point with local/parallel-integration.
Owner paths ending in / are directories, other paths name one file. A .meta
inherits its asset's owner. Ignored build outputs do not enter this Git check.
"""
import argparse
import json
from pathlib import Path, PurePosixPath
import re
import stat
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[2]
POLICY = "tools/parallel/owners.json"
ASSETS = "UnityStrategy/Assets/"
SHARED = (".asmdef", ".asmref", ".unity", ".prefab", ".asset", ".json", ".yaml",
          ".yml", ".config", ".ini", ".toml")
GUID = re.compile(rb"(?m)^guid:[ \t]*([a-fA-F0-9]{32})[ \t]*\r?$")


def require(ok, message):
    if not ok:
        raise ValueError(message)


def git(root, *args, data=None):
    return subprocess.check_output(["git", "--no-optional-locks", *args], cwd=root, input=data)


def names(raw):
    return raw.decode("utf-8").rstrip("\0").split("\0") if raw else []


def snapshot(root, rev=None):
    args = ("ls-tree", "-r", "-z", rev) if rev else ("ls-files", "--stage", "-z")
    files = {}
    for entry in names(git(root, *args)):
        info, path = entry.split("\t", 1)
        mode, kind, oid = info.split()
        if not rev:
            oid, stage = kind, oid
            require(stage=="0", "Unmerged path: "+path)
        require(mode in ("100644","100755"), "Unexpected link or submodule: "+path)
        files[path] = oid
    return files


def changes(root, *args):
    fields = iter(names(git(root, "diff", "--name-status", "-z", "-M",
                            "--ignore-submodules=none", "--no-ext-diff", *args, "--")))
    touched, moved = set(), []
    for status in fields:
        path = next(fields)
        touched.add(path)
        if status[0] in "RC":
            target = next(fields)
            touched.add(target)
            if status[0]=="R":
                moved.append((path,target))
    return touched, moved


def contains(rule, path):
    if rule.endswith("/"):
        return path.startswith(rule) or path==rule[:-1]+".meta"
    return path==rule or path==rule+".meta"


def permitted(policy, domain, path):
    asset = path.removesuffix(".meta")
    if asset.lower().endswith(SHARED) or any(contains(rule,path) for rule in policy["protected"]):
        return False
    if asset.startswith(ASSETS):
        parts = PurePosixPath(asset).parts
        if any(p.lower() in {"contracts","config","settings"} for p in parts):
            return False
        if asset.lower().endswith(("contract.cs","contracts.cs","ports.cs","config.cs","settings.cs")):
            return False
    owners = {key for key,rules in policy["domains"].items() if any(contains(rule,path) for rule in rules)}
    return owners=={domain}


def regular(root, path):
    # A junction in an allowed directory must never point our reader at another worktree.
    current = root
    for part in path.split("/"):
        require(part not in ("", ".", "..") and "\\" not in part and ":" not in part,
                "Unsafe path: "+path)
        current /= part
        try:
            info = current.lstat()
        except (FileNotFoundError, NotADirectoryError):
            return False
        require(not stat.S_ISLNK(info.st_mode) and not getattr(info,"st_file_attributes",0)
                & stat.FILE_ATTRIBUTE_REPARSE_POINT, "Linked worktree path: "+path)
    require(stat.S_ISREG(info.st_mode), "Expected regular file: "+path)
    return True


def metadata(root, states):
    # Read each tracked metadata blob once, including unchanged assets for GUID collisions.
    selected = [{p:k for p,k in state.items() if p.startswith(ASSETS) and p.endswith(".meta")}
                for state in states]
    keys = {oid for state in selected for oid in state.values() if oid}
    raw = git(root,"cat-file","--batch",data="".join(k+"\n" for k in keys).encode())
    blobs = {}
    pos = 0
    while pos<len(raw):
        end = raw.index(b"\n",pos)
        oid,kind,length = raw[pos:end].split()
        require(kind==b"blob", "Missing metadata blob")
        pos = end+1+int(length)
        blobs[oid.decode()] = raw[end+1:pos]
        pos += 1
    known = {}
    for state in selected:
        unique, ids = {}, {}
        for path,oid in state.items():
            data = blobs[oid] if oid else (root/path).read_bytes()
            match = GUID.findall(data.removeprefix(b"\xef\xbb\xbf"))
            require(len(match)==1, "Invalid Unity GUID: "+path)
            guid = match[0].lower()
            require(guid not in unique, f"Duplicate Unity GUID: {path}, {unique.get(guid)}")
            require(known.setdefault(path,guid)==guid, "Changed Unity GUID: "+path)
            unique[guid] = path
            ids[path[:-5]] = guid
        yield ids


def unity(root, states, steps):
    ids = list(metadata(root,states))
    for i,(paths,moves) in enumerate(steps):
        before, after = states[i:i+2]
        old, new = ids[i:i+2]
        directories = {str(p) for path in after if path.startswith(ASSETS)
                       for p in PurePosixPath(path).parents}
        assets = {p.removesuffix(".meta") for p in paths if p.startswith(ASSETS)}
        for item in sorted(assets):
            present = item in after or item in directories
            require(present==(item in new), ("Missing" if present else "Orphan")+" .meta: "+item)
            if present:
                for parent in PurePosixPath(item).parents:
                    if not str(parent).startswith(ASSETS):
                        break
                    require(str(parent) in new, "Missing directory .meta: "+str(parent))
        # Unstaged moves to an untracked path have no Git rename record.
        removed = [p for p in assets if p in before and p not in after]
        added = [p for p in assets if p in after and p not in before]
        if removed and added:
            for src in removed:
                if old.get(src) in new.values():
                    continue
                for dst in added:
                    if after[dst]:
                        same = after[dst]==before[src]
                    else:
                        original = git(root,"cat-file","blob",before[src])
                        same = original.replace(b"\r\n",b"\n")== (root/dst).read_bytes().replace(b"\r\n",b"\n")
                    require(not same, f"Lost Unity GUID on move: {src} -> {dst}")
        for src,dst in moves:
            if src.startswith(ASSETS) and dst.startswith(ASSETS):
                require(old[src.removesuffix(".meta")]==new[dst.removesuffix(".meta")],
                        f"Changed Unity GUID on rename: {src} -> {dst}")


def check(root=ROOT, domain=None, base=None):
    root = root.resolve()
    require(Path(git(root,"rev-parse","--show-toplevel").decode().strip()).resolve()==root,
            "Wrong Git working tree")
    branch = git(root,"branch","--show-current").decode().strip()
    agent = re.fullmatch(r"local/([a-z0-9-]+)-agent",branch)
    if agent:
        require(not domain or domain==agent[1], "Domain differs from agent branch")
        domain = agent[1]
    require(domain, "Select an agent branch or specify --domain")
    if not base:
        base = git(root,"merge-base","HEAD","refs/heads/local/parallel-integration").decode().strip()
    rev = git(root,"rev-parse","--verify","--end-of-options",base+"^{commit}").decode().strip()
    baseline = snapshot(root,rev)
    # The branch cannot grant itself additional paths by editing the working copy.
    data = (git(root,"cat-file","blob",baseline[POLICY]) if POLICY in baseline
            else Path(__file__).with_name("owners.json").read_bytes())
    policy = json.loads(data.decode("utf-8-sig"))
    require(domain in policy["domains"], "Unknown domain: "+domain)
    steps = [changes(root,rev,"HEAD"),changes(root,"--cached","HEAD"),changes(root)]
    steps[-1][0].update(names(git(root,"ls-files","--others","--exclude-standard","-z")))
    touched = set().union(*(p for p,_ in steps))
    rejected = sorted(p for p in touched if p==POLICY or not permitted(policy,domain,p))
    require(not rejected, f"Out of scope for {domain}: "+", ".join(rejected))
    head, index = snapshot(root,"HEAD"), snapshot(root)
    working = index.copy()
    for path in touched:
        exists = regular(root,path)
        if path in steps[-1][0]:
            if exists:
                working[path] = None
            else:
                working.pop(path,None)
    if any(p.startswith(ASSETS) for p in touched):
        unity(root,[baseline,head,index,working],steps)
    return domain,rev,sorted(touched)


if __name__=="__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--domain")
    parser.add_argument("--base")
    args = parser.parse_args()
    try:
        domain,base,paths = check(domain=args.domain,base=args.base)
        print(f"PASS {domain} base {base[:12]} ({len(paths)} changed paths)")
    except (ValueError,KeyError,OSError,subprocess.CalledProcessError) as error:
        sys.exit(f"Scope check failed: {error}")
