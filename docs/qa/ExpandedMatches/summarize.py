"""Python 3. Run in the scratch build directory. Arguments are room directories."""
import csv, math, re, sys, gzip
from pathlib import Path
from collections import defaultdict
from statistics import mean

out=Path('results')
out.mkdir(exist_ok=True)
matches=[]; peers=[]; events=[]; sections=[]; logs=[]; frames=[]; fps=[]; traces=[]
stalls=[]
completed_escort={}

def find_stalls(name,track,duration):
    # Flag local oscillation as well as idling. Keep interaction and chase samples.
    for pid in range(4):
        start=None
        for t in [*track,duration]:
            p=track[t][pid] if t in track else None
            active=p and p[2] in ('P','F','Q')
            if start is not None and (not active or math.dist(anchor,p[:2])>2):
                if t-start>=8:
                    stalls.append([name,pid,start,t,round(t-start,2),*anchor])
                start=None
            if start is None and active:
                start=t
                anchor=p[:2]
def write(name,header,rows):
    with (out/name).open('w',encoding='utf-8',newline='') as f:
        w=csv.writer(f,lineterminator='\n')
        w.writerow(header.split());w.writerows(rows)

def performance(ms):
    values=sorted(ms)
    p=lambda v: values[math.ceil(v*len(values))-1]
    return [len(ms),round(sum(ms)/1000,3),round(1000/mean(ms),2),
            round(p(.95),3),round(p(.99),3),round(1000/mean(values[-math.ceil(len(ms)*.01):]),2),
            sum(x>1000/60 for x in ms),sum(x>1000/30 for x in ms)]

def classic_room(room):
    # Protocol 26 records both teams explicitly. Keep the historical four-seat
    # reports below for older captures whose police camera was always owner 0.
    with (room/'h.csv').open() as stream:
        start = next(csv.reader(stream))
    players, police = map(int, start[14:16])
    cops, thieves = (set(field.split('-')) for field in (start[2], start[16]))
    assert 4 <= players <= 8 and 1 <= police and 2 * police < players, start
    assert len(cops) == police and len(thieves) == players - police and not cops & thieves, start
    owners, outcomes, durations = set(), set(), []
    attempts = defaultdict(list)
    for seat in ['h', *map(str, range(1, players))]:
        with (room/(seat+'.csv')).open() as stream:
            rows = list(csv.reader(stream))
        first, end = rows[0], rows[-1]
        assert first[:5] == start[:5] and first[6:] == start[6:] and end[0] == 'END', seat
        assert not re.search(r'\w+Exception:|\[Netcode\].*(?:[Ee]rror|[Ff]ailed)|TIMEOUT',
                             (room/(seat+'.log')).read_text(errors='replace')), seat
        owners.add(first[5])
        outcomes.add((end[2], *end[4:7]))
        durations.append(float(end[3]))
        if seat == 'h':
            for row in rows:
                if row[0] == 'ATTEMPT':
                    assert row[5] in cops, row
                    attempts[row[5]].append(float(row[3]))
    assert owners == cops | thieves and len(outcomes) == 1, (owners, outcomes)
    assert max(durations) - min(durations) < .5, durations
    for times in attempts.values():
        assert all(b - a >= float(start[12]) - .06 for a,b in zip(times,times[1:])), times
    outcome, arrests, rescues, deposits = outcomes.pop()
    assert outcome in ('TimeExpired', 'AllThievesCaughtOrLeft')
    assert int(arrests) >= int(deposits) >= int(rescues)
    if outcome == 'AllThievesCaughtOrLeft':
        assert int(deposits) - int(rescues) == len(thieves)
    with (room/'h.csv.frames').open() as stream:
        intervals = [float(f['ms']) for f in csv.DictReader(stream)]
    map_id = {'ExpandedCity_Test':'expanded_city', 'Classic_Blockout':'city'}[start[3]]
    return [room.name, map_id, players, police, start[2], start[16], outcome, durations[0],
            arrests, deposits, rescues, sum(map(len, attempts.values())),
            round(mean(intervals), 3) if intervals else '']


current, historical = [], []
for folder in sys.argv[1:]:
    with (Path(folder)/'h.csv').open() as stream:
        header = next(csv.reader(stream))
    if len(header) >= 17 and header[0] == 'START':
        current.append(classic_room(Path(folder)))
    else:
        historical.append(folder)
if current:
    write('classic_rooms.csv', 'id map players police police_ids thief_ids outcome seconds arrests deposits rescues attempts mean_render_ms', current)
    if not historical:
        sys.exit(0)

