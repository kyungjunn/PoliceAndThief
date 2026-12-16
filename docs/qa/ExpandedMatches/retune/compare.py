"""Compare two summarize.py outputs from the same four-player protocol."""
import csv
import gzip
import math
from collections import defaultdict
from pathlib import Path
from statistics import mean

here = Path(__file__).resolve().parent
versions = [here.parent / "results", here / "results"]


def read(folder, name):
    with (folder / name).open(encoding="utf-8") as f:
        return list(csv.DictReader(f))


def intervals(folder):
    data = defaultdict(list)
    with gzip.open(folder / "frames.csv.gz", "rt") as f:
        for row in csv.DictReader(f):
            data[row["id"]].append((float(row["t"]), float(row["ms"])))
    return data


def metrics(frames, until):
    values = sorted(ms for t, ms in frames if t < until)
    slowest = values[-math.ceil(len(values) / 100):]
    return (round(1000 / mean(values), 2), round(1000 / mean(slowest), 2),
            sum(ms > 1000 / 30 for ms in values))


def main():
    old, new = [{r["id"]: r for r in read(v, "matches.csv")} for v in versions]
    assert old.keys() == new.keys() and len(new) == 14
    frames = [intervals(v) for v in versions]
    assert frames[0].keys() == frames[1].keys()
    assert len(frames[0]) == 6
    fields = ["outcome", "seconds", "firstSeen", "firstArrest", "arrests", "released", "visiblePct"]
    with (here / "pairs.csv").open("w", newline="") as f:
        out = csv.writer(f, lineterminator="\n")
        out.writerow(["id", "route", "mode"] +
                     [k + suffix for k in fields for suffix in ("Before", "After")])
        for key in sorted(old):
            assert all(old[key][k] == new[key][k] for k in ["scene", "route", "mode"])
            out.writerow([key, new[key]["route"], new[key]["mode"]] +
                         [r[key][k] for k in fields for r in (old, new)])
    # Match the shorter interval in each pair, including the unchanged control map.
    with (here / "common-fps.csv").open("w", newline="") as f:
        out = csv.writer(f, lineterminator="\n")
        out.writerow(["id", "seconds", "fpsBefore", "fpsAfter", "low1Before", "low1After",
                      "over33msBefore", "over33msAfter"])
        for key in sorted(frames[0]):
            until = min(float(r[key]["seconds"]) for r in (old, new))
            a, b = (metrics(series[key], until) for series in frames)
            out.writerow([key, until, *[v for pair in zip(a, b) for v in pair]])


if __name__ == "__main__":
    main()
