"""Run against checked-in telemetry. Never merge purpose-directed N starts into the A/B/C baseline."""
import csv
from collections import Counter
from pathlib import Path
from statistics import median

here=Path(__file__).resolve().parent
last=here.parent/'PoliceStamina'


def rows(folder,table):
    with (folder/(table+'.csv')).open(encoding='utf-8-sig') as f:
        return list(csv.DictReader(f))


def mid(seq):
    values=[float(x) for x in seq if x!='']
    return round(median(values),3) if values else '-'


def compare(folder,labels):
    names={c+str(n) for c in labels for n in range(1,5)}
    games=rows(folder,'matches')
    assert {g['game'] for g in games}==names and len(games)==len(names)
    events=rows(folder,'events')
    peers=rows(folder,'peers')
    rules=rows(folder,'rules')
    assert len(peers)==4*len(names) and len(rules)==len(names) and {r['game'] for r in rules}==names
    for r in rules:
        assert tuple(float(r[k]) for k in ('walk','sprint','cooldown'))==(5.8,6.6,4)
    for g in games:
        group=[p for p in peers if p['game']==g['game']]
        assert sorted(p['owner'] for p in group)==list('0123')
        result={'P':'AllThievesCaughtOrLeft','T':'TimeExpired'}[g['winner']]
        assert all(p['arrests']==g['arrests'] and p['releases']==g['releases'] and p['police']==g['police']
                   and p['result']==result for p in group)
        if g['winner']=='P':
            assert int(g['arrests'])-int(g['releases'])==3
        assert int(g['arrests'])==sum(e['game']==g['game'] and e['action']=='arrest' for e in events)
    print(folder.name,labels,Counter(g['winner'] for g in games))
    for group in [labels]+(list(labels) if len(labels)>1 else []):
        matches=[g for g in games if g['game'][0] in group]
        print(group,'first/end/max',mid(g['firstArrest'] for g in matches),mid(g['seconds'] for g in matches),
              max(float(g['seconds']) for g in matches))
    freed=[e['nextArrestSeconds'] for e in events if e['action']=='release']
    print('arrests / attempts',sum(int(g['arrests']) for g in games),len(rows(folder,'attempts')))
    print('released / starts / median recapture / within 8s',len(freed),sum(int(g['directStarts']) for g in games),
          mid(freed),sum(bool(x) and float(x)<=8 for x in freed))
    print('passes',Counter(e['location'] for e in events if e['location']))
    if labels=='N':
        tracks=rows(folder,'tracks')
        targets={(game,window) for game in names for window in ('W4','W5')}
        for e in events:
            if e['location'] not in ('W4','W5'):continue
            t=float(e['seconds'])
            path=[p for p in tracks if p['game']==e['game'] and p['owner']==e['player'] and
                  t-.5<=float(p['seconds'])<=t+2]
            x=float(e['x'])
            entering=float(path[0]['x'])<x
            after=[p for p in path if float(p['seconds'])>=t and p['state'] in 'FQ']
            assert any((float(p['x'])-x)*(1 if entering else -1)>.65 and float(p['y'])<.3 for p in after)
            expected_entry=e['game'] in (('N2','N4') if e['location']=='W4' else ('N3','N4'))
            if t<=15 and entering==expected_entry:
                targets.discard((e['game'],e['location']))
            if e['location']=='W5' and not entering:
                assert any(float(p['x'])<10 and float(p['z'])>29 for p in after)
            print(e['game'],e['location'],'in' if entering else 'out','to arrest',e['nextArrestSeconds'])
        print('missed initial targets',sorted(targets))


if __name__=='__main__':
    for parent in [last,here]:
        compare(parent,'ABC')
        compare(parent/'east','T')
    compare(here/'north','N')
