using System;
using UnityEngine;
namespace Podz {
internal static class F1AuthoredGladeMount {
 // Call after room surfaces/physics/portals/wells/monster placement are finalized.
 // worldRoot + roomOrigin are in the same authored basis; 'candidate' is room-local.
 // A caller must supply all exact no-decor world AABBs (ports/spawns, well/interactables,
 // retained non-collider rock and decor meshes). Empty arrays deliberately reject.
 // Only call for manually confirmed exact room-index/dimensions/ports.
 internal static bool TryMount(Transform worldRoot, Transform roomOrigin, int roomIndex,
 GameObject prefab,Vector3 candidate,float yaw,Collider actualFloor,Bounds[] noDecorWorld,
 Action<Transform,int,Transform> register,out string reason) {
  reason="unverified inputs";
  if(!worldRoot||!roomOrigin||!actualFloor||!actualFloor.enabled||actualFloor.isTrigger||!prefab||
     roomIndex<0||roomIndex>7||register==null||noDecorWorld==null||noDecorWorld.Length==0)return false;
  var f=prefab.GetComponent<MeshFilter>();var mp=prefab.transform.Find("HidePoint");
  if(!f||!f.sharedMesh||!mp||prefab.GetComponentInChildren<Collider>(true)){reason="invalid authored module";return false;}
  var s=roomOrigin.lossyScale;
  if((s-Vector3.one).sqrMagnitude>.0001f){reason="authored basis must be unit scale";return false;}
  var local=Matrix4x4.TRS(candidate,Quaternion.Euler(0,yaw,0),Vector3.one);
  var mat=roomOrigin.localToWorldMatrix*local;
  var box=f.sharedMesh.bounds; Vector3 foot=mat.MultiplyPoint3x4(mp.localPosition);
  Vector3 up=roomOrigin.up;
  if(Vector3.Dot(up,Vector3.up)<.999f){reason="tilted room basis";return false;}
  // Centre and four footprint corners must share the same collider and support height.
  if(!actualFloor.Raycast(new Ray(mat.MultiplyPoint3x4(Vector3.zero)+up*.5f,-up),out var floorHit,1.05f)){reason="not on floor";return false;}
  float dy=floorHit.point.y-mat.MultiplyPoint3x4(Vector3.zero).y;
  if(Mathf.Abs(dy)>.37f){reason="wrong floor level";return false;}
  mat.m13+=dy;foot.y+=dy;
  for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2){
    var q=mat.MultiplyPoint3x4(new Vector3(box.center.x+x*box.extents.x,0f,box.center.z+z*box.extents.z));
    if(!actualFloor.Raycast(new Ray(q+up*.20f,-up),out var hit,.37f)||Vector3.Dot(hit.normal,up)<.82f){reason="uneven/outside footprint";return false;}
  }
  if(!actualFloor.Raycast(new Ray(foot+up*.20f,-up),out var markerGround,.35f)){reason="hide marker has no floor";return false;}
  foot=markerGround.point+up*.018f;
  Vector3 center=mat.MultiplyPoint3x4(box.center);
  var size=box.extents+new Vector3(.06f,.06f,.06f);
  var angle=roomOrigin.rotation*Quaternion.Euler(0,yaw,0);
  Bounds aa=new Bounds(center,Vector3.zero);
  for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2)
   aa.Encapsulate(center+angle*Vector3.Scale(size,new Vector3(x,y,z)));
  Bounds hide=new Bounds(foot+up*.25f,new Vector3(.66f,.5f,.66f));
  foreach(var b in noDecorWorld)if(aa.Intersects(b)||hide.Intersects(b)){reason="authored exclusion";return false;}
  foreach(var c in Physics.OverlapBox(center,size,angle,~0,QueryTriggerInteraction.Collide))
   if(c!=actualFloor){reason="footprint collider "+c.name;return false;}
  foreach(var c in Physics.OverlapCapsule(foot+up*.34f,foot+up*.56f,.33f,~0,QueryTriggerInteraction.Collide))
   if(c!=actualFloor){reason="hide clearance collider "+c.name;return false;}
  Vector3 pos=mat.MultiplyPoint3x4(Vector3.zero);
  var inst=UnityEngine.Object.Instantiate(prefab,pos,angle,roomOrigin);
  var liveMarker=inst.transform.Find("HidePoint");liveMarker.position=foot;
  register(worldRoot,roomIndex,liveMarker);
  reason="mounted";
  return true;
 }
}
}



