"""Compare v21 and v22, holding movement speeds and arrest cooldown constant."""
from collections import Counter
import csv
from pathlib import Path
from statistics import median

here=Path(__file__).resolve().parent
baseline=here.parent/'EastParking'


def table(folder,file):
    with (folder/(file+'.csv')).open(encoding='utf-8-sig') as stream:
        return list(csv.DictReader(stream))


def middle(values):
    nums=[float(v) for v in values if v!='']
    return round(median(nums),3) if nums else '-'


def check(folder,labels,stamina):
    names={letter+str(i) for letter in labels for i in range(1,5)}
    matches=[m for m in table(folder,'matches') if m['game'] in names]
    assert {m['game'] for m in matches}==names and len(matches)==len(names)
    rules=table(folder,'rules')
    peers=table(folder,'peers')
    events=[e for e in table(folder,'events') if e['game'] in names]
    attempts=[e for e in table(folder,'attempts') if e['game'] in names]
    energy=table(folder,'energy') if stamina else []
    for m in matches:
        game=m['game']
        config=[r for r in rules if r['game']==game]
        assert len(config)==1
        assert [float(config[0][k]) for k in ('walk','sprint','cooldown')]==[5.8,6.6,4]
        players=[p for p in peers if p['game']==game]
        assert sorted(p['owner'] for p in players)==list('0123')
        assert all(p['arrests']==m['arrests'] and p['releases']==m['releases'] and p['police']==m['police']
                   and (p['result']=='TimeExpired')==(m['winner']=='T') for p in players)
        times=sorted(float(a['readyAt']) for a in attempts if a['game']==game)
        assert len(times)>=int(m['arrests']) and all(b-a>=3.998 for a,b in zip(times,times[1:]))
        if stamina:
            points=[e for e in energy if e['game']==game]
            v=[float(p['stamina']) for p in points]
            assert v and min(v)>=0 and max(v)<=100
            assert any(b<a for a,b in zip(v,v[1:])) and any(b>a for a,b in zip(v,v[1:])),game
    print(folder.name,Counter(m['winner'] for m in matches))
    for label in [labels] + (list(labels) if len(labels)>1 else []):
        part=[m for m in matches if m['game'][0] in label]
        print(label,'first / end / max',middle(m['firstArrest'] for m in part),middle(m['seconds'] for m in part),
              max(float(m['seconds']) for m in part))
    freed=[e['nextArrestSeconds'] for e in events if e['action']=='release']
    print('arrests / attempts',sum(int(m['arrests']) for m in matches),len(attempts))
    print('rescues / starts / median recapture / within 8s',len(freed),sum(int(m['directStarts']) for m in matches),
          middle(freed),sum(bool(x) and float(x)<=8 for x in freed))
    if stamina:
        print('police sample counts',Counter(e['gait'] for e in energy))
        # Use adjacent sprint samples strictly within the same escort to measure actual drain.
        rates=[]
        for a,b in zip(energy,energy[1:]):
            if (a['game']==b['game'] and a['carrying']==b['carrying']=='True'
                    and a['gait']==b['gait']=='Sprint'):
                seconds=float(b['seconds'])-float(a['seconds'])
                if .17<=seconds<=.23:
                    rates.append((float(a['stamina'])-float(b['stamina']))/seconds)
        print('escort drain sample pairs / median per second',len(rates),middle(rates))
        assert rates and 23<=median(rates)<=27
    if labels=='T':
        print('S4 to next arrest',[(e['game'],e['nextArrestSeconds']) for e in events if e['location']=='eastParking'])


if __name__=='__main__':
    check(baseline,'ABC',False)
    check(here,'ABC',True)
    check(baseline/'tuning','T',False)
    check(here/'east','T',True)
