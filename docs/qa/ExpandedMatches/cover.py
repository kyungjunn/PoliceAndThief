"""Optional third tactic in scratch after runner.py. All three rotate behind cover."""
from pathlib import Path
assert not Path('.git').exists()
p=Path('Assets/BalanceBot.cs')
s=p.read_text()
needle='    void Thief(float t)'
assert s.count(needle)==1 and 'void Cover(' not in s
s=s.replace(needle,'''    int post;
    bool quiet;
    Vector3[] cover;
    void Cover(float t,int job,float gap)
    {
        if(cover==null){
            cover=expanded
              ? (job==0?new[]{P(-51,46),P(-43,50),P(-29,49),P(-52,38)}:
                 job==1?new[]{P(-52,-40),P(-46,-47),P(-34,-47),P(-49,-31)}:
                        new[]{P(52,44),P(43,51),P(30,51),P(53,36)})
              : (job==0?new[]{P(-32,34),P(-19,40),P(-10,40),P(-35,28)}:
                 job==1?new[]{P(-37,-17),P(-31,-23),P(-18,-21),P(-36,-8)}:
                        new[]{P(38,33),P(34,40),P(21,40),P(38,21)});
            post=route%cover.Length;
            nextThink=-1;
        }
        quiet=false;
        // React to a visible officer or nearby moving footsteps within walking range.
        bool audible=gap<12 && cop.Gait.Value!=GroundMotion.Idle;
        if(audible || (gap<26 && ClassicArena.Visible(Here+Vector3.up,Pos(cop)+Vector3.up))){
            memory=Pos(cop);threatUntil=t+4;
        }
        if(t<threatUntil){
            Evade(t,gap);run=gap<12;nextThink=-1;return;
        }
        if(t>=nextThink || D(Here,goal)<1.5f){
            goal=cover[post++%cover.Length];nextThink=t+10;
        }
        Walk(goal);run=false;quiet=true;
    }
''' +needle)
s=s[:s.index('        if(team.Count(Free)==1)')]+'''        Cover(t,job,gap);
    }
}
'''
s=s.replace('yaw,run,false,hold,0','yaw,run,quiet,hold,0')
p.write_text(s)
b=Path('Assets/Editor/BalanceBuild.cs')
b.write_text(b.read_text().replace('Survival/Classic.app','Cover/Classic.app'))
