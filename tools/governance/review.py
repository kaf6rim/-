"""Review all reachable Git blobs plus the exact index without displaying matches."""
import csv, hashlib, json, re, subprocess as sp
from pathlib import Path

root=Path(__file__).resolve().parents[2]
import argparse
parser=argparse.ArgumentParser(description=__doc__)
parser.add_argument("--output",type=Path,help="A fresh, local review directory")
args=parser.parse_args()
out=root/(args.output or "reports/governance")
out.mkdir(exist_ok=args.output is None,parents=True)
def git(*args):
    return sp.check_output(["git",*args],cwd=root)

def index():
    for line in git("ls-files","--stage","-z").decode().split("\0"):
        if not line: continue
        info,path=line.split("\t",1)
        mode,oid,stage=info.split()
        if mode not in ("100644","100755") or stage!="0":
            raise ValueError("Unmerged file, submodule or symlink: "+path)
        yield oid,path

checks={
 "local-path":rb"(?i)(?:\b[a-z]:[\\/](?![\\/])|/(?:Users)/[^/\s]+/|/(?:home)/[^/\s]+/|\\\\[^\\\s]+\\Users\\)",
 "private-key":rb"-----BEGIN (?:[A-Z0-9]+ )*PRIVATE KEY-----",
 "token":rb"(?:gh[pousr]_[a-zA-Z0-9]{30,}|github_pat_[A-Za-z0-9_]{50,}|sk-[a-zA-Z0-9_-]{32,}|AKIA[0-9A-Z]{16}|xox[baprs]-[\w-]{20,}|https?://[^\s/:]+:[^\s/@]+@)",
 "credential":rb'(?i)(?:password|passwd|api[_-]?key|client[_-]?secret|private[_-]?key|access[_-]?token|keystorepass)[ \t]*["\x27]?[ \t]*[:=][ \t]*["\x27]?[\w+./@-]{6,}',
 "user-data":rb'(?i)(?:\+86[ -]?)?1[3-9][0-9]{9}\b(?![a-zA-Z])',
}
blocked=["code/","Unity/","images/","reports/","instruction/","docs/archive/","local-archive/","releases/"]
private=(root/"docs/art/LOCAL_ONLY.txt").read_text(encoding="utf-8-sig").splitlines()
entries=list(index())
if not entries: raise ValueError("Empty index")
known={k:v for k,v in entries}
issues=[]
by_file={}
def path_check(name):
    if name in private or name.startswith(tuple(blocked)) or re.search(r'(?i)(?:/(?:library|temp|obj|logs|usersettings|builds)/|\.(?:fvr|pem|exe|pfx|keystore|log|zip)$|(?:^|/)\.env)',name):
        issues.append(("excluded",name,0))
for k,v in entries: path_check(v)
commits=git("rev-list","--all").splitlines()
if commits:
    for record in git("rev-list","--objects","--all").decode().splitlines():
        key,_,name=record.partition(" ")
        if name:
            path_check(name)
            known.setdefault(key,name)
proc=sp.Popen(["git","cat-file","--batch"],stdin=sp.PIPE,stdout=sp.PIPE,cwd=root)
emails=set()
for oid,name in known.items():
    proc.stdin.write((oid+"\n").encode())
    proc.stdin.flush()
    _,kind,n=proc.stdout.readline().split()
    b=proc.stdout.read(int(n))
    if proc.stdout.read(1)!=b"\n": raise RuntimeError("Invalid git batch")
    if kind!=b"blob": continue
    by_file[oid]=(len(b),hashlib.sha256(b).hexdigest())
    if len(b)>=10*1024**2: issues.append(("large",name,len(b)))
    if b"\0" in b[:4096]: continue
    for test,rx in checks.items():
        for match in re.finditer(rx,b):
            if test=="user-data" and match.start() and b[match.start()-1:match.start()].isalnum(): continue
            # Blockbench stores UVs as JSON decimals. Do not treat their fractional
            # digits as standalone phone numbers. Still scan names and notes.
            if (test=="user-data" and name.endswith(".bbmodel")
                and re.search(rb'[\[,]-?\d+\.$',b[max(0,match.start()-32):match.start()])
                and b[match.end():match.end()+1] in (b",", b"]")): continue
            issues.append((test,name,b.count(b"\n",0,match.start())+1))
            break
    if re.search(rb"[\w.+-]+@[\w.-]+\.[a-zA-Z]{2,}",b):
        emails.add(name)
proc.stdin.close()
if proc.wait(): raise ValueError("git cat-file failed")
rows=sorted([(v,*by_file[k]) for k,v in entries])
with (out/"tracked.csv").open("w",encoding="utf-8-sig",newline="") as f:
    w=csv.writer(f)
    w.writerow(("path","bytes","sha256"))
    w.writerows(rows)
r={"tracked":len(rows),"bytes":sum(x[1] for x in rows),"largest":max(rows,key=lambda r:r[1]),
   "historyCommits":len(commits),"uniqueBlobs":len(by_file),"findings":issues,"manualEmailReview":sorted(emails)}
(out/"review.json").write_text(json.dumps(r,ensure_ascii=False,indent=2),encoding="utf-8")
print(json.dumps(r,ensure_ascii=False))
if issues: raise SystemExit(1)
