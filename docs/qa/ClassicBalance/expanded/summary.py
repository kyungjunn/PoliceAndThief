"""Pool the protocol 28 Expanded City rooms, retaining batch and route."""
import csv
import sys
from collections import defaultdict
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent))
from rescue.compare import PROFILES, WIN, check_arrests, read, summarize
from run import matrix


def batch(folder, original=False):
    def records(name):
        rows = read(folder, name + ".csv")
        return [r for r in rows if not original or r["id"].startswith("E")]

    games = records("matches")
    by_id = {r["id"]: r for r in games}
    assert len(games) == 22 and set(by_id) == set(matrix(expanded=True))
    peers = defaultdict(list)
    for peer in records("peers"):
        assert peer["id"] in by_id
        peers[peer["id"]].append(peer)
    for key, game in by_id.items():
        _, n, p, route = key
        assert game["map"] == "expanded_city" and game["players"] == n and game["police"] == p
        assert len(peers[key]) == int(n) and float(game["max_sample_gap_s"]) < 1
        owners = set(game["police_ids"].split("-")) | set(game["thief_ids"].split("-"))
        assert len(owners) == int(n) and {r["owner"] for r in peers[key]} == owners
        for row in [game, *peers[key]]:
            assert row["route"] == route and float(row["arrest_cooldown_s"]) == 2 + 2 * int(p)
            assert tuple(float(row[k]) for k in ("hack_s", "rescue_s", "open_s", "cooldown_s")) == PROFILES[p]
        for peer in peers[key]:
            assert peer["scene"] == "ExpandedCity_Test"
            assert all(peer[k] == game[k] for k in ("outcome", "arrests", "deposits", "rescues", "police_ids"))
        assert sum(map(int, game["police_attempts"].split("-"))) == int(game["attempts"])
    check_arrests(records("arrest_events"), by_id)
    return games


def groups(games):
    # Separate the population where all three team sizes are selectable.
    for scope, rows in [
        ("all", games),
        ("new", [r for r in games if r["batch"] != "A"]),
        ("4-6", [r for r in games if int(r["players"]) < 7]),
        ("6-8", [r for r in games if int(r["players"]) >= 6]),
        ("7-8", [r for r in games if int(r["players"]) >= 7]),
        *((label, [r for r in games if r["batch"] == label]) for label in "ABC"),
        *((str(n), [r for r in games if r["players"] == str(n)]) for n in range(4, 9)),
    ]:
        for police in ("all", "1", "2", "3"):
            subset = [r for r in rows if police == "all" or r["police"] == police]
            if not subset:
                continue
            result = summarize(subset)
            for route in ("0", "1"):
                selected = [r for r in subset if r["route"] == route]
                assert len(selected) * 2 == len(subset)
                result["wins_route_" + route] = sum(r["outcome"] == WIN for r in selected)
            for field in ("attempts", "arrests", "gate_opens"):
                result[field] = sum(int(r[field]) for r in subset)
            yield dict(group=scope, police=police, **result)


def write(name, rows):
    with (HERE / name).open("w", newline="") as f:
        writer = csv.DictWriter(f, fieldnames=list(rows[0]), lineterminator="\n")
        writer.writeheader()
        writer.writerows(rows)


if __name__ == "__main__":
    if not __debug__:
        raise SystemExit("Run without -O to enable checks")
    games = []
    for label, folder in (("A", HERE.parent / "arrest"), ("B", HERE / "B"), ("C", HERE / "C")):
        print("Batch", label)
        games.extend(dict(batch=label, **r) for r in batch(folder, original=label == "A"))
    write("summary.csv", list(groups(games)))
