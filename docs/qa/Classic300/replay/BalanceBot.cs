using System.Collections;
using System.IO;
using System.Linq;
using CatchMe;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.AI;

// Test build only. Run one instance per owner. No position or rule writes.
public sealed partial class BalanceBot : MonoBehaviour
{
    static readonly string[] args=System.Environment.GetCommandLineArgs();
    [RuntimeInitializeOnLoadMethod] static void Launch()
    {
        if (!args.Contains("-balance")) return;
        var root=new GameObject("Balance test");
        DontDestroyOnLoad(root);
        root.AddComponent<BalanceBot>();
    }

    ClassicArena arena;
    RoundController r;
    ChasePlayer me,cop;
    ChasePlayer[] team;
    NetworkWindow[] windows;
    NetworkWindow market;
    NetworkWindow[] northWindows;
    bool North=>variant>=60 && variant<=63;
    Vector3[] gateCenters;
    NetworkDoor[] doors;
    StreamWriter log;
    bool Tuning=>variant>=40 && variant<=43;
    bool East=>Tuning || (variant>=50 && variant<=53);
    bool Park=>East || (variant>=30 && variant<=33);
    double previousReady;
    string Profile()
    {
        previousReady=0;
        // Four independent rooms. Rotate the four profiles across rounds and police turns.
        int profile=Tuning?(route+round-1)%4:3;
        if(Tuning){
            r.config.policeSpeed=(profile&1)==0?6.2f:5.8f;
            r.config.policeSprintSpeed=(profile&1)==0?7.5f:6.6f;
            r.config.arrestCooldown=(profile&2)==0?2.5f:4f;
        }
        log.WriteLine($"RULES,{round},{r.config.policeSpeed},{r.config.policeSprintSpeed},{r.config.arrestCooldown}");
        if(North)return "N";
        return Tuning?"LSCT"[profile].ToString():East?"T":Park?"D":Sweep?"C":shortcuts?"B":"A";
    }
    bool Sweep=>variant>=10;
    bool host, shortcuts, active;
    int count,variant,round,slot,tick,route,progress;
    float yaw, nextUse, skillAt, nextSample, nextCheck, lastSeen, until, nextThink;
    uint seq=100000;
    Vector3 previous, goal, memory, face, dir;
    bool run, hold;
    byte edge;
    InteriorTarget interact;
    InteriorAction verb;
    ChasePlayer quarry;
    readonly Vector3 offset=new Vector3(1000,0,1000);
    NavMeshPath path;
    readonly Vector3[] corners=new Vector3[80];
    static Vector3 P(float x,float z)=>new Vector3(x,.08f,z);
    static Vector3 Flat(Vector3 p)=>new Vector3(p.x,0,p.z);
    static Vector3 Pos(ChasePlayer p)=>p.transform.position;
    Vector3 Here=>Pos(me);
    double Now=>r.NetworkManager.ServerTime.Time;
    float T=>(float)(Now-r.Deadline.Value)+(r.State.Value==Phase.Preparing?0:300);
    static float D(Vector3 a,Vector3 b)=>Flat(b-a).magnitude;
    static bool See(ChasePlayer a,ChasePlayer b)
    {
        var d=Flat(Pos(b)-Pos(a));
        return d.magnitude<26 && (d.magnitude<3 || Vector3.Angle(a.transform.forward,d)<85)
            && ClassicArena.Visible(Pos(a)+Vector3.up,Pos(b)+Vector3.up*(b.Crouched.Value?.48f:1));
    }

