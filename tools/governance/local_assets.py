"""Local only. The committed digest, never a ZIP pathname, controls restoration."""
import argparse, hashlib, json, zipfile
from pathlib import Path

root = Path(__file__).resolve().parents[2]
index = root/"docs/art/required.json"
names = (index.parent/"LOCAL_ONLY.txt").read_text(encoding="utf-8-sig").splitlines()
def asset(name):
    f = (root/name).resolve()
    if not f.is_relative_to(root/"UnityStrategy/Assets/StreamingAssets") or f.relative_to(root).as_posix()!=name:
        raise ValueError("Invalid local asset path")
    return f

def digest(b):
    return {"bytes":len(b),"sha256":hashlib.sha256(b).hexdigest()}

def check(cond, name):
    if not cond:
        raise ValueError("Local asset mismatch: "+name)

def inventory():
    return {n:digest(asset(n).read_bytes()) for n in names}

def main():
    p=argparse.ArgumentParser()
    p.add_argument("op",choices=["index","pack","restore","verify"])
    p.add_argument("zip",type=Path,nargs="?")
    opt=p.parse_args()
    if opt.op=="index":
        with index.open("x",encoding="utf-8") as f:
            json.dump(inventory(),f,indent=2)
            f.write("\n")
        return
    expected=json.loads(index.read_text(encoding="utf-8"))
    check(list(expected)==names,"manifest")
    if opt.op=="restore":
        with zipfile.ZipFile(opt.zip) as z:
            check(sorted(z.namelist())==sorted(names),"archive members")
            pending={}
            for n in names:
                check(z.getinfo(n).file_size==expected[n]["bytes"],n)
                data=z.read(n)
                check(digest(data)==expected[n],n)
                f=asset(n)
                if f.exists():
                    check(f.read_bytes()==data,n)
                else:
                    pending[f]=data
            for f,data in pending.items():
                with f.open("xb") as out:
                    out.write(data)
    check(inventory()==expected,"working tree")
    if opt.op=="pack":
        with zipfile.ZipFile(opt.zip,"x",compression=zipfile.ZIP_DEFLATED) as z:
            for n in names:
                z.writestr(n,asset(n).read_bytes())
    print("Verified",len(names),"local-only inputs")
if __name__=="__main__":
    main()