for folder in historical:
    room=Path(folder)
    name=room.name
    results=set(); ids=set(); durations=[]
    for seat in ['h','1','2','3']:
        raw=list(csv.reader((room/(seat+'.csv')).read_text().splitlines()))
        assert raw and raw[0][0]=='START' and raw[-1][0]=='END', (name,seat,raw[-1:])
        start=raw[0]
        assert start[2]=='0' and start[6:]==['300','30','5.8','6.6','5.5','7.5','4','1'],start
        _,_,outcome,seconds,arrests,releases=raw[-1]
        assert outcome in ('TimeExpired','AllThievesCaughtOrLeft')
        results.add((start[3],start[4],outcome,arrests,releases))
        ids.add(start[5]); durations.append(float(seconds))
        peers.append([name,seat,start[5],start[2],start[3],start[4],outcome,seconds,arrests,releases])
        log=(room/(seat+'.log')).read_text(errors='replace')
        assert not re.search(r'\w+Exception:|\[Netcode\].*(?:[Ee]rror|[Ff]ailed)|TIMEOUT',log),(name,seat)
        if seat=='h':
            assert start[5]=='0'
            host=raw
            server=[line for line in log.splitlines() if line.startswith('[Classic] round=1 ')]
            logs.extend(name+' '+line for line in server)
    assert len(results)==1 and ids==set('0123') and max(durations)-min(durations)<.5, (name,results,ids,durations)
    scene,route,result,arrests,releases=results.pop()
    assert scene==('ExpandedCity_Test' if name.startswith('E') else 'Classic_Blockout')
    arrests,releases=int(arrests),int(releases)
    duration=durations[0]
    assert duration<=300.5 and (result!='TimeExpired' or duration>=299.95)
    track=defaultdict(dict)
    attempts=[];captures=[]
    recorded=0
    for row in host:
        if row[0]=='ATTEMPT':
            attempts.append(float(row[2]))
            if int(row[4])>len(captures):captures.append(float(row[2]))
        elif row[0]=='S' and float(row[2])>=0:
            t=float(row[2]);pid=int(row[3])
            track[t][pid]=(float(row[4]),float(row[5]),row[7],int(row[8]),int(row[10]))
            traces.append([name,row[2],*row[3:]])
        elif row[0]=='DISPLAY':
            display=row
            recorded=int(row[-1])
    assert len(captures)==arrests and all(b-a>=3.94 for a,b in zip(attempts,attempts[1:])), (name,attempts,captures)
    count=lambda s:sum('round=1 '+s in line for line in server)
    assert count('release=')==releases
    keys=list(track)
    assert len(keys)>0 and max(b-a for a,b in zip(keys,keys[1:]))<1 and duration-keys[-1]<1
    prev=None; visible=escort=total=distance=0; quiet=0; longest=0; paused=0; anchor=None
    deposits=[];frees=[];caught=[]; slides=0;seen=[];openDoors=0
    for j,t in enumerate(keys):
        row=track[t]
        assert len(row)==4
        dt=(keys[j+1] if j+1<len(keys) else duration)-t
        p=row[0]; openDoors=max(openDoors,p[4])
        if prev:distance+=math.dist(prev[0][:2],p[:2])
        if anchor is None or math.dist(anchor,p[:2])>1:
            anchor=p[:2];paused=0
        paused+=dt;longest=max(longest,paused)
        carrying=any(e[2]=='D' for e in row.values())
        if carrying:escort+=dt
        else:
            total+=dt
            if any(e[2] in ('F','Q') and e[3] for e in row.values()):
                visible+=dt;seen.append(t)
        if prev:
            for pid in (1,2,3):
                before=prev[pid][2]; x,z,state,_,_=row[pid]
                if state==before:continue
                if state=='D':
                    caught.append(t);action='arrest'
                    x,z=prev[pid][:2]
                elif state=='J':
                    # At the intake, arrest and deposit may be 1 tick apart.
                    if before!='D':
                        at=captures[len(caught)]
                        assert keys[j-1] <= at <= t+.01
                        caught.append(at)
                        events.append([name,at,pid,'arrest',*prev[pid][:2]])
                    deposits.append(t);action='jail'
                elif before=='J':frees.append(t);action='release'
                elif state=='Q':slides+=1;action='slide'
                else:continue
                events.append([name,t,pid,action,x,z])
        prev=row
    assert len(caught)==arrests and len(frees)==releases and abs(total+escort-duration)<.3,(name,caught,captures,frees)
    assert all(abs(a-b)<.5 for a,b in zip(captures,caught))
    # DepositPrisoner finishes the round in that same server tick, before the next sample.
    jail=count('unrescued=')
    if result=='AllThievesCaughtOrLeft' and len(deposits)-releases==2:
        last=[pid for pid in (1,2,3) if prev[pid][2]=='D']
        assert len(last)==1 and jail==3
        deposits.append(duration)
        events.append([name,duration,last[0],'jailAtEnd','',''])
    assert len(deposits)-releases==jail
    # Time can expire in transit. Keep every carrying sample in matches.csv
    # but exclude that last partial trip from the mean per completed delivery.
    completed_escort[name]=round(escort,2)
    if result=='TimeExpired' and len(deposits)<len(caught):
        assert len(caught)==len(deposits)+1 and any(e[2]=='D' for e in prev.values())
        completed_escort[name]=round(max(0,escort-(duration-caught[-1])),2)
    find_stalls(name,track,duration)
    assert result!='AllThievesCaughtOrLeft' or (jail==3 and arrests-releases==3)
    first=round(captures[0],2) if captures else ''
    matches.append([name,scene,route,'render' if recorded else 'headless',result,round(duration,2),
        seen[0] if seen else '',first,len(attempts),arrests,len(deposits),count('hold_start gate=Locked '),
        count('gate=Open '),count('hold_start gate=Open '),releases,round(escort,2),round(visible,2),
        round(total,2),round(100*visible/total,2),round(distance,1),round(longest,2),openDoors,slides])
    if recorded:
        assert display[1:4]==['1920','1080','Metal'] and display[5:10]==['PC','0','-1','1920','1080'], display
        assert display[10]==('False' if name.startswith('E') else 'True')
        rawframes=list(csv.DictReader((room/'h.csv.frames').open()))
        assert len(rawframes)==recorded-1
        bysec=defaultdict(list);ms=[]
        for f in rawframes:
            t=float(f['t']); delta=float(f['ms'])
            assert delta>0
            frames.append((name,f['t'],f['ms']))
            ms.append(delta)
            bysec[min(int(t),299)].append(delta)
        assert abs(sum(ms)/1000-duration)<.5
        fps.append([name,*display[1:-1],*performance(ms)])
        for sec,series in sorted(bysec.items()):
            sections.append([name,sec,*performance(series)])
    print(*matches[-1])
    if recorded:print(*fps[-1])

