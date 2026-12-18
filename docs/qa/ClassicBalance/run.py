"""Run the two route variants in separate, loopback-only headless rooms."""
import argparse
import subprocess
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

ROOM = Path(__file__).resolve().parents[1] / "ExpandedMatches" / "room.sh"
MAPS = {"C": "city", "E": "expanded_city"}


def matrix(expanded=False):
    prefixes = ("E",) if expanded else ("E", "C")
    for route in (0, 1):
        for police in (1, 2, 3):
            for players in range(8, max(3, 2 * police), -1):
                for prefix in prefixes:
                    yield f"{prefix}{players}{police}{route}"


def play(name, port):
    prefix, players, police, route = name
    subprocess.run(["bash", str(ROOM), MAPS[prefix], route, str(port), "headless",
                    name, "Game", players, police], check=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--jobs", type=int, choices=(1, 2, 3), default=1)
    parser.add_argument("--port", type=int, default=32500)
    parser.add_argument("--expanded", action="store_true", help="Only the 22 Expanded City games")
    parser.add_argument("rooms", nargs="*", help="Optional subset, e.g. C810 E810")
    args = parser.parse_args()
    available = list(matrix(args.expanded))
    rooms = args.rooms or available
    if len(set(rooms)) != len(rooms) or not set(rooms) <= set(available):
        parser.error("Unknown or duplicate room")
    if not 1024 <= args.port <= 65536 - len(rooms):
        parser.error("Invalid port range")
    if not Path("Game/Classic.app/Contents/MacOS/ThiefTag").is_file():
        parser.error("Run from the scratch directory containing the QA build")
    if any(Path(name).exists() for name in rooms):
        parser.error("Output already exists. Use a fresh directory or specify missing rooms.")
    with ThreadPoolExecutor(args.jobs) as pool:
        list(pool.map(play, rooms, range(args.port, args.port + len(rooms))))
