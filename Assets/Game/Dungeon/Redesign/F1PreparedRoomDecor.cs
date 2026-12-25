using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using System.IO;
using System.Security.Cryptography;
#endif

namespace Podz
{
    // Serialized, room-local, render-only composition. No new physical or gameplay nodes.
    public sealed class F1PreparedRoomDecor : MonoBehaviour
    {
        internal const string ResourceRoot = "Locations/PreparedRoomDecor/Floor_01";
        internal const string CaptureKey = "Podz.CaptureF1PreparedRooms";
        internal const string RebuildKey = "Podz.RebuildF1PreparedRooms";
        const int Revision = 1;
        [SerializeField] int revision, roomIndex, triangleCount;
        [SerializeField] string layoutKey, sourceFingerprint;
        [SerializeField] Material atmosphere;
        [SerializeField] Mesh[] meshes;
        [SerializeField] string[] indexedHashes;
        [SerializeField] Vector3[] offsets;
        [SerializeField] int[] vertices, indices;
        internal int Triangles => triangleCount;
        internal string LayoutKey => layoutKey;
        internal string Fingerprint => sourceFingerprint;
        internal static string RoomName(int i) => $"Room_{i:00}";
        internal static string ResourcePath(int i) => ResourceRoot + "/" + RoomName(i);
        internal static bool CaptureRequested
        {
            get
            {
#if UNITY_EDITOR
                if (!SessionState.GetBool(CaptureKey,false)) return false;
                if (!Application.isPlaying || !SaveSystem.VrLabProfileExpected ||
                    string.IsNullOrEmpty(SaveSystem.VrLabIsolatedSavePath))
                    throw new InvalidOperationException("F1 decor capture requires armed isolated Play.");
                return true;
#else
                return false;
#endif
            }
        }
        static bool Same(Vector3 a, Vector3 b) =>
            a.x==b.x && a.y==b.y && a.z==b.z;
        internal bool Matches(int i, string key, Material material, string fingerprint)
        {
            if(revision!=Revision || roomIndex!=i || string.IsNullOrEmpty(key) || layoutKey!=key ||
                string.IsNullOrEmpty(sourceFingerprint) || (fingerprint!=null && fingerprint!=sourceFingerprint) ||
                atmosphere==null || atmosphere!=material || meshes==null || meshes.Length==0 ||
                offsets==null || offsets.Length!=meshes.Length || vertices==null || vertices.Length!=meshes.Length ||
                indices==null || indices.Length!=meshes.Length || indexedHashes==null || indexedHashes.Length!=meshes.Length ||
                transform.childCount!=meshes.Length || !gameObject.activeSelf ||
                !Same(transform.localPosition,Vector3.zero) || !Same(transform.localScale,Vector3.one) ||
                transform.localRotation!=Quaternion.identity || GetComponentsInChildren<Collider>(true).Length!=0 ||
                GetComponentsInChildren<Behaviour>(true).Length!=1 ||
                GetComponentsInChildren<MeshFilter>(true).Length!=meshes.Length ||
                GetComponentsInChildren<MeshRenderer>(true).Length!=meshes.Length) return false;
            long triangles=0;
            for(int n=0;n<meshes.Length;n++)
            {
                var t=transform.GetChild(n); var m=meshes[n];
                if(!t.gameObject.activeSelf || t.childCount!=0 || !Same(t.localPosition,offsets[n]) ||
                    !Same(t.localScale,Vector3.one) || t.localRotation!=Quaternion.identity ||
                    m==null || m.subMeshCount!=1 || m.GetTopology(0)!=MeshTopology.Triangles ||
                    m.vertexCount!=vertices[n] || m.GetIndexCount(0)!=indices[n] ||
                    !t.TryGetComponent<MeshFilter>(out var f) || f.sharedMesh!=m ||
                    !t.TryGetComponent<MeshRenderer>(out var r) || !r.enabled ||
                    r.sharedMaterial!=atmosphere || r.sharedMaterials.Length!=1 ||
                    r.shadowCastingMode!=ShadowCastingMode.Off || r.receiveShadows ||
                    t.GetComponents<Component>().Length!=3) return false;
                triangles+=(long)m.GetIndexCount(0)/3;
            }
            return triangles==triangleCount && triangles>0;
        }

#if UNITY_EDITOR
        internal const string AssetRoot = "Assets/Game/Dungeon/Locations/Resources/" + ResourceRoot;
        internal static string PrefabPath(int i) => AssetRoot + "/" + RoomName(i) + ".prefab";
        internal static string BankPath(int i) => AssetRoot + "/" + RoomName(i) + "_Meshes.asset";
        internal static string SourceFingerprint()
        {
            // Read only the actual authored F1 inputs; do not hash the full runtime config
            // which also contains protected kitchen/merchant assets.
            const string R="Assets/Game/Dungeon/Redesign/";
            const string L="Assets/Game/Dungeon/Locations/Resources/Locations/";
            var paths=new SortedSet<string>(StringComparer.Ordinal);
            void Add(string p)
            {
                if(!p.StartsWith("Assets/",StringComparison.Ordinal)||AssetDatabase.IsValidFolder(p)||!File.Exists(p)) return;
                if(p.StartsWith(AssetRoot+"/",StringComparison.Ordinal)) return;
                paths.Add(p);
                if(File.Exists(p+".meta"))paths.Add(p+".meta");
            }
            void Depends(string p)
            {
                if(!File.Exists(p))throw new InvalidOperationException("Missing F1 room-decor source "+p);
                Add(p);
                foreach(var d in AssetDatabase.GetDependencies(p,true)) Add(d);
            }
            foreach(var file in new[]{"F1PreparedRoomDecor.cs","F1PreparedPassageDecor.cs","RHEnvironment.ReferenceGrotto.cs",
                "RHEnvironment.cs","RHEnvironment.CaveContinuity.cs","RHEnvironment.AuthoredProps.cs",
                "RHEnvironment.F1Architecture.cs","RHEnvironment.F1DecorPrune.cs",
                "RHEnvironment.F1ExteriorIntegration.cs","AuthoredFloorSurfaces.cs",
                "PreparedMeshExactStorage.cs","RHEnvironment.OpenCave.cs","RHEnvironment.FloodedCave.cs","F1PreparedGlades.cs","F1AuthoredGladeMount.cs"}) Depends(R+file);
            Depends(R+"F1PreparedRoomArchitecture.cs");
            foreach(var name in new[]{"Pathside","Split","Pocket","Ring","Thicket"}) Depends(R+"Resources/DungeonRedesign/F1PassageKit/Glades/F1Glade_"+name+".prefab");
            foreach(var model in new[]{"cave_limestone_scan","cave_limestone_distance"}) foreach(var id in AssetDatabase.FindAssets(model,new[]{R+"Resources/DungeonRedesign/Models"})){var path=AssetDatabase.GUIDToAssetPath(id);if(!AssetDatabase.IsValidFolder(path))Depends(path);}
            Depends("Assets/Game/Dungeon/Floor01_UpperCaves/Environment/UpperCaves.cs");
            Depends("Assets/Game/Dungeon/Common/Generation/DungeonBlock.cs");
            foreach(var c in new[]{"DungeonManager.cs","MonsterSpawnPoint.cs","HealPickup.cs","HealingWellVariants.cs","DungeonStairVisuals.cs"})
                Depends("Assets/Game/Dungeon/Common/Generation/"+c);
            Depends("Assets/_Project/Configs/Original/Well_F1.asset");
            Depends("Assets/Game/Dungeon/Common/Objects/Well_Floor1_Generated/Well.prefab");
            Depends(L+"HealingWell/HealingWell.prefab");
            Depends(L+"StairVisuals/StairVisuals.prefab");
            Depends(L+"FloorSurfaces/Floor_01/Floor_01.prefab");
            Depends(L+"AtlasProps/Floor_01/Floor_01.prefab");
            foreach(var guid in AssetDatabase.FindAssets("t:Prefab",new[]{"Assets/Game/Dungeon/Floor01_UpperCaves/Blocks"}))
                Depends(AssetDatabase.GUIDToAssetPath(guid));
            foreach(var folder in new[]{R+"Resources/DungeonRedesign/ReferenceGrotto",
                R+"Resources/DungeonRedesign/F1PassageKit/Foliage"})
                foreach(var guid in AssetDatabase.FindAssets("",new[]{folder}))
                {var p=AssetDatabase.GUIDToAssetPath(guid);if(!AssetDatabase.IsValidFolder(p)) Depends(p);}
            using var stream=new MemoryStream();
            using var writer=new BinaryWriter(stream);
            using var sha=SHA256.Create();
            foreach(var path in paths)
            { writer.Write(path);using(var file=File.OpenRead(path))writer.Write(sha.ComputeHash(file)); }
            writer.Flush();stream.Position=0;
            return Convert.ToBase64String(sha.ComputeHash(stream));
        }
        // Only one dependency hash per actual Play run. Capture and build always use
        // a fresh digest; normal Editor re-entry does not repeatedly scan the disk.
        static string _playFingerprint;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetFingerprint() => _playFingerprint=null;
        internal static string CurrentPlayFingerprint() => _playFingerprint??=SourceFingerprint();

