"""Run from the temporary project after variant 24. Write both tables to checks/."""
import csv
from itertools import product
from pathlib import Path

folder = Path("checks")
cases = list(product(("W4", "W5"), ("T", "P"), ("1", "-1"), (-.45, 0, .45)))
passes, occupancy, peers = [], [], []
for path in sorted(folder.glob("24-*.csv")):
    with path.open() as f:
        log = list(csv.reader(f))
    assert log[-1] == ["COMPLETE"]
    peer = next(row[5] for row in log if row[0] == "START")
    peers.append(peer)
    checks = [row[1:] for row in log if row[0] == "CHECK"]
    assert len(checks) == len(cases)
    for case, check in zip(cases, checks):
        # The offset is implicit in NorthChecks.Traverse call order.
        assert tuple(check[:3]) == case[:3]
        assert check[3:7] == ["True"] * 4 and check[-1] == "True"
        assert float(check[7]) > .85 and float(check[8]) < .25
        passes.append([peer, *case, *check[3:]])
    occupied = [row[1:] for row in log if row[0] == "OCCUPIED"]
    assert occupied == [[window, "True", "True", "True"] for window in ("W4", "W5")]
    occupancy.extend([[peer, *row] for row in occupied])

assert sorted(peers) == list("0123")
for name, fields, rows in [
    ("passes", "peer window role direction offsetZ walkBlocked ready opened closed landing height passed", passes),
    ("occupancy", "peer window prompt closeBlocked closedAfterClear", occupancy),
]:
    with (folder / (name + ".csv")).open("w", newline="") as f:
        writer = csv.writer(f, lineterminator="\n")
        writer.writerow(fields.split())
        writer.writerows(sorted(rows))
    print(name, len(rows))
