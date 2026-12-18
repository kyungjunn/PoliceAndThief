"""Run with a disposable copy of Assets, Packages and ProjectSettings as cwd."""
from pathlib import Path
replay = Path(__file__).resolve().parents[1] / 'Classic300' / 'replay'
root=Path('Assets')
assert not Path('.git').exists() and not (root/'BalanceBot.cs').exists()
def patch(name,old,new):
    p=root/'Scripts'/name
    s=p.read_text()
    assert s.count(old)==1
    p.write_text(s.replace(old,new))
# Log the authoritative tick and deadline, including unsuccessful attempts.
patch('Gameplay/RoundController.cs', 'officer.SkillReady.Value = now + ArrestCooldown;',
      'officer.SkillReady.Value = now + ArrestCooldown;\n            Debug.Log(System.FormattableString.Invariant($"[Balance] arrest,{officer.OwnerClientId},{now:F6},{officer.SkillReady.Value:F6}"));')
patch('Networking/SessionConnector.cs','transport.ConnectionData.Port, "0.0.0.0"','transport.ConnectionData.Port, "127.0.0.1"')
patch('Player/ThirdPersonControls.cs','NetworkManager.NetworkTickSystem.Tick += SendInput;', 'controls.Disable();')
patch('Player/ThirdPersonControls.cs','if (engaged != InRound)','if (BalanceBot.Automatic) { yaw = BalanceBot.Look; return; }\n            if (engaged != InRound)')
build=(replay/'BalanceBuild.cs').read_text()
build=build[:build.index('  EditorSceneManager.OpenScene')] + '''  foreach(var map in new[]{"Classic_Blockout","ExpandedCity_Test"}){
  EditorSceneManager.OpenScene("Assets/Scenes/"+map+".unity");
  var a=Object.FindFirstObjectByType<ClassicArena>();
  Physics.SyncTransforms();
''' + build[build.index('  // Door leaves'):]
build=build.replace('new Vector3(96,15,100)','new Vector3(126,15,126)').replace('"Assets/Resources/BotWalk.asset"','"Assets/Resources/BotWalk_"+map+".asset"').replace('AssetDatabase.SaveAssets();','''AssetDatabase.SaveAssets();
  }
  EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
  ExpandedCityCheck.Verify();
  Build();''')
(root/'Editor/BalanceBuild.cs').write_text(build)
bot=(replay/'BalanceBot.cs').read_text()
def section(start,end,insert):
    global bot
    bot=bot[:bot.index(start)]+insert+bot[bot.index(end):]
section('    NetworkWindow market;', '    NetworkDoor[] doors;', '')
section('    bool Tuning=>', '    float yaw,', '''    double previousReady;
    bool host, active, expanded;
    int count,variant,round,slot,tick,route,progress;
    Vector3[] loop,patrol;
    public static bool Automatic => true;
    public static float Look;
    Camera chase;
    double previousFrame;
    int frame, renderCount;
    readonly System.Collections.Generic.List<double> samples=new(160000);
    readonly System.Collections.Generic.List<float> times=new(160000);
    void Rendered(UnityEngine.Rendering.ScriptableRenderContext context,Camera camera)
    {
        if (!active || camera!=chase || r.State.Value!=Phase.Playing || frame==Time.frameCount)return;
        double at=Time.realtimeSinceStartupAsDouble;
        frame=Time.frameCount;
        renderCount++;
        if(previousFrame>0){samples.Add(1000*(at-previousFrame));times.Add(T);}
        previousFrame=at;
    }
    void FlushFrames(string file)
    {
        if(!host)return;
        log.WriteLine($"DISPLAY,{Screen.width},{Screen.height},{SystemInfo.graphicsDeviceType},{SystemInfo.graphicsDeviceName},{QualitySettings.names[QualitySettings.GetQualityLevel()]},{QualitySettings.vSyncCount},{Application.targetFrameRate},{chase.pixelWidth},{chase.pixelHeight},{chase.useOcclusionCulling},{renderCount}");
        using(var f=new StreamWriter(file+".frames")){
            f.WriteLine("t,ms");
            for(int n=0;n<samples.Count;n++)f.WriteLine($"{times[n]:F4},{samples[n]:F4}");
        }
    }
''')
section('        Application.targetFrameRate=50;', '        s.manager.GetComponent', '''        expanded=args[i+6]=="expanded_city";
        string map=args[i+6];
        int players=int.Parse(args[i+7]), police=int.Parse(args[i+8]);
        QualitySettings.vSyncCount=0;
        Application.targetFrameRate=host&&!Application.isBatchMode?-1:60;
        if(host)UnityEngine.Rendering.RenderPipelineManager.endCameraRendering+=Rendered;
        yield return new WaitForSeconds(1);
        var s=FindFirstObjectByType<SessionConnector>();
        r=s.round;
        var data=Resources.Load<NavMeshData>("BotWalk_"+(expanded?"ExpandedCity_Test":"Classic_Blockout"));
        NavMesh.AddNavMeshData(data,offset,Quaternion.identity);
''')
bot=bot.replace('if(host&&r.CanStart(0,rt))', """if(host&&rt.Length==players&&(r.SelectedMapId!=map||r.PoliceCount!=police))
                    r.ApplyRoomSettingsRpc(map,police,r.LobbyRevision.Value);
                else if(host&&rt.Length==players&&r.CanStart(0,rt))""")
