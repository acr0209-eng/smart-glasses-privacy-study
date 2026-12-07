"""Generate the frozen PC exhibition study schedule (Python standard library)."""
import argparse
import csv
import itertools
import json
import random
import uuid
from pathlib import Path
from collections import Counter

ROOT = Path(__file__).resolve().parents[1]
# 0-based Williams sequence. Its six rotations cover all directed transitions once.
BASE = (0, 1, 5, 2, 4, 3)
SCENES = tuple((z,0) for z in range(6))
LEVELS = (0,2,3,0,2,3)


def assignments(rng, n):
    orders = list(range(6))
    rng.shuffle(orders)
    orders = (orders + rng.sample(orders, max(0, n-6)))[:n]
    # Distinct scene permutations. Opposite parity omissions balance left/right per condition.
    missing = rng.randrange(6)
    maps = [(1,k) for k in range(6) if k!=missing] + [(-1,k) for k in range(6) if k!=(missing+1)%6]
    for attempt in range(80000):
        if attempt%100==0 and n==10:
            orders=orders[:6]+rng.sample(range(6),4)
        rng.shuffle(maps)
        rotations = [(direction*row+offset)%6 for row,(direction,offset) in zip(orders,maps)]
        positions = Counter((i,(direction*BASE[i]+rotation)%6)
                            for (direction,_),rotation in zip(maps,rotations) for i in range(6))
        if n<10 or (len(positions)==36 and max(positions.values())==2):
            return [(r,d,k) for r,(d,k) in zip(orders,maps)]
    raise ValueError("Could not balance scenes across positions")


def generate(seed):
    rng = random.Random(seed)
    used = {"01234", "12345", "54321", "98765"}
    # Every risk code has one of 0/6/8/9 in two positions. Each condition
    # independently cycles all ten pairs of positions and both digit pools.
    pairs = [(a, b) for a in range(5) for b in range(a + 1, 5)]
    queues = {}
    def take(key, pool):
        if not queues.get(key):
            queues[key] = list(pool)
            rng.shuffle(queues[key])
        return queues[key].pop()

    def code(group, level):
        hard = take((group, level, "positions"), pairs)
        while True:
            s = "".join(take((group, level, i in hard),
                             "0689" if i in hard else "123457") for i in range(5))
            if s in "0123456789" or s in "9876543210" or len(set(s)) < 3 or any(
                    f"{int(s)+d:05d}" in used for d in (-1, 0, 1)):
                continue
            used.add(s)
            return s

    people = []
    for group, prefix, n in (("main","M",10),("pilot","P",8),("demo","D",1)):
        for j,(row,direction,offset) in enumerate(assignments(rng,n)):
            trials=[]
            for i,base in enumerate(BASE):
                slot=(base+row)%6
                c=slot%3
                scene=(direction*slot+offset)%6
                zone, variant=SCENES[scene]
                trials.append(dict(block=i+1, condition_id=f"C{c+1}", scene_id=f"S{scene+1}",
                                   sensitive_present=True, level=LEVELS[c], zone=zone, variant=variant,
                                   side=1 if scene%2 else -1, layout=0, material=(zone+variant)%4,
                                   code=code(group,c), clip=uuid.UUID(int=rng.getrandbits(128)).hex))
            # Public warnings occupy two interior positions, separated by private trials.
            for k,pos in enumerate((1+j%3,4+(j+1)%3)):
                zone=(k+j//2)%2
                level=(2,3)[(k+j)%2]
                trials.insert(pos,dict(block=0,condition_id="C5" if level==2 else "C6",
                    scene_id=f"P{zone+1}",sensitive_present=False,level=level,zone=zone,variant=1,
                    side=1 if (j+k)%2 else -1,layout=0,material=(zone+1)%4,
                    code=str(10000+500*j+2000*k),clip=uuid.UUID(int=rng.getrandbits(128)).hex))
            for order,t in enumerate(trials,1):
                t["block"]=order
            people.append(dict(id=f"{prefix}{j+1:02d}",group=group,order=row,rotation=offset,trials=trials))
    return dict(version=7, seed=seed, participants=people)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--seed", type=int, default=20261201)
    parser.add_argument("--output", type=Path, default=ROOT / "Assets/Resources/Schedule.json")
    parser.add_argument("--assignment", type=Path, help="Export the main cohort's assignments as a researcher CSV")
    args = parser.parse_args()
    args.output.parent.mkdir(parents=True, exist_ok=True)
    schedule=generate(args.seed)
    args.output.write_text(json.dumps(schedule, separators=(",", ":")), encoding="utf-8")
    if args.assignment:
        args.assignment.parent.mkdir(parents=True,exist_ok=True)
        with args.assignment.open("w",encoding="utf-8-sig",newline="") as handle:
            writer=csv.writer(handle)
            writer.writerow(["participant_id","trial_order","condition_id","scene_id","zone","variant","side","sensitive_present","warning_level"])
            for p in schedule["participants"]:
                if p["group"]=="main":
                    for t in p["trials"]:
                        writer.writerow([p["id"],t["block"],t["condition_id"],t["scene_id"],t["zone"],t["variant"],t["side"],t["sensitive_present"],t["level"]])

