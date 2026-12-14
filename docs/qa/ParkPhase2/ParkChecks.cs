using System.Collections;
using System.Linq;
using CatchMe;
using UnityEngine;

// Test-only variant 22. Teleport to each approach on the server, then use the owner's normal inputs.
public sealed partial class BalanceBot
{
    IEnumerator Drive(float untilTime, ChasePlayer owner, Vector3 look, bool walk=false)
    {
        while(T<untilTime)
        {
            if(me==owner && tick!=r.NetworkManager.ServerTime.Tick){
                tick=r.NetworkManager.ServerTime.Tick;
                me.InputRpc(r.RoundId.Value,++seq,walk?Vector2.up:Vector2.zero,
                    Mathf.Atan2(look.x,look.z)*Mathf.Rad2Deg,false,false,false,0);
            }
            yield return null;
        }
    }

    IEnumerator ParkChecks()
    {
        while(r.State.Value!=Phase.Playing)yield return null;
        var thief=team.First(p=>p!=cop && p.OwnerClientId!=0);
        var lanes=arena.GetComponentsInChildren<JumpLane>().OrderByDescending(l=>l.trim.position.z)
            .ThenBy(l=>l.trim.position.x).ToArray();
        var bars=arena.GetComponentsInChildren<SlideGate>().Where(g=>g.transform.position.z< -15)
            .OrderBy(g=>g.transform.position.x).ToArray();
        float at=1;
        for(int i=0;i<4;i++){
            yield return Traverse(at,"S"+(3+i/2),thief,bars[i/2].transform.position,
                i%2==0?Vector3.forward:Vector3.back,true);
            at+=2.9f;
            foreach(var actor in new[]{thief,cop})
            foreach(int side in new[]{1,-1}){
                yield return Traverse(at,"V"+(i+1),actor,lanes[i].trim.position,lanes[i].trim.forward*side);
                at+=2.9f;
            }
        }
        foreach(var actor in new[]{thief,cop})
        foreach(int side in new[]{1,-1}){
            yield return Traverse(at,"W3",actor,market.transform.position,Vector3.right*side,false,market);
            at+=2.9f;
        }
        log.WriteLine("COMPLETE");
        yield return new WaitForSeconds(host?2:1);
        Application.Quit();
    }

    IEnumerator Traverse(float at,string id,ChasePlayer actor,Vector3 center,Vector3 axis,
        bool slide=false,NetworkWindow w=null)
    {
        center.y=.08f;
        var start=center-axis*(slide?1.50f:w?1.42f:1.88f);
        yield return Drive(at,actor,axis);
        var home=Pos(actor);
        if(host)actor.Relocate(start);
        yield return Drive(at+.25f,actor,axis);
        // Walking alone must be blocked.
        yield return Drive(at+.70f,actor,axis,true);
        yield return Drive(at+.80f,actor,axis);
        bool blocked=Vector3.Dot(Pos(actor)-center,axis)<-.2f;
        if(host)actor.Relocate(start);
        yield return Drive(at+1.16f,actor,axis);
        bool ready=!w||(!w.Open.Value&&w.Reachable(actor,axis,out _));
        if(w&&actor==me)me.RequestInteractRpc(r.RoundId.Value,++seq,w.NetworkObject,InteriorAction.OpenWindow);
        yield return Drive(at+1.40f,actor,axis);
        bool opened=!w||w.Open.Value;
        if(me==actor)me.ActionRpc(r.RoundId.Value,++seq,slide?ChasePlayer.Skill:ChasePlayer.Jump);
        yield return Drive(at+(w?(actor==cop?1.84f:1.90f):1.98f),actor,axis,!slide);
        yield return Drive(at+2.23f,actor,-axis);
        if(w&&actor==me)me.RequestInteractRpc(r.RoundId.Value,++seq,w.NetworkObject,InteriorAction.CloseWindow);
        yield return Drive(at+2.52f,actor,-axis);
        float across=Vector3.Dot(Pos(actor)-center,axis);
        bool ok=blocked&&ready&&opened&&(!w||!w.Open.Value)&&across>.85f&&Pos(actor).y<.25f&&!actor.Sliding;
        float height=Pos(actor).y;
        yield return Drive(at+2.70f,actor,-axis);
        // Clear the landing before switching roles.
        if(host)actor.Relocate(home);
        log.WriteLine($"CHECK,{id},{(actor==cop?"P":"T")},{(axis.x+axis.z>0?1:-1)},{blocked},{ready},{opened},{(!w||!w.Open.Value)},{across:F2},{height:F2},{ok}");
    }
}
