"""Compare an audited mission match to the reference *without* modifying either input.

The pre-mission ledger stores global recording positions in column 1. Verify each
of those positions against the actual ore record before projecting only the two
new engineering journal tags out of the global numbering. All other bytes, even
line endings, must match the old digest. Requires the independently audited FVR2.
"""
from pathlib import Path
from collections import Counter
import argparse
import hashlib
import json
import sys

sys.path.insert(0, str(Path(__file__).resolve().parents[1]/"unity"/"strategy"))
import fvr2


def compare(match, baseline=None):
    reference = json.loads(Path(__file__).with_name("regression.json").read_bytes())["match"]
    for name in ("teams.csv", "decisions.csv"):
        if hashlib.sha256((match/name).read_bytes()).hexdigest() != reference[name]:
            raise ValueError(name + " mismatch")
    recording, = match.glob("*.fvr")
    audit = json.loads((match/"checks.json").read_text(encoding="utf-8-sig"))
    if hashlib.sha256(recording.read_bytes()).hexdigest() != audit["sha256"].lower():
        raise ValueError("Independent recording audit required")
    lines = (match/"ledger.csv").read_bytes().splitlines(keepends=True)
    data = [lines[0]]
    count = Counter()
    with recording.open("rb") as stream:
        for seq, (tag, row) in enumerate(fvr2.records(stream, False, {}), 1):
            if tag != "E":
                continue
            kind = row["kind"]
            if kind in ("missionCreated", "mission"):
                if row["fields"]["kind"] != "Engineering":
                    raise ValueError("Unexpected mission in fixed-seed control match")
                count[kind] += 1
            elif kind == "ore":
                order, rest = lines[len(data)].split(b",", 1)
                if order != str(seq).encode("ascii"):
                    raise ValueError("Source ledger seq disagrees with recording")
                data.append(str(seq-sum(count.values())).encode("ascii") + b"," + rest)
    if len(data) != len(lines) or len(lines)-1 != audit["depositsAndCharges"]:
        raise ValueError("Ledger count mismatch")
    projected = b"".join(data)
    if hashlib.sha256(projected).hexdigest() != reference["ledger.csv"]:
        raise ValueError("Reference mismatch after accounting for additional events")
    if baseline and (baseline/"ledger.csv").read_bytes() != projected:
        raise ValueError("Pre-mission ledger differs")
    print("PASS audit, teams.csv, decisions.csv")
    print("PASS", len(lines)-1, "ore rows, all source sequence positions checked")
    print("Extra records", dict(count))
    print("PASS pre-mission projection SHA256", reference["ledger.csv"])
    print("Actual ledger SHA256", hashlib.sha256(b"".join(lines)).hexdigest())


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("match", type=Path)
    parser.add_argument("--baseline", type=Path)
    args = parser.parse_args()
    compare(args.match, args.baseline)
