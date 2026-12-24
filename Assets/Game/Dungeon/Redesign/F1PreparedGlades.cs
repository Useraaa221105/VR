using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
using System.IO;
using System.Globalization;
#endif
namespace Podz {
[Serializable] public sealed class F1GladeRow{public int room;public string module;public Vector3 local;public Vector3 hideLocal;public float yaw;}
[Serializable] public sealed class F1FernShelterRow{
 public int room;public Vector3 local;public Vector3 sourceLocal;public float scale;
 public int seed;public int lowerOccluded;public int upperClear;
}
[Serializable] public sealed class F1GladeLayout{
 public string key;public string dependencies;public F1GladeRow[] rows;public F1FernShelterRow[] vegetation;
}
public static class F1PreparedGlades {
 const string Resource="DungeonRedesign/F1PassageKit/Glades/";
 static string Num(float f)=>Mathf.RoundToInt(f*1000f).ToString(System.Globalization.CultureInfo.InvariantCulture);
 internal static string Key(FloorLayout l) {
  if(l==null||l.Rooms.Count!=8||l.Mouths.Count!=14)return null;
  var s=new System.Text.StringBuilder("F1-glades-v2-pocket");
  for(int i=0;i<8;i++){
   var b=l.Rooms[i];var c=b.center-l.Origin;int m=0;
   foreach(var p in l.Mouths) {
    var q=p.Center-b.center;q.y=0f;
    if(Mathf.Abs(q.x)>b.extents.x+.06f||Mathf.Abs(q.z)>b.extents.z+.06f)continue;
    var n=p.Outward;
    if(Mathf.Abs(q.x*n.x+q.z*n.z)-(Mathf.Abs(n.x)>.5f?b.extents.x:b.extents.z)<-.06f)continue;
    m|=n.z>.5f?1:n.x>.5f?2:n.z<-.5f?4:8;
   }
   s.Append('|').Append(i).Append(':').Append(Num(c.x)).Append(',').Append(Num(c.z)).Append(':').Append(Num(b.size.x)).Append(',').Append(Num(b.size.z)).Append(':').Append(m);
  }
  return s.ToString();
 }
 static bool MatchVegetationRoot(GameObject p,F1FernShelterRow[] rows){
  if(!p||rows==null||p.transform.childCount!=rows.Length||rows.Length<1||rows.Length>2||
     p.GetComponentsInChildren<Component>(true).Any(c=>!(c is Transform)))return false;
  for(int j=0;j<rows.Length;j++){
   var c=p.transform.GetChild(j);var r=rows[j];var m=c.Find("HidePoint");
   if(c.name!=$"VegetationShelter_{j:00}"||!m||c.childCount!=1||m.childCount!=0||
      (c.localPosition-r.local).sqrMagnitude>.000001f||m.localPosition.sqrMagnitude>.000001f||
      c.localRotation!=Quaternion.identity||c.localScale!=Vector3.one||
      r.lowerOccluded<2||r.upperClear<4||r.scale<.58f)return false;
  }
  return true;
 }
 public static bool Mount(Transform world,FloorLayout layout,Action<Transform,int,Transform> register,string preparedDecorFingerprint) {
  if(!world||layout==null||register==null||string.IsNullOrEmpty(preparedDecorFingerprint))return false;
  var key=Key(layout);var meta=Resources.Load<TextAsset>(Resource+"PreparedGladeLayout");
  if(key==null||!meta)return false;
  var baked=JsonUtility.FromJson<F1GladeLayout>(meta.text);
  if(baked==null||key!=baked.key||preparedDecorFingerprint!=baked.dependencies||baked.rows==null||baked.rows.Length==0)return false;
  // Validate ALL stable assets BEFORE mounting any. No collision/monster/reroll condition at runtime.
  var groups=baked.rows.GroupBy(r=>r.room).ToArray();
  var roots=new Dictionary<int,GameObject>();
  foreach(var g in groups){
   if(g.Key<0||g.Key>=8||g.Count()<3||g.Count()>6)return false;
   var p=Resources.Load<GameObject>(Resource+$"PreparedRoom_{g.Key:00}");
   if(!p||p.transform.childCount!=g.Count()||p.GetComponentInChildren<Collider>(true))return false;
   int k=0;foreach(Transform c in p.transform){var row=g.ElementAt(k++);var mark=c.Find("HidePoint");if(!mark||(c.localPosition-row.local).sqrMagnitude>.000001f||(mark.localPosition-row.hideLocal).sqrMagnitude>.000001f||Quaternion.Angle(c.localRotation,Quaternion.Euler(0,row.yaw,0))>.01f)return false;}
   roots.Add(g.Key,p);
  }
  var fernGroups=(baked.vegetation??Array.Empty<F1FernShelterRow>()).GroupBy(r=>r.room).ToArray();
  var fernRoots=new Dictionary<int,GameObject>();
  foreach(var g in fernGroups){
   if(g.Key<0||g.Key>=8)return false;
   var p=Resources.Load<GameObject>(Resource+$"PreparedVegetationRoom_{g.Key:00}");
   if(!MatchVegetationRoot(p,g.ToArray()))return false;
   fernRoots.Add(g.Key,p);
  }
  // Existing world hierarchy is stable for the lifetime of this floor, not globally static.
  if(world.Find("F1 Prepared Glades"))return true;
  var host=new GameObject("F1 Prepared Glades").transform;host.SetParent(world,false);
  foreach(var g in groups){
   var b=layout.Rooms[g.Key];var origin=new Vector3(b.center.x,layout.Origin.y,b.center.z);
   var p=UnityEngine.Object.Instantiate(roots[g.Key],origin,world.rotation,host);
   p.name=$"PreparedRoom_{g.Key:00}";
   foreach(Transform c in p.transform)register(world,g.Key,c.Find("HidePoint"));
  }
  foreach(var g in fernGroups){
   var b=layout.Rooms[g.Key];var origin=new Vector3(b.center.x,layout.Origin.y,b.center.z);
   var p=UnityEngine.Object.Instantiate(fernRoots[g.Key],origin,world.rotation,host);
   p.name=$"PreparedVegetationRoom_{g.Key:00}";
   foreach(Transform c in p.transform)register(world,g.Key,c.Find("HidePoint"));
  }
  return true;
 }
#if UNITY_EDITOR
 sealed class FernSample{public Vector3 foot;public float scale;public int seed;public Vector3[] triangles;}
 static Transform fernWorld;
 static readonly List<FernSample> FernSamples=new List<FernSample>();
 internal static void BeginFernCapture(Transform world){FernSamples.Clear();fernWorld=world;}
 internal static void RecordFern(Transform world,Vector3 foot,float scale,int seed,List<Vector3> triangles){
  if(world!=fernWorld||!world||triangles==null||triangles.Count<3||triangles.Count%3!=0||scale<.58f)return;
  FernSamples.Add(new FernSample{foot=world.TransformPoint(foot),scale=scale,seed=seed,
   triangles=triangles.Select(x=>world.TransformPoint(x)).ToArray()});
 }
 // Two-sided analytic triangle intersections; the existing leaflets are thin
 // decor. No new collider just to test whether those actual leaves hide the body.
 static bool LeafRay(Vector3 a,Vector3 d,float distance,Vector3[] tris){
  for(int i=0;i<tris.Length;i+=3){
   Vector3 e1=tris[i+1]-tris[i], e2=tris[i+2]-tris[i], p=Vector3.Cross(d,e2);
   float det=Vector3.Dot(e1,p);if(Mathf.Abs(det)<.0000001f)continue;
   float inv=1f/det;Vector3 v=a-tris[i];float u=Vector3.Dot(v,p)*inv;if(u<0f||u>1f)continue;
   Vector3 q=Vector3.Cross(v,e1);float b=Vector3.Dot(d,q)*inv;if(b<0f||u+b>1f)continue;
   float t=Vector3.Dot(e2,q)*inv;if(t>.015f&&t<distance)return true;
  }
  return false;
 }
 static F1FernShelterRow[] CaptureVegetation(Transform world,FloorLayout live,Bounds[] protectedWorld,Bounds[] gladeBounds,List<string> reports){
  if(world!=fernWorld)throw new InvalidOperationException("Fern capture did not see the authored room geometry");
  var results=new List<F1FernShelterRow>();var used=new List<Bounds>();
  var viable=new List<(F1FernShelterRow row,Bounds clear,float score)>();
  foreach(var sample in FernSamples){
   int room=-1;
   for(int i=0;i<live.Rooms.Count;i++){
    var b=live.Rooms[i];var q=sample.foot-b.center;
    if(Mathf.Abs(q.x)<b.extents.x-.45f&&Mathf.Abs(q.z)<b.extents.z-.45f){room=i;break;}
   }
   if(room<0)continue;
   var rb=live.Rooms[room];var origin=new Vector3(rb.center.x,live.Origin.y,rb.center.z);
   var excluded=new List<Bounds>(protectedWorld);excluded.AddRange(gladeBounds);
   foreach(var m in live.Mouths)if(rb.Contains(m.Center+Vector3.up*.03f)){
    excluded.Add(new Bounds(m.Center+Vector3.up*.7f,new Vector3(3.2f,1.4f,3.2f)));
    var delta=m.Center-origin;
    excluded.Add(new Bounds((m.Center+origin)*.5f+Vector3.up*.7f,new Vector3(Mathf.Abs(delta.x)>.5f?Mathf.Abs(delta.x):2.30f,1.4f,Mathf.Abs(delta.z)>.5f?Mathf.Abs(delta.z):2.30f)));
   }
   excluded.Add(new Bounds(origin+Vector3.up*.7f,new Vector3(2f,1.4f,2f)));
   if(live.TransitionForward.sqrMagnitude>.5f)excluded.Add(new Bounds(live.TransitionEntrance+Vector3.up*.8f,new Vector3(4.3f,1.6f,4.3f)));
   int accepted=0;
   // At most .12m from a verified living fern root. Check its actual rendered
   // triangles, then independently check player/monster physics and room paths.
   for(int j=0;j<9;j++){
    Vector3 q=sample.foot+(j==0?Vector3.zero:Quaternion.Euler(0,45f*(j-1),0)*Vector3.forward*.12f);
    var hit=Physics.RaycastAll(q+Vector3.up*.34f,Vector3.down,.70f,~0,QueryTriggerInteraction.Ignore)
      .Where(h=>h.collider&&h.collider.name=="CaveStoneFloor"&&h.collider.transform.IsChildOf(world)).OrderBy(h=>h.distance).FirstOrDefault();
    var floor=hit.collider;if(!floor||Mathf.Abs(hit.point.y-sample.foot.y)>.07f||Vector3.Dot(hit.normal,Vector3.up)<.82f)continue;
    var foot=hit.point+Vector3.up*.018f;
    bool ground=true;
    for(int k=0;k<8;k++){
     var at=foot+Quaternion.Euler(0,k*45f,0)*Vector3.forward*.33f;
     if(!floor.Raycast(new Ray(at+Vector3.up*.20f,Vector3.down),out var f,.37f)||Vector3.Dot(f.normal,Vector3.up)<.82f||Mathf.Abs(f.point.y-hit.point.y)>.06f){ground=false;break;}
    }
    var clear=new Bounds(foot+Vector3.up*.25f,new Vector3(.66f,.50f,.66f));
    if(!ground||excluded.Any(b=>b.Intersects(clear))||
       Physics.OverlapCapsule(foot+Vector3.up*.34f,foot+Vector3.up*.56f,.33f,~0,QueryTriggerInteraction.Collide).Any(c=>c!=floor))continue;
    int lower=0,upper=0;
    for(int k=0;k<8;k++){
     var dir=Quaternion.Euler(0,k*45f,0)*Vector3.forward;
     if(LeafRay(foot+Vector3.up*.08f,dir,.64f,sample.triangles))lower++;
     if(!LeafRay(foot+Vector3.up*.245f,dir,.64f,sample.triangles))upper++;
    }
    if(lower<2||upper<4||LeafRay(foot+Vector3.up*.55f,Vector3.down,.30f,sample.triangles))continue;
    viable.Add((new F1FernShelterRow{room=room,local=foot-origin,sourceLocal=sample.foot-origin,scale=sample.scale,seed=sample.seed,lowerOccluded=lower,upperClear=upper},clear,lower*2f+upper*.25f+sample.scale-.1f*j));
    accepted++;
   }
   reports.Add($"FERN_CANDIDATE	{room}	{sample.seed}	{sample.scale:F3}	{sample.foot}	{accepted}/9");
  }
  foreach(var choice in viable.OrderByDescending(c=>c.score).ThenBy(c=>c.row.room).ThenBy(c=>c.row.seed)){
   var r=choice.row;
   if(results.Count(x=>x.room==r.room)>=2||used.Any(b=>b.Intersects(choice.clear)))continue;
   results.Add(r);var b=choice.clear;b.Expand(.18f);used.Add(b);
   reports.Add($"FERN_ACCEPT	{r.room}	{r.seed}	{r.local}	actual leaf lower={r.lowerOccluded}/8 upper clear={r.upperClear}/8");
  }
  reports.Add($"FERN_RESULT	actual source samples={FernSamples.Count}	verified markers={results.Count}");
  FernSamples.Clear();fernWorld=null;
  return results.OrderBy(x=>x.room).ToArray();
 }
 const string Folder="Assets/Game/Dungeon/Redesign/Resources/DungeonRedesign/F1PassageKit/Glades/";
 // Authoring-only: fixed explicit coordinates, order is the artistic priority.
 // If fewer than three fit, report failed and DO NOT replace the existing layout/assets.
 static readonly (int room,(float x,float z,int module,float yaw)[] points)[] Candidates={
 (1,new (float x,float z,int module,float yaw)[]{(-4.3f,-3.25f,1,31f),(-4.75f,3.25f,0,90f),(4.75f,3f,2,90f),(-2.25f,0.75f,3,90f),(4.75f,4.25f,0,90f),(-4.75f,2f,0,90f),(-4.75f,4.5f,0,0f),(2.75f,4.5f,0,0f),(-3.5f,0.5f,0,90f)}),
 (2,new (float x,float z,int module,float yaw)[]{(-3.7f,-4.15f,2,62f),(4.75f,-4f,0,90f),(4.75f,-0.5f,1,90f),(-0.75f,-4.5f,3,0f),(4.75f,-2.75f,0,90f),(2.75f,-0.25f,0,0f),(4.25f,-1.75f,0,90f),(-0.5f,-3.25f,0,90f),(5f,0.75f,0,90f),(5f,2f,0,90f),(5f,3.25f,0,90f),(5f,4.5f,0,90f)}),
 (3,new (float x,float z,int module,float yaw)[]{(-0.45f,3.8f,4,160f),(3.25f,0f,0,0f),(-3f,0f,1,90f),(-5.25f,3.5f,2,90f),(4.5f,0f,0,0f),(-5.25f,1.5f,0,90f),(5.25f,-4f,0,90f),(5.25f,-2.75f,0,90f),(5.25f,-1.5f,0,90f),(5.25f,1f,0,90f),(5.25f,2.25f,0,90f),(5.25f,3.5f,0,90f)}),
 (5,new (float x,float z,int module,float yaw)[]{(-4.1f,-0.3f,1,222f),(0f,4.25f,0,90f),(-4f,-4.75f,2,0f),(-4f,4.75f,3,0f),(-2.75f,4.75f,0,0f),(-1.5f,4.75f,0,0f),(1f,4.75f,0,0f),(2.25f,4.75f,0,0f),(3f,-4.75f,0,0f),(3.5f,4.75f,0,0f),(4.25f,-4.75f,0,0f),(-2.75f,-4.75f,0,90f)})
 };
 static readonly string[] Modules={"Pathside","Split","Pocket","Ring","Thicket"};
 // Root supplies the verified protected geometry bounds and prepared decor identity from its capture.
 // Static AABBs are deliberately conservative; dynamic actors excluded from this authoring snapshot
 // still get live marker selection checks, rather than conditioning the existence of the glade.
 public static string Capture(Transform world,FloorLayout live,int seed,string decorFingerprint,Bounds[] protectedWorld,string jsonPath) {
  if(!Application.isPlaying||!SaveSystem.VrLabProfileExpected||!SaveSystem.VrLabProfileActive||!world||string.IsNullOrEmpty(decorFingerprint)||protectedWorld==null||protectedWorld.Length==0)throw new InvalidOperationException("Capture requires armed isolated live fixture and verified exclusions.");
  var savePath=SaveSystem.VrLabIsolatedSavePath;
  string safeRoot=Path.GetFullPath(Path.Combine(Application.temporaryCachePath,"podz-vr-lab"))+Path.DirectorySeparatorChar;
  if(string.IsNullOrEmpty(savePath)||!Path.GetFullPath(savePath).StartsWith(safeRoot,StringComparison.OrdinalIgnoreCase))
    throw new InvalidOperationException("Capture aborted: isolated save path not verified.");
  var p=DungeonSourcePlan.Read(1,seed);
  if(p.Rooms.Count!=8||live.Rooms.Count!=8||Key(live)==null)throw new InvalidOperationException("Unexpected F1 plan");
  for(int i=0;i<8;i++)if((p.Rooms[i].center-(live.Rooms[i].center-live.Origin)).sqrMagnitude>.0001f||(p.Rooms[i].size-live.Rooms[i].size).sqrMagnitude>.0001f)throw new InvalidOperationException("Plan mismatch "+i);
  Physics.SyncTransforms();
  var rows=new List<F1GladeRow>();var reports=new List<string>();
  var priorAsset=Resources.Load<TextAsset>(Resource+"PreparedGladeLayout");
  var prior=priorAsset?JsonUtility.FromJson<F1GladeLayout>(priorAsset.text):null;
  if(prior==null||prior.key!=Key(live)||prior.rows==null||prior.rows.Length!=16)
   throw new InvalidOperationException("Preserve approved 16 glades: exact existing manifest unavailable");
  var gladeBounds=new List<Bounds>();
  foreach(var group in prior.rows.GroupBy(x=>x.room)){
   int i=group.Key;var room=live.Rooms[i];var origin=new Vector3(room.center.x,live.Origin.y,room.center.z);
   var anchor=new GameObject("Temporary glade authoring anchor").transform;anchor.SetParent(world,false);anchor.position=origin;
   var exclusions=new List<Bounds>(protectedWorld);
   foreach(var m in live.Mouths)if(room.Contains(m.Center+Vector3.up*.03f)){
    exclusions.Add(new Bounds(m.Center+Vector3.up*.7f,new Vector3(3.2f,1.4f,3.2f)));
    var delta=m.Center-origin;
    exclusions.Add(new Bounds((m.Center+origin)*.5f+Vector3.up*.7f,new Vector3(Mathf.Abs(delta.x)>.5f?Mathf.Abs(delta.x):2.30f,1.4f,Mathf.Abs(delta.z)>.5f?Mathf.Abs(delta.z):2.30f)));
   }
   if(live.TransitionForward.sqrMagnitude>.5f)exclusions.Add(new Bounds(live.TransitionEntrance+Vector3.up*.8f,new Vector3(4.3f,1.6f,4.3f)));
   exclusions.Add(new Bounds(origin+Vector3.up*.7f,new Vector3(2f,1.4f,2f)));
   exclusions.AddRange(gladeBounds);
   try{
    foreach(var row in group){
     var asset=Resources.Load<GameObject>(Resource+row.module);if(!asset)throw new InvalidOperationException("Missing "+row.module);
     var q=row.local+Vector3.up*.03f;
     var at=anchor.TransformPoint(q);
     var floor=Physics.RaycastAll(at+Vector3.up*.4f,Vector3.down,1.1f,~0,QueryTriggerInteraction.Ignore)
      .Where(h=>h.collider&&h.collider.name=="CaveStoneFloor"&&h.collider.transform.IsChildOf(world)).OrderBy(h=>h.distance).FirstOrDefault().collider;
     Transform marker=null;
     if(!F1AuthoredGladeMount.TryMount(world,anchor,i,asset,q,row.yaw,floor,exclusions.ToArray(),(_,__,m)=>marker=m,out var reason))
      throw new InvalidOperationException($"Approved glade {i}/{row.module}/{row.local} no longer clears: {reason}");
     var inst=marker.parent;
     try{
      if((inst.localPosition-row.local).sqrMagnitude>.000001f||(marker.localPosition-row.hideLocal).sqrMagnitude>.000001f)
       throw new InvalidOperationException("Approved glade anchor changed");
      rows.Add(row);
      var rb=inst.GetComponent<MeshRenderer>().bounds;rb.Expand(.18f);exclusions.Add(rb);gladeBounds.Add(rb);
      var hide=new Bounds(marker.position+Vector3.up*.25f,new Vector3(.66f,.5f,.66f));exclusions.Add(hide);gladeBounds.Add(hide);
      reports.Add($"{i}\tACCEPT_PRIOR\t{row.module}\t{row.local}\t{row.yaw}");
     }finally{UnityEngine.Object.DestroyImmediate(inst.gameObject);}
    }
   }finally{UnityEngine.Object.DestroyImmediate(anchor.gameObject);}
  }
  var vegetation=CaptureVegetation(world,live,protectedWorld,gladeBounds.ToArray(),reports);
  string text=string.Join("\n",reports);File.WriteAllText(jsonPath+".validation.tsv",text);
  if(rows.Count!=16||!rows.SequenceEqual(prior.rows))throw new InvalidOperationException("Glade validation failed; see report. Prior assets untouched.");
  File.WriteAllText(jsonPath,JsonUtility.ToJson(new F1GladeLayout{key=Key(live),dependencies=decorFingerprint,rows=rows.ToArray(),vegetation=vegetation},true));return text;
 }
 // Run outside Play after the exact report has been reviewed. No source room or mesh editing.
 public static void BakeCaptured(string jsonPath,string expectedDecorFingerprint){
  if(Application.isPlaying)throw new InvalidOperationException("Bake after Play ends");
  var data=JsonUtility.FromJson<F1GladeLayout>(File.ReadAllText(jsonPath));
  if(data==null||data.dependencies!=expectedDecorFingerprint||data.rows==null||data.rows.Length<12)throw new InvalidOperationException("Stale/unaccepted capture.");
  // Existing approved glade root prefabs are serialized unchanged whenever
  // anchors and names already match. Preserve prefab local IDs in that case.
  foreach(var g in data.rows.GroupBy(r=>r.room)){
   var existing=AssetDatabase.LoadAssetAtPath<GameObject>(Folder+$"PreparedRoom_{g.Key:00}.prefab");
   var gr=g.ToArray();
   if(existing&&existing.transform.childCount==gr.Length&&Enumerable.Range(0,gr.Length).All(i=>{
    var c=existing.transform.GetChild(i);var r=gr[i];var h=c.Find("HidePoint");
    return h&&c.name==r.module&&(c.localPosition-r.local).sqrMagnitude<.000001f&&
      (h.localPosition-r.hideLocal).sqrMagnitude<.000001f&&Quaternion.Angle(c.localRotation,Quaternion.Euler(0,r.yaw,0))<.01f;
   }))continue;
   var root=new GameObject($"PreparedRoom_{g.Key:00}");
   try{
    foreach(var r in g){
     var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Folder+r.module+".prefab");
     if(!prefab)throw new InvalidOperationException("Missing "+r.module);
     var inst=PrefabUtility.InstantiatePrefab(prefab,root.transform) as GameObject;
     if(!inst)throw new InvalidOperationException("Prefab instance failed");
     inst.transform.localPosition=r.local;inst.transform.localRotation=Quaternion.Euler(0,r.yaw,0);inst.transform.Find("HidePoint").localPosition=r.hideLocal;
    }
    if(!PrefabUtility.SaveAsPrefabAsset(root,Folder+root.name+".prefab"))throw new InvalidOperationException("Save failed");
   }finally{UnityEngine.Object.DestroyImmediate(root);}
  }
  foreach(var g in (data.vegetation??Array.Empty<F1FernShelterRow>()).GroupBy(r=>r.room)){
   string name=$"PreparedVegetationRoom_{g.Key:00}";var gr=g.ToArray();
   var existing=AssetDatabase.LoadAssetAtPath<GameObject>(Folder+name+".prefab");
   if(MatchVegetationRoot(existing,gr))continue;
   var root=new GameObject(name);
   try{
    for(int i=0;i<gr.Length;i++){
     var shelter=new GameObject($"VegetationShelter_{i:00}").transform;shelter.SetParent(root.transform,false);shelter.localPosition=gr[i].local;
     var hide=new GameObject("HidePoint").transform;hide.SetParent(shelter,false);
    }
    if(!MatchVegetationRoot(root,gr)||!PrefabUtility.SaveAsPrefabAsset(root,Folder+name+".prefab"))throw new InvalidOperationException("Failed saving verified fern markers "+name);
   }finally{UnityEngine.Object.DestroyImmediate(root);}
  }
  File.WriteAllText(Folder+"PreparedGladeLayout.json",JsonUtility.ToJson(data,true));AssetDatabase.ImportAsset(Folder+"PreparedGladeLayout.json",ImportAssetOptions.ForceSynchronousImport);
  AssetDatabase.SaveAssets();
 }
#endif
}
}