    IEnumerator Start()
    {
        path=new NavMeshPath();
        int i=System.Array.IndexOf(args,"-balance");
        var port=ushort.Parse(args[i+1]);
        host=args[i+2]=="h";
        variant=int.Parse(args[i+3]);
        count=int.Parse(args[i+4]);
        log=new StreamWriter(args[i+5]){AutoFlush=true};
        Application.targetFrameRate=50;
        yield return new WaitForSeconds(1);
        var s=FindFirstObjectByType<SessionConnector>();
        r=s.round;
        var data=Resources.Load<NavMeshData>("BotWalk");
        NavMesh.AddNavMeshData(data,offset,Quaternion.identity);
        s.manager.GetComponent<UnityTransport>().SetConnectionData("127.0.0.1",port);
        s.Connect(host,"127.0.0.1");
        while(!r.IsSpawned)yield return null;
        for(round=1;round<=count;round++)
        {
            while(r.State.Value!=Phase.Waiting)yield return null;
            while(r.State.Value==Phase.Waiting)
            {
                var rt=r.Roster();
                var local=rt.FirstOrDefault(x=>x.IsOwner);
                if(local&&!host&&!local.Ready.Value)local.ReadyRpc(true,r.LobbyRevision.Value);
                if(host&&r.CanStart(0,rt))r.StartGameRpc(r.LobbyRevision.Value);
                yield return new WaitForSeconds(.2f);
            }
            while(r.State.Value!=Phase.Preparing)yield return null;
            yield return new WaitForSeconds(.35f);
            team=r.Roster();
            me=team.Single(x=>x.IsOwner);
            cop=team.Single(x=>x.Police.Value);
            slot=System.Array.IndexOf(team.Where(x=>x!=cop).ToArray(),me);
            arena=FindFirstObjectByType<ClassicArena>();
            doors=arena.Targets.OfType<NetworkDoor>().ToArray();
            // Keep the original cafe assignments and telemetry bit order across revisions.
            var allWindows=arena.Targets.OfType<NetworkWindow>().OrderBy(w=>w.transform.position.x).ToArray();
            market=allWindows.SingleOrDefault(w=>w.transform.position.z<20 && w.transform.position.x<0);
            windows=allWindows.Where(w=>w.transform.position.z<20 && w!=market).ToArray();
            northWindows=allWindows.Where(w=>w.transform.position.z>=20).ToArray();
            gateCenters=arena.GetComponentsInChildren<SlideGate>().Where(g=>g.transform.position.z> -15).OrderBy(g=>g.transform.position.x)
                .Select(g=>P(g.transform.position.x,g.transform.position.z)).ToArray();
            shortcuts=((variant+round-1)%2)==1;
            route=(Park||North)?variant%10:Sweep?(variant-10)%4:(variant/2+round-1)%4;
            progress=0;
            lastSeen=-100; until=nextUse=skillAt=nextSample=nextThink=-20;
            nextCheck=-8; previous=Here; goal=Here;quarry=null;
            log.WriteLine($"START,{round},{cop.OwnerClientId},{Profile()},{route},{me.OwnerClientId},{r.config.matchSeconds},{r.NetworkManager.NetworkConfig.TickRate}");
            // Optional isolated fixture, compiled only when EscortTrials.cs is present.
            if(variant==20){yield return StartCoroutine("EscortTrials");yield break;}
            if(variant==21){yield return StartCoroutine("ReplayEast");yield break;}
            if(variant==22){yield return StartCoroutine("ParkChecks");yield break;}
            if(variant==23){yield return StartCoroutine("StaminaTrial");yield break;}
            if(variant==24){yield return StartCoroutine("NorthChecks");yield break;}
            active=true;
            while(r.State.Value==Phase.Playing || r.State.Value==Phase.Preparing)yield return null;
            active=false;
            yield return new WaitForSeconds(.15f);
            log.WriteLine($"END,{round},{r.Result.Value},{T-.15f:F2},{r.TotalArrests.Value},{r.TotalRescues.Value}");
            yield return new WaitForSeconds(.8f);
            if(host&&round<count)r.RematchRpc();
        }
        yield return new WaitForSeconds(host?2:1);
        Application.Quit();
    }
    void OnDestroy()=>log?.Dispose();
    void Sample(float time)
    {
        if(!host||time<nextSample)return;
        nextSample=time+.18f;
        log.WriteLine($"ENERGY,{round},{time:F2},{cop.Stamina.Value:F2},{cop.Gait.Value},{cop.IsCarrying}");
        var bits=market&&market.Open.Value?4:0;
        for(int j=0;j<2;j++)if(windows[j].Open.Value)bits|=1<<j;
        for(int j=0;j<northWindows.Length;j++)if(northWindows[j].Open.Value)bits|=1<<(3+j);
        foreach(var p in team)
        {
            var pos=Pos(p);
            string state=p==cop?"P":p.Captured.Value?"J":p.Dragged.Value?"D":p.Sliding?"Q":p.Spot?"H":"F";
            log.WriteLine($"S,{round},{time:F2},{p.OwnerClientId},{pos.x:F2},{pos.z:F2},{pos.y:F2},{state},{(p!=cop&&See(cop,p)?1:0)},{r.Security.Value},{bits},{p.Arrests.Value},{p.Rescues.Value},{(p.WantsRescue?1:0)}");
        }
    }

