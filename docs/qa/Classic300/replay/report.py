"""Run from the test project after rooms.sh. No external dependencies."""
from pathlib import Path
from collections import defaultdict,Counter
from statistics import median
import csv, re, math, sys
out=Path('results')
out.mkdir(exist_ok=True)

def dump(name,fields,data):
    with (out/(name+'.csv')).open('w', encoding='utf-8-sig',newline='') as file:
        w=csv.writer(file,lineterminator='\n')
        w.writerow(fields.split());w.writerows(sorted(data))

# Derive pass planes from this build's surveyed colliders.
gates=[]
for line in Path('geometry.tsv').read_text().splitlines():
    name,*bounds=line.split('\t')
    if name.endswith('/Slide clearance'):
        x,z,u,v,*_=map(float,bounds)
        gates.append(((x+u)/2,(z+v)/2))
gates.sort()
assert len(gates)==2, gates
games=[]; events=[]; records=[]; peer=[]; logs=[]
for folder in ('league','spread'):
    for host in Path(folder).glob('*-h.csv'):
        if not host.stat().st_size:continue
        lobby=host.name.split('-')[0]
        raw=list(csv.reader(host.open()))
        lines=host.with_suffix('.log').read_text().splitlines()
        for start in (s for s in raw if s[0]=='START'):
            _,number,police,mode,route,_,duration,hz=start
            game=mode+str(1+int(route))
            end=next((s for s in raw if s[0]=='END' and s[1]==number),None)
            if not end:continue
            _,_,result,time,hits,rescues=end
            assert duration=='300' and hz=='30'
            assert result in ('TimeExpired','AllThievesCaughtOrLeft')
            results=[]
            for f in sorted(Path(folder).glob(lobby+'-*.csv')):
                rows=list(csv.reader(f.open()))
                owner=next(s for s in rows if s[0]=='START' and s[1]==number)
                final=next(s for s in rows if s[0]=='END' and s[1]==number)
                assert owner[2:5]==start[2:5] and final[2]==result and final[-2:]==end[-2:]
                results.append(owner[5]);peer.append([game,owner[5],police,*final[2:]])
            assert sorted(results)==list('0123')
            filtered=[line.split(' ',2)[2] for line in lines if line.startswith('[Classic] round='+number+' ')]
            logs.extend([game+' '+l for l in filtered])
            def num(prefix):return sum(l.startswith(prefix) for l in filtered)
            track=defaultdict(dict)
            for row in raw:
                if row[:2]!=['S',number]:continue
                _,_,ts,i,x,z,y,state,seen,gate,bits,*extra=row
                ts=float(ts)
                if ts<0:continue
                track[ts][i]=(float(x),float(z),state,int(seen),float(y),int(bits))
                records.append([game,ts,int(i),x,z,y,state,seen,gate,bits,*extra])
            times=list(track)
            def gap(t,i):return math.dist(track[t][i][:2],track[t][police][:2])
            sight=[];cap=[];opens=[];stats=Counter();stuck=0
            for i in sorted(track[times[0]]):
                if i==police:continue
                prev=None; prevtime=None;recent=-20
                for j,t in enumerate(times):
                    x,z,state,seen,y,bits=track[t][i]
                    def event(key,ex=x,ez=z,detail=''):
                        stats[key]+=1
                        nxt=next((u for u in times[j:] if u>=t+1.96),None)
                        before=times[max(0,j-1)]
                        after=track[nxt][i] if nxt else None
                        fn=lambda u: round(gap(u,i),2)
                        caught=next((u for u in times[j:] if track[u][i][2]=='D'),None)
                        events.append([game,t,i,key,round(ex,2),round(ez,2),detail,fn(before),fn(nxt) if after and after[2] in 'FQ' else '',round(caught-t,2) if caught!=None else ''])
                    if seen and state in 'FQ':sight.append(t)
                    if prev and state=='D' and prev[2] in 'FQ':
                        cap.append(t);event('arrest',*prev[:2])
                    if prev and state=='J' and prev[2]=='D':event('jail')
                    if prev and prev[2]=='J' and state in 'FQ':event('release')
                    if state=='Q' and (not prev or prev[2]!='Q'):event('slide')
                    if prev and state in 'FQ' and prev[2] in 'FQ':
                        for k,(wx,wz) in enumerate([(16.11,5),(31.89,2.03)]):
                            if (bits&(1<<k) and ((prev[0]<wx<=x) or (x<wx<=prev[0])) and
                                abs(z-wz)<1.15 and max(y,prev[4])>.55):event('window',wx,wz,'WE'[k])
                        for k,(sx,sz) in enumerate(gates):
                            if ((prev[1]<sz<=z) or (z<sz<=prev[1])) and abs(x-sx)<1.15 and 'Q' in (state,prev[2]):
                                event('bar',sx,sz,['terrace','alley'][k])
                    prev=track[t][i]
            assert len(cap)==int(hits) and stats['release']==int(rescues), (game,len(cap),hits,stats)
            assert num('release=')==int(rescues)
            games.append([game,police,'P' if result.startswith('All') else 'T',float(time),min(sight,default=''),min(cap,default=''),int(hits),num('gate=Open '),num('hold_start gate=Open '),int(rescues),stats['window'],stats['bar'],stats['slide']])
dump('matches','game police winner seconds sight firstArrest arrests openings directStarts releases windowPass barPass slides',games)
dump('events','game seconds player action x z location gapBefore gapAfter2s nextArrestSeconds',events)
dump('peers','game owner police result seconds arrests releases',peer)
dump('tracks','game seconds owner x z y state seen gate windows arrests releases hold',records)
(out/'server.txt').write_text(''.join(l+'\n' for l in logs))
for g in sorted(games):print(*g)
for m in ('A','B','C',''):
    subset=[g for g in games if g[0].startswith(m)]
    if not subset:continue
    print(m or 'all',len(subset),'medians',*[median([g[j] for g in subset if g[j]!=''] or [0]) for j in range(3,6)],'sums',*[sum(g[j] for g in subset) for j in range(6,13)])
