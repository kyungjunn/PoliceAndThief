"""Run a local ClassicRoomBuild on macOS, one Netcode process per seat."""
import argparse
import csv
from pathlib import Path
import subprocess
import time

parser = argparse.ArgumentParser()
parser.add_argument('map', choices=('expanded_city', 'city'))
parser.add_argument('output', type=Path)
parser.add_argument('rooms', nargs='*', default=['41', '81', '52', '83', '51', '612', '7123', '82'])
parser.add_argument('--binary', type=Path, default=Path('/private/tmp/PatRoomQA/Classic.app/Contents/MacOS/ThiefTag'))
parser.add_argument('--port', type=int, default=28465)
parser.add_argument('--capture', type=int, choices=(1280, 1920))
args = parser.parse_args()
args.output.mkdir(parents=True, exist_ok=False)


def room(index, code):
    folder = args.output / f'{index}-{code}'
    folder.mkdir()
    n, plan = int(code[0]), code[1:]
    processes = []
    logs = []
    try:
        for seat in range(n):
            log = (folder / f'{seat}.log').resolve()
            logs.append(log)
            mode = ['-batchmode', '-nographics']
            if seat == 0 and args.capture:
                mode = ['-screen-fullscreen', '0', '-screen-width', str(args.capture), '-screen-height',
                        str(args.capture * 9 // 16), '-roomCapture', str(folder.resolve())]
            cmd = [str(args.binary), *mode, '-noaudio', '-logFile', str(log),
                   '-roomQA', str(args.port+index), str(seat), str(n), args.map, plan]
            processes.append(subprocess.Popen(cmd, stdout=subprocess.DEVNULL, stderr=subprocess.STDOUT))
            if seat == 0:
                time.sleep(2)
        deadline = time.monotonic() + 165
        for proc in processes:
            assert proc.wait(timeout=max(1, deadline-time.monotonic())) == 0, folder
    finally:
        for proc in processes:
            if proc.poll() is None:
                proc.terminate()
    records = []
    for log in logs:
        data = log.read_text(errors='replace')
        assert 'Exception:' not in data and '[RoomQA] FAIL' not in data, log
        rows = [line.split('RESULT,')[1].split(',') for line in data.splitlines() if '[RoomQA] RESULT,' in line]
        assert len(rows) == len(plan), log
        if records:
            assert [r[:-1] for r in rows] == [r[:-1] for r in records], log
        else:
            assert '[RoomQA] PASS' in data, log
            records = rows
    print(folder, records, flush=True)
    return records


with (args.output/'results.csv').open('w') as f:
    writer = csv.writer(f)
    writer.writerow('map,players,police,police_ids,thief_ids,result,arrests,deposits,rescues,host_mean_frame_ms'.split(','))
    for index, code in enumerate(args.rooms):
        writer.writerows(room(index, code))
        f.flush()