    void Update()
    {
        if(Time.realtimeSinceStartup>count*340+65){active=false;log?.WriteLine("TIMEOUT");Application.Quit();return;}
        if(!active||!me||!r||tick==r.NetworkManager.ServerTime.Tick)return;
        tick=r.NetworkManager.ServerTime.Tick;
        float t=T;
        if(host && cop.SkillReady.Value>previousReady){
            previousReady=cop.SkillReady.Value;
            log.WriteLine($"ATTEMPT,{round},{t:F3},{previousReady:F3},{cop.Arrests.Value}");
        }
        Sample(t);
        if(me.Dragged.Value||me.Captured.Value){progress=20;return;}
        dir=face=Vector3.zero;edge=0;interact=null;run=true;hold=false;
        if(me==cop)Police(t);else Thief(t);
        if(face.sqrMagnitude<.01f)face=dir;
        if(face.sqrMagnitude>.001f)yaw=Mathf.Atan2(face.x,face.z)*Mathf.Rad2Deg;
        var local=Quaternion.Euler(0,-yaw,0)*dir.normalized;
        me.InputRpc(r.RoundId.Value,++seq,new Vector2(local.x,local.z),yaw,run,false,hold,0);
        if(edge!=0)me.ActionRpc(r.RoundId.Value,++seq,edge);
        if(interact&&t>=nextUse)
        {
            me.RequestInteractRpc(r.RoundId.Value,++seq,interact.NetworkObject,verb);
            nextUse=t+.23f;
        }
    }

