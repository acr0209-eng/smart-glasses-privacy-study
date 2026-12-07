"""Recalculate reported segment metrics from held-out aggregate counts."""
import csv
from pathlib import Path

source = Path(__file__).resolve().parents[1] / "data/results/ml_policy.csv"
with source.open() as handle:
    for row in csv.DictReader(handle):
        positives = int(row["sensitive_segments"])
        negatives = int(row["non_sensitive_segments"])
        hits = positives - int(row["miss"])
        alarms = int(row["false_positive"])
        print(f"{row['policy']:20} recall={hits/positives:.1%} FPR={alarms/negatives:.1%} precision={hits/(hits+alarms):.1%}")