bot=bot.replace("team.Single(x=>x.Police.Value)", "me.Police.Value?me:team.First(x=>x.Police.Value)")
bot=bot.replace("x!=cop", "!x.Police.Value").replace("p==cop?", "p.Police.Value?")
bot=bot.replace("p!=cop&&See(cop,p)", "!p.Police.Value&&team.Any(c=>c.Police.Value&&See(c,p))")
bot=bot.replace("double previousReady;", "readonly System.Collections.Generic.Dictionary<ulong,double> attempts=new();")
section("        if(host && cop.SkillReady", "        Sample(t);", """        if(!me.Police.Value)cop=team.Where(p=>p.Police.Value).OrderBy(p=>D(Here,Pos(p))).First();
        if(host)foreach(var officer in team.Where(p=>p.Police.Value)){
            attempts.TryGetValue(officer.OwnerClientId,out var previous);
            if(officer.SkillReady.Value<=previous)continue;
            attempts[officer.OwnerClientId]=officer.SkillReady.Value;
            log.WriteLine($"ATTEMPT,{round},{t:F3},{officer.SkillReady.Value:F3},{officer.Arrests.Value},{officer.OwnerClientId}");
        }
""")
bot=bot.replace('log.WriteLine($"ENERGY,', 'foreach(var officer in team.Where(p=>p.Police.Value))log.WriteLine($"ENERGY,').replace('cop.Stamina.Value','officer.Stamina.Value').replace('cop.Gait.Value','officer.Gait.Value').replace('cop.IsCarrying}', 'officer.IsCarrying},{officer.OwnerClientId}')
bot=bot.replace('{r.TotalRescues.Value}', '{r.TotalRescues.Value},{r.TotalDeposits.Value}')
section('            // Keep the original', '            progress=0;', '''            windows=arena.Targets.OfType<NetworkWindow>().ToArray();
            chase=FindFirstObjectByType<InGame>().chaseCamera;
            route=variant%4;
            loop=expanded
                ?new[]{P(20,-14),P(49,6),P(53,35),P(12,49),P(-24,35),P(-40,21),P(-50,-11),P(-29,-38),P(0,-42),P(23,-35)}
                :new[]{P(13,-6),P(35,9),P(38,26),P(9,40),P(-10,32),P(-29,12),P(-36,-10),P(-16,-18),P(0,-14),P(16,-19)};
            patrol=expanded
                ?new[]{P(-33,10),P(-47,20),P(-12,40),P(37,34),P(47,-20),P(34,-1),P(0,-22),P(-35,-28)}
                :new[]{P(-26,-5),P(-25,10),P(0,29),P(25,26),P(25,16),P(21,2),P(0,-12),P(-30,-18)};
''')
section('            log.WriteLine($"START', '            active=true;', '''            log.WriteLine($"START,{round},{string.Join("-",team.Where(p=>p.Police.Value).Select(p=>p.OwnerClientId))},{arena.gameObject.scene.name},{route},{me.OwnerClientId},{r.config.matchSeconds},{r.NetworkManager.NetworkConfig.TickRate},{r.config.policeSpeed},{r.config.policeSprintSpeed},{r.config.thiefSpeed},{r.config.sprintSpeed},{r.ArrestCooldown},{Time.timeScale},{players},{police},{string.Join("-",team.Where(p=>!p.Police.Value).Select(p=>p.OwnerClientId))},{r.RescueRules.hackTime},{r.RescueRules.rescueTime},{r.RescueRules.openSeconds},{r.RescueRules.rescueCooldown}");
''')
bot=bot.replace('active=false;\n            yield return new WaitForSeconds(.15f);','active=false;\n            var duration=T;\n            FlushFrames(args[i+5]);\n            yield return new WaitForSeconds(.2f);').replace('{T-.15f:F2}','{duration:F3}')
section('        var bits=market','        foreach(var p in team)', '''        var bits=doors.Count(d=>d.State.Value==NetworkDoor.DoorState.Open);
        log.WriteLine($"RENDER,{time:F2},{renderCount},{chase.pixelWidth},{chase.pixelHeight},{Time.realtimeSinceStartupAsDouble:F3}");
''')
bot=bot.replace('        var local=Quaternion','        Look=yaw;\n        var local=Quaternion')
section('    readonly Vector3[] loop=', '    bool Free(', '')
bot=bot.replace('foreach(var w in North?windows.Concat(northWindows):Park?windows.Append(market):windows)','foreach(var w in windows)')
section('            // Patrol the perimeter','            nextThink=t+8;', '''            // Route search without querying unseen player positions.
            goal=patrol[(progress++ +route*2)%patrol.Length];
''')
section('    bool Cross(', '        if(r.HasPrisoner.Value', '''    void Thief(float t)
    {
        int job=(slot+route)%3;
        var gap=D(Here,Pos(cop));
        bool danger=gap<14&&ClassicArena.Visible(Here+Vector3.up,Pos(cop)+Vector3.up);
        if(t<0){
            var start=expanded
              ?(job==0?P(-13,25):job==1?P(-34,8):P(35,23))
              :(job==0?P(0,18.6f):job==1?P(-20.5f,8.25f):P(22.5f,16.8f));
            Walk(start);return;
        }
        if(t<9 && !danger && progress<2){
            var first=expanded
             ?(job==0?P(-13,40):job==1?P(-33,-1):P(37,35))
             :(job==0?P(0,29):job==1?P(-20,1):P(24,26));
            var second=expanded
             ?(job==0?P(-24,40):job==1?P(-39,-16):P(50,40))
             :(job==0?P(0,39.5f):job==1?P(-26,-14.5f):P(37,31));
            var dest=progress==0?first:second;
            if(D(Here,dest)<1.1f)progress++;else Walk(dest);
            return;
        }
''')
bot=bot.replace('if(t>=nextThink||D(Here,goal)<1.4f)', 'if(t>=nextThink||D(Here,goal)<1.4f||(danger&&t+1.85f<nextThink))')
(root/'BalanceBot.cs').write_text(bot)