        internal void Configure(int i,string key,string source,Material material,Mesh[] data,Vector3[] localOffsets)
        {
            revision=Revision;roomIndex=i;layoutKey=key;sourceFingerprint=source;atmosphere=material;
            meshes=data;offsets=localOffsets;indexedHashes=new string[data.Length];vertices=new int[data.Length];indices=new int[data.Length];
            triangleCount=0;
            for(int n=0;n<data.Length;n++)
            {
                vertices[n]=data[n].vertexCount;indices[n]=checked((int)data[n].GetIndexCount(0));
                triangleCount=checked(triangleCount+indices[n]/3);
                indexedHashes[n]=PreparedMeshExactStorage.IndexedSha(PreparedMeshExactStorage.Read(data[n]));
            }
        }
        internal void VerifyPersistent()
        {
            for(int n=0;n<meshes.Length;n++)
            {
                if(AssetDatabase.GetAssetPath(meshes[n])!=BankPath(roomIndex) ||
                    indexedHashes[n]!=PreparedMeshExactStorage.IndexedSha(PreparedMeshExactStorage.Read(meshes[n])))
                    throw new InvalidOperationException("Prepared F1 room mesh hash/path mismatch: "+roomIndex+"/"+n);
                PreparedMeshExactStorage.AssertCanonical(meshes[n]);
            }
        }
        internal Material Material=>atmosphere;
        internal Mesh[] Meshes=>meshes;
        internal Vector3[] Offsets=>offsets;
        internal static void ValidateAll()
        {
            var source=SourceFingerprint();string layout=null;
            for(int i=0;i<8;i++)
            {
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(i));
                if(prefab==null || !prefab.TryGetComponent<F1PreparedRoomDecor>(out var data))
                    throw new InvalidOperationException("Missing prepared F1 room "+i);
                layout??=data.LayoutKey;
                if(!data.Matches(i,layout,data.Material,source))throw new InvalidOperationException("Stale/invalid prepared F1 room "+i);
                data.VerifyPersistent();
            }
            Debug.Log("[Prepared F1 room decor] VERIFY_PASS 8/8");
        }
        [MenuItem("Podz/Verify prepared F1 room decor")]
        public static void Verify() => ValidateAll();
#endif
    }

