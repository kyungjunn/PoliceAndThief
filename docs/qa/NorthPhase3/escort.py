"""Compare C2 to two repeats in the temporary project, keeping repeats out of results/."""
import csv
from pathlib import Path


def summarize(folder, number):
    peers = {}
    for path in Path(folder).glob("11-*.csv"):
        with path.open() as f:
            rows = [r for r in csv.reader(f) if len(r) > 1 and r[1] == number]
        start, = [r for r in rows if r[0] == "START"]
        end, = [r for r in rows if r[0] == "END"]
        assert start[3:5] == ["C", "1"] and start[6:] == ["300", "30"]
        assert ["RULES", number, "5.8", "6.6", "4"] in rows
        peers[start[5]] = (start[2], end[2], end[4], end[5])
        if start[5] == "0":
            host, seconds = rows, end[3]
    assert set(peers) == set("0123") and len(set(peers.values())) == 1
    cop, result, arrests, releases = peers["0"]
    assert result in ("TimeExpired", "AllThievesCaughtOrLeft")
    carrying = {r[2] for r in host if r[0] == "ENERGY" and r[5] == "True"}
    first = jail = start = None
    longest = 0
    for row in host:
        if row[0] != "S" or float(row[2]) < 0:
            continue
        t = float(row[2])
        if row[7] == "D" and first is None:
            first = row[2:6]
        if row[7] == "J" and jail is None:
            jail = t
        if row[3] != cop:
            continue
        x, z = map(float, row[4:6])
        if row[2] in carrying and 0 <= x <= 4 and 38 <= z <= 42:
            if start is None:
                start = t
            longest = max(longest, t - start)
        else:
            start = None
    return [folder, number, cop, result, seconds, arrests, releases, *(first or [""] * 4), jail, round(longest, 2)]


if __name__ == "__main__":
    games = [summarize("spread", "1"), summarize("c2repeat", "1"), summarize("c2repeat", "2")]
    with Path("escort.csv").open("w", newline="") as f:
        writer = csv.writer(f, lineterminator="\n")
        writer.writerow("folder round police result seconds arrests releases firstArrest player x z firstJail longestNorthEscort".split())
        writer.writerows(games)
