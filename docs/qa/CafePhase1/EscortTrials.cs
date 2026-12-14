using System.Collections;
using System.Linq;
using CatchMe;
using UnityEngine;

namespace CatchMe
{
    public partial class RoundController
    {
        public void Fixture(NetworkDoor east, ChasePlayer officer, ChasePlayer[] team, Vector3 entrance,
            Vector3 opener, int followers)
        {
            ClearEscort();
            east.ResetInteraction();
            int k=0;
            foreach(var p in team) p.Relocate(new Vector3(-8+2*k++,.1f,14));
            officer.Relocate(opener);
            double t=NetworkManager.ServerTime.Time;
            east.Use(officer,team,t-.5,InteriorAction.OpenDoor);
            east.Advance(team,t);
            officer.Relocate(entrance);
            foreach(var p in team.Where(p=>p!=officer).Take(followers))AttachPrisoner(officer,p,t);
            Physics.SyncTransforms();
        }
    }
}

public sealed partial class BalanceBot
{
    IEnumerator EscortTrials()
    {
        var east=doors.OrderBy(d=>D(d.hinge.position,P(31.89f,4.8f))).First();
        Vector3 centre=P(31.89f,5.99f);
        while(r.State.Value!=Phase.Playing)yield return null;
        int index=0;
        foreach(int followers in new[]{1,2})
        foreach(int opening in new[]{1,-1})
        foreach(int direction in new[]{1,-1})
        foreach(int angle in new[]{-30,0,30})
        for(int rep=0;rep<5;rep++){
            float start=1+index*1.22f;
            var normal=Vector3.right*direction;
            var approach=Quaternion.Euler(0,angle,0)*normal;
            float heading=Mathf.Atan2(approach.x,approach.z)*Mathf.Rad2Deg;
            float advance=followers==1?.51f:.64f;
            var entry=centre-approach*1.26f;
            while(T<start)yield return null;
            if(host)r.Fixture(east,cop,team,entry,centre-Vector3.right*opening*1.32f,followers);
            float maxDepth=0;bool opened=false; int checks=0,clipping=0;
            while(T<start+1.08f){
                if(me==cop&&tick!=r.NetworkManager.ServerTime.Tick){
                    tick=r.NetworkManager.ServerTime.Tick;
                    bool walk=T>=start+.19f&&T<start+.19f+advance;
                    me.InputRpc(r.RoundId.Value,++seq,walk?Vector2.up:Vector2.zero,heading,true,false,false,0);
                }
                if(host&&T>=start+.16f){
                    opened|=east.State.Value==NetworkDoor.DoorState.Open;
                    maxDepth=Mathf.Max(maxDepth,Vector3.Dot(Pos(cop)-centre,normal));
                    foreach(var p in team.Where(x=>x.Dragged.Value||x==cop)){
                        checks++;
                        var p1=Pos(p)+Vector3.up;
                        if(Vector3.Distance(east.leaf.ClosestPoint(p1),p1)<.18f)clipping++;
                    }
                }
                yield return null;
            }
            if(host){
                float lastDepth=team.Where(x=>x.Dragged.Value).Select(x=>Vector3.Dot(Pos(x)-centre,normal)).DefaultIfEmpty(-99).Min();
                log.WriteLine($"TRIAL,{++index},{followers},{opening},{direction},{angle},{rep+1},{opened},{maxDepth:F2},{lastDepth:F2},{cop.EscortedCount.Value},{clipping},{checks}");
            }else index++;
        }
        log.WriteLine("COMPLETE");
        yield return new WaitForSeconds(host?2:1);
        Application.Quit();
    }
}
