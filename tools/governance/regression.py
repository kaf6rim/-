"""Check fixed-seed simulation outputs against pre-split recordings (no private log transfer)."""
import argparse
import csv
import hashlib
import json
import sys
from pathlib import Path


def fingerprint(path):
    if path.name == "result.csv" and path.parent.parent.name == "league":
        # Field order and every game field count. Only host execution time varies.
        with path.open(encoding="utf-8-sig", newline="") as stream:
            rows = list(csv.reader(stream))
        if len(rows) != 2 or len(rows[0]) != len(rows[1]) or rows[0].count("wall") != 1:
            raise ValueError(f"Invalid league result {path}")
        wall = rows[0].index("wall")
        for row in rows:
            del row[wall]
        payload = json.dumps(rows, separators=(",", ":")).encode("utf-8")
    else:
        payload = path.read_bytes()
    return hashlib.sha256(payload).hexdigest()


def verify(reference, root):
    differences = []
    for name, expected in reference.items():
        path = root / name
        if not path.is_file() or fingerprint(path) != expected:
            differences.append(name)
    if differences:
        raise ValueError("Missing or changed regression outputs: " + ", ".join(differences))
    print(f"PASS {len(reference)} reference outputs in {root}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("checks", type=Path, help="Completed -Full output directory")
    parser.add_argument("--match", type=Path, help="Audited scripted player match, seed 38, two opponents")
    args = parser.parse_args()
    data = json.loads(Path(__file__).with_name("regression.json").read_text(encoding="utf-8-sig"))
    try:
        verify(data["checks"], args.checks)
        if args.match:
            verify(data["match"], args.match)
    except (OSError, ValueError) as exc:
        sys.exit(str(exc))