write('matches.csv','id scene route mode outcome seconds firstSeen firstArrest attempts arrests deposits hackStarts opened rescueStarts released carryingSeconds visibleSeconds searchSeconds visiblePct policeMeters maxWithin1mSeconds openDoors slides',matches)
write('events.csv','id seconds owner event x z',events)
write('stalls.csv','id owner start end seconds x z',stalls)
write('peers.csv','id process owner police scene route outcome seconds arrests released',peers)
metrics='frameIntervals elapsedSeconds meanFPS p95ms p99ms low1FPS above16ms67 above33ms33'
write('fps.csv','id width height api gpu quality vsync target widthPx heightPx occlusion '+metrics,fps)
write('seconds.csv','id second '+metrics,sections)
(out/'server.txt').write_text(''.join(s+'\n' for s in logs))
for label,header,values in [('frames','id t ms',frames),('tracks','id t owner x z y state visible gate doors arrests rescues hold',traces)]:
    with gzip.open(out/(label+'.csv.gz'),'wt',encoding='utf-8',newline='') as file:
        w=csv.writer(file,lineterminator='\n');w.writerow(header.split());w.writerows(values)

# Compare matches within each tactic. Pool real frame intervals, never mean FPS rows.
from statistics import median
def records(file):
    with (out/file).open() as f:
        return list(csv.DictReader(f))

data=records('matches.csv')
balance=[];performance_rows=[]
def strategy(name):
    return {'S':'survival','H':'cover'}.get(name[1],'rescue')

for scenario in ['rescue','survival','cover']:
    for city in ['C','E']:
        subset=[r for r in data if r['id'][0]==city and strategy(r['id'])==scenario]
        if not subset:continue
        mid=lambda key: round(median(float(r[key]) for r in subset if r[key]),2) if any(r[key] for r in subset) else ''
        total=lambda key: sum(float(r[key]) for r in subset)
        count=lambda key:int(total(key))
        balance.append([scenario,city,len(subset),sum(r['outcome']=='AllThievesCaughtOrLeft' for r in subset),
                        mid('seconds'),mid('firstSeen'),mid('firstArrest'),count('arrests'),
                        count('opened'),count('rescueStarts'),count('released'),mid('visiblePct'),
                        round(sum(completed_escort[r['id']] for r in subset)/count('deposits'),2)
                        if count('deposits') else ''])
        names={r['id'] for r in subset if r['mode']=='render'}
        for window in ['full','first30']:
            values=[float(ms) for name,t,ms in frames if name in names and (window=='full' or float(t)<30)]
            if values:performance_rows.append([scenario,city,window,len(names),*performance(values)])
write('balance.csv','strategy map matches policeWins medianDuration medianFirstSeen medianFirstArrest arrests gateOpens rescueStarts released medianVisiblePct escortPerDeposit',balance)
write('performance.csv','strategy map window games '+metrics,performance_rows)
