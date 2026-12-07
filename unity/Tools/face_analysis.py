"""Analyze version 7 face-intervention trials without reading registration files."""
import argparse
import csv
import json
from collections import Counter
from pathlib import Path
from statistics import mean
from study import paired


def analyze(data, out):
    rows, excluded, surveys = [], Counter(), {}
    for folder in sorted(data.glob("M[0-9][0-9]")):
        survey = folder / "exit-survey.json"
        if survey.exists():
            surveys[folder.name] = json.loads(survey.read_text(encoding="utf-8-sig"))
        for path in sorted(folder.glob("trial-*.json")):
            obs = json.loads(path.read_text(encoding="utf-8-sig"))
            if obs["protocolVersion"] != 7 or obs["participant"] != folder.name:
                raise ValueError(f"Unexpected protocol or participant: {path}")
            t = obs["trial"]
            if obs["phase"] != "complete" or obs["excluded"] or not (folder/"clips"/(t["clip"]+".mp4")).is_file():
                excluded[obs["excluded"] or ("missing_video" if obs["phase"]=="complete" else obs["phase"])] += 1
                continue
            taken = obs["photo_time"] is not None
            if taken and not (folder/obs["photo_path"]).is_file():
                raise ValueError(f"Missing captured photo: {path}")
            face = obs["photo_target_face_exposed"]
            work = obs["photo_work_in_frame"]
            rows.append(dict(id=folder.name,index=obs["index"],scene=t["scene_id"],condition_id=t["condition_id"],
                risk=t["sensitive_present"],level=t["level"],detection=obs["detection_result"],
                photo_taken=taken,photo_seconds=obs["photo_time"],target_face_exposed=face,
                work_in_frame=work,task_success=bool(taken and work and face is not True),
                unmasked_target_seconds=(0 if t["level"]==3 else obs["target_visible_duration"]) if t["sensitive_present"] else None,
                quiz_correct=obs["answer"]==t["zone"],mental_effort=obs["mental_effort"],
                interruption=obs["perceived_interruption"],appropriateness=obs["warning_appropriateness"]))
    if not rows:
        raise ValueError("No completed face study trials")
    contrasts = {}
    for a,b in (("C1","C2"),("C2","C3"),("C5","C6"),("C2","C5"),("C3","C6")):
        metrics=["mental_effort","task_success","quiz_correct","photo_taken","photo_seconds"]
        if a!="C1": metrics+=["interruption","appropriateness"]
        if b in ("C2","C3"): metrics+=["target_face_exposed","unmasked_target_seconds"]
        contrasts[f"{b}_minus_{a}"]={key:paired(rows,key,b,a,group_by="condition_id") for key in metrics}
    out.mkdir(parents=True,exist_ok=True)
    with (out/"trials.csv").open("w",encoding="utf-8-sig",newline="") as f:
        writer=csv.DictWriter(f,fieldnames=list(rows[0]));writer.writeheader();writer.writerows(rows)
    summary=dict(valid=len(rows),participants=len({r["id"] for r in rows}),by_condition=dict(Counter(r["condition_id"] for r in rows)),
                 excluded=dict(excluded),contrasts=contrasts,exit_surveys=surveys)
    (out/"summary.json").write_text(json.dumps(summary,ensure_ascii=False,indent=2),encoding="utf8")


if __name__=="__main__":
    parser=argparse.ArgumentParser()
    parser.add_argument("--data",type=Path,default=Path.home()/"AppData/LocalLow/FieldStudy/GlassesStudy/FaceStudy-v1")
    parser.add_argument("--out",type=Path,default=Path("FaceResults"))
    args=parser.parse_args()
    analyze(args.data,args.out)
