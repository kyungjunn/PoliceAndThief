using System.Collections;
using System.Linq;
using CatchMe;
using UnityEngine;

// Test-only variant 24. Reuse the same approach, jump and close checks as the market.
public sealed partial class BalanceBot
{
    IEnumerator NorthChecks()
    {
        while(r.State.Value!=Phase.Playing)yield return null;
        var thief=team.First(p=>p!=cop && p.OwnerClientId!=0);
        float at=1;
        for(int j=0;j<northWindows.Length;j++)
        {
            var w=northWindows[j];
            string id="W"+(4+j);
            foreach(var actor in new[]{thief,cop})
            foreach(int sign in new[]{1,-1})
            foreach(float dz in new[]{-.45f,0,.45f})
            {
                yield return Traverse(at,id,actor,
                    w.transform.position+Vector3.forward*dz,Vector3.right*sign,false,w);
                at+=2.95f;
            }
            yield return OccupiedWindow(at,id,w,thief);
            at+=2.8f;
        }
        log.WriteLine("COMPLETE");
        yield return new WaitForSeconds(host?2:1);
        Application.Quit();
    }

    IEnumerator OccupiedWindow(float at,string id,NetworkWindow w,ChasePlayer actor)
    {
        var axis=Vector3.right;
        yield return Drive(at,actor,axis);
        var home=Pos(actor);
        var saved=Pos(cop);
        if(host)actor.Relocate(w.transform.position-axis*1.42f+Vector3.up*.08f);
        yield return Drive(at+.5f,actor,axis);
        if(me==actor)me.RequestInteractRpc(r.RoundId.Value,++seq,w.NetworkObject,InteriorAction.OpenWindow);
        yield return Drive(at+.85f,actor,axis);
        if(host)cop.Relocate(w.transform.position+Vector3.up*.8f);
        yield return Drive(at+1.25f,actor,axis);
        bool occupied=w.Prompt(actor,team)=="창문 통과 중";
        if(me==actor)me.RequestInteractRpc(r.RoundId.Value,++seq,w.NetworkObject,InteriorAction.CloseWindow);
        yield return Drive(at+1.6f,actor,axis);
        bool blocked=w.Open.Value;
        if(host)cop.Relocate(saved);
        yield return Drive(at+2,actor,axis);
        if(me==actor)me.RequestInteractRpc(r.RoundId.Value,++seq,w.NetworkObject,InteriorAction.CloseWindow);
        yield return Drive(at+2.4f,actor,axis);
        log.WriteLine($"OCCUPIED,{id},{occupied},{blocked},{!w.Open.Value}");
        if(host)actor.Relocate(home);
    }
}