    void Walk(Vector3 dest,float stop=.4f)
    {
        if(D(Here,dest)<stop)return;
        dest.y=.1f;
        var aim=dest;
        if(NavMesh.SamplePosition(Here+offset,out var from,1.6f,-1)&&NavMesh.SamplePosition(dest+offset,out var to,2.1f,-1)
            &&NavMesh.CalculatePath(from.position,to.position,-1,path))
        {
            int n=path.GetCornersNonAlloc(corners);
            for(int i=1;i<n;i++){
                aim=corners[i]-offset;
                if(D(Here,aim)>.31f)break;
            }
        }
        dir=Flat(aim-Here).normalized;
        if(T<0)return;
        foreach(var d in doors)
        {
            var center=d.hinge.position+d.transform.right*d.leaf.size.x*d.leaf.transform.lossyScale.x*.5f;
            var delta=Flat(center-Here);
            if(delta.magnitude>1.72f||Vector3.Dot(delta,dir)<.03f)continue;
            if(d.State.Value!=NetworkDoor.DoorState.Closed)continue;
            face=delta;
            if(d.Reachable(me,delta.normalized,out _)){
                interact=d;verb=InteriorAction.OpenDoor;
                if(delta.magnitude<1.02f)dir=Vector3.zero;
            }
        }
        if(T>=nextCheck)
        {
            if(D(Here,previous)<.38f && !interact && D(Here,dest)>1.5f){
                until=T+.38f;
                memoryUnstick=Quaternion.Euler(0,((int)T%2==0?115:-115),0)*dir;
            }
            previous=Here;nextCheck=T+1.12f;
        }
        if(T<until && !interact)dir=memoryUnstick;
    }
    Vector3 memoryUnstick;
    readonly Vector3[] loop={P(13,-6),P(35,9),P(38,26),P(9,30),P(-10,32),P(-29,12),P(-36,-10),P(-16,-18),P(0,-14),P(16,-19)};
    bool Free(ChasePlayer x)=>x!=cop&&!x.Captured.Value&&!x.Dragged.Value;
    void Police(float t)
    {
        if(t<0){face=Vector3.forward;return;}
        if(me.IsCarrying){
            lastSeen=-100;
            Walk(arena.jailIntake.position);
            if(arena.CheckIntake(Here,me.Grounded,r.config.jailIntakeRange)==ClassicArena.IntakeStatus.Ready)
                edge=ChasePlayer.Deposit;
            return;
        }
        var target=team.Where(x=>Free(x)&&See(me,x)).OrderBy(x=>D(Here,Pos(x))).FirstOrDefault();
        if(target){
            quarry=target;lastSeen=t;memory=Pos(target);
            if(D(Here,memory)<1.42f&&Now>=me.SkillReady.Value&&t>=skillAt){
                edge=ChasePlayer.Arrest;skillAt=t+.35f;
            }
        }
        if(t-lastSeen<3.2f && quarry && Free(quarry) && (target||D(Here,memory)>.45f)){
            Walk(memory,.1f);
            if(target&&!interact)face=Flat(memory-Here);
            if(target&&D(Here,memory)<4.6f&&me.Grounded){
                foreach(var w in North?windows.Concat(northWindows):Park?windows.Append(market):windows){
                    var v=Flat(w.transform.position-Here);
                    if(w.Open.Value&&v.magnitude<1.65f&&Vector3.Dot(v.normalized,face.normalized)>.85f&&D(memory,Here)>v.magnitude){
                        edge|=ChasePlayer.Jump;dir=v.normalized;
                    }
                }
            }
            return;
        }
        if(r.Security.Value==GatePhase.Open||r.Security.Value==GatePhase.Opening){
            if(t>nextThink||D(Here,goal)<1.2f){
                goal=arena.directRescuePoints[progress++%2].position;
                nextThink=t+6;
            }
        }else if(t>nextThink||D(Here,goal)<1.3f){
            // Patrol the perimeter and sweep likely routes after a long quiet interval.
            goal=progress==0?(route%2==0?P(18,-5):P(33,4)):loop[(progress+(route<2?0:5))%loop.Length];
            progress++;
            if(Sweep){
                var visit=new[]{P(-26,-5),P(-25,10),P(0,29),P(25,26),P(25,16),P(21,2),P(0,-12)};
                goal=visit[(progress-1+route*2)%visit.Length];
            }else if(t-lastSeen>12 && t>12 && progress%2==0){
                var nearest=team.Where(Free).OrderBy(x=>D(Here,Pos(x))).FirstOrDefault();
                if(nearest)goal=Pos(nearest);
            }
            nextThink=t+8;
        }
        Walk(goal);
    }
    bool Cross(float t,Vector3 origin,Vector3 normal,NetworkWindow window=null)
    {
        var delta=Flat(origin-Here);
        var approach=origin-normal*1.42f;
        var ahead=Vector3.Dot(delta,normal);
        var side=(delta-normal*ahead).magnitude;
        if(ahead<-.68f && side<1.3f)return true;
        if(ahead>1.64f || side>.45f || ahead<-.68f){
            Walk(approach,.09f);return false;
        }
        face=normal;
        if(t<0)return false;
        if(window){
            if(!window.Open.Value){interact=window;verb=InteriorAction.OpenWindow;return false;}
            dir=normal;run=false;
            if(ahead>.05f&&me.Grounded)edge=ChasePlayer.Jump;
        }else{
            if(me.Sliding||ahead<0)dir=normal;
            else if(Now>=me.SkillReady.Value && t>=skillAt){edge=ChasePlayer.Skill;skillAt=t+.45f;}
        }
        return false;
    }
    // D only. During preparation walk to the approach. The server still validates every action.
    bool ParkStart(float t,int job)
    {
        if(East && job==2 && (route==0||route==2)){
            if(t>=13 || progress>=5)return false;
            if(progress==0){
                if(Cross(t,P(26,-25),Vector3.forward))progress++;
                return true;
            }
            var dest=route==0 ? new[]{P(19,-23),P(19,-17.85f),P(16,-17.85f),P(16,-12)}
                              : new[]{P(26.85f,-20),P(26.85f,-16),P(26.85f,-12),P(30,-10)};
            if(D(Here,dest[progress-1])<.55f)progress++;else Walk(dest[progress-1],.15f);
            return true;
        }
        if(t>=13 || progress>=2)return false;
        int side=route%2==0?-1:1;
        if(job==0){
            if(Cross(t,market.transform.position,route<2?Vector3.right:Vector3.left,market))progress=2;
            return true;
        }
        if(job==2 && progress==0){
            if(Cross(t,P(side<0?-24:26,-25),Vector3.forward))progress++;
            return true;
        }
        var centre=job==1?P(side*8.3f,-9):P(side*16,-23);
        var normal=job==1?(route<2?Vector3.back:Vector3.forward):Vector3.left*side;
        var delta=Flat(centre-Here);
        float ahead=Vector3.Dot(delta,normal);
        if(ahead<-.8f && (!East || progress==1)){progress=2;return false;}
        if(ahead>2.07f || (delta-normal*ahead).magnitude>.40f){
            Walk(centre-normal*1.88f,.07f);
        }else if(t>=0){
            if(East)progress=1;
            dir=face=normal;run=false;
            if(ahead>0 && me.Grounded)edge=ChasePlayer.Jump;
        }
        return true;
    }

