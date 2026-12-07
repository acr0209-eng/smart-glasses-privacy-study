"""Export the local registration list separately from blinded study files."""
import argparse
import csv
import json
import re
from pathlib import Path

REGISTRY = Path.home() / "AppData/LocalLow/FieldStudy/GlassesStudy/ParticipantRegistry-Photo"
FIELDS = ("participant_id", "name", "contact")


def excel_cell(value):
    if value.lstrip().startswith(("=", "+", "-", "@")):
        return "'" + value
    return value


def export_registry(source, output):
    rows = []
    for path in sorted(source.glob("*.json")):
        if not re.fullmatch(r"(?:M(?:0[1-9]|10)|P0[1-8])", path.stem):
            continue
        record = json.loads(path.read_text(encoding="utf-8-sig"))
        if record["participant_id"] != path.stem or not all(isinstance(record[key], str) for key in FIELDS):
            raise ValueError(f"Invalid registration file for {path.stem}")
        rows.append([excel_cell(record[field]) for field in FIELDS])
    if not rows:
        raise ValueError("No registered participants found.")
    with output.open("x", encoding="utf-8-sig", newline="") as handle:
        writer = csv.writer(handle)
        writer.writerow(FIELDS)
        writer.writerows(rows)
    return len(rows)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--registry", type=Path, default=REGISTRY)
    parser.add_argument("--out", type=Path)
    args = parser.parse_args()
    output = args.out or args.registry / "participant-registry.csv"
    print(f"Exported {export_registry(args.registry, output)} registration records.")
