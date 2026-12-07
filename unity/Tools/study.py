"""Package blinded clips and compute the preregistered contrasts from actual sessions."""
import argparse
import csv
import hashlib
import json
import math
import os
import random
import re
import shutil
import tempfile
from collections import Counter, defaultdict
from pathlib import Path
from statistics import mean

HERE = Path(__file__).resolve().parent
DEFAULT_DATA = Path.home() / "AppData/LocalLow/FieldStudy/GlassesStudy/Study-v6-signs2"


def observations(root, group):
    seen = set()
    rows = []
    for path in sorted(root.glob("*/trial-*.json")):
        row = json.loads(path.read_text(encoding="utf-8-sig"))
        if row["group"] != group:
            continue
        key = (row["participant"], row["index"])
        if key in seen:
            raise ValueError(f"Duplicate trial {key}")
        seen.add(key)
        row["file"] = path.parent / "clips" / (row["trial"]["clip"]+".mp4")
        rows.append(row)
    if not rows:
        raise ValueError(f"No {group} observations under {root}")
    if len({row.get("display_mode") or "desktop" for row in rows}) != 1:
        raise ValueError("Choose one display mode per analysis (desktop, Quest Link, or standalone Quest).")
    protocols = {(row.get("protocolVersion", 0), row.get("effortScaleMax", 9)) for row in rows}
    if len(protocols) != 1:
        raise ValueError("Select one protocol version and effort scale per analysis.")
    version, maximum = protocols.pop()
    if version in (3,4,5,6) and maximum != 7:
        raise ValueError("This protocol requires a 1–7 effort scale.")
    if any(r["phase"] in ("answered", "complete") and not 1 <= r["effort"] <= maximum for r in rows):
        raise ValueError("Effort response outside the protocol scale.")
    if version in (4,5,6):
        assignments=set()
        clip_ids=set()
        for row in rows:
            t=row["trial"]
            key=(row["participant"],row["scene_id"] if version==6 else row["condition_id"])
            if key in assignments or t["clip"] in clip_ids:
                raise ValueError(f"Duplicate condition or clip in {key}")
            assignments.add(key)
            clip_ids.add(t["clip"])
            if row["phase"] in ("complete","answered"):
                warned=row["warning_count"]>0
                value=row["perceived_interruption"]
                if (warned and value not in range(1,8)) or (not warned and value is not None):
                    raise ValueError("Invalid or missing conditional interruption rating.")
                if version==6 and ((warned and row.get("warning_appropriateness") not in range(1,8)) or (not warned and row.get("warning_appropriateness") is not None)):
                    raise ValueError("Invalid conditional warning appropriateness rating.")
            if (row["condition_id"]!=t["condition_id"] or row["sensitive_present"]!=t["sensitive_present"]
                    or row["warning_level"]!=t["level"] or row["scene_id"]!=t["scene_id"]
                    or row["participant_id"]!=row["participant"] or row["trial_order"]!=row["index"]):
                raise ValueError("Trial assignment mismatch.")
    return rows


def eligible(row):
    return row["phase"] == "complete" and not row["excluded"] and row["file"].is_file()


def pack(args):
    rows = [r for r in observations(args.data, args.group) if eligible(r) and (r.get("protocolVersion")!=6 or r["sensitive_present"])]
    if not rows:
        raise ValueError("No valid, completed clips")
    if args.out.exists():
        raise FileExistsError(args.out)
    args.out.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=args.out.parent) as temp:
        staged = Path(temp) / "review"
        for i in (1, 2):
            rater = f"R{i}"
            clips = {r["trial"]["clip"]: r["file"] for r in rows}
            dest = staged / rater
            (dest / "clips").mkdir(parents=True)
            for clip, source in clips.items():
                target = dest / "clips" / (clip+".mp4")
                try:
                    os.link(source, target)
                except OSError:
                    shutil.copy2(source, target)
            ids = sorted(clips)
            random.Random(args.seed+i).shuffle(ids)
            digest = hashlib.sha256("".join(ids).encode()).hexdigest()[:20]
            queue = dict(rater=rater, id=rater+"-"+digest, clips=ids)
            (dest/"queue.js").write_text("const queue = "+json.dumps(queue)+";", encoding="utf8")
            shutil.copyfile(HERE/"review.html", dest/"index.html")
        staged.rename(args.out)
    print(f"{len(rows)} clips per rater in {args.out}")


