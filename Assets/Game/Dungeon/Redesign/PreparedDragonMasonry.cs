using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Podz
{
    // Persistent, exact derivative of the four original F4 static masonry groups.
    public sealed class PreparedDragonMasonry : MonoBehaviour
    {
        internal const string ResourcePath = "Locations/PreparedDragonMasonry/F4Masonry";
        internal const string CaptureKey = "Podz.CapturePreparedDragonMasonry";
        internal static readonly string[] Names = {"Lair modules - ancient entrance arch", "Lair modules - west collapsed masonry", "Lair modules - east collapsed masonry", "Lair modules - three rooted perches"};
        internal const string PierName = "Dungeon arch collision - Lair entrance";
        [SerializeField] string layoutKey, arenaSignature;
        [SerializeField] string[] hiddenPaths;
        [SerializeField] int triangles;
        internal int Triangles => triangles;
        static string V(Vector3 p) => FormattableString.Invariant($"{p.x:F4},{p.y:F4},{p.z:F4}");
        static string Q(Quaternion p) => FormattableString.Invariant($"{p.x:F4},{p.y:F4},{p.z:F4},{p.w:F4}");
        internal static string PathTo(Transform root, Transform t)
        {
            var parts=new Stack<string>();
            while(t!=root) {if(t==null)throw new InvalidOperationException("Foreign transform");parts.Push(t.GetSiblingIndex()+":"+t.name);t=t.parent;}
            return string.Join("/",parts);
        }
        internal static Transform Resolve(Transform root,string path)
        {
            return root.GetComponentsInChildren<Transform>(true).SingleOrDefault(t=>PathTo(root,t)==path);
        }
        internal static string ArenaSignature(DragonArenaLayout arena)
        {
            var lines=new List<string>{FormattableString.Invariant($"{arena.InteriorSize:F4}|{arena.WallHeight:F4}"),V(arena.transform.InverseTransformPoint(arena.Entrance.position))};
            foreach(var p in arena.Perches)lines.Add(p!=null?V(arena.transform.InverseTransformPoint(p.position)):"null");
            foreach(var c in arena.GetComponentsInChildren<BoxCollider>(false))
                lines.Add(PathTo(arena.transform,c.transform)+"|"+V(c.center)+"|"+V(c.size)+"|"+V(arena.transform.InverseTransformPoint(c.transform.position))+"|"+Q(Quaternion.Inverse(arena.transform.rotation)*c.transform.rotation)+"|"+V(c.transform.lossyScale)+"|"+c.enabled+"|"+c.isTrigger);
            using(var sha=System.Security.Cryptography.SHA256.Create()) return Convert.ToBase64String(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(string.Join("\n",lines))));
        }
        internal static bool IsSouthernShell(Renderer r,DragonArenaLayout arena,Transform world)
        {
            if(r==null||!r.enabled||!r.transform.IsChildOf(arena.transform)||r.sharedMaterial==null||r.sharedMaterial.name!="Limestone"||!r.TryGetComponent<MeshFilter>(out var f)||f.sharedMesh==null||f.sharedMesh.name!="Cube"||!r.TryGetComponent<BoxCollider>(out var c)||!c.enabled||c.isTrigger)return false;
            var center=world.InverseTransformPoint(c.transform.TransformPoint(c.center));
            return Mathf.Abs(Mathf.Abs(center.x)-16.6f)<=.08f&&Mathf.Abs(center.z+16.55f)<=.08f&&Mathf.Abs(center.y-3.2f)<=.08f;
        }
        internal bool Validate(DragonArenaLayout arena,Transform world,AuthoredFloorSurfaces surface,RedesignView view,out Renderer[] hidden)
        {
            hidden=null;
            if(surface==null||layoutKey!=surface.LayoutKey||arenaSignature!=ArenaSignature(arena)||hiddenPaths==null||hiddenPaths.Length!=2||triangles<=0||transform.localPosition!=Vector3.zero||transform.localRotation!=Quaternion.identity||transform.localScale!=Vector3.one)return false;
            hidden=hiddenPaths.Select(p=>Resolve(arena.transform,p)?.GetComponent<Renderer>()).ToArray();
            if(hidden.Distinct().Count()!=2||hidden.Any(r=>!IsSouthernShell(r,arena,world)||view.Hidden.Contains(r)))return false;
            if(transform.childCount!=5||GetComponentsInChildren<MeshRenderer>(true).Length!=4||GetComponentsInChildren<MeshFilter>(true).Length!=4||GetComponentsInChildren<Collider>(true).Length!=2)return false;
            int count=0;
            foreach(string name in Names){var t=transform.Find(name);if(t==null||!t.gameObject.activeSelf||!t.TryGetComponent<MeshFilter>(out var f)||f.sharedMesh==null||f.sharedMesh.subMeshCount!=1||f.sharedMesh.GetTopology(0)!=MeshTopology.Triangles||!t.TryGetComponent<MeshRenderer>(out var r)||r.sharedMaterial!=surface.Atmosphere||r.shadowCastingMode!=ShadowCastingMode.Off||r.receiveShadows)return false;count+=checked((int)f.sharedMesh.GetIndexCount(0)/3);}
            var pier=transform.Find(PierName);if(pier==null||!pier.gameObject.activeSelf)return false;
            var colliders=pier.GetComponents<BoxCollider>();if(colliders.Length!=2||colliders.Any(c=>c.enabled||c.isTrigger||Vector3.Distance(c.size,new Vector3(.487f,2.562f,1.116f))>.001f||Mathf.Abs(Mathf.Abs(c.center.x)-4.5655f)>.001f||Mathf.Abs(c.center.y-1.281f)>.001f||Mathf.Abs(c.center.z+18.88f)>.001f))return false;
            return count==triangles;
        }
#if UNITY_EDITOR
        internal void Configure(string key,string signature,string[] paths,int count){layoutKey=key;arenaSignature=signature;hiddenPaths=paths;triangles=count;}
#endif
    }

    internal static partial class RHEnvironment
    {
        internal sealed partial class Backdrop
        {
            bool TryMountPreparedDragonMasonry(DragonArenaLayout arena,RedesignView view)
            {
                if(_mountedSurface==null||_captureProps)return false;
#if UNITY_EDITOR
                if(SessionState.GetBool(PreparedDragonMasonry.CaptureKey,false)||SessionState.GetBool("Podz.SkipPreparedDragonMasonry",false)||SessionState.GetBool(SurfaceCaptureState,false))return false;
#endif
                var source=Resources.Load<GameObject>(PreparedDragonMasonry.ResourcePath);
                if(source==null||!source.TryGetComponent<PreparedDragonMasonry>(out var data)||!data.Validate(arena,_world,_mountedSurface,view,out var hide))return false;
                GameObject mounted=null;
                try{
                    mounted=UnityEngine.Object.Instantiate(source,_host,false);mounted.name="Prepared F4 static masonry";
                    foreach(var r in mounted.GetComponentsInChildren<MeshRenderer>(true))_mountedSurface.ApplyShaderState(r);
                    var pier=mounted.transform.Find(PreparedDragonMasonry.PierName);pier.gameObject.layer=_world.gameObject.layer;
                    var expected=_host.worldToLocalMatrix*_world.localToWorldMatrix;
                    if(Vector3.Distance(pier.localPosition,expected.MultiplyPoint3x4(Vector3.zero))>.0001f||Quaternion.Angle(pier.localRotation,expected.rotation)>.001f||Vector3.Distance(pier.localScale,expected.lossyScale)>.0001f)throw new InvalidOperationException("Baked pier frame differs");
                    // Commit only after every validation. Switch(true/false) handles old renderers and physical pier state.
                    view.Hidden.AddRange(hide);view.ArchPierColliders.AddRange(pier.GetComponents<BoxCollider>());view.Triangles+=data.Triangles;
                    Debug.Log($"[Prepared F4 masonry] mounted 4 mesh assets, {data.Triangles} triangles; 2 original renderer switches; 2 identical pier colliders; no runtime construction.");
                    return true;
                }catch(Exception e){if(mounted!=null){mounted.SetActive(false);UnityEngine.Object.Destroy(mounted);}Debug.LogWarning("[Prepared F4 masonry] mount failed; original fallback: "+e.Message);return false;}
            }
#if UNITY_EDITOR
            void CapturePreparedDragonMasonry(DragonArenaLayout arena,RedesignView view)
            {
                if(!SessionState.GetBool(PreparedDragonMasonry.CaptureKey,false))return;
                SessionState.EraseBool(PreparedDragonMasonry.CaptureKey);
                if(!Application.isPlaying||!SaveSystem.VrLabProfileActive||!SaveSystem.VrLabProfileCheats||!DebugOverlay.TestMode||_mountedSurface==null||!EditorUtility.IsPersistent(_mountedSurface.Atmosphere)||_captureProps)throw new InvalidOperationException("F4 capture requires armed isolated cheat fixture and actual authored surface");
                const string dir="Assets/Game/Dungeon/Locations/Resources/Locations/PreparedDragonMasonry";
                if(AssetDatabase.IsValidFolder(dir))throw new InvalidOperationException("Fresh bake destination required; never overwrite existing files");
                // Actual original four static module meshes and disabled collision pair, before Switch(true).
                var hidden=view.Hidden.Where(r=>PreparedDragonMasonry.IsSouthernShell(r,arena,_world)).Distinct().ToArray();
                if(hidden.Length!=2)throw new InvalidOperationException("Expected exactly two original southern shell renderers");
                var nodes=PreparedDragonMasonry.Names.Select(n=>_host.Find(n)).ToArray();
                var pier=_host.Find(PreparedDragonMasonry.PierName);
                if(nodes.Any(t=>t==null)||pier==null||pier.GetComponents<BoxCollider>().Length!=2)throw new InvalidOperationException("Original masonry groups/pier missing");
                foreach(var t in nodes){var f=t.GetComponent<MeshFilter>();var r=t.GetComponent<MeshRenderer>();if(f==null||f.sharedMesh==null||!f.sharedMesh.isReadable||r==null||r.sharedMaterial!=_mountedSurface.Atmosphere)throw new InvalidOperationException("Invalid source mesh "+t.name);}
                if(string.IsNullOrEmpty(AssetDatabase.CreateFolder("Assets/Game/Dungeon/Locations/Resources/Locations","PreparedDragonMasonry")))throw new InvalidOperationException("Create F4 bake folder failed");
                var root=new GameObject("F4Masonry");
                try{
                    int triangles=0;
                    void CopyFrame(Transform a,Transform b){b.SetParent(root.transform,false);b.SetLocalPositionAndRotation(a.localPosition,a.localRotation);b.localScale=a.localScale;b.gameObject.layer=a.gameObject.layer;}
                    for(int i=0;i<nodes.Length;i++){
                        var src=nodes[i];var node=new GameObject(src.name);CopyFrame(src,node.transform);var m=UnityEngine.Object.Instantiate(src.GetComponent<MeshFilter>().sharedMesh);m.name=src.name;AssetDatabase.CreateAsset(m,dir+"/Mesh_"+i+".asset");
                        node.AddComponent<MeshFilter>().sharedMesh=m;var r=node.AddComponent<MeshRenderer>();r.sharedMaterial=_mountedSurface.Atmosphere;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;triangles+=checked((int)m.GetIndexCount(0)/3);
                        // Bit-identical copy: preserve full mesh records, not just triangle count.
                        var orig=PreparedMeshExactStorage.Read(src.GetComponent<MeshFilter>().sharedMesh);var copy=PreparedMeshExactStorage.Read(m);
                        if(orig.Count!=copy.Count||!orig.Bytes.SequenceEqual(copy.Bytes)||!orig.Indices.SequenceEqual(copy.Indices))throw new InvalidOperationException("Mesh data differs: "+src.name);
                    }
                    var pc=new GameObject(pier.name);CopyFrame(pier,pc.transform);
                    foreach(var c in pier.GetComponents<BoxCollider>()){var d=pc.AddComponent<BoxCollider>();d.center=c.center;d.size=c.size;d.sharedMaterial=c.sharedMaterial;d.contactOffset=c.contactOffset;d.isTrigger=c.isTrigger;d.enabled=c.enabled;}
                    var marker=root.AddComponent<PreparedDragonMasonry>();marker.Configure(_mountedSurface.LayoutKey,PreparedDragonMasonry.ArenaSignature(arena),hidden.Select(r=>PreparedDragonMasonry.PathTo(arena.transform,r.transform)).ToArray(),triangles);
                    // Existing source renderers are already registered in Hidden during authoring. Verify against an empty validation context.
                    var tempView=root.AddComponent<RedesignView>();bool validated=marker.Validate(arena,_world,_mountedSurface,tempView,out _);UnityEngine.Object.DestroyImmediate(tempView);if(!validated)throw new InvalidOperationException("Independent captured prefab validation failed");
                    var asset=PrefabUtility.SaveAsPrefabAsset(root,dir+"/F4Masonry.prefab",out bool saved);if(!saved||asset==null)throw new InvalidOperationException("F4 prefab save failed");AssetDatabase.SaveAssets();
                    Debug.Log($"[Prepared F4 masonry] CAPTURE_PASS: 4 exact mesh assets, {triangles} triangles, 2 original renderer paths, 2 exact collider components.");
                }finally{UnityEngine.Object.DestroyImmediate(root);}
            }
#endif
        }
    }
}
