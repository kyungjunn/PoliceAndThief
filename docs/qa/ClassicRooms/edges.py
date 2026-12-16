"""Run join/leave and simultaneous-action cases on the loopback test build."""
import argparse
from pathlib import Path
import subprocess
import time

parser = argparse.ArgumentParser()
parser.add_argument('scenario', choices=('edges', 'conflicts'))
parser.add_argument('output', type=Path)
parser.add_argument('--port', type=int, default=28712)
args = parser.parse_args()
args.output.mkdir(parents=True, exist_ok=False)
peers = []
binary = '/private/tmp/PatRoomQA/Classic.app/Contents/MacOS/ThiefTag'


def add(n, plan=args.scenario):
    for _ in range(n):
        log = (args.output / f'{len(peers)}.log').resolve()
        command = [binary, '-batchmode', '-nographics', '-noaudio', '-logFile', str(log),
                   '-roomQA', str(args.port), str(len(peers)), '8', 'expanded_city', plan]
        peers.append(subprocess.Popen(command, stdout=subprocess.DEVNULL, stderr=subprocess.STDOUT))


def wait_for(marker):
    deadline = time.monotonic() + 140
    while time.monotonic() < deadline:
        text = (args.output / '0.log').read_text(errors='replace')
        if '[RoomQA] ' + marker in text:
            print(marker, flush=True)
            return
        if peers[0].poll() is not None or '[RoomQA] FAIL' in text:
            break
        time.sleep(.1)
    raise RuntimeError(marker)


try:
    add(1)
    time.sleep(2)
    if args.scenario == 'edges':
        add(2)
        wait_for('JOIN 1')
        add(1)
        wait_for('JOIN 4')
        add(4)
        wait_for('FULL')
        add(1, 'full')
    else:
        add(7)
    wait_for('PASS')
    for peer in peers:
        assert peer.wait(timeout=10) == 0
    for log in args.output.glob('*.log'):
        text = log.read_text(errors='replace')
        assert 'Exception:' not in text and '[RoomQA] FAIL' not in text, log
    if args.scenario == 'edges':
        assert '[RoomQA] FULL PASS' in (args.output/'8.log').read_text(errors='replace')
finally:
    for peer in peers:
        if peer.poll() is None:
            peer.terminate()