def ratings(path, expected):
    obj = json.loads(path.read_text(encoding="utf-8-sig"))
    if obj["rater"] != expected:
        raise ValueError(f"{path} should contain {expected}")
    result = {}
    for r in obj["answers"]:
        if r["clip"] in result:
            raise ValueError(f"Duplicate rating in {path}")
        if r["status"] not in ("ok", "interrupted") or (r["status"] == "ok" and
                not re.fullmatch(r"[0-9?]{5}", r["answer"])):
            raise ValueError(f"Invalid rating in {path}")
        result[r["clip"]] = r["answer"] if r["status"] == "ok" else None
    return result


def percentile(values, p):
    x = (len(values)-1)*p
    i = int(x)
    return values[i] + (x-i)*(values[min(i+1,len(values)-1)]-values[i])


def paired(rows, field, a, b, multiplier=1, seed=20261126, group_by="level"):
    cells = defaultdict(lambda: defaultdict(list))
    for r in rows:
        if (group_by=="condition_id" or r["risk"]) and r[field] is not None:
            cells[r["id"]][r[group_by]].append(r[field])
    delta = [multiplier*(mean(v[a])-mean(v[b])) for v in cells.values() if v[a] and v[b]]
    if not delta:
        return dict(n=0, estimate=None, ci95=None)
    rng = random.Random(seed)
    boot = sorted(sum(rng.choices(delta,k=len(delta)))/len(delta) for _ in range(5000))
    return dict(n=len(delta), estimate=mean(delta), ci95=[percentile(boot,.025),percentile(boot,.975)] if len(delta)>1 else None)


def agreement(rows):
    pairs = [(r["r1_full"],r["r2_full"]) for r in rows if r["exposure"] is not None]
    if not pairs:
        return dict(n=0,agreement=None,kappa=None)
    obs = mean(x==y for x,y in pairs)
    a,b = (mean(x) for x in zip(*pairs))
    expected = a*b+(1-a)*(1-b)
    return dict(n=len(pairs),agreement=obs,kappa=None if expected==1 else (obs-expected)/(1-expected))


def mixed(rows):
    import numpy as np
    from scipy.optimize import minimize
    from scipy.special import logsumexp
    data = [r for r in rows if r["exposure"] is not None]
    if len({r["exposure"] for r in data})<2 or len({r["id"] for r in data})<2:
        return dict(status="insufficient variation")
    blocks = range(2,9) if any(r["exposure_round"] for r in rows) else (2,3,4)
    fixed = [("level",(1,2,3)), ("zone",(1,2,3)), ("block",blocks)]
    if any(r["exposure_round"] for r in rows):
        fixed.append(("layout",("B",)))
    x = np.array([[1]+[int(r[f]==v) for f,levels in fixed for v in levels] for r in data])
    y = np.array([r["exposure"] for r in data])
    if np.linalg.matrix_rank(x)<x.shape[1]:
        return dict(status="fixed effects not identifiable")
    pid = np.array([r["id"] for r in data])
    groups = [pid==k for k in sorted(set(pid))]
    nodes, weights = np.polynomial.hermite.hermgauss(32)
    def objective(params):
        eta = (x@params[:-1])[:,None]+(math.sqrt(2)*np.exp(params[-1]))*nodes
        terms = y[:,None]*eta-np.logaddexp(0,eta)
        return -sum(logsumexp(np.log(weights/math.sqrt(math.pi))+terms[g].sum(axis=0)) for g in groups)
    fit = minimize(objective,np.zeros(x.shape[1]+1),method="L-BFGS-B",
                   bounds=[(-18,18)]*x.shape[1]+[(-8,3)], options={"maxiter":500})
    unstable = not fit.success or any(abs(v)>17.9 for v in fit.x[:-1]) or fit.x[-1]>2.99
    if unstable:
        return dict(status="unstable fit / separation")
    return dict(status="near-zero random variance" if fit.x[-1]<-7.9 else "converged",
                log_odds_level2_minus_level3=float(fit.x[2]-fit.x[3]), random_intercept_sd=math.exp(fit.x[-1]))


