using System;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
#endif
namespace Podz {
internal static class F1PassageModels {
 const string Resource="DungeonRedesign/F1PassageKit";
 static readonly float[] Lengths={6.16f,3.66f,4.66f,4.16f,6.66f,5.16f,6.16f};
 internal static GameObject PlaceBridge(Transform parent,int passage,Vector3 pos,Quaternion rot)=>Place(parent,"Bridges/Bridge_"+passage,pos,rot);
 internal static GameObject PlaceArch(Transform parent,int variant,Vector3 pos,Quaternion rot)=>Place(parent,"Arches/Arch_"+variant,pos,rot);
 static GameObject Place(Transform parent,string key,Vector3 pos,Quaternion rot){
  var go=F1PassagePreparedLayout.TryInstantiate(parent,key);
  bool prepared=go!=null;
  if(!prepared){
   var asset=Resources.Load<GameObject>(Resource+"/"+key);if(asset==null)return null;
   go=UnityEngine.Object.Instantiate(asset,parent,false);go.name=asset.name;
  }
  go.transform.SetLocalPositionAndRotation(pos,rot);go.transform.localScale=Vector3.one;
  if(!prepared)CombinePassageArt(go);
  var a=new Vector4[4];int k=0;
  foreach(var t in go.GetComponentsInChildren<Transform>(true)){
   if(k==4)break;if(!t.name.StartsWith("Lantern_")||!int.TryParse(t.name.Substring(8),out int v))continue;
   var p=t.TransformPoint(F1PassageLantern.LightAnchor(v));a[k++]=new Vector4(p.x,p.y,p.z,1.25f);
  }
  var mpb=new MaterialPropertyBlock();
  foreach(var r in go.GetComponentsInChildren<MeshRenderer>(true)){
   r.GetPropertyBlock(mpb);mpb.SetVector("_LampA",a[0]);mpb.SetVector("_LampB",a[1]);mpb.SetVector("_LampC",a[2]);mpb.SetVector("_LampD",a[3]);r.SetPropertyBlock(mpb);
  }
  return go;
 }
 static void CombinePassageArt(GameObject root) {
  if(!Application.isPlaying)return;
  var owner=root.GetComponentInParent<RedesignView>();if(owner==null)return;
  var parts=new System.Collections.Generic.List<MeshFilter>();
  Material material=null;
  foreach(var f in root.GetComponentsInChildren<MeshFilter>(false)){
   var r=f.GetComponent<MeshRenderer>();var mesh=f.sharedMesh;
   if(r==null||mesh==null||mesh.subMeshCount!=1||r.sharedMaterial==null||r.sharedMaterial.shader.name!="Podz/F1 Passage Art")continue;
   if(material==null)material=r.sharedMaterial;
   if(r.sharedMaterial==material)parts.Add(f);
  }
  if(parts.Count<2)return;
  var ci=new CombineInstance[parts.Count];
  for(int i=0;i<parts.Count;i++){ci[i].mesh=parts[i].sharedMesh;ci[i].subMeshIndex=0;ci[i].transform=root.transform.worldToLocalMatrix*parts[i].transform.localToWorldMatrix;}
  var combined=new Mesh{name=root.name+" combined opaque",indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
  try{combined.CombineMeshes(ci,true,true,false);}catch(Exception ex){UnityEngine.Debug.LogWarning("[F1 passage batch] "+ex.Message);UnityEngine.Object.Destroy(combined);return;}
  if(combined.vertexCount==0){UnityEngine.Object.Destroy(combined);return;}
  var g=new GameObject("F1 Passage combined opaque");g.transform.SetParent(root.transform,false);
  g.AddComponent<MeshFilter>().sharedMesh=combined;var mr=g.AddComponent<MeshRenderer>();mr.sharedMaterial=material;mr.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;mr.receiveShadows=true;
  owner.Meshes.Add(combined);foreach(var part in parts)part.sharedMesh=null;
 }

#if UNITY_EDITOR
 const string Dir="Assets/Game/Dungeon/Redesign/Resources/"+Resource;
 static void Ensure(string path){if(AssetDatabase.IsValidFolder(path))return;var i=path.LastIndexOf('/');Ensure(path.Substring(0,i));AssetDatabase.CreateFolder(path.Substring(0,i),path.Substring(i+1));}
 static Material Mat(string name,string shader){
  var path=Dir+"/"+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);if(m==null){var s=Shader.Find(shader);if(s==null)throw new Exception(shader);m=new Material(s){name=name};AssetDatabase.CreateAsset(m,path);}return m;
 }
 static void SetTex(Material m,string name,string path){var t=Resources.Load<Texture2D>("DungeonRedesign/ReferenceGrotto/"+path);if(t!=null)m.SetTexture(name,t);}
 public static string BakeAll(){
  Ensure(Dir+"/Bridges");Ensure(Dir+"/Arches");
  var m=Mat("PassageArt","Podz/F1 Passage Art");Mat("PassageGlass","Podz/F1 Passage Glass");
  SetTex(m,"_Stone","wall_albedo");SetTex(m,"_Moss","rock_albedo");SetTex(m,"_Normal","wall_normal");SetTex(m,"_ARM","wall_arm");
  var texPath=Dir+"/LeafPattern.asset";var leaf=AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
  if(leaf==null){leaf=new Texture2D(128,128,TextureFormat.RGBA32,true);leaf.name="LeafPattern";leaf.wrapMode=TextureWrapMode.Clamp;for(int y=0;y<128;y++)for(int x=0;x<128;x++){float u=x/127f-.5f,v=y/127f;float vein=Mathf.Exp(-Mathf.Abs(u)*110f);float branch=Mathf.Exp(-Mathf.Abs(Mathf.Sin((v-Mathf.Abs(u)*.7f)*44f))*9f)*.4f;float c=.35f+.20f*Mathf.Sin(v*3.1f)+vein*.22f+branch;leaf.SetPixel(x,y,new Color(c*.65f,c,c*.50f,1));}leaf.Apply();AssetDatabase.CreateAsset(leaf,texPath);}m.SetTexture("_Leaf",leaf);m.enableInstancing=true;EditorUtility.SetDirty(m);
  var old=SceneManager.GetActiveScene();var tmp=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);SceneManager.SetActiveScene(tmp);
  try{
   F1PassageLantern.BakeAll();int plants=F1PassageFoliage.Bake(m);
   for(int i=0;i<Lengths.Length;i++){int j=i;Save("Bridges/Bridge_"+i,RHEnvironment.Backdrop.BuildPassageBridgeMesh(i,Lengths[i]),m,t=>RHEnvironment.Backdrop.DressPassageBridgeModel(t,j,Lengths[j]));}
   for(int i=0;i<4;i++){int j=i;Save("Arches/Arch_"+i,RHEnvironment.Backdrop.BuildPassageArchMesh(i),m,t=>RHEnvironment.Backdrop.DressPassageArchModel(t,j));}
   AssetDatabase.SaveAssets();AssetDatabase.Refresh();return "7 bridges, 4 arches, 3 lanterns, "+plants+" foliage prefabs";
  }finally{SceneManager.SetActiveScene(old);EditorSceneManager.CloseScene(tmp,true);}
 }
 static void Save(string key,Mesh mesh,Material mat,Action<Transform> dress){
  var path=Dir+"/"+key;var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path+".asset");if(existing==null)AssetDatabase.CreateAsset(mesh,path+".asset");else{EditorUtility.CopySerialized(mesh,existing);UnityEngine.Object.DestroyImmediate(mesh);mesh=existing;EditorUtility.SetDirty(mesh);}
  var root=new GameObject(key.Substring(key.LastIndexOf('/')+1));try{
   root.AddComponent<MeshFilter>().sharedMesh=mesh;var r=root.AddComponent<MeshRenderer>();r.sharedMaterial=mat;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=true;dress(root.transform);PrefabUtility.SaveAsPrefabAsset(root,path+".prefab");
  }finally{UnityEngine.Object.DestroyImmediate(root);}
 }
#endif
}
}