#if UNITY_EDITOR
    public sealed class F1PreparedRoomDecorBuildCheck : IPreprocessBuildWithReport
    {
        public int callbackOrder=>-49;
        public void OnPreprocessBuild(BuildReport report)
        {
            try { F1PreparedRoomDecor.ValidateAll(); }
            catch(Exception e){throw new BuildFailedException(e.Message);}
        }
    }
#endif

    internal static partial class RHEnvironment
    {
        internal sealed partial class Backdrop
        {
            string F1RoomDecorLayoutKey(FloorLayout layout)
            {
                if(_level!=1||Rooms.Length!=8||layout==null||layout.Mouths.Count!=14||
                    _mountedSurface==null||!HasF1Exterior||string.IsNullOrEmpty(_propsKey))return null;
                var key=new System.Text.StringBuilder(_propsKey);
                void Add(Vector3 p)
                {
                    key.Append('/').Append(BitConverter.SingleToInt32Bits(p.x))
                        .Append('/').Append(BitConverter.SingleToInt32Bits(p.y))
                        .Append('/').Append(BitConverter.SingleToInt32Bits(p.z));
                }
                var blocks=_world.GetComponentsInChildren<DungeonBlock>(true);
                for(int i=0;i<8;i++)
                {
                    int count=0; DungeonBlock found=null;
                    foreach(var block in blocks)
                    {
                        if(block.Floor!=1||block.Corridor)continue;
                        var p=_world.InverseTransformPoint(block.transform.position);p.y=0;
                        if((p-Rooms[i].center).sqrMagnitude>.0001f)continue;
                        found=block;count++;
                    }
                    if(count!=1||string.IsNullOrEmpty(found.SourceKey)||found.Connections==null)return null;
                    key.Append('/').Append(found.SourceKey);
                    Add(Rooms[i].center);Add(Rooms[i].size);
                    Add(found.Footprint.center);Add(found.Footprint.size);
                    foreach(var port in found.Connections){Add(port.Position);Add(port.Forward);Add(new Vector3(port.Clearance.x,port.Clearance.y,0));}
                }
                foreach(var mouth in layout.Mouths)
                {Add(_world.InverseTransformPoint(mouth.Center));Add(_world.InverseTransformDirection(mouth.Outward));}
                Add(_world.InverseTransformPoint(layout.TransitionEntrance));Add(_world.InverseTransformDirection(layout.TransitionForward));
                return key.ToString();
            }

            static string F1RoomDecorHierarchyKey(Renderer renderer)
            {
                if(renderer==null)return "";
                var key=new System.Text.StringBuilder();
                for(var t=renderer.transform;t!=null;t=t.parent)
                    key.Insert(0,t.GetSiblingIndex().ToString("D6",System.Globalization.CultureInfo.InvariantCulture)+"/");
                return key.ToString();
            }
            bool TryMountF1RoomDecor(RedesignView view,string key)
            {
                if(key==null||_mountedSurface==null)return false;
                var prefabs=new F1PreparedRoomDecor[8];var staged=new List<GameObject>();
                try
                {
                    string fingerprint=null;
#if UNITY_EDITOR
                    fingerprint=F1PreparedRoomDecor.CurrentPlayFingerprint();
#endif
                    for(int i=0;i<8;i++)
                    {
                        var p=Resources.Load<GameObject>(F1PreparedRoomDecor.ResourcePath(i));
                        if(p==null||!p.TryGetComponent<F1PreparedRoomDecor>(out var data)||
                            !data.Matches(i,key,_mountedSurface.Atmosphere,fingerprint))return false;
                        prefabs[i]=data;
                    }
                    int triangles=0;
                    for(int i=0;i<8;i++)
                    {
                        var item=Object.Instantiate(prefabs[i].gameObject,_host,false);staged.Add(item);
                        item.name="Prepared F1 room decor "+F1PreparedRoomDecor.RoomName(i);
                        item.transform.localPosition=Rooms[i].center;
                        var c=_world.TransformPoint(Rooms[i].center);
                        // Exactly the same MPB sequence as the original Group():
                        // default authored shader state, then these three room overrides.
                        foreach(var r in item.GetComponentsInChildren<MeshRenderer>(true))
                        {
                            _mountedSurface.ApplyShaderState(r);
                            var props=new MaterialPropertyBlock();r.GetPropertyBlock(props);
                            props.SetFloat("_F1InteriorRemaster",1f);
                            props.SetFloat("_F1InteriorMood",i);
                            props.SetVector("_F1RemasterBounds",new Vector4(c.x,c.z,Rooms[i].extents.x,Rooms[i].extents.z));
                            r.SetPropertyBlock(props);
                        }
                        triangles+=prefabs[i].Triangles;
                    }
                    view.Triangles+=triangles;
                    Debug.Log($"[Prepared F1 room decor] MOUNT_PASS 8/8 triangles={triangles}; no live room scatter");
                    return true;
                }
                catch(Exception ex)
                {
                    foreach(var o in staged){o.SetActive(false);Object.Destroy(o);}
                    Debug.LogError("[Prepared F1 room decor] mount failure "+ex.Message);return false;
                }
            }
            void BeginCaptureF1RoomDecor(string key)
            {
#if UNITY_EDITOR
                if(key==null||!F1PreparedRoomDecor.CaptureRequested)
                    throw new InvalidOperationException("F1 capture requires exact mounted surface/exterior and 8-room authored layout");
                _f1CaptureKey=key;_f1CaptureFingerprint=F1PreparedRoomDecor.SourceFingerprint();
                _f1CaptureGroups=new List<CaptureGroup>(8);
#endif
            }
            void CaptureF1RoomDecorGroup(int roomIndex,Bounds room,int from)
            {
#if UNITY_EDITOR
                if(_f1CaptureGroups==null||_f1CaptureGroups.Count!=roomIndex)throw new InvalidOperationException("F1 decor capture order");
                var group=new CaptureGroup { Index=roomIndex };
                string label=$"UpperCaves interior details - room {roomIndex:00}";
                for(int n=from;n<_host.childCount;n++)
                {
                    var t=_host.GetChild(n);
                    if(t.name!=label&&!t.name.StartsWith(label+" / quadrant ",StringComparison.Ordinal))
                        throw new InvalidOperationException("Unexpected F1 capture node "+t.name);
                    if(t.childCount!=0||t.GetComponents<Component>().Length!=3||
                        t.localRotation!=Quaternion.identity||t.localScale!=Vector3.one||
                        !t.TryGetComponent<MeshFilter>(out var mf)||mf.sharedMesh==null||
                        !t.TryGetComponent<MeshRenderer>(out var mr)||mr.sharedMaterial!=_mountedSurface.Atmosphere||
                        mr.sharedMaterials.Length!=1||!mr.enabled||mr.shadowCastingMode!=ShadowCastingMode.Off||mr.receiveShadows)
                        throw new InvalidOperationException("Non-render-only F1 capture node "+t.name);
                    // Preserve raw indexed position/normal/color/UV data exactly, but compact
                    // redundant storage before the derivative is persisted.
                    var m=PreparedMeshExactStorage.OptimizeCopy(mf.sharedMesh);
                    PreparedMeshExactStorage.CompareIndexed(PreparedMeshExactStorage.Read(mf.sharedMesh),PreparedMeshExactStorage.Read(m));
                    m.name=group.Meshes.Count==0?$"Room_{roomIndex:00}_Meshes":$"Room_{roomIndex:00}_Part_{group.Meshes.Count:00}";
                    var offset=t.localPosition-room.center;
                    var reconstructed=_host.localToWorldMatrix*Matrix4x4.Translate(room.center)*Matrix4x4.Translate(offset);
                    for(int j=0;j<16;j++)if(reconstructed[j]!=t.localToWorldMatrix[j])
                        throw new InvalidOperationException("Capture room-local matrix mismatch "+t.name);
                    group.Meshes.Add(m);group.Offsets.Add(offset);
                }
                if(group.Meshes.Count==0)throw new InvalidOperationException("Empty F1 room decor "+roomIndex);
                _f1CaptureGroups.Add(group);
#endif
            }
            void FinishCaptureF1RoomDecor()
            {
#if UNITY_EDITOR
                // Source dependencies must be frozen at capture end. No mutation until
                // every current room, geometry, matrix and prior artifact has been checked.
                if(_f1CaptureGroups==null||_f1CaptureGroups.Count!=8||
                    _f1CaptureFingerprint!=F1PreparedRoomDecor.SourceFingerprint())
                    throw new InvalidOperationException("F1 room capture incomplete/stale");
                try
                {
                    BakeF1CapturedGroups();
                    F1PreparedRoomDecor.ValidateAll();
                    Debug.Log("[Prepared F1 room decor] CAPTURE_PASS 8/8");
                }
                finally
                {
                    foreach(var group in _f1CaptureGroups)
                        foreach(var m in group.Meshes)
                            if(m!=null&&!EditorUtility.IsPersistent(m))Object.DestroyImmediate(m);
                    _f1CaptureGroups=null;
                    SessionState.EraseBool(F1PreparedRoomDecor.CaptureKey);
                    SessionState.EraseBool(F1PreparedRoomDecor.RebuildKey);
                }
#endif
            }
#if UNITY_EDITOR
            sealed class CaptureGroup
            {
                internal int Index;
                internal readonly List<Mesh> Meshes=new List<Mesh>();
                internal readonly List<Vector3> Offsets=new List<Vector3>();
            }
            string _f1CaptureKey,_f1CaptureFingerprint;
            List<CaptureGroup> _f1CaptureGroups;
            static void EnsureFolder(string path)
            {
                if(AssetDatabase.IsValidFolder(path))return;
                int slash=path.LastIndexOf('/');
                EnsureFolder(path.Substring(0,slash));
                AssetDatabase.CreateFolder(path.Substring(0,slash),path.Substring(slash+1));
            }
            void BakeF1CapturedGroups()
            {
                bool rebuild=SessionState.GetBool(F1PreparedRoomDecor.RebuildKey,false);
                var prior=new F1PreparedRoomDecor[8];int existing=0;
                foreach(var g in _f1CaptureGroups)
                {
                    var p=AssetDatabase.LoadAssetAtPath<GameObject>(F1PreparedRoomDecor.PrefabPath(g.Index));
                    var bank=AssetDatabase.LoadMainAssetAtPath(F1PreparedRoomDecor.BankPath(g.Index));
                    if(p==null&&bank==null)continue;
                    if(p==null||bank==null||!p.TryGetComponent<F1PreparedRoomDecor>(out var data)||
                        !data.Matches(g.Index,data.LayoutKey,_mountedSurface.Atmosphere,null)||
                        data.Meshes.Length!=g.Meshes.Count||data.LayoutKey!=_f1CaptureKey)
                        throw new InvalidOperationException("Incomplete or incompatible existing room assets; targeted review required "+g.Index);
                    data.VerifyPersistent();
                    if(Array.FindAll(AssetDatabase.LoadAllAssetsAtPath(F1PreparedRoomDecor.BankPath(g.Index)),x=>x is Mesh).Length!=g.Meshes.Count)
                        throw new InvalidOperationException("Unexpected bank subassets "+g.Index);
                    for(int n=0;n<g.Meshes.Count;n++)
                    {
                        if(data.Meshes[n].name!=g.Meshes[n].name||data.Offsets[n]!=g.Offsets[n])
                            throw new InvalidOperationException("Existing mesh identity/placement changed "+g.Index+"/"+n);
                        if(!rebuild)PreparedMeshExactStorage.CompareStorage(PreparedMeshExactStorage.Read(data.Meshes[n]),PreparedMeshExactStorage.Read(g.Meshes[n]));
                    }
                    if(!rebuild&&data.Fingerprint!=_f1CaptureFingerprint)
                        throw new InvalidOperationException("Source edited; explicit rebuild approval required "+g.Index);
                    prior[g.Index]=data;existing++;
                }
                if(existing!=0&&existing!=8)throw new InvalidOperationException("Partial prior bank set: no auto repair");
                if(existing==8&&!rebuild){Debug.Log("[Prepared F1 room decor] repeat capture EXACT 8/8, no writes");return;}
                EnsureFolder(F1PreparedRoomDecor.AssetRoot);
                foreach(var g in _f1CaptureGroups)
                {
                    string bankPath=F1PreparedRoomDecor.BankPath(g.Index);
                    Mesh[] assets=new Mesh[g.Meshes.Count];
                    for(int n=0;n<assets.Length;n++)
                    {
                        var source=g.Meshes[n];
                        if(prior[g.Index]!=null)
                        {
                            assets[n]=prior[g.Index].Meshes[n];
                            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(assets[n],out string guid,out long id);
                            EditorUtility.CopySerialized(source,assets[n]);
                            EditorUtility.SetDirty(assets[n]);
                            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(assets[n],out string guid2,out long id2);
                            if(guid!=guid2||id!=id2)throw new InvalidOperationException("Mesh local fileID changed");
                        }
                        else
                        {
                            assets[n]=source;
                            if(n==0)AssetDatabase.CreateAsset(source,bankPath);
                            else AssetDatabase.AddObjectToAsset(source,bankPath);
                        }
                        PreparedMeshExactStorage.CompareStorage(PreparedMeshExactStorage.Read(source),PreparedMeshExactStorage.Read(assets[n]));
                    }
                    var node=new GameObject(F1PreparedRoomDecor.RoomName(g.Index));
                    try
                    {
                        for(int n=0;n<assets.Length;n++)
                        {
                            var child=new GameObject(assets[n].name);
                            child.transform.SetParent(node.transform,false);child.transform.localPosition=g.Offsets[n];
                            child.AddComponent<MeshFilter>().sharedMesh=assets[n];
                            var r=child.AddComponent<MeshRenderer>();r.sharedMaterial=_mountedSurface.Atmosphere;
                            r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
                        }
                        node.AddComponent<F1PreparedRoomDecor>().Configure(g.Index,_f1CaptureKey,_f1CaptureFingerprint,
                            _mountedSurface.Atmosphere,assets,g.Offsets.ToArray());
                        var p=PrefabUtility.SaveAsPrefabAsset(node,F1PreparedRoomDecor.PrefabPath(g.Index));
                        if(p==null)throw new InvalidOperationException("Prefab save failed "+g.Index);
                    }
                    finally {Object.DestroyImmediate(node);}
                }
                AssetDatabase.SaveAssets();
                // No AssetDatabase.Refresh here: Play remains controlled by the existing QA run.
            }
#endif
        }
    }
}
