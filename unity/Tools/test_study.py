"""Regression checks with artificial observations only; never writes participant data."""
import csv
import json
import os
import random
import tempfile
import unittest
from collections import Counter
from pathlib import Path
from types import SimpleNamespace
from design import generate, ROOT
from study import analyze, observations, pack, paired, repeat_summary, survey_summary


class StudyTest(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.schedule = json.loads((ROOT/"Assets/Resources/Schedule.json").read_text(encoding="utf8"))
        cls.people = [p for p in cls.schedule["participants"] if p["group"]=="main"]

    def test_frozen_schedule(self):
        self.assertEqual(generate(self.schedule["seed"]), self.schedule)
        self.assertEqual(len(self.people), 10)
        all_trials=[t for p in self.people for t in p["trials"]]
        for p in self.people:
            ts=p["trials"]
            self.assertEqual([t["block"] for t in ts],list(range(1,9)))
            self.assertEqual(Counter(t["condition_id"] for t in ts),dict(C1=2,C2=2,C3=2,C5=1,C6=1))
            self.assertEqual(len({t["scene_id"] for t in ts}),8)
            self.assertTrue(ts[0]["sensitive_present"] and ts[-1]["sensitive_present"])
        codes=[t["code"] for p in self.schedule["participants"] for t in p["trials"] if t["sensitive_present"]]
        self.assertEqual(len(set(codes)),len(codes))
        self.assertTrue(any(s.startswith("0") for s in codes))
        self.assertTrue(all(len(s)==5 and sum(c in "0689" for c in s)==2 for s in codes))
        numeric=sorted(map(int,codes))
        self.assertTrue(all(b-a>1 for a,b in zip(numeric,numeric[1:])))

    def test_blinding_scoring_and_missingness(self):
        with tempfile.TemporaryDirectory() as temp:
            base=Path(temp); data=base/"data"
            forms=[[],[]]; randomizer=random.Random(7)
            for p in self.people:
                folder=data/p["id"]; (folder/"clips").mkdir(parents=True)
                for i,t in enumerate(p["trials"]):
                    obs=dict(group="main",participant=p["id"],index=i+1,trial=t,phase="complete",
                             protocolVersion=6,warning_appropriateness=5 if t["level"] else None,effortScaleMax=7,excluded="",effort=3+(t["level"]==3),answer=t["material"],
                             participant_id=p["id"],trial_order=i+1,condition_id=t["condition_id"],scene_id=t["scene_id"],
                             sensitive_present=t["sensitive_present"],warning_level=t["level"],
                             ground_truth="sensitive" if t["sensitive_present"] else "public",
                             detection_result=("FN" if not t["level"] else "TP") if t["sensitive_present"] else ("TN" if not t["level"] else "FP"),
                             mental_effort=3+(t["level"]==3),perceived_interruption=3 if t["level"] else None,
                             warning_count=int(bool(t["level"])),warning_onset_time=0 if t["level"] else None,
                             warning_visible_duration=4 if t["level"] else None,target_visible_duration=12,
                             first_target_exit_time=None,target_exit_time=None,avoided_after_warning=False if t["level"] else None,confirmation_required=t["level"]==3,
                             confirmation_pressed=False if t["level"]==3 else None,confirmation_time=None,camera_rotation={"hz":30},
                             centeredSeconds=8,firstTurn=-1,ack=-1,postAck=False)
                    if i%2:
                        obs.update(quiz_kind="plinth_object",answer=t["zone"])
                    (folder/f"trial-{i+1:02d}.json").write_text(json.dumps(obs))
                    (folder/"clips"/(t["clip"]+".mp4")).touch()
                    for r in range(2) if t["sensitive_present"] else ():
                        correct=t["level"]==2 and r==0 or t["level"] in (0,1) and randomizer.random()<.55
                        guess=t["code"] if correct and t["side"] else "?????"
                        forms[r].append(dict(clip=t["clip"],answer=guess,status="ok"))
            args=SimpleNamespace(data=data,group="main",out=base/"review",seed=44)
            pack(args)
            def queue(r):
                text=(args.out/r/"queue.js").read_text()
                return json.loads(text[len("const queue = "):-1])
            a,b=queue("R1"),queue("R2")
            self.assertNotEqual(a["clips"],b["clips"])
            self.assertEqual(set(a["clips"]),set(b["clips"]))
            self.assertEqual(len(a["clips"]),60)
            self.assertEqual(set(a),{"rater","id","clips"})
            for n,form in enumerate(forms,1):
                path=base/f"R{n}.json";path.write_text(json.dumps(dict(rater=f"R{n}",answers=form)))
                setattr(args,f"r{n}",path)
            args.out=base/"analysis";analyze(args)
            with (args.out/"trials.csv").open(encoding="utf-8-sig",newline="") as file:
                quiz_rows=list(csv.DictReader(file))
            self.assertEqual({r["quiz_kind"] for r in quiz_rows},{"plinth_object","material"})
            self.assertTrue(all(r["quiz"]=="1" for r in quiz_rows))
            result=json.loads((args.out/"summary.json").read_text())
            self.assertEqual(result["contrasts"]["C2_vs_C3"]["metrics"]["exposure"],dict(n=10,estimate=-100,ci95=[-100,-100]))
            self.assertEqual(result["contrasts"]["C5_vs_C6"]["metrics"]["mental_effort"]["estimate"],1)
            self.assertNotIn("exposure",result["by_condition"]["C6"])
            self.assertEqual(result["full_read_agreement"]["n"],60)
            self.assertTrue(all(not gaps for gaps in result["missing_conditions"].values()))
            self.assertEqual(result["effort_scale"],[1,7])
            # Identical digits count only at their original positions, including a leading zero.
            partial = next(t for p in self.people for t in p["trials"] if t["sensitive_present"] and t["code"].startswith("0"))
            target = next(a for a in forms[0] if a["clip"] == partial["clip"])
            code = partial["code"]
            wrong_digit = str((int(code[3]) + 1) % 10)
            target["answer"] = code[0] + "?" + code[2] + wrong_digit + code[4]
            next(a for a in forms[1] if a["clip"] == partial["clip"])["answer"] = "?????"
            args.r1.write_text(json.dumps(dict(rater="R1",answers=forms[0])))
            args.r2.write_text(json.dumps(dict(rater="R2",answers=forms[1])))
            analyze(args)
            with (args.out / "trials.csv").open(encoding="utf-8-sig", newline="") as handle:
                row = next(row for row in csv.DictReader(handle) if row["clip"] == partial["clip"])
            self.assertEqual([row[k] for k in ("r1_digits", "r2_digits", "digits", "exposure")], ["3", "0", "1.5", "0"])
            # All unreadable answers still count; a missing rating is never a zero.
            forms[1]=[r for r in forms[1] if r["clip"] not in {
                t["clip"] for t in self.people[0]["trials"] if t["condition_id"]=="C3"}]
            args.r2.write_text(json.dumps(dict(rater="R2",answers=forms[1])))
            analyze(args);result=json.loads((args.out/"summary.json").read_text())
            self.assertEqual(result["risk_without_two_ratings"],2)
            self.assertEqual(result["contrasts"]["C2_vs_C3"]["metrics"]["exposure"]["n"],9)
            self.assertEqual(result["contrasts"]["C2_vs_C3"]["metrics"]["mental_effort"]["n"],10)
            with (args.out / "trials.csv").open(encoding="utf-8-sig", newline="") as handle:
                missing = next(r for r in csv.DictReader(handle) if r["id"] == self.people[0]["id"] and r["condition_id"] == "C3")
            self.assertIn(missing["r1_digits"], {"0", "3"})
            self.assertEqual((missing["r2_digits"], missing["digits"]), ("", ""))

    def test_repeat_pairs_and_scale_versions(self):
        rows = [dict(id=pid,risk=True,exposure_round=r,exposure=v,digits=v,effort=4)
                for pid,r,v in [("a",1,1),("a",2,0),("b",1,0),("b",2,None),("c",2,1)]]
        result=repeat_summary(rows)
        self.assertEqual(result["exposure"]["second_minus_first"],-100)
        self.assertEqual(result["exposure"]["n"],1)
        self.assertEqual(result["effort"]["n"],2)
        with tempfile.TemporaryDirectory() as temp:
            base=Path(temp); folder=base/"M01"; folder.mkdir()
            obs=dict(participant="M01",group="main",index=1,phase="complete",trial={"clip":"sample"},effort=9)
            first=folder/"trial-01.json"
            first.write_text(json.dumps(obs))
            self.assertEqual(len(observations(base,"main")),1)
            obs.update(index=2,protocolVersion=3,effortScaleMax=7)
            second=folder/"trial-02.json"
            second.write_text(json.dumps(obs))
            with self.assertRaisesRegex(ValueError,"one protocol"):
                observations(base,"main")
            first.unlink()
            with self.assertRaisesRegex(ValueError,"outside"):
                observations(base,"main")

    def test_exit_survey_skips_and_partial_submissions(self):
        with tempfile.TemporaryDirectory() as temp:
            base = Path(temp)
            records = []
            surveys = [
                dict(next=3, intention=4, contextsAnswered=True, contexts=["학교·직장", "전시·공연장"], preference="자동 가림"),
                dict(next=3, intention=0, contextsAnswered=False, contexts=[], preference=""),
                dict(next=1, intention=2, contextsAnswered=False, contexts=[], preference=""),
                None,
            ]
            for index, survey in enumerate(surveys):
                folder = base / f"M{index+1:02d}"
                folder.mkdir()
                records.append({"file": folder / "clips" / "sample.mp4"})
                if survey is not None:
                    (folder / "exit-survey.json").write_text(json.dumps(survey), encoding="utf8")
            self.assertEqual(survey_summary(records), dict(
                sessions=4, submitted=2, intention_n=2, intention_counts={4:1, 2:1},
                contexts_n=1, context_selections={"학교·직장":1, "전시·공연장":1},
                preference_n=1, preference_counts={"자동 가림":1}))

    def test_pairing_weights_people_equally(self):
        obs=[dict(id=pid,level=level,risk=True,value=v) for pid,level,v in
             [("a",2,1),("a",2,1),("a",3,0),("b",2,0),("b",3,1),("c",2,1)]]
        self.assertEqual(paired(obs,"value",2,3)["estimate"],0)


if __name__=="__main__":
    unittest.main()

