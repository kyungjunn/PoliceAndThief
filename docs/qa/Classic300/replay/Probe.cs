using System.Linq;
using CatchMe;
using UnityEngine;
using UnityEngine.AI;
using UnityEditor.SceneManagement;
using System.Collections.Generic;

public static class Probe{
 static ClassicArena a;
 static Vector3 P(float x,float z)=>new Vector3(x,.08f,z);
 static string Path(Vector3 from,Vector3 dest){
  if(!NavMesh.SamplePosition(from,out var s,.9f,-1)||!NavMesh.SamplePosition(dest,out var d,.9f,-1))return "off mesh";
  var path=new NavMeshPath();
  if(!NavMesh.CalculatePath(s.position,d.position,-1,path)||path.status!=NavMeshPathStatus.PathComplete)return "unreachable";
  float metres=0;
  var lines=path.corners;
  for(int j=1;j<lines.Length;j++)metres+=Vector3.Distance(lines[j-1],lines[j]);
  return metres.ToString("F2")+" "+string.Join(" ",lines.Take(4).Select(p=>$"({p.x:F1},{p.z:F1})"));
 }
 static NavMeshDataInstance Bake(){
  Physics.SyncTransforms();
  var s=NavMesh.GetSettingsByIndex(0);
  s.agentRadius=.49f;s.agentHeight=1.8f;s.agentClimb=.30f;s.overrideVoxelSize=true;s.voxelSize=.09f;
  var src=new List<NavMeshBuildSource>();
  UnityEngine.AI.NavMeshBuilder.CollectSources(a.transform,1,NavMeshCollectGeometry.PhysicsColliders,0,new List<NavMeshBuildMarkup>(),src);
  var data=UnityEngine.AI.NavMeshBuilder.BuildNavMeshData(s,src,new Bounds(Vector3.zero,new Vector3(96,15,100)),Vector3.zero,Quaternion.identity);
  return NavMesh.AddNavMeshData(data);
 }
 static void Test(string name,Vector3 center,Vector3 axis,float start=1.5f){
  var left=Vector3.Cross(axis,Vector3.up);
  int pass=0,total=0;
  var hits=new HashSet<string>();
  foreach(var o in new[]{-.45f,0,.45f})foreach(int sign in new[]{-1,1}){
    var pt=center+axis*(sign*start)+left*o;
    var h=Physics.OverlapCapsule(pt+Vector3.up*.42f,pt+Vector3.up*1.42f,.4f,1,QueryTriggerInteraction.Ignore);
    if(h.Length==0&&Physics.Raycast(pt+Vector3.up*.35f,Vector3.down,.62f,1,QueryTriggerInteraction.Ignore))pass++;
    foreach(var b in h)hits.Add(b.name);total++;
  }
  Debug.Log($"PROBE {name} {center} approach {pass}/{total} {string.Join(",",hits)} walk {Path(center+axis*start,center-axis*start)}");
 }
 static void Gate(string name,Vector3 center){
  // Same final-capsule test as BeginSlide. The approach is normal to the crossbar.
  var ans="";
  foreach(float start in new[]{.6f,.85f,1.25f,1.5f,2f,2.25f}){
   var pt=center+Vector3.forward*(3-start);
   bool blocked=Physics.CheckCapsule(pt+Vector3.up*.38f,pt+Vector3.up*1.45f,.33f,1,QueryTriggerInteraction.Ignore);
   ans+=blocked?"X":"O";
  }
  Debug.Log("PROBE "+name+" north exit "+ans);
 }
 public static void Run(){
  EditorSceneManager.OpenScene("Assets/Scenes/Classic_Blockout.unity");
  a=Object.FindFirstObjectByType<ClassicArena>();
  var doors=a.Targets.OfType<NetworkDoor>().ToArray();
  var door=doors.OrderBy(d=>Vector3.Distance(d.hinge.position,P(32,5))).First();
  var gates=a.GetComponentsInChildren<SlideGate>().Select(g=>g.transform.parent).OrderBy(g=>g.position.x).ToArray();
  var surface=Bake();
  Test("Home",P(-7.89f,28),Vector3.right);
  Test("Market",P(-18.11f,-2.5f),Vector3.right);
  Test("Garage",P(15.11f,28),Vector3.right);
  Test("ParkWest",P(-8.3f,-9),Vector3.forward,2);
  Test("ParkEast",P(8.3f,-9),Vector3.forward,2);
  Test("SouthWest",P(-16,-23),Vector3.right,2);
  Test("SouthEast",P(16,-23),Vector3.right,2);
  Test("ParkingWest",P(-24,-25),Vector3.forward);
  Test("ParkingEast",P(26,-25),Vector3.forward);
  Test("CafeWest",P(16.11f,5),Vector3.right);
  Test("CafeEast",P(31.89f,2.03f),Vector3.right);
  Test("Terrace",P(18,-3.5f),Vector3.forward);
  Test("Alley",P(34.8f,1),Vector3.forward);
  Gate("Terrace",P(18,-3.5f));
  surface.Remove();
  foreach(var d in doors)d.leaf.enabled=false;
  foreach(bool move in new[]{false,true}){
    if(move){
       var table=a.GetComponentsInChildren<Collider>().Single(c=>c.name=="Table_Coffee_01"&&c.bounds.center.x>25);
       table.transform.position-=Vector3.right*1.3f;
       gates[0].position=new Vector3(18,0,-5.5f);
       gates[1].position=new Vector3(35.5f,0,-2.5f);
    }
    foreach(int rot in new[]{0,90,-90}){
     door.leaf.enabled=rot!=0;door.hinge.localRotation=Quaternion.Euler(0,rot,0);
     surface=Bake();
     Debug.Log($"PROBE moved={move} leaf={rot} {door.leaf.bounds.center} return {Path(P(32.66f,4.32f),a.jailIntake.position)}");
     if(move&&rot==0){
       Test("CafeEastShift",P(31.89f,2.03f),Vector3.right);
       Test("ProposedTerrace",P(18,-5.5f),Vector3.forward);
       Test("ProposedAlley",P(35.5f,-2.5f),Vector3.forward);
       Gate("ProposedTerrace",P(18,-5.5f));
     }
     if(!move&&rot==0){
       Test("DoorsHome",P(-7.89f,28),Vector3.right);
       Test("DoorsMarket",P(-18.11f,-2.5f),Vector3.right);
       Test("DoorsGarage",P(15.11f,28),Vector3.right);
     }
     surface.Remove();
    }
  }
 }
}
