"""Summarize checked-in telemetry. Compare A/B/C separately from the D opening."""
from collections import Counter
import csv
from pathlib import Path
from statistics import median


def read(folder,name):
    with (folder/(name+'.csv')).open(encoding='utf-8-sig') as f:
        return list(csv.DictReader(f))


def summary(folder):
    games=read(folder,'matches')
    peers=read(folder,'peers')
    events=read(folder,'events')
    expected=4 if folder.name=='park' else 12
    assert len(games)==expected and len(peers)==4*expected
    for g in games:
        players=[p for p in peers if p['game']==g['game']]
        assert sorted(p['owner'] for p in players)==list('0123')
        assert all(p['arrests']==g['arrests'] and p['releases']==g['releases']
                   and p['police']==g['police'] and (p['result'].startswith('All')==(g['winner']=='P'))
                   for p in players)
    print(folder.name,'wins',Counter(g['winner'] for g in games))
    for key in ('firstArrest','seconds'):
        values=[float(g[key]) for g in games if g[key]]
        print(key,median(values),min(values),max(values))
    print('attempts / released',*(sum(int(g[k]) for g in games) for k in ('directStarts','releases')))
    captures=[float(e['nextArrestSeconds']) for e in events if e['action']=='release' and e['nextArrestSeconds']]
    print('recapture',len(captures),sum(t<=8 for t in captures),median(captures) if captures else '-')
    arrests=[e for e in events if e['action']=='arrest']
    print('arrests',len(arrests))
    for name,(a,b,c,d) in dict(cafe=(14,36,-8,11),terrace=(16,23,-8,0),market=(-36,-17,-17,14),
                               park=(-14,14,-16,18),station=(-18,18,-34,-16)).items():
        print(name,sum(a<=float(e['x'])<=b and c<=float(e['z'])<=d for e in arrests))
    print('passes',Counter(e['location'] for e in events if e['location']))
    tracks=read(folder,'tracks')
    dragged={(p['game'],p['seconds']) for p in tracks if p['state']=='D'}
    longest=0
    start=None
    for p in tracks:
        if p['state']!='P':continue
        t=float(p['seconds'])
        if (p['game'],p['seconds']) in dragged and 32<=float(p['x'])<=36 and 2<=float(p['z'])<=5:
            if start is None or game!=p['game'] or t-last>.5:start=t
            longest=max(longest,t-start)
            game,last=p['game'],t
        else:start=None
    print('east escort dwell',round(longest,2))


here=Path(__file__).resolve().parent
for directory in (here.parent/'CafePhase1',here,here/'park'):
    summary(directory)
