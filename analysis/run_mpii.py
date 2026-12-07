"""Reconstructed from the methods in the revised MPIIPrivacEye report."""
import argparse
import re
import zipfile
from pathlib import Path

import numpy as np
import pandas as pd
from sklearn.base import clone
from sklearn.ensemble import RandomForestClassifier
from sklearn.linear_model import LogisticRegression
from sklearn.metrics import roc_auc_score
from sklearn.model_selection import GroupKFold, LeaveOneGroupOut, cross_val_predict
from sklearn.pipeline import make_pipeline
from sklearn.preprocessing import StandardScaler
from sklearn.tree import DecisionTreeClassifier


def recordings(archive):
    records = []
    with zipfile.ZipFile(archive) as z:
        for name in z.namelist():
            match = re.fullmatch(r"Features_and_Ground_Truth/P(\d+)_R(\d+)_data.npy", name)
            if match:
                with z.open(name) as stream:
                    features = np.load(stream, allow_pickle=False)[:, :52]
                with z.open(name.replace("_data.npy", "_gt.npy")) as stream:
                    labels = np.load(stream, allow_pickle=False).ravel()
                assert len(features) == len(labels) and np.isin(labels, [0, 1]).all()
                records.append((int(match[1]), int(match[2]), features, labels))
    return sorted(records, key=lambda r: r[:2])


def thresholds(y, score):
    grid = np.r_[np.arange(101) / 100, np.nextafter(1., 2.)]
    recall = np.array([(score[y == 1] >= t).mean() for t in grid])
    fpr = np.array([(score[y == 0] >= t).mean() for t in grid])
    return {"detection_first": grid[recall >= .8][-1], "balanced": grid[np.argmax(recall - fpr)],
            "fixed_050": .5, "false_alarm_control": grid[fpr <= .1][0]}


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("archive", type=Path)
    parser.add_argument("--out", type=Path, required=True)
    args = parser.parse_args()
    rec = recordings(args.archive)
    X = np.concatenate([x[::30] for _, _, x, _ in rec])
    y = np.concatenate([v[::30] for _, _, _, v in rec])
    groups = np.concatenate([np.repeat(p, len(v[::30])) for p, _, _, v in rec])
    assert (len(rec), len(set(groups)), len(y), int(y.sum())) == (51, 17, 7821, 3139)
    models = {"logistic": make_pipeline(StandardScaler(), LogisticRegression(max_iter=2000)),
              "tree": DecisionTreeClassifier(max_depth=6, min_samples_leaf=30, random_state=2026),
              "forest": RandomForestClassifier(n_estimators=100, min_samples_leaf=15, max_features=7,
                                                random_state=2026, n_jobs=-1)}
    scores = {key: np.zeros(len(y)) for key in models}
    policy, alerts = [], []
    for train, test in LeaveOneGroupOut().split(X, y, groups):
        pid = groups[test[0]]
        for key, spec in models.items():
            model = clone(spec).fit(X[train], y[train])
            scores[key][test] = model.predict_proba(X[test])[:, 1]
        inner = cross_val_predict(models["forest"], X[train], y[train], groups=groups[train],
                                  cv=GroupKFold(4), method="predict_proba")[:, 1]
        cuts = thresholds(y[train], inner)
        for key, cut in cuts.items():
            pred = scores["forest"][test] >= cut
            policy.append(dict(person=pid, policy=key, threshold=cut, miss=sum(~pred & (y[test]==1)),
                               false_positive=sum(pred & (y[test]==0))))
        for p, recording, x, labels in rec:
            if p != pid:
                continue
            score = model.predict_proba(x)[:, 1]
            for key, cut in cuts.items():
                positive = score >= cut
                starts = np.flatnonzero(positive & ~np.r_[False, positive[:-1]])
                accepted = []
                for idx in starts:
                    if not accepted or idx-accepted[-1] >= 60:
                        accepted.append(idx)
                alerts.append(dict(person=p, recording=recording, policy=key, alerts=len(accepted),
                                   false_starts=sum(labels[idx]==0 for idx in accepted), seconds=len(labels)))
    args.out.mkdir(parents=True, exist_ok=True)
    pd.DataFrame(policy).to_csv(args.out/"policy_folds.csv", index=False)
    pd.DataFrame(alerts).to_csv(args.out/"alerts.csv", index=False)
    metrics = [dict(model=k, auc=roc_auc_score(y,v), accuracy=((v>=.5)==y).mean()) for k,v in scores.items()]
    pd.DataFrame(metrics).to_csv(args.out/"models.csv", index=False)


if __name__ == "__main__":
    main()
