"""Collect the separate variant 23 sessions or validate a checked-in run."""
import csv
from itertools import groupby
from pathlib import Path
import sys

output=Path(__file__).with_name('probe.csv')
if len(sys.argv)>1:
    samples=[]
    for i,name in enumerate(sys.argv[1:],1):
        files=sorted(Path(name).glob('23-*.csv'))
        assert len(files)==4
        for file in files:
            rows=list(csv.reader(file.open()))
            assert rows[-1]==['COMPLETE']
            start=next(r for r in rows if r[0]=='START')
            for row in rows:
                if row[0]=='PROBE':
                    samples.append([i,start[2],start[5],*row[1:]])
    with output.open('w',newline='',encoding='utf-8-sig') as f:
        w=csv.writer(f,lineterminator='\n')
        w.writerow('trial police peer seconds stamina z gait pose hud'.split())
        w.writerows(samples)

with output.open(encoding='utf-8-sig') as f:
    data=list(csv.DictReader(f))
for (trial,peer),group in groupby(data,lambda x:(x['trial'],x['peer'])):
    rows=list(group)
    def near(t):
        return min(rows,key=lambda p:abs(float(p['seconds'])-t))
    assert all(0<=float(p['stamina'])<=100 for p in rows)
    assert near(.8)['gait']=='Idle' and float(near(.8)['stamina'])==100
    assert abs(float(near(3)['stamina'])-50)<5
    assert near(3)['gait']=='Sprint' and near(3)['pose']=='Run'
    assert float(near(5.8)['stamina'])<1 and near(5.8)['pose']=='Walk'
    assert near(6.8)['gait']=='Walk' and 12<float(near(6.8)['stamina'])<21
    assert near(7.6)['gait']=='Sprint' and near(8.5)['gait']=='Idle'
    assert float(near(14.4)['stamina'])==float(near(15.3)['stamina'])==100
    assert near(15)['gait']=='StealthWalk' and near(16.8)['gait']=='Walk'
    assert 70<float(near(16.9)['stamina'])<80
    if peer==rows[0]['police']:
        assert '회복' in near(6.8)['hud'] and '체력' in near(3)['hud']
        print(trial,'officer',peer,[(p['seconds'],p['gait']) for p in
              (next(records) for _,records in groupby(rows,lambda x:x['gait']))])
print('Verified peer traces',len(set((x['trial'],x['peer']) for x in data)))
