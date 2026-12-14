using System.Collections;
using CatchMe;
using UnityEngine;

// Variant 23 runs in a separate four-player session and is never counted as a match.
public sealed partial class BalanceBot
{
    IEnumerator StaminaTrial()
    {
        while(r.State.Value!=Phase.Playing)yield return null;
        if(host)cop.Relocate(P(-42,-33));
        var hud=FindFirstObjectByType<MatchScreen>();
        while(T<17)
        {
            if(tick!=r.NetworkManager.ServerTime.Tick)
            {
                tick=r.NetworkManager.ServerTime.Tick;
                float t=T;
                bool move=(t>=1 && t<8) || t>=14.5f;
                bool stealth=t>=14.5f && t<15.5f;
                if(me==cop)me.InputRpc(r.RoundId.Value,++seq,move?Vector2.up:Vector2.zero,0,
                    t<16.5f,stealth,false,0);
                log.WriteLine($"PROBE,{t:F3},{cop.Stamina.Value:F3},{Pos(cop).z:F3},{cop.Gait.Value},{cop.Pose.Value},{(cop.IsOwner?hud.skill.text:"-")}");
            }
            yield return null;
        }
        log.WriteLine("COMPLETE");
        yield return new WaitForSeconds(host?2:1);
        Application.Quit();
    }
}
