"""Rebuild the five Quest tables from the public trial file (Python 3)."""
import argparse
import csv
import math
import random
import sys
from collections import Counter
from pathlib import Path
from statistics import mean, median

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "unity" / "Tools"))
from study import paired, percentile

CONDITIONS = ("C1", "C2", "C3", "C5", "C6")


def read_csv(path):
    with path.open(encoding="utf-8-sig", newline="") as source:
        return list(csv.DictReader(source))


def load_trials():
    rows = read_csv(ROOT / "data/quest/trials.csv")
    for r in rows:
        for key, value in list(r.items()):
            if key in ("id", "condition_id"):
                continue
            if key in ("photo_taken", "target_face_exposed", "work_in_frame", "quiz_correct"):
                r[key] = {"True": True, "False": False, "": None}[value]
            else:
                r[key] = float(value) if value else None
        c = r["condition_id"]
        r["task_success"] = bool(r["photo_taken"] and r["work_in_frame"] and r["target_face_exposed"] is not True)
        r["unmasked_target_seconds"] = (0 if c == "C3" else r["target_visible_s"]) if c in CONDITIONS[:3] else None
    people = sorted({r["id"] for r in rows})
    assert len(people) == 10 and sum(r["photo_taken"] for r in rows) == 74
    for person in people:
        trials = [r for r in rows if r["id"] == person]
        assert sorted(r["index"] for r in trials) == list(range(1, 9))
        assert Counter(r["condition_id"] for r in trials) == dict(zip(CONDITIONS, (2, 2, 2, 1, 1)))
    return rows, people


def summarize(rows, people):
    tables = {k: [] for k in ("conditions", "behavior", "repeated_exposure", "paired_contrasts", "interaction")}
    for condition in CONDITIONS:
        trials = [r for r in rows if r["condition_id"] == condition]
        def values(key):
            return [r[key] for r in trials if r[key] is not None]

        n, photos = len(trials), sum(values("photo_taken"))
        ratings = {k: mean(values(k)) if values(k) else None for k in ("interruption", "appropriateness")}
        tables["conditions"].append(dict(condition=condition, trials=n, photos=photos, no_photo=n-photos,
            target_face_exposed=sum(values("target_face_exposed")) if condition in CONDITIONS[:3] else None,
            work_in_photo=sum(values("work_in_frame")), quiz_correct=sum(values("quiz_correct")),
            effort=mean(values("mental_effort")), **ratings, shutter_seconds=round(mean(values("photo_seconds")), 3)))
        turns = Counter(values("first_turn_relative"))
        exits = values("first_exit_s")
        tables["behavior"].append(dict(condition=condition, n=n, joint_success=sum(values("task_success")),
            target_visible_s=mean(values("target_visible_s")), work_center_s=mean(values("work_center_s")),
            ever_exited=len(exits), median_first_exit_s=median(exits),
            first_away=turns[-1], first_still=turns[0], first_toward=turns[1]))
        if condition in CONDITIONS[:3]:
            by_person = [sorted((r for r in trials if r["id"] == p), key=lambda r:r["index"]) for p in people]
            for occurrence, group in enumerate(zip(*by_person), 1):
                tables["repeated_exposure"].append(dict(condition=condition, occurrence=occurrence,
                    n=len(group), photos=sum(r["photo_taken"] for r in group),
                    quiz_correct=sum(r["quiz_correct"] for r in group), effort=mean(r["mental_effort"] for r in group)))
    for a,b in (("C1","C2"), ("C2","C3"), ("C5","C6"), ("C2","C5"), ("C3","C6")):
        metrics = ["mental_effort","task_success","quiz_correct","photo_taken","photo_seconds"]
        if a != "C1":
            metrics += ["interruption","appropriateness"]
        if b in ("C2","C3"):
            metrics += ["target_face_exposed","unmasked_target_seconds"]
        for metric in metrics:
            s = paired(rows, metric, b, a, group_by="condition_id")
            tables["paired_contrasts"].append(dict(contrast=f"{b}_minus_{a}", metric=metric,
                n=s["n"], difference=s["estimate"], ci_low=s["ci95"][0], ci_high=s["ci95"][1]))
    for metric, label in (("mental_effort","mental_effort"), ("interruption","perceived_interruption"),
                          ("appropriateness","warning_appropriateness")):
        differences = []
        for person in people:
            cell = {c:mean(r[metric] for r in rows if r["id"] == person and r["condition_id"] == c)
                    for c in CONDITIONS[1:]}
            differences.append((cell["C6"]-cell["C5"]) - (cell["C3"]-cell["C2"]))
        rng = random.Random(20261126)
        boot = sorted(mean(rng.choices(differences, k=len(people))) for _ in range(5000))
        tables["interaction"].append(dict(metric=label, n=len(people), difference_of_differences=mean(differences),
            lower=percentile(boot, .025), upper=percentile(boot, .975)))
    return tables


def verify(name, computed):
    reference = read_csv(ROOT / "data/results" / (name + ".csv"))
    assert len(reference) == len(computed), name
    for expected, actual in zip(reference, computed):
        assert expected.keys() == actual.keys(), name
        for key, value in actual.items():
            if isinstance(value, (int, float)):
                ok = math.isclose(value, float(expected[key]), rel_tol=1e-9, abs_tol=1e-9)
            else:
                ok = ("" if value is None else value) == expected[key]
            if not ok:
                raise ValueError(f"{name}.{key}: calculated {value}, published {expected[key]}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--out", type=Path, help="Also write the recomputed tables to this directory")
    args = parser.parse_args()
    rows, people = load_trials()
    for name, table in summarize(rows, people).items():
        verify(name, table)
        if args.out:
            args.out.mkdir(parents=True, exist_ok=True)
            with (args.out / (name + ".csv")).open("w", encoding="utf-8", newline="") as dest:
                writer = csv.DictWriter(dest, fieldnames=table[0])
                writer.writeheader()
                writer.writerows(table)
        print(f"Verified {name}: {len(table)} rows")