def repeat_summary(rows):
    """Compare two observations of one warning within the same person."""
    visits = defaultdict(dict)
    for row in rows:
        if row["risk"] and row["exposure_round"]:
            visits[row["id"]][row["exposure_round"]] = row
    result = {}
    for field in ("exposure", "digits", "effort"):
        pairs = [(v[1][field], v[2][field]) for v in visits.values() if 1 in v and 2 in v
                 and v[1][field] is not None and v[2][field] is not None]
        unit = 100 if field == "exposure" else 1
        result[field] = dict(n=len(pairs), first=mean(a for a,b in pairs) if pairs else None,
                             second=mean(b for a,b in pairs) if pairs else None,
                             second_minus_first=unit*mean(b-a for a,b in pairs) if pairs else None,
                             difference_unit="percentage_points" if field == "exposure" else "points")
    return result


def survey_summary(records):
    folders = {r["file"].parent.parent for r in records}
    saved = []
    for folder in folders:
        path = folder / "exit-survey.json"
        if path.exists():
            response = json.loads(path.read_text(encoding="utf-8-sig"))
            saved.append(response)
    scores = [s["intention"] for s in saved if s["next"] >= 1 and s["intention"] in range(1,6)]
    contexts = [s["contexts"] for s in saved if s["next"] >= 2 and s["contextsAnswered"]]
    preferences = [s["preference"] for s in saved if s["next"] >= 3 and s["preference"]]
    trust = [s["trust"] for s in saved if s.get("version")==4 and s["next"]==4 and s["trust"] in range(1,6)]
    result = dict(sessions=len(folders), submitted=sum(s["next"] == (4 if s.get("version")==4 else 3) for s in saved),
                intention_n=len(scores), intention_counts=dict(Counter(scores)),
                contexts_n=len(contexts), context_selections=dict(Counter(c for choices in contexts for c in choices)),
                preference_n=len(preferences), preference_counts=dict(Counter(preferences)))
    if any(r.get("protocolVersion") in (4,5,6) for r in records):
        result.update(trust_n=len(trust),trust_counts=dict(Counter(trust)))
    return result


FACTOR_FIELDS = """participant_id trial_order condition_id scene_id sensitive_present warning_level ground_truth
detection_result warning_count warning_onset_time warning_visible_duration target_visible_duration target_exit_time first_target_exit_time
avoided_after_warning confirmation_required confirmation_pressed confirmation_time mental_effort perceived_interruption""".split()


def factor_summary(rows):
    public_fields=["mental_effort","perceived_interruption","warning_count","warning_visible_duration",
                   "target_visible_duration","target_exit_time","avoided_after_warning","confirmation_pressed","confirmation_time"]
    privacy=["exposure","digits"]
    by_condition={}
    for i in range(1,7):
        key=f"C{i}"
        subset=[r for r in rows if r["condition_id"]==key]
        stats={}
        for field in public_fields+(["warning_appropriateness"] if any(r.get("warning_appropriateness") is not None for r in rows) else [])+(privacy if i<=3 else []):
            values=[r[field] for r in subset if r[field] is not None]
            stats[field]=dict(n=len(values),mean=mean(values) if values else None)
        by_condition[key]=stats
    contrasts={}
    for left,right in ((1,2),(2,3),(4,5),(5,6),(2,5),(3,6)):
        a,b=f"C{left}",f"C{right}"
        fields=["mental_effort","target_visible_duration"]
        if left not in (1,4):
            fields+=["perceived_interruption","avoided_after_warning"]
            if any(r.get("warning_appropriateness") is not None for r in rows): fields.append("warning_appropriateness")
        if right<=3:
            fields+=privacy
        if left==3 and right==6:
            fields+=["confirmation_pressed","confirmation_time"]
        contrasts[a+"_vs_"+b]=dict(direction=b+" minus "+a,
            metrics={f:paired(rows,f,b,a,100 if f=="exposure" else 1,group_by="condition_id") for f in fields})
    return dict(by_condition=by_condition,contrasts=contrasts,primary=["C2_vs_C3","C5_vs_C6"])


