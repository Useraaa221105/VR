using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
namespace Podz.EditorTools {
internal static class F1AuthoredMushroomGlades {
 const string Kit="Assets/Game/Dungeon/Redesign/Resources/DungeonRedesign/F1PassageKit/";
 const string Out=Kit+"Glades/";
 const string Monster="Assets/Game/Dungeon/Floor01_UpperCaves/Monsters/Mushroom/Mushroom_Generated/Mushroom.prefab";
 // Count, silhouette width, preferred density. Seedless, repeatable, scale = metres.
 static readonly (int count,float diameter)[] Profiles={(6,1.30f),(8,1.48f),(11,1.67f),(14,1.85f),(19,2.0f)};
 static readonly string[] Names={"Pathside","Split","Pocket","Ring","Thicket"};
 // Each row: index, source dimensions, expected port mask, candidate room-local XZ anchors.
 // Coordinates are proposals, not spawn authority. Never mount an unvalidated row.
 internal static readonly (int room, int width, int length, int ports, Vector2[] anchors)[] Trials={
 (1,12,11,7,new[]{new Vector2(-4.3f,-3.25f),new Vector2(-4.5f,-.5f),new Vector2(-4.2f,2.65f)}),
 (2,13,12,9,new[]{new Vector2(-3.7f,-4.15f),new Vector2(.1f,-4.15f),new Vector2(3.9f,-3.75f),new Vector2(4.4f,1.35f)}),
 (3,13,11,4,new[]{new Vector2(-4.6f,2.95f),new Vector2(-.45f,3.8f),new Vector2(3.5f,3.45f)}),
 (5,11,12,6,new[]{new Vector2(-3.95f,-3.55f),new Vector2(-4.1f,-.3f),new Vector2(-3.95f,3.55f)})
 };
 sealed class Part {internal Mesh mesh;internal Matrix4x4 local;internal int sub;internal int cells;internal string name;internal Color32? tint;}
 [MenuItem("Podz/F1/Bake candidate mushroom glades (unmounted)")]
 internal static void Bake()=>Build(false);
 [MenuItem("Podz/F1/Recolor baked mushroom glades (geometry locked)")]
 internal static void RecolorBaked()=>Build(true);
 [MenuItem("Podz/F1/Resize baked mushroom glades (preserve anchors and assets)")]
 internal static void ResizeBaked()=>Build(false,true);
 static bool SameGeometry(Mesh a,Mesh b)=>a&&b&&a.vertexCount==b.vertexCount&&a.subMeshCount==b.subMeshCount&&a.indexFormat==b.indexFormat&&
   a.vertices.SequenceEqual(b.vertices)&&a.normals.SequenceEqual(b.normals)&&a.uv.SequenceEqual(b.uv)&&
   a.GetIndices(0).SequenceEqual(b.GetIndices(0))&&a.bounds.Equals(b.bounds);
 static void Build(bool recolorOnly,bool resizeOnly=false) {
  var material=AssetDatabase.LoadAssetAtPath<Material>(Kit+"PassageArt.mat");
  var source=AssetDatabase.LoadAssetAtPath<GameObject>(Monster);
  if(!material||!source) throw new InvalidOperationException("Current approved source missing.");
  // Explicit whitelist: only natural silhouette; never eyes/mouth/legs/AI components.
  var white=new HashSet<string>{"DomedCap","PaleGillUnderside","CreamSpot","Stem","PlumpPaleBody"};
  var mushroom=Parts(source,x=>white.Contains(x.name),x=>{
    var n=x.name;
    return n=="CreamSpot"?new Color32(222,198,150,117):
     n=="DomedCap"?new Color32(151,66,42,117):
     n=="PaleGillUnderside"?new Color32(193,149,104,117):new Color32(183,153,119,117);
  });
  if(!source.GetComponentsInChildren<MeshFilter>(true).Any(m=>m.name=="DomedCap")||
     !source.GetComponentsInChildren<MeshFilter>(true).Any(m=>m.name=="CreamSpot")||
     mushroom.Length==0) throw new InvalidOperationException("Authored mushroom silhouettes did not resolve.");
  // Preserve seven of the original placed spots, not generic dots or face parts.
  int spotCount=0;mushroom=mushroom.Where(part=>part.name!="CreamSpot"||spotCount++<7).ToArray();
  var boxes=BoundsOf(mushroom);
  if(boxes.size.y<.01f||Mathf.Max(boxes.size.x,boxes.size.z)<.01f)throw new InvalidOperationException("Invalid template bounds.");
  var under=new Dictionary<string,Part[]>();
  foreach(var k in new[]{"Fern","Moss"})
   for(int v=1;v<=3;v++) {
    string key=$"{k}_{v:00}";var art=AssetDatabase.LoadAssetAtPath<GameObject>(Kit+"Foliage/F1Plant_"+key+".prefab");
    if(!art)throw new InvalidOperationException("Missing foliage "+key);
    under[key]=Parts(art,_=>true,_=>null);
   }
  var baked=new Mesh[Profiles.Length];var prior=resizeOnly?new Mesh[Profiles.Length]:null;var cover=new Vector3[Profiles.Length];
  try {
   // Validate every mesh before writing any serialized file.
   for(int k=0;k<Profiles.Length;k++) {
    var p=Profiles[k];
    // Pick only existing young mushrooms close to compact live 0.165m cap / 0.266m body.
    // No geometry, placement, pocket, or size changes: variant indices only select vertex pigment.
    int darkCount=k<2?2:k<4?3:4;
    float Fit(int i){
     float desired=(i==0||i==p.count/2) ? .43f : i%5==1 ? .34f : i%5==2 ? .25f : .13f+.033f*((i+k)%4);
     float w=Mathf.Min(desired,(p.diameter*.5f-.33f-.035f)/1.415f);
     float h=w*(.94f+.30f*((i+2*k)%4));
     return Mathf.Abs(w-.17f)+.65f*Mathf.Abs(h-.24f);
    }
    var darkYoung=new HashSet<int>(Enumerable.Range(0,p.count).OrderBy(Fit).ThenBy(i=>i).Take(darkCount));
    int budget=k<2?3000:k==2?4500:k==3?5500:7000;
    for(int attempt=0;attempt<3;attempt++){
    foreach(var part in mushroom){part.cells=part.name=="DomedCap"?Mathf.Max(3,5-attempt):part.name=="PlumpPaleBody"?Mathf.Max(2,4-attempt):part.name=="CreamSpot"?1:Mathf.Max(2,3-attempt);}
    var batch=new Batch();var previous=resizeOnly?new Batch():null;
    for(int i=0;i<p.count;i++){
     // Clear pocket for the saved body radius .25 m: reserve .33 m
     // around the foot marker and a forward 60-degree entrance.
     // Crescents differ by two deterministic ring offsets; no random placement.
     const float clear=.33f;
     float az=34f+(292f*i/Mathf.Max(1,p.count-1))+((i%3)-1)*3.2f;
     float desired=(i==0||i==p.count/2) ? .43f : i%5==1 ? .34f : i%5==2 ? .25f : .13f+.033f*((i+k)%4);
     float w=Mathf.Min(desired,(p.diameter*.5f-clear-.035f)/1.415f);
     float radBound=w*.707107f;
     float inner=clear+radBound+.008f;
     float outer=p.diameter*.5f-radBound-.014f;
     if(outer<inner)throw new InvalidOperationException("Insufficient pocket width "+Names[k]);
     float rad=Mathf.Lerp(inner,outer,.70f+.26f*((i+k)%3)/2f);
     Vector3 at=Quaternion.Euler(0,az,0)*Vector3.forward*rad;
     // 475368c RHEnvironment.ReferenceGrotto.SpottedCap: .11-.24 m young,
     // .19-.29 m mature, cap radius .41-.59 times height. Keep the approved
     // live cap/spot silhouette but shrink around each existing rooted anchor.
     // The old layout radii above deliberately remain unchanged.
     float oldH=w*(.94f+.30f*((i+2*k)%4)), oldW=w;
     bool dark=darkYoung.Contains(i);
     float h=dark?Mathf.Min(oldH,.266f-.012f*((i+k)%3)):Mathf.Clamp(.025f+.54f*oldH,.11f,.29f);
     h=Mathf.Min(h,oldH);
     w=Mathf.Min(oldW,h*(dark?.83f:.86f+.075f*((i+k)%4)));
     Matrix4x4 Place(float width,float height){
      var scale=new Vector3(width/Mathf.Max(boxes.size.x,boxes.size.z),height/boxes.size.y,width/Mathf.Max(boxes.size.x,boxes.size.z));
      return Matrix4x4.TRS(at,Quaternion.Euler(0,az,0),scale)*Matrix4x4.Translate(-new Vector3(boxes.center.x,boxes.min.y,boxes.center.z));
     }
     if(h<.1099f||h>.2901f||w>oldW||h>oldH||
        rad-w*.707107f<clear||rad+w*.707107f>p.diameter*.5f)
       throw new InvalidOperationException("Mushroom size or pocket footprint invalid: "+Names[k]+"/"+i);
     float shade=i==0?1f:.90f+.034f*((i+k)%6);
     int pigment=dark?1+(i+k)%3:0;
     if(previous!=null)previous.Add(mushroom,Place(oldW,oldH),shade,pigment);
     batch.Add(mushroom,Place(w,h),shade,pigment);
     if(resizeOnly&&attempt==0)Debug.Log($"[Glade rooted scale] {Names[k]}/{i} {oldW:F3}x{oldH:F3} -> {w:F3}x{h:F3} m; anchor={at}; dark={dark}");
    }
    for(int i=0;i<3;i++){
     float az=56+62*i+5*k;
     var parts=under[$"{(i==0?"Fern":"Moss")}_{1+(i+k)%3:00}"];var bb=BoundsOf(parts);
     foreach(var part in parts)part.cells=i==0?Mathf.Max(7,11-attempt*2):Mathf.Max(3,6-attempt);
     const float clear=.33f;
     float largest=Mathf.Max(bb.size.x,bb.size.z);
     float footprint=Mathf.Min(i==0?.23f:.18f,(p.diameter*.5f-clear-.035f)/1.415f);
     float radBound=footprint*.707107f;
     float rad=p.diameter*.5f-radBound-.014f;
     if(rad-radBound<clear)throw new InvalidOperationException("Pocket obstructed by foliage");
     Vector3 at=Quaternion.Euler(0,az,0)*Vector3.forward*rad;
     var placed=Matrix4x4.TRS(at,Quaternion.Euler(0,az,0),Vector3.one*(footprint/Mathf.Max(.001f,largest)))*Matrix4x4.Translate(-new Vector3(bb.center.x,bb.min.y,bb.center.z));
     batch.Add(parts,placed,1f);if(previous!=null)previous.Add(parts,placed,1f);
    }
    baked[k]=batch.Result("F1Glade_"+Names[k]);
    var bounds=baked[k].bounds;float width=Mathf.Max(bounds.size.x,bounds.size.z);
    // Do not rescale: doing so would shrink the verified central clearance.
    if(width<.7f || width>2.001f)throw new InvalidOperationException($"Reject {Names[k]}: width={width:F2}");
    int triangles=(int)baked[k].GetIndexCount(0)/3;
    if(triangles<=budget){
     cover[k]=new Vector3(0f,.015f,0f);
     if(previous!=null)prior[k]=previous.Result(baked[k].name);
     break;
    }
    if(attempt==2)throw new InvalidOperationException($"Reject {Names[k]}: {triangles} tris > budget {budget} after reduction; no sphere fallback");
    UnityEngine.Object.DestroyImmediate(baked[k]);baked[k]=null;
    }
   }
   if(resizeOnly){
    // Both old and new authoring must match exactly except position, normals,
    // bounds. Verify every source prefab before touching any existing asset.
    var old=new Mesh[Profiles.Length];var ids=new (string guid,long local)[Profiles.Length];
    for(int k=0;k<Profiles.Length;k++){
     var n=baked[k];var o=prior[k];
     var m=AssetDatabase.LoadAssetAtPath<Mesh>(Out+n.name+".asset");old[k]=m;
     var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Out+n.name+".prefab");
     var marker=prefab?prefab.transform.Find("HidePoint"):null;
     if(!m||!prefab||!marker||!marker.localPosition.Equals(cover[k])||
        prefab.GetComponent<MeshFilter>()?.sharedMesh!=m||
        prefab.GetComponent<MeshRenderer>()?.sharedMaterial!=material||
        prefab.GetComponentsInChildren<Collider>(true).Length!=0||
        !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(m,out string g,out long id)||
        !(SameGeometry(m,o)||SameGeometry(m,n))||
        m.vertexCount!=n.vertexCount||m.subMeshCount!=n.subMeshCount||m.indexFormat!=n.indexFormat||
        !m.GetIndices(0).SequenceEqual(n.GetIndices(0))||
        !m.uv.SequenceEqual(n.uv)||!m.colors32.SequenceEqual(n.colors32))
      throw new InvalidOperationException("RESIZE BLOCKED: mesh/marker/topology or pigment mismatch "+n.name);
     ids[k]=(g,id);
     if(n.bounds.min.y<-.001f||n.bounds.max.y>Mathf.Max(.291f,o.bounds.max.y)||
        n.bounds.min.x<o.bounds.min.x-.001f||n.bounds.max.x>o.bounds.max.x+.001f||
        n.bounds.min.z<o.bounds.min.z-.001f||n.bounds.max.z>o.bounds.max.z+.001f)
      throw new InvalidOperationException("RESIZE BLOCKED: expanded rooted footprint "+n.name);
    }
    for(int k=0;k<Profiles.Length;k++){
     var m=old[k];var n=baked[k];
     m.vertices=n.vertices;m.normals=n.normals;m.bounds=n.bounds;EditorUtility.SetDirty(m);
     AssetDatabase.SaveAssetIfDirty(m);
     if(!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(m,out string g,out long id)||ids[k].guid!=g||ids[k].local!=id)
      throw new InvalidOperationException("RESIZE BLOCKED: changed local asset ID "+n.name);
     Debug.Log($"[Glade resized in place] {m.name} vertices={m.vertexCount} tris={m.GetIndexCount(0)/3} old={prior[k].bounds.size} new={m.bounds.size} id={g}/{id}");
    }
    return;
   }
   if(recolorOnly){
    // Strict parity with the already tested serialized mesh; all 5 must pass before any edit.
    var old=new Mesh[Profiles.Length]; 
    for(int k=0;k<Profiles.Length;k++){
     var n=baked[k];var m=AssetDatabase.LoadAssetAtPath<Mesh>(Out+n.name+".asset");old[k]=m;
     if(!m||m.vertexCount!=n.vertexCount||m.subMeshCount!=n.subMeshCount||m.indexFormat!=n.indexFormat||
        !m.vertices.SequenceEqual(n.vertices)||!m.normals.SequenceEqual(n.normals)||!m.uv.SequenceEqual(n.uv)||
        !m.GetIndices(0).SequenceEqual(n.GetIndices(0))||!m.bounds.Equals(n.bounds))
       throw new InvalidOperationException("RECOLOR BLOCKED: geometry mismatch "+n.name);
    }
    for(int k=0;k<Profiles.Length;k++){
     old[k].colors32=baked[k].colors32;EditorUtility.SetDirty(old[k]);
     Debug.Log("[Glade color only] "+old[k].name+" unchanged geometry; dark young="+(k<2?2:k<4?3:4));
    }
    AssetDatabase.SaveAssets();return;
   }
   if(!AssetDatabase.IsValidFolder(Out.TrimEnd('/')))AssetDatabase.CreateFolder(Kit.TrimEnd('/'),"Glades");
   for(int k=0;k<Profiles.Length;k++){
    var mesh=baked[k];string path=Out+mesh.name+".asset";
    var saved=AssetDatabase.LoadAssetAtPath<Mesh>(path);
    if(saved){EditorUtility.CopySerialized(mesh,saved);EditorUtility.SetDirty(saved);}
    else{AssetDatabase.CreateAsset(mesh,path);saved=mesh;baked[k]=null;}
    var go=new GameObject(saved.name);
    try {
     go.AddComponent<MeshFilter>().sharedMesh=saved;
     var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=material;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
     var mark=new GameObject("HidePoint");mark.transform.SetParent(go.transform,false);mark.transform.localPosition=cover[k];
     if(!PrefabUtility.SaveAsPrefabAsset(go,Out+go.name+".prefab")) throw new InvalidOperationException("Failed saving "+go.name);
     Debug.Log($"[F1 glade candidate] {go.name} count={Profiles[k].count} bounds={saved.bounds.size} tris={saved.GetIndexCount(0)/3} hide={cover[k]}");
    }finally{UnityEngine.Object.DestroyImmediate(go);}
   }
   AssetDatabase.SaveAssets();
  }finally{
   foreach(var m in baked)if(m)UnityEngine.Object.DestroyImmediate(m);
   if(prior!=null)foreach(var m in prior)if(m)UnityEngine.Object.DestroyImmediate(m);
  }
 }
 static Part[] Parts(GameObject asset,Func<MeshFilter,bool> allowed,Func<MeshFilter,Color32?> tint){
  var list=new List<Part>();
  foreach(var f in asset.GetComponentsInChildren<MeshFilter>(true)){
   if(!allowed(f)||!f.sharedMesh)continue;
   var mesh=f.sharedMesh;
   if(!mesh.isReadable)throw new InvalidOperationException("Non-readable source: "+f.name);
   for(int i=0;i<mesh.subMeshCount;i++){
    if(mesh.GetTopology(i)!=MeshTopology.Triangles)continue;
    list.Add(new Part{mesh=mesh,local=asset.transform.worldToLocalMatrix*f.transform.localToWorldMatrix,sub=i,name=f.name,cells=0,tint=tint(f)});
   }
  }
  return list.ToArray();
 }
 static Bounds BoundsOf(Part[] parts){
  if(parts.Length==0)throw new InvalidOperationException("Empty visual source");
  Bounds b=default;bool first=true;
  foreach(var p in parts)foreach(var v in p.mesh.vertices){
   var q=p.local.MultiplyPoint3x4(v);
   if(first){b=new Bounds(q,Vector3.zero);first=false;}else b.Encapsulate(q);
  }
  return b;
 }
 sealed class Batch{
  readonly List<Vector3> v=new List<Vector3>(), n=new List<Vector3>();
  readonly List<Vector2> uv=new List<Vector2>();
  readonly List<Color32> c=new List<Color32>();
  readonly List<int> t=new List<int>();
  internal void Add(Part[] pp, Matrix4x4 at,float shade,int dark=0){
   foreach(var p in pp){var m=at*p.local;var tr=m.inverse.transpose;bool flip=m.determinant<0;
    var sv=p.mesh.vertices;var sn=p.mesh.normals;var st=p.mesh.uv;var sc=p.mesh.colors32;
    var index=p.mesh.GetIndices(p.sub);var map=new Dictionary<int,int>();var clusters=new Dictionary<Vector3Int,int>();var bnd=p.mesh.bounds;
    int Q(float f,float min,float size)=>Mathf.RoundToInt((f-min)/Mathf.Max(size,.00001f)*p.cells);
    int V(int a){if(map.TryGetValue(a,out int b))return b;Vector3Int key=default;if(p.cells>0){var q=sv[a];key=new Vector3Int(Q(q.x,bnd.min.x,bnd.size.x),Q(q.y,bnd.min.y,bnd.size.y),Q(q.z,bnd.min.z,bnd.size.z));if(clusters.TryGetValue(key,out b)){map[a]=b;return b;}}b=v.Count;map[a]=b;if(p.cells>0)clusters[key]=b;
     v.Add(m.MultiplyPoint3x4(sv[a]));n.Add(sn.Length==sv.Length?tr.MultiplyVector(sn[a]).normalized:Vector3.up);
     uv.Add(st.Length==sv.Length?st[a]:Vector2.zero);
     var tint=p.tint??(sc.Length==sv.Length?sc[a]:new Color32(104,143,69,117));
     if(dark>0&&p.tint.HasValue){
      byte alpha=tint.a; int v=dark-1;
      if(p.name=="DomedCap")tint=new Color32((byte)(45+v*9),(byte)(25+v*6),(byte)(33+v*7),alpha);
      else if(p.name=="CreamSpot")tint=new Color32((byte)(93+v*8),(byte)(63+v*6),(byte)(71+v*7),alpha);
      else if(p.name=="PaleGillUnderside")tint=new Color32(111,82,70,alpha);
      else tint=new Color32(132,106,88,alpha);
     }
     c.Add(new Color32((byte)Mathf.Min(255,tint.r*shade),(byte)Mathf.Min(255,tint.g*shade),(byte)Mathf.Min(255,tint.b*shade),tint.a));return b;}
    var faces=new HashSet<(int,int,int)>(); for(int i=0;i<index.Length;i+=3){int a=V(index[i]),b=V(index[i+(flip?2:1)]),c=V(index[i+(flip?1:2)]);if(a==b||b==c||c==a)continue;int lo=Math.Min(a,Math.Min(b,c)),hi=Math.Max(a,Math.Max(b,c));if(!faces.Add((lo,a+b+c-lo-hi,hi)))continue;t.Add(a);t.Add(b);t.Add(c);}
   }
  }
  internal Mesh Result(string name){
   var m=new Mesh{name=name,indexFormat=v.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};
   m.SetVertices(v);m.SetNormals(n);m.SetUVs(0,uv);m.SetColors(c);m.SetTriangles(t,0);m.RecalculateBounds();return m;
  }
 }
}
}

