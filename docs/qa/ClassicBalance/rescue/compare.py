"""Pair baseline and retuned multiplayer bot results by map, lineup and route."""
import argparse
import csv
from collections import Counter
from pathlib import Path
from statistics import median

HERE = Path(__file__).resolve().parent
WIN = "AllThievesCaughtOrLeft"
# Freeze the intended profiles for the recorded experiment, in seconds.
PROFILES = {"1": (3.5, 3, 18, 4), "2": (1.8, 1.2, 30, 1.5), "3": (1, .8, 35, 1.2)}


def read(folder, name):
    with (folder / "results" / name).open() as f:
        return list(csv.DictReader(f))


def load(folder):
    matches = read(folder, "matches.csv")
    result = {row["id"]: row for row in matches}
    assert len(result) == len(matches) == 44
    return result


def summarize(rows):
    def total(key):
        return sum(int(row[key]) for row in rows)

    def midpoint(key):
        values = [float(row[key]) for row in rows if row[key]]
        return round(median(values), 2) if values else ""

    wins = sum(row["outcome"] == WIN for row in rows)
    return dict(games=len(rows), wins=wins, win_pct=round(100*wins/len(rows), 1),
                median_s=midpoint("seconds"), first_arrest_s=midpoint("first_arrest_s"),
                deposits=total("deposits"), rescue_starts=total("rescue_starts"),
                rescues=total("rescues"), released_pct=round(100*total("rescues")/total("deposits"), 1)
                if total("deposits") else "")


def check_arrests(events, matches, *, baseline=False):
    previous = {}
    counts = Counter()
    gaps = {p: [] for p in PROFILES}
    for event in events:
        key = event["id"], event["officer"]
        match = matches[key[0]]
        assert key[1] in match["police_ids"].split("-")
        ready = float(event["ready_s"])
        # Protocol 27 only recorded ready times. The cooldown was always 4s,
        # so differences between deadlines equal differences between attempts.
        if not baseline:
            cooldown = float(match["arrest_cooldown_s"])
            assert float(event["cooldown_s"]) == cooldown
            assert abs(ready - float(event["server_s"]) - cooldown) < .000002
        else:
            cooldown = 4
        if key in previous:
            gap = ready - previous[key]
            assert gap >= cooldown - .000002, (key, gap)
            assert abs(gap - float(event["interval_s"])) < .000002
            gaps[match["police"]].append(gap)
        else:
            assert not event["interval_s"]
        previous[key] = ready
        counts[key] += 1
    for key, match in matches.items():
        actual = [counts[key, officer] for officer in match["police_ids"].split("-")]
        assert actual == list(map(int, match["police_attempts"].split("-")))
    for p, threshold in (("1", 4), ("2", 6), ("3", 8)):
        early = sum(gap < threshold - .000002 for gap in gaps[p])
        print("before" if baseline else "after", p, "officers:",
              f"{early}/{len(gaps[p])} repeats below {threshold}s, min {min(gaps[p]):.3f}s")


def compare(arrest=False):
    folder = HERE.parent / "arrest" if arrest else HERE
    before, after = load(HERE if arrest else HERE.parent), load(folder)
    assert before.keys() == after.keys()
    for key, row in after.items():
        assert all(before[key][f] == row[f] for f in ("players", "police", "route", "map"))
    peers = read(folder, "peers.csv")
    assert len(peers) == 284
    for row in peers + list(after.values()):
        expected = PROFILES[after[row["id"]]["police"]]
        actual = tuple(float(row[k]) for k in ("hack_s", "rescue_s", "open_s", "cooldown_s"))
        assert actual == expected, (row["id"], actual, expected)
        if arrest:
            police = after[row["id"]]["police"]
            assert float(row["arrest_cooldown_s"]) == {"1": 4, "2": 6, "3": 8}[police]
            assert all(row[k] == before[row["id"]][k] for k in ("hack_s", "rescue_s", "open_s", "cooldown_s"))
    if arrest:
        with (folder / "previous_attempts.csv").open() as f:
            check_arrests(csv.DictReader(f), before, baseline=True)
        check_arrests(read(folder, "arrest_events.csv"), after)

    # Use the same IDs on both sides even if only one run has a long escort.
    paired = {key for key in before if all(float(r[key]["max_escort_s"]) < 30 for r in (before, after))}
    print("Long escorts in either run:", *sorted(before.keys() - paired))
    groups = {"all": before.keys(), "paired_under_30s": paired,
              "7-8": {k for k, r in before.items() if int(r["players"]) >= 7},
              "4-6": {k for k, r in before.items() if int(r["players"]) < 7}}
    for name in ("city", "expanded_city"):
        groups[name] = {k for k, r in before.items() if r["map"] == name}
    for group, keys in groups.items():
        for police in ("all", "1", "2", "3"):
            ids = sorted(k for k in keys if police == "all" or before[k]["police"] == police)
            if not ids:
                continue
            for version, records in (("before", before), ("after", after)):
                games = [records[k] for k in ids]
                summary = summarize(games)
                if arrest:
                    summary.update(attempts=sum(int(r["attempts"]) for r in games),
                                   arrests=sum(int(r["arrests"]) for r in games))
                yield dict(group=group, police=police, version=version, **summary)


if __name__ == "__main__":
    if not __debug__:
        raise SystemExit("Run without -O to enable checks")
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--arrest", action="store_true", help="Compare arrest cooldowns against the rescue run")
    args = parser.parse_args()
    rows = list(compare(args.arrest))
    out = HERE.parent / "arrest" if args.arrest else HERE
    with (out / "comparison.csv").open("w", newline="") as f:
        writer = csv.DictWriter(f, fieldnames=list(rows[0]), lineterminator="\n")
        writer.writeheader()
        writer.writerows(rows)
