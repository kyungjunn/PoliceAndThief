"""Verify the two new samples and print the v20 baseline from the repository."""
from collections import Counter, defaultdict
from pathlib import Path
import csv
from statistics import median

root=Path(__file__).resolve().parent
profiles={'L':(6.2,7.5,2.5),'S':(5.8,6.6,2.5),'C':(6.2,7.5,4),'T':(5.8,6.6,4)}


def read(folder,table):
    with (folder/(table+'.csv')).open(encoding='utf-8-sig') as f:
        return list(csv.DictReader(f))


def med(data):
    values=[float(x) for x in data if x!='']
    return round(median(values),3) if values else '-'


def inspect(folder,tuning=False,old=False):
    games=read(folder,'matches')
    names={g['game'] for g in games}
    expected={f'{letter}{i}' for letter in ('LSCT' if tuning else 'ABC') for i in range(1,5)}
    assert names==expected and len(games)==len(names)
    peers=read(folder,'peers')
    events=read(folder,'events')
    attempts=defaultdict(list)
    if not old:
        rules={r['game']:r for r in read(folder,'rules')}
        assert set(rules)==names
        for row in read(folder,'attempts'):
            attempts[row['game']].append(float(row['readyAt']))
    for game in games:
        name=game['game']
        rows=[r for r in peers if r['game']==name]
        assert sorted(r['owner'] for r in rows)==list('0123')
        assert all(r['police']==game['police'] and (r['result']=='TimeExpired')==(game['winner']=='T')
                   and r['arrests']==game['arrests'] and r['releases']==game['releases'] for r in rows)
        assert int(game['arrests'])==sum(e['action']=='arrest' and e['game']==name for e in events)
        if old:continue
        rule=rules[name]
        values=tuple(float(rule[k]) for k in ('walk','sprint','cooldown'))
        assert values==profiles[name[0] if tuning else 'T']
        times=sorted(attempts[name])
        assert len(times)>=int(game['arrests'])
        assert all(b-a>=values[-1]-.002 for a,b in zip(times,times[1:]))
    for label in ('LSCT' if tuning else ['']):
        selected=[g for g in games if g['game'].startswith(label)]
        ev=[e for e in events if e['game'].startswith(label)]
        freed=[e['nextArrestSeconds'] for e in ev if e['action']=='release']
        print(folder.name,label,Counter(g['winner'] for g in selected))
        print('first / duration / max',med(g['firstArrest'] for g in selected),
              med(g['seconds'] for g in selected),max(float(g['seconds']) for g in selected))
        print('arrests / attempts',sum(int(g['arrests']) for g in selected),
              sum(len(attempts[g['game']]) for g in selected) if not old else '-')
        print('released / starts / recapture / within 8s',len(freed),sum(int(g['directStarts']) for g in selected),
              med(freed),sum(bool(x) and float(x)<=8 for x in freed))
        print('passes',Counter(e['location'] for e in ev if e['location']))
    if tuning:
        tracks=read(folder,'tracks')
        for name in sorted(names):
            route=name[-1]
            slides=[e for e in events if e['game']==name and e['location']=='eastParking' and float(e['seconds'])<3]
            if not slides:
                print(name,'no S4 pass')
                continue
            player=slides[0]['player']
            path=[p for p in tracks if p['game']==name and p['owner']==player
                  and p['state'] in ('Q','F') and 0<float(p['seconds'])<8]
            if route=='1':
                passed=any(17.25<float(p['x'])<20.75 and -21.5<float(p['z'])<-19 for p in path)
            elif route=='3':
                passed=any(25.85<float(p['x'])<28.1 and -17<float(p['z'])<-13 for p in path)
            else:
                passed=any(e['game']==name and e['player']==player and e['location']=='V4'
                           and float(e['seconds'])<8 for e in events)
            print(name,'path',passed,'S4 to arrest',slides[0]['nextArrestSeconds'] or '-')


if __name__=='__main__':
    inspect(root.parent/'ParkPhase2',old=True)
    inspect(root)
    inspect(root/'tuning',tuning=True)
