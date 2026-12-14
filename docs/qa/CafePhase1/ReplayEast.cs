using System.Collections;
using System.Linq;
using CatchMe;
using UnityEngine;

// Test-only. Preserve the same navigation, door requests and intake check as in the match bot.
public sealed partial class BalanceBot
{
    IEnumerator ReplayEast()
    {
        var east=doors.OrderBy(d=>D(d.hinge.position,P(31.89f,4.8f))).First();
        var centre=P(31.89f,5.99f);
        while(r.State.Value!=Phase.Playing)yield return null;
        int index=0;
        foreach(int followers in new[]{1,2})
        foreach(int opening in new[]{1,-1})
        {
            float start=1+index*13;
            var entry=P(32.66f,4.32f);
            while(T<start)yield return null;
            if(host)r.Fixture(east,cop,team,entry,centre-Vector3.right*opening*1.32f,followers);
            nextCheck=start+1.3f;nextUse=start;until=start;previous=entry;
            float exit=-1,reach=-1;int wrong=0;
            bool valid=false;
            while(T<start+12.8f){
                if(T>=start+.22f){
                    if(host){
                        var p=Pos(cop);
                        valid|=east.State.Value==NetworkDoor.DoorState.Open;
                        if(cop.EscortedCount.Value!=followers)wrong++;
                        if(exit<0&&(p.z<2||p.z>5||p.x<32||p.x>36))exit=T-start-.22f;
                        if(reach<0&&arena.CheckIntake(p,cop.Grounded,r.config.jailIntakeRange)==ClassicArena.IntakeStatus.Ready)
                            reach=T-start-.22f;
                    }
                    if(me==cop&&tick!=r.NetworkManager.ServerTime.Tick){
                        tick=r.NetworkManager.ServerTime.Tick;
                        face=dir=Vector3.zero;interact=null;
                        if(arena.CheckIntake(Here,me.Grounded,r.config.jailIntakeRange)!=ClassicArena.IntakeStatus.Ready)
                            Walk(arena.jailIntake.position);
                        if(face.sqrMagnitude<.01f)face=dir;
                        if(face.sqrMagnitude>.001f)yaw=Mathf.Atan2(face.x,face.z)*Mathf.Rad2Deg;
                        var local=Quaternion.Euler(0,-yaw,0)*dir.normalized;
                        me.InputRpc(r.RoundId.Value,++seq,new Vector2(local.x,local.z),yaw,true,false,false,0);
                        if(interact&&T>=nextUse){
                           me.RequestInteractRpc(r.RoundId.Value,++seq,interact.NetworkObject,verb);nextUse=T+.23f;
                        }
                    }
                }
                yield return null;
            }
            index++;
            if(host)log.WriteLine($"REPLAY,{index},{followers},{opening},{valid},{exit:F2},{reach:F2},{wrong},{Pos(cop).x:F2},{Pos(cop).z:F2}");
        }
        log.WriteLine("COMPLETE");
        yield return new WaitForSeconds(host?2:1);
        Application.Quit();
    }
}
