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
[Serializable] public sealed class F1GladeLayout{public string key;public string dependencies;public F1GladeRow[] rows;}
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
  // Existing world hierarchy is stable for the lifetime of this floor, not globally static.
  if(world.Find("F1 Prepared Glades"))return true;
  var host=new GameObject("F1 Prepared Glades").transform;host.SetParent(world,false);
  foreach(var g in groups){
   var b=layout.Rooms[g.Key];var origin=new Vector3(b.center.x,layout.Origin.y,b.center.z);
   var p=UnityEngine.Object.Instantiate(roots[g.Key],origin,world.rotation,host);
   p.name=$"PreparedRoom_{g.Key:00}";
   foreach(Transform c in p.transform)register(world,g.Key,c.Find("HidePoint"));
  }
  return true;
 }
#if UNITY_EDITOR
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
  foreach(var trial in Candidates){
   int i=trial.room;var room=live.Rooms[i];var origin=new Vector3(room.center.x,live.Origin.y,room.center.z);
   var anchor=new GameObject("Temporary glade authoring anchor").transform;anchor.SetParent(world,false);anchor.position=origin;
   var exclusions=new List<Bounds>(protectedWorld);
   foreach(var m in live.Mouths)if(room.Contains(m.Center+Vector3.up*.03f)){
    exclusions.Add(new Bounds(m.Center+Vector3.up*.7f,new Vector3(3.2f,1.4f,3.2f)));
    // Keep an explicit 2.30m-wide unobstructed walk lane from center to every existing mouth.
    var delta=m.Center-origin;
    exclusions.Add(new Bounds((m.Center+origin)*.5f+Vector3.up*.7f,new Vector3(Mathf.Abs(delta.x)>.5f?Mathf.Abs(delta.x):2.30f,1.4f,Mathf.Abs(delta.z)>.5f?Mathf.Abs(delta.z):2.30f)));
   }
   if(live.TransitionForward.sqrMagnitude>.5f)exclusions.Add(new Bounds(live.TransitionEntrance+Vector3.up*.8f,new Vector3(4.3f,1.6f,4.3f)));
   exclusions.Add(new Bounds(origin+Vector3.up*.7f,new Vector3(2f,1.4f,2f)));
   int n=0;
   try{
    for(int j=0;j<trial.points.Length&&n<4;j++){
     var q=new Vector3(trial.points[j].x,.03f,trial.points[j].z);
     string mod="F1Glade_"+Modules[trial.points[j].module];var asset=Resources.Load<GameObject>(Resource+mod);
     if(!asset)throw new InvalidOperationException("Missing "+mod);
     var at=anchor.TransformPoint(q);
     var floor=Physics.RaycastAll(at+Vector3.up*.4f,Vector3.down,1.1f,~0,QueryTriggerInteraction.Ignore)
      .Where(h=>h.collider&&h.collider.name=="CaveStoneFloor"&&h.collider.transform.IsChildOf(world)).OrderBy(h=>h.distance).FirstOrDefault().collider;
     float yaw=trial.points[j].yaw;
     Transform marker=null;
     if(!F1AuthoredGladeMount.TryMount(world,anchor,i,asset,q,yaw,floor,exclusions.ToArray(),(_,__,m)=>marker=m,out var reason)){
      reports.Add($"{i}\t{j}\tREJECT\t{reason}");continue;
     }
     var inst=marker.parent;rows.Add(new F1GladeRow{room=i,module=mod,local=inst.localPosition,hideLocal=marker.localPosition,yaw=yaw});
     var rb=inst.GetComponent<MeshRenderer>().bounds;rb.Expand(.18f);exclusions.Add(rb);
     exclusions.Add(new Bounds(marker.position+Vector3.up*.25f,new Vector3(.66f,.5f,.66f)));
     reports.Add($"{i}\t{j}\tACCEPT\t{mod}\t{inst.localPosition}\t{yaw}");n++;
     // The capture specimen is temporary, never registered with real monster AI.
     UnityEngine.Object.DestroyImmediate(inst.gameObject);
    }
   }finally{UnityEngine.Object.DestroyImmediate(anchor.gameObject);}
   if(n<3)reports.Add($"ROOM {i} FAIL count={n}");
  }
  string text=string.Join("\n",reports);File.WriteAllText(jsonPath+".validation.tsv",text);
  if(Candidates.Any(x=>rows.Count(r=>r.room==x.room)<3))throw new InvalidOperationException("Glade validation failed; see report. Prior assets untouched.");
  File.WriteAllText(jsonPath,JsonUtility.ToJson(new F1GladeLayout{key=Key(live),dependencies=decorFingerprint,rows=rows.ToArray()},true));return text;
 }
 // Run outside Play after the exact report has been reviewed. No source room or mesh editing.
 public static void BakeCaptured(string jsonPath,string expectedDecorFingerprint){
  if(Application.isPlaying)throw new InvalidOperationException("Bake after Play ends");
  var data=JsonUtility.FromJson<F1GladeLayout>(File.ReadAllText(jsonPath));
  if(data==null||data.dependencies!=expectedDecorFingerprint||data.rows==null||data.rows.Length<12)throw new InvalidOperationException("Stale/unaccepted capture.");
  foreach(var g in data.rows.GroupBy(r=>r.room)){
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
  File.WriteAllText(Folder+"PreparedGladeLayout.json",JsonUtility.ToJson(data,true));AssetDatabase.ImportAsset(Folder+"PreparedGladeLayout.json",ImportAssetOptions.ForceSynchronousImport);
  AssetDatabase.SaveAssets();
 }
#endif
}
}

