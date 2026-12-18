"""Check protocol 26–28 rooms and write comparable match and team statistics."""
import argparse
import csv
import gzip
import math
import subprocess
import sys
from collections import Counter, defaultdict
from pathlib import Path
from statistics import median

from run import MAPS, ROOM, matrix

OUT = Path("results")
POLICE_WIN = "AllThievesCaughtOrLeft"


def write(filename, rows):
    with (OUT / filename).open("w", newline="", encoding="utf-8") as f:
        writer = csv.DictWriter(f, fieldnames=list(rows[0]), lineterminator="\n")
        writer.writeheader()
        writer.writerows(rows)


def check_timing(log, timing):
    """Check successful holds, opening deadlines and lockout using server timestamps."""
    hack, rescue, window, cooldown = timing
    # Server events round to 0.01s, and completion can wait up to one 30Hz tick.
    def elapsed(actual, expected):
        assert -.011 <= actual - expected <= 1 / 30 + .011, (actual, expected)

    terminals = {}
    gate_ready = expires = direct = None
    last_release = -100
    starts = completed = releases = 0
    for line in log.splitlines():
        if not line.startswith("[Classic] round=1 "):
            continue
        event = line.split()[2:]
        data = dict(field.split("=", 1) for field in event if "=" in field)
        if event[0] == "hold_start":
            t = float(data["at"])
            if data["gate"] == "Locked":
                terminals[data["slot"]] = t
                starts += 1
            else:
                assert t >= last_release + cooldown - .011 and t + rescue <= expires + .011
                direct = t
        elif event[0] == "hold_cancel":
            terminals.pop(data["slot"], None)
            direct = None
        elif event[0] == "gate=Opening":
            gate_ready = float(data["until"])
            elapsed(gate_ready - .8 - min(terminals.values()), hack)
            terminals.clear()
            completed += 1
        elif event[0] == "gate=Open":
            expires = float(data["until"])
            elapsed(expires - gate_ready, window)
        elif event[0].startswith("release="):
            last_release = float(data["at"])
            elapsed(last_release - direct, rescue)
            assert last_release <= expires + .011
            direct = None
            releases += 1
    return starts, completed, releases


def check(room, match, peers, stalls, tracks=None, arrest_events=None):
    prefix, n, p, route = room.name
    assert (match["map"], match["players"], match["police"]) == (MAPS[prefix], n, p)
    duration = float(match["seconds"])
    assert 0 < duration <= 300.5 and (match["outcome"] == POLICE_WIN or duration >= 299.95)
    cops = match["police_ids"].split("-")
    attempts = Counter()
    deadlines = defaultdict(list)
    captures = Counter()
    first_arrest = None
    anchors = {}
    frames = defaultdict(set)
    escorts = {}
    trips = []
    north_samples = Counter()

    def update(owner, t, pos):
        if owner in anchors:
            start, anchor, carrying = anchors[owner]
            if pos and math.dist(anchor, pos) <= 3 and carrying == (owner in escorts):
                return
            if t - start >= 8:
                stalls.append(dict(id=room.name, owner=owner, role="police" if owner in cops else "thief",
                                   escort=int(carrying), start=start, end=t, seconds=round(t-start, 2),
                                   x=anchor[0], z=anchor[1]))
            del anchors[owner]
        if pos:
            anchors[owner] = (t, pos, owner in escorts)

    for seat in ["h", *map(str, range(1, int(n)))]:
        with (room / (seat + ".csv")).open() as f:
            rows = csv.reader(f)
            start = next(rows)
            assert start[4] == route and start[6:12] == ["300", "30", "5.8", "6.6", "5.5", "7.5"]
            assert start[13] == "1" and float(start[12]) in (4, 6, 8)
            timing = tuple(map(float, start[17:]))
            assert len(timing) in (0, 4)
            for row in rows:
                if row[0] == "ATTEMPT":
                    owner = row[5]
                    attempts[owner] += 1
                    deadlines[owner].append(float(row[3]))
                    if int(row[4]) > captures[owner]:
                        captures[owner] += 1
                        if first_arrest is None:
                            first_arrest = float(row[2])
                    assert captures[owner] == int(row[4])
                elif row[0] == "ENERGY" and float(row[2]) >= 0:
                    t, owner = float(row[2]), row[6]
                    if row[5] == "True":
                        escorts.setdefault(owner, t)
                    elif owner in escorts:
                        trips.append(t - escorts.pop(owner))
                elif row[0] == "S" and float(row[2]) >= 0:
                    t, owner = float(row[2]), row[3]
                    frames[t].add(owner)
                    pos = tuple(map(float, row[4:6])) if row[7] in ("P", "F", "Q") else None
                    update(owner, t, pos)
                    if prefix == "C" and owner in escorts and 0 <= pos[0] <= 4 and 38 <= pos[1] <= 42:
                        north_samples[t] += 1
                    if tracks and row[7] == "P":
                        tracks.writerow([room.name, t, owner, *pos, int(owner in escorts), row[11]])
            assert row[0] == "END"
            peers.append(dict(id=room.name, seat=seat, owner=start[5], police_ids=start[2],
                              scene=start[3], route=route, outcome=row[2], seconds=row[3],
                              arrests=row[4], deposits=row[6], rescues=row[5], arrest_cooldown_s=float(start[12])))
            if timing:
                peers[-1].update(hack_s=timing[0], rescue_s=timing[1], open_s=timing[2], cooldown_s=timing[3])
    for owner in list(anchors):
        update(owner, duration, None)
    trips.extend(duration - start for start in escorts.values())
    times = [0, *frames, duration]
    north_seconds = sum((b-a) * north_samples[a] for a, b in zip(times, times[1:]))
    assert frames and all(len(group) == int(n) for group in frames.values())
    max_gap = max(b-a for a, b in zip(times, times[1:]))
    assert max_gap < 1, (room, max_gap)
    assert sum(captures.values()) == int(match["arrests"]), (room, captures, match)
    log = (room / "h.log").read_text(errors="replace")
    # Older captures only have the replicated ready time. Protocol 28 also
    # records the authoritative request tick and deadline on the server.
    cooldown = float(start[12])
    server = [line for line in log.splitlines() if line.startswith("[Balance] arrest,")]
    if server or cooldown != 4:
        assert cooldown == {"1": 4, "2": 6, "3": 8}[p]
        counts = Counter()
        previous = {}
        for line in server:
            _, officer, stamp, ready = line.split(",")
            now, end = float(stamp), float(ready)
            assert officer in cops and abs(end - now - cooldown) < .000002, (room, line)
            assert abs(deadlines[officer][counts[officer]] - end) <= .00051, (room, line)
            gap = ""
            if officer in previous:
                gap = round(now - previous[officer], 6)
                assert gap >= cooldown - .000002, (room, officer, gap)
            if arrest_events is not None:
                arrest_events.append(dict(id=room.name, officer=officer, server_s=stamp, ready_s=ready,
                                          cooldown_s=cooldown, interval_s=gap))
            previous[officer] = now
            counts[officer] += 1
        assert counts == attempts, (room, counts, attempts)
    match["arrest_cooldown_s"] = cooldown
    rescues = int(match["rescues"])
    jailed = int(match["deposits"]) - rescues
    assert log.count("round=1 release=") == rescues
    assert log.count("round=1 unrescued=") == jailed
    assert (jailed == int(n) - int(p)) == (match["outcome"] == POLICE_WIN)
    starts = log.count("round=1 hold_start gate=Open ")
    assert starts >= rescues
    match.pop("mean_render_ms")
    if timing:
        hacks, completions, verified = check_timing(log, timing)
        assert verified == rescues
        match.update(hack_s=timing[0], rescue_s=timing[1], open_s=timing[2], cooldown_s=timing[3],
                     hack_starts=hacks, hacks=completions)
    match.update(route=route, first_arrest_s=first_arrest, jailed_at_end=jailed,
                 gate_opens=log.count("round=1 gate=Open "), rescue_starts=starts,
                 police_arrests="-".join(str(captures[c]) for c in cops),
                 police_attempts="-".join(str(attempts[c]) for c in cops),
                 max_escort_s=round(max(trips, default=0), 2),
                 north_escort_s=round(north_seconds, 2) if prefix == "C" else "",
                 max_sample_gap_s=round(max_gap, 3))


