"""Run after prepare.py in the scratch build. Use --recovery-only for rescue trials."""
import argparse
from pathlib import Path
parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("--recovery-only", action="store_true")
recovery_only = parser.parse_args().recovery_only
assert not Path('.git').exists()
p=Path('Assets/BalanceBot.cs')
s=p.read_text()
needle='    void Thief(float t)'
assert s.count(needle)==1 and 'void Evade(' not in s and 'recoverUntil' not in s
evade='''    // The last free thief prioritizes survival. Track the last position actually
    // seen, favor open escape lanes, then rotate to another part of the map.
    float threatUntil=-10, turnAt=-10;
    Vector3 flight;
    void Evade(float t, float gap)
    {
        bool spotted=gap<24 && ClassicArena.Visible(Here+Vector3.up,Pos(cop)+Vector3.up);
        if(spotted){memory=Pos(cop);threatUntil=t+4;}
        if(t<threatUntil && NavMesh.SamplePosition(Here+offset,out var here,1.5f,-1)){
            if(t>=turnAt){
                turnAt=t+.25f;
                var away=Flat(Here-memory).normalized;
                float best=float.NegativeInfinity;
                for(int k=0;k<16;k++){
                    var step=Quaternion.Euler(0,22.5f*k,0)*Vector3.forward;
                    var end=here.position+step*12;
                    if(NavMesh.Raycast(here.position,end,out var hit,-1))end=hit.position;
                    var lane=D(end,here.position);
                    if(lane<1.2f)continue;
                    var dest=end-offset;
                    float score=Vector3.Dot(step,away)*6+lane*.42f+
                        Vector3.Dot(step,flight)*1.8f;
                    if(!ClassicArena.Visible(memory+Vector3.up,dest+Vector3.up))score+=2;
                    if(score>best){best=score;goal=dest;flight=step;}
                }
                nextThink=threatUntil;
            }
            Walk(goal,.2f);
            run=spotted && gap<11;
            if(run && gap<6.8f && !interact && Now>=me.SkillReady.Value && t>=skillAt && me.Grounded){
                edge=ChasePlayer.Skill;skillAt=t+.5f;
            }
        }else{
            if(t>=nextThink||D(Here,goal)<1.4f){
                goal=loop[(slot*3+progress++ +route+4)%loop.Length];nextThink=t+8;
            }
            Walk(goal);run=false;
        }
    }
'''
start='        if(r.HasPrisoner.Value && !danger'
assert s.count(start)==1
walk='        if(T<until && !interact)dir=memoryUnstick;'
assert s.count(walk)==1
s=s.replace('    Vector3 memoryUnstick;', '''    Vector3 memoryUnstick, anchor, recovery;
    float since=-100, recoverUntil=-100, lastWalk=-100;''')
# Circling the diner doorway can take a bot over 2 m from its anchor.
# For rescue trials allow more room and let the detour run its full duration.
reset = ('if(T-lastWalk>.4f || D(Here,anchor)>3){anchor=Here;since=T;}'
         if recovery_only else
         'if(T-lastWalk>.4f || D(Here,anchor)>2){anchor=Here;since=T;recoverUntil=-100;}')
s=s.replace(walk,walk+'\n        '+reset+'''
        lastWalk=T;
        if(T-since>3.5f){
            since=T;
            float best=0;
            for(int i=0;i<16;i++){
                var step=Quaternion.Euler(0,i*22.5f,0)*Vector3.forward;
                float length=Physics.SphereCast(Here+Vector3.up*.7f,.32f,step,out var hit,6,1,QueryTriggerInteraction.Ignore)
                    ?hit.distance:6;
                float score=length+Vector3.Dot(step,Flat(dest-Here).normalized);
                if(score>best){best=score;recovery=step;}
            }
            if(best>1)recoverUntil=T+.85f;
        }
        if(T<recoverUntil){dir=recovery;face=recovery;interact=null;}''')
if not recovery_only:
    s=s.replace(needle,evade+needle)
    s=s.replace(start,'        if(team.Count(Free)==1){Evade(t,gap);return;}\n'+start)
    b=Path('Assets/Editor/BalanceBuild.cs')
    b.write_text(b.read_text().replace('Game/Classic.app','Survival/Classic.app'))
p.write_text(s)
