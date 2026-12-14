"""Compare both 12-match samples. Runs from any directory using the checked-in CSV files."""
import csv
from pathlib import Path
from statistics import median

def rows(folder,table):
    with (folder/(table+'.csv')).open(encoding='utf-8-sig') as f:
        return list(csv.DictReader(f))

def box(e, xlo, xhi, zlo, zhi):
    return xlo <= float(e['x']) <= xhi and zlo <= float(e['z']) <= zhi

def summarize(folder):
    games=rows(folder,'matches')
    events=rows(folder,'events')
    tracks=rows(folder,'tracks')
    assert len(games)==12 and len(rows(folder,'peers'))==48
    arrests=[e for e in events if e['action']=='arrest']
    print(folder.name)
    print('Police wins',sum(g['winner']=='P' for g in games))
    print('Median time / first arrest',*(median(float(g[k]) for g in games) for k in ('seconds','firstArrest')))
    print('Arrests / cafe / terrace',len(arrests),sum(box(e,14,36,-8,11) for e in arrests),
          sum(box(e,16,23,-8,0) for e in arrests))
    print('Rescue starts / completed',*(sum(int(g[k]) for g in games) for k in ('directStarts','releases')))
    for action in ('window','bar'):
        uses=[e for e in events if e['action']==action]
        print(action,len(uses),'closest officer',min(float(e['gapBefore']) for e in uses))
    # Continuous presence in the east doorway area with at least one escorted thief.
    dragged={(t['game'],t['seconds']) for t in tracks if t['state']=='D'}
    periods=[]
    start=None
    for p in tracks:
        if p['state']!='P':continue
        t=float(p['seconds'])
        if (p['game'],p['seconds']) in dragged and box(p,32,36,2,5):
            if start is None or p['game']!=previous or t-last>.5:start=t
            periods.append((round(t-start,2),p['game']))
            previous,last=p['game'],t
        else:start=None
    print('Longest east escort dwell',max(periods,default=(0,'-')))

here=Path(__file__).resolve().parent
summarize(here.parent/'Classic300')
summarize(here)