def rate(n, d):
    return round(100 * n / d, 1) if d else ""


def aggregate(matches):
    groups = defaultdict(list)
    for row in matches:
        groups[row["map"], int(row["players"]), int(row["police"])].append(row)
    for (name, n, p), rows in sorted(groups.items()):
        assert {r["route"] for r in rows} == {"0", "1"} and len(rows) == 2
        wins = sum(r["outcome"] == POLICE_WIN for r in rows)
        deposits = sum(int(r["deposits"]) for r in rows)
        rescues = sum(int(r["rescues"]) for r in rows)
        starts = sum(r["rescue_starts"] for r in rows)
        yield dict(map=name, players=n, police=p, thieves=n-p, matches=len(rows),
                   police_wins=wins, police_win_pct=rate(wins, len(rows)),
                   median_s=round(median(float(r["seconds"]) for r in rows), 2),
                   arrests=sum(int(r["arrests"]) for r in rows), deposits=deposits,
                   rescues=rescues, rescue_starts=starts, released_pct=rate(rescues, deposits),
                   hold_success_pct=rate(rescues, starts))


def main():
    if not __debug__:
        sys.exit("Checks require Python without -O")
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--expanded", action="store_true", help="Only the 22 Expanded City games")
    args = parser.parse_args()
    rooms = list(matrix(args.expanded))
    # Reuse the existing role, cooldown, per-client result and error checks.
    subprocess.run([sys.executable, ROOM.with_name("summarize.py"), *rooms], check=True)
    with (OUT / "classic_rooms.csv").open() as f:
        matches = list(csv.DictReader(f))
    peers, stalls, arrest_events = [], [], []
    with gzip.open(OUT / "police.csv.gz", "wt", newline="", encoding="utf-8") as f:
        tracks = csv.writer(f, lineterminator="\n")
        tracks.writerow(["id", "seconds", "owner", "x", "z", "escort", "arrests"])
        for match in matches:
            check(Path(match["id"]), match, peers, stalls, tracks, arrest_events)
    assert [m["id"] for m in matches] == rooms
    assert (len(matches), len(peers)) == ((22, 142) if args.expanded else (44, 284))
    write("matches.csv", matches)
    write("peers.csv", peers)
    write("teams.csv", list(aggregate(matches)))
    if arrest_events:
        assert len(arrest_events) == sum(int(m["attempts"]) for m in matches)
        write("arrest_events.csv", arrest_events)
    if stalls:
        write("stalls.csv", stalls)
    print(f"Validated {len(matches)} games, {len(peers)} peers, {len(stalls)} possible stalls")


if __name__ == "__main__":
    main()
