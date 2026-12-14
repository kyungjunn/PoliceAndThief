using System.Collections.Generic;
using System.Linq;
using CatchMe;
using UnityEngine;
using UnityEngine.AI;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class BalanceBuild {
 public static void Survey(){
  EditorSceneManager.OpenScene("Assets/Scenes/Classic_Blockout.unity");
  var a=Object.FindFirstObjectByType<ClassicArena>();
  Physics.SyncTransforms();
  Debug.Log($"RAM {SystemInfo.systemMemorySize} CPU {SystemInfo.processorCount}");
  foreach(var t in a.Targets)Debug.Log($"POINT {t.name} {t.interactPoint.position} {t.transform.forward}");
  foreach(var t in a.terminals.Concat(a.directRescuePoints))Debug.Log($"POINT {t.name} {t.position} {t.forward}");
  using(var f=new System.IO.StreamWriter("geometry.tsv")){
   foreach(var c in a.GetComponentsInChildren<Collider>()){
    if(!c.enabled||c.isTrigger||c.gameObject.layer!=0)continue;
    var b=c.bounds;string name=c.name;
    for(var tr=c.transform.parent; tr && tr!=a.transform; tr=tr.parent)name=tr.name+"/"+name;
    f.WriteLine($"{name}\t{b.min.x:F3}\t{b.min.z:F3}\t{b.max.x:F3}\t{b.max.z:F3}\t{b.min.y:F3}\t{b.max.y:F3}");
   }
  }
  // Door leaves ignored only in the separate steering mesh. Server still uses the original bake.
  foreach(var d in a.Targets.OfType<NetworkDoor>())d.leaf.enabled=false;
  var s=NavMesh.GetSettingsByIndex(0);
  s.agentRadius=.49f;s.agentHeight=1.8f;s.agentClimb=.30f;s.overrideVoxelSize=true;s.voxelSize=.09f;
  var src=new List<NavMeshBuildSource>();
  UnityEngine.AI.NavMeshBuilder.CollectSources(a.transform,1,NavMeshCollectGeometry.PhysicsColliders,0,new List<NavMeshBuildMarkup>(),src);
  var data=UnityEngine.AI.NavMeshBuilder.BuildNavMeshData(s,src,new Bounds(Vector3.zero,new Vector3(96,15,100)),Vector3.zero,Quaternion.identity);
  if(!data)throw new System.Exception("bake failed");
  AssetDatabase.CreateAsset(data,"Assets/Resources/BotWalk.asset");
  AssetDatabase.SaveAssets();
 }
 public static void Build(){
  ClassicInteriorCheck.Verify();ClassicScaleCheck.CheckMap();CatchMe.Editor.RescueInputCheck.Verify();
  var paths=EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray();
  EditorSceneManager.OpenScene(paths[0]);
  var report=BuildPipeline.BuildPlayer(paths,"Game/Classic.app",BuildTarget.StandaloneOSX,BuildOptions.Development);
  if(report.summary.result!=UnityEditor.Build.Reporting.BuildResult.Succeeded)throw new System.Exception("Build failed");
 }
}