    // N1..N4 alternate both west windows between entry and exit, with the third thief on the market route.
    bool NorthStart(float t,int job)
    {
        if(t>=15 || progress>=4)return false;
        var w=northWindows[job];
        bool exiting=(route & (1<<job))==0;
        var axis=exiting?Vector3.left:Vector3.right;
        var origin=w.transform.position;
        if(progress>=2){
            if(job!=1 || !exiting)return false;
            var turn=progress==2?P(13.5f,30):P(9.5f,30);
            if(D(Here,turn)<.5f)progress++;else Walk(turn,.2f);
            return true;
        }
        if(progress==0){
            var approach=origin-axis*1.42f;
            if(D(Here,approach)>.17f){
                Walk(approach,.08f);
                return true;
            }
            progress=1;
        }
        if(Cross(t,origin,axis,w))progress=2;
        return true;
    }

    void Thief(float t)
    {
        int job=(slot+route)%3;
        if(North && job<2 && NorthStart(t,job))return;
        if(Park && ParkStart(t,job))return;
        var gap=D(Here,Pos(cop));
        bool danger=gap<10&&ClassicArena.Visible(Here+Vector3.up,Pos(cop)+Vector3.up);
        bool east=route%2==0;
        int first=east?0:1;
        var v=east?Vector3.right:Vector3.left;
        if(Sweep&&!Park && (!North || job==2)){
            if(North)job=1; // Third thief follows the market route.
            if(t<0){
                Walk(job==0?P(0,18.6f):job==1?P(-20.5f,8.25f):P(22.5f,16.8f));
                return;
            }
            if(t<9&&progress<2){
                var firstStop=job==0?P(0,29):job==1?P(-20,1):P(24,26);
                var secondStop=job==0?P(0,39.5f):job==1?P(-26,-14.5f):P(37,31);
                var dest=progress==0?firstStop:secondStop;
                if(D(Here,dest)<1.1f)progress++;else Walk(dest);
                return;
            }
        }
        if(!Sweep&&t<13&&progress<2&&job==0){
            var w=windows[progress==0?first:1-first];
            if(shortcuts){
                if(Cross(t,w.transform.position,v,w))progress++;
            }else{
                var dest=progress==0?windows[first].transform.position-v*1.43f:windows[1-first].transform.position+v*1.55f;
                if(D(Here,dest)<.81f&&t>=0)progress++;else Walk(dest);
            }
            return;
        }
        if(!Sweep&&t<9&&progress<2&&job==1){
            var g=gateCenters[east?0:1];
            var forward=route<2?Vector3.forward:Vector3.back;
            if(t<0){Walk(g-forward*5);return;}
            if(shortcuts){
                if(Cross(t,g,forward))progress=2;
            }else{
                var dest=g+forward*(progress==0?-1.42f:1.42f);
                if(D(Here,dest)<.65f&&t>=0)progress++;else Walk(dest);
            }
            return;
        }
        if(t<0){Walk(P(-22,14));return;}
        if(r.HasPrisoner.Value && !danger && (r.Security.Value==GatePhase.Locked || r.Security.Value==GatePhase.Open || r.Security.Value==GatePhase.Opening)){
            bool direct=r.Security.Value!=GatePhase.Locked;
            var devices=direct?arena.directRescuePoints:arena.terminals;
            var point=devices.OrderBy(x=>D(Here,x.position)).First().position;
            var aim=Flat(point-Here).normalized;
            if(RescueTerminal.CheckApproach(point,Here,aim,r.config.rescueRange)==RescueTerminal.Status.Holding){
                face=aim;hold=true;run=false;return;
            }
            Walk(point,.1f);return;
        }
        if(t>=nextThink||D(Here,goal)<1.4f){
            var away=Flat(Here-Pos(cop)).normalized;
            if(danger){
                goal=loop.OrderByDescending(x=>Vector3.Dot(Flat(x-Here).normalized,away)-.013f*D(x,Here)).First();
                nextThink=t+1.8f;
            }else{
                goal=loop[(slot*3+progress++ +route+4)%loop.Length];nextThink=t+6;
            }
        }
        Walk(goal);
        run=danger||gap<16;
        if(danger && gap<6.8f && !interact && Now>=me.SkillReady.Value && t>=skillAt&&me.Grounded){
            edge=ChasePlayer.Skill;skillAt=t+.5f;
        }
    }
}