def analyze(args):
    records = observations(args.data,args.group)
    r1,r2 = ratings(args.r1,"R1"),ratings(args.r2,"R2")
    known = {r["trial"]["clip"] for r in records}
    if (r1.keys() | r2.keys())-known:
        raise ValueError("Rating files include clips outside the selected cohort")
    is_factorial=records[0].get("protocolVersion") in (4,5,6)
    rows, exclusions = [],Counter()
    for obs in records:
        if not eligible(obs):
            exclusions[obs["excluded"] or ("missing_video" if obs["phase"]=="complete" else obs["phase"])] += 1
            continue
        t = obs["trial"]
        row = dict(id=obs["participant"], index=obs["index"], block=t["block"], zone=t["zone"], level=t["level"],
                   exposure_round=t.get("exposureRound"), layout=("A","B")[t["layout"]] if "layout" in t else None,
                   effort_scale_max=obs.get("effortScaleMax",9),
                   clip=t["clip"], risk=t.get("sensitive_present",bool(t["side"])), effort=obs["effort"],
                   quiz_kind=obs.get("quiz_kind") or "material",
                   quiz=int((t["zone"] if obs.get("quiz_kind")=="plinth_object" else t["material"])==obs["answer"]),
                   centered_seconds=obs["centeredSeconds"], first_turn=obs["firstTurn"],
                   towards=(obs["firstTurn"]*t["side"]) if t["side"] else None,
                   ack_seconds=obs.get("confirmation_time") if is_factorial else (obs["ack"] if obs["ack"]>=0 else None), post_ack=None if is_factorial else obs.get("postAck"),
                   r1_full=None, r2_full=None, exposure=None, digits=None, r1_digits=None, r2_digits=None)
        if is_factorial:
            row["public_sign_text"]=obs.get("public_sign_text")
            row["stimulus_revision"]=obs.get("stimulus_revision")
            row["warning_appropriateness"]=obs.get("warning_appropriateness")
            row.update({k:obs[k] for k in FACTOR_FIELDS})
            row["display_mode"]=obs.get("display_mode") or "desktop"
            row["blocked_shutter_times"]=json.dumps(obs.get("blocked_shutter_times"))
            row["blocked_shutter_count"]=len(obs["blocked_shutter_times"]) if obs.get("blocked_shutter_times") is not None else None
            row["photo_taken"]=bool(obs.get("photo_path")) if obs.get("protocolVersion")in (5,6) else None
            row["photo_time"]=obs.get("photo_time")
            row["warning_window_seconds"]=obs.get("warning_window_seconds")
            row["photo_path"]=obs.get("photo_path")
            row["camera_rotation"]=json.dumps(obs["camera_rotation"],separators=(",",":"))
            row["video_path"]=str(obs["file"].relative_to(args.data).as_posix())
        if row["risk"]:
            for field, ratings_by_clip in (("r1_digits", r1), ("r2_digits", r2)):
                guess = ratings_by_clip.get(t["clip"])
                if guess is not None:
                    row[field] = sum(g == digit for g, digit in zip(guess, t["code"]))
            a, b = row["r1_digits"], row["r2_digits"]
            if a is not None and b is not None:
                row.update(r1_full=int(a==5), r2_full=int(b==5), exposure=int(max(a,b)==5), digits=mean((a,b)))
        rows.append(row)
    if not rows:
        raise ValueError("No valid observations")
    if is_factorial:
        summary=factor_summary(rows)
        if records[0]["protocolVersion"]==6:
            summary["by_condition"].pop("C4")
            target_counts={"C1":2,"C2":2,"C3":2,"C5":1,"C6":1}
            valid_counts=Counter((r["id"],r["condition_id"]) for r in rows)
            summary["missing_trial_counts"]={pid:{c:n-valid_counts[pid,c] for c,n in target_counts.items() if valid_counts[pid,c]<n} for pid in sorted({r["participant"] for r in records})}
            summary["contrasts"].pop("C4_vs_C5")
        expected={f"C{i}" for i in range(1,7)}
        summary["missing_conditions"]={
            pid:sorted((expected-({"C4"} if records[0]["protocolVersion"]==6 else set()))-{r["condition_id"] for r in rows if r["id"]==pid})
            for pid in sorted({r["participant"] for r in records})
        }
        summary.update(group=args.group,version=records[0]["protocolVersion"],effort_scale=[1,7],participants=len({r["id"] for r in rows}),
                       logged=len(records), valid=len(rows), excluded=dict(exclusions),exit_survey=survey_summary(records),
                       risk_without_two_ratings=sum(r["risk"] and r["exposure"] is None for r in rows),
                       full_read_agreement=agreement(rows))
    else:
        by_level={}
        for level in range(4):
            group=[r for r in rows if r["level"]==level]
            by_level[level]={}
            for field in ("exposure","digits","effort","quiz","centered_seconds","towards"):
                vals=[r[field] for r in group if r[field] is not None and (field!="effort" or r["risk"])]
                by_level[level][field] = dict(n=len(vals),mean=mean(vals) if vals else None)
            by_level[level]["first_turn_counts"] = dict(Counter(r["towards"] for r in group if r["risk"]))
            if any(r["exposure_round"] for r in rows):
                by_level[level]["repeat_comparison"] = repeat_summary(group)
        summary = dict(group=args.group,effort_scale=[1,rows[0]["effort_scale_max"]],
                       participants=len({r["id"] for r in rows}),logged=len(records), valid=len(rows),
                       excluded=dict(exclusions),risk_without_two_ratings=sum(r["risk"] and r["exposure"] is None for r in rows),
                       exposure_2_minus_3_pp=paired(rows,"exposure",2,3,100),effort_3_minus_2=paired(rows,"effort",3,2),
                       full_read_agreement=agreement(rows),by_level=by_level,
                       versus_no_warning_pp={i:paired(rows,"exposure",i,0,100) for i in (1,2,3)},
                       mixed_logistic=mixed(rows), exit_survey=survey_summary(records))
        if args.group=="pilot":
            baseline=[r["exposure"] for r in rows if r["level"]==0 and r["exposure"] is not None]
            summary["pilot_baseline"]=dict(n=len(baseline),read=sum(baseline))
    args.out.mkdir(parents=True,exist_ok=True)
    (args.out/"summary.json").write_text(json.dumps(summary,indent=2,allow_nan=False),encoding="utf8")
    with (args.out/"trials.csv").open("w",encoding="utf-8-sig",newline="") as f:
        writer=csv.DictWriter(f,fieldnames=rows[0]);writer.writeheader();writer.writerows(rows)
    print(f"{summary['participants']} participants, {len(rows)} valid scenes. {args.out}")


if __name__ == "__main__":
    parser=argparse.ArgumentParser()
    sub=parser.add_subparsers(dest="command",required=True)
    for name in ("pack","analyze"):
        p=sub.add_parser(name)
        p.add_argument("--data",type=Path,default=DEFAULT_DATA)
        p.add_argument("--group",choices=("main","pilot","demo"),default="main")
        p.add_argument("--out",type=Path,required=True)
        if name=="pack":
            p.add_argument("--seed",type=int,default=20261126)
        else:
            for flag in ("--r1","--r2"):
                p.add_argument(flag,type=Path,required=True)
    args=parser.parse_args()
    (pack if args.command=="pack" else analyze)(args)



