using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
#if UNITY_EDITOR
using System.IO;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
#endif

namespace Podz
{
    // Prepared upper masonry only. The final terrain-dependent skirt is deliberately
    // not baked against a guessed layout. Positions are dungeon-local (not cell-local).
    public sealed class PreparedFortressBeds : MonoBehaviour
    {
        internal const string Resource = "Locations/PreparedFortressBeds/Catalog";
        internal const int ExpectedKeys = 384;
        const int Revision = 3;
        [Serializable] internal sealed class Row
        {
            public int key, vertices, triangles;
            public string resourcePath;
            public Bounds bounds;
            public string indexedSha;
        }

        [SerializeField] int revision;
        [SerializeField] string sourceFingerprint;
        [SerializeField] Row[] rows;
        [SerializeField] GameObject module;
        [NonSerialized] Dictionary<int, Row> lookup;

        static readonly Vector2[] Sizes = { new Vector2(8,8), new Vector2(12,8), new Vector2(8,11) };
        static int MaskAllowed(int x,int z)
            => (z < FloorGenerator.Grid-1 ? 1:0) | (x < FloorGenerator.Grid-1 ? 2:0)
             | (z > 0 ? 4:0) | (x > 0 ? 8:0);

        internal static IEnumerable<int> Keys()
        {
            for(int z=0;z<FloorGenerator.Grid;z++)
            for(int x=0;x<FloorGenerator.Grid;x++)
            for(int size=0;size<Sizes.Length;size++)
            for(int mask=1;mask<16;mask++)
                if((mask & ~MaskAllowed(x,z))==0)
                    yield return ((z*FloorGenerator.Grid+x)*Sizes.Length+size)*16+mask;
        }

        internal static Bounds RoomForKey(int key, out int mask)
        {
            mask=key%16;
            int packed=key/16, size=packed%Sizes.Length, cell=packed/Sizes.Length;
            int x=cell%FloorGenerator.Grid, z=cell/FloorGenerator.Grid;
            return new Bounds(new Vector3(x*FloorGenerator.Cell,0,z*FloorGenerator.Cell),
                new Vector3(Sizes[size].x,0,Sizes[size].y));
        }

        internal static bool TryKey(Bounds room,int mask,out int key)
        {
            key=-1;
            int x=Mathf.RoundToInt(room.center.x/FloorGenerator.Cell);
            int z=Mathf.RoundToInt(room.center.z/FloorGenerator.Cell);
            if(x<0||x>=FloorGenerator.Grid||z<0||z>=FloorGenerator.Grid||mask<1||mask>15||
                (mask&~MaskAllowed(x,z))!=0||room.center.x!=x*FloorGenerator.Cell||
                room.center.z!=z*FloorGenerator.Cell||room.center.y!=0||room.size.y!=0) return false;
            for(int size=0;size<Sizes.Length;size++)
                if(room.size.x==Sizes[size].x&&room.size.z==Sizes[size].y)
                {
                    key=((z*FloorGenerator.Grid+x)*Sizes.Length+size)*16+mask;
                    return true;
                }
            return false;
        }

        internal static PreparedFortressBeds Load()
        {
            var prefab=Resources.Load<GameObject>(Resource);
            var data=prefab==null?null:prefab.GetComponent<PreparedFortressBeds>();
            if(data==null || !data.Initialize()) return null;
#if UNITY_EDITOR
            try { if(data.sourceFingerprint!=Fingerprint()) return null; }
            catch(Exception error)
            {
                Debug.LogWarning("[Prepared fortress beds] Source validation unavailable: "+error.Message);
                return null;
            }
#endif
            return data;
        }

        bool Initialize()
        {
            if(revision!=Revision||string.IsNullOrEmpty(sourceFingerprint)||rows==null||
                rows.Length!=ExpectedKeys||module==null||module.transform.parent!=transform||
                transform.childCount!=1||module.transform.childCount!=0||
                module.transform.localPosition!=Vector3.zero||module.transform.localRotation!=Quaternion.identity||
                module.transform.localScale!=Vector3.one||
                module.GetComponents<Component>().Length!=3||!module.TryGetComponent<MeshFilter>(out var filter)||
                !module.TryGetComponent<MeshRenderer>(out var renderer)||filter.sharedMesh!=null||
                renderer.sharedMaterials.Length!=1||renderer.sharedMaterial==null||
                GetComponentsInChildren<Collider>(true).Length!=0) return false;
            var expected=new HashSet<int>(Keys());
            if(expected.Count!=ExpectedKeys)return false;
            var result=new Dictionary<int,Row>(ExpectedKeys);
            foreach(var row in rows)
            {
                if(row==null||!expected.Remove(row.key)||row.resourcePath!=MeshResource(row.key)||
                    row.vertices<=0||row.triangles<=0||string.IsNullOrEmpty(row.indexedSha))return false;
                result.Add(row.key,row);
            }
            if(expected.Count!=0)return false;
            lookup=result;
            return true;
        }

        static bool Matches(Row row,Mesh mesh)
            => row!=null&&mesh!=null&&mesh.name==MeshName(row.key)&&mesh.subMeshCount==1&&
                mesh.GetTopology(0)==MeshTopology.Triangles&&mesh.vertexCount==row.vertices&&
                mesh.GetIndexCount(0)==3L*row.triangles&&mesh.bounds.center==row.bounds.center&&
                mesh.bounds.extents==row.bounds.extents;

        internal bool TrySelect(Bounds room,int mask,out Row row,out Mesh mesh)
        {
            row=null;mesh=null;
            if(lookup==null||!TryKey(room,mask,out int key)||!lookup.TryGetValue(key,out row))return false;
            // No retained Mesh reference in the catalogue. Only the selected key
            // becomes a runtime resource; normal Unity unload handles ownership.
            var bank=Resources.Load<PreparedFortressBedMesh>(row.resourcePath);
            mesh=bank!=null&&bank.key==row.key?bank.mesh:null;
            // A native main Mesh is the exact-storage fallback if binary conversion
            // was declined or cannot be performed safely on this editor version.
            if(bank==null)mesh=Resources.Load<Mesh>(row.resourcePath);
            if(!Matches(row,mesh))
            {
                Debug.LogWarning("[Prepared fortress beds] Missing/invalid selected mesh "+row.resourcePath);
                mesh=null;return false;
            }
            return true;
        }

        internal GameObject InstantiateModule(Transform host,Mesh mesh,Material material,string label)
        {
            if(mesh==null||material==null)return null;
            var instance=Object.Instantiate(module,host,false);
            instance.name=label;
            instance.GetComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=instance.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=material;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            return instance;
        }

        internal static string MeshName(int key)=>"Bed_"+key.ToString("0000");
        internal static string MeshResource(int key)=>"Locations/PreparedFortressBeds/Meshes/Bed_"+key.ToString("0000");

#if UNITY_EDITOR
        const string Folder="Assets/Game/Dungeon/Locations/Resources/Locations/PreparedFortressBeds";
        const string MeshFolder=Folder+"/Meshes", Prefab=Folder+"/Catalog.prefab";
        static string MeshPath(int key)=>"Assets/Game/Dungeon/Locations/Resources/"+MeshResource(key)+".asset";
        static string Fingerprint()
        {
            string[] paths={
                "Assets/Game/Dungeon/Redesign/PreparedFortressBeds.cs",
                "Assets/Game/Dungeon/Redesign/PreparedFortressBedMesh.cs",
                "Assets/Game/Dungeon/Redesign/RHEnvironment.FortressConnectivity.cs",
                "Assets/Game/Dungeon/Redesign/RHEnvironment.AuthoredProps.cs",
                "Assets/Game/Dungeon/Redesign/RHEnvironment.cs",
                "Assets/Game/Dungeon/Common/Generation/FloorGenerator.cs",
                "Assets/Game/Dungeon/Redesign/PreparedMeshExactStorage.cs"
            };
            using(var ms=new MemoryStream())
            using(var w=new BinaryWriter(ms))
            {
                w.Write("PreparedFortressBeds-"+Revision);
                w.Write(Application.unityVersion);
                foreach(var path in paths){w.Write(path);var bytes=File.ReadAllBytes(path);w.Write(bytes.Length);w.Write(bytes);}
                w.Flush();
                using(var sha=SHA256.Create())return Convert.ToBase64String(sha.ComputeHash(ms.ToArray()));
            }
        }

        static void Require(bool condition,string detail)
        {
            if(!condition)throw new InvalidOperationException("[Prepared fortress beds] "+detail);
        }

        static bool IsBinaryAsset(string path)
        {
            using(var f=File.OpenRead(path))
            {
                var head=new byte[5];
                return f.Read(head,0,head.Length)==head.Length &&
                    System.Text.Encoding.ASCII.GetString(head)!="%YAML";
            }
        }

        static Mesh StoredMesh(string path,int key,bool verifyMembership=true)
        {
            var main=AssetDatabase.LoadMainAssetAtPath(path);
            var bank=main as PreparedFortressBedMesh;
            var mesh=bank==null?main as Mesh:bank.mesh;
            if(mesh==null)return null;
            Require(mesh.name==MeshName(key)&&AssetDatabase.GetAssetPath(mesh)==path,
                "unexpected mesh identity "+path);
            if(bank!=null)Require(bank.key==key&&AssetDatabase.GetAssetPath(bank)==path,
                "invalid binary bank "+path);
            if(verifyMembership)
            {
                int meshCount=0,wrapperCount=0;
                foreach(var obj in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    if(obj==mesh)meshCount++;
                    else if(bank!=null&&obj==bank)wrapperCount++;
                    else Require(obj!=null&&obj.name=="ImportLog"&&
                        obj.GetType().FullName.StartsWith("UnityEditor.",StringComparison.Ordinal),
                        "unexpected subasset "+path+" / "+obj);
                }
                Require(meshCount==1&&wrapperCount==(bank==null?0:1),"unexpected bank membership "+path);
            }
            return mesh;
        }

        static Mesh ConvertBinary(string path,int key,Mesh mesh)
        {
            var current=AssetDatabase.LoadMainAssetAtPath(path);
            if(current is PreparedFortressBedMesh)
            {
                Require(IsBinaryAsset(path),"wrapper asset not binary "+path);return mesh;
            }
            Require(current==mesh,"conversion requires a main Mesh "+path);
            Require(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(mesh,out string guid,out long id),
                "cannot identify Mesh "+path);
            var before=PreparedMeshExactStorage.Read(mesh);
            // The entire rollback is limited to this one new, uncommitted asset.
            // Save pending authoring changes before retaining the exact original bytes.
            AssetDatabase.SaveAssets();
            var assetBytes=File.ReadAllBytes(path);
            var metaBytes=File.ReadAllBytes(path+".meta");
            try
            {
                var bank=ScriptableObject.CreateInstance<PreparedFortressBedMesh>();
                bank.name=MeshName(key);bank.key=key;bank.mesh=mesh;
                AssetDatabase.AddObjectToAsset(bank,path);
                AssetDatabase.SetMainObject(bank,path);
                EditorUtility.SetDirty(bank);
                AssetDatabase.SaveAssets();
                AssetDatabase.ForceReserializeAssets(new[]{path});
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate);
                var stored=StoredMesh(path,key);
                Require(AssetDatabase.LoadMainAssetAtPath(path) is PreparedFortressBedMesh,
                    "wrapper did not become main asset "+path);
                Require(IsBinaryAsset(path),"wrapper did not serialize as binary "+path);
                Require(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(stored,out string afterGuid,out long afterId)&&
                    guid==afterGuid&&id==afterId,"conversion changed mesh GUID/localID "+path);
                PreparedMeshExactStorage.CompareStorage(before,PreparedMeshExactStorage.Read(stored));
                var resource=Resources.Load<PreparedFortressBedMesh>(MeshResource(key));
                Require(resource!=null&&resource==AssetDatabase.LoadMainAssetAtPath(path)&&
                    resource.key==key&&resource.mesh==stored,"lazy resource wrapper lookup failed "+path);
                return stored;
            }
            catch(Exception error)
            {
                // Restore the original data and meta verbatim, without deleting the asset.
                File.WriteAllBytes(path,assetBytes);File.WriteAllBytes(path+".meta",metaBytes);
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate);
                var restored=StoredMesh(path,key);
                Require(AssetDatabase.LoadMainAssetAtPath(path)==restored&&
                    AssetDatabase.TryGetGUIDAndLocalFileIdentifier(restored,out string restoredGuid,out long restoredId)&&
                    guid==restoredGuid&&id==restoredId,"rollback mesh identity failed "+path);
                PreparedMeshExactStorage.CompareStorage(before,PreparedMeshExactStorage.Read(restored));
                throw new InvalidOperationException("Binary conversion rolled back "+path+": "+error.Message,error);
            }
        }

        [MenuItem("Tools/Podz/Fortress/Probe binary upper bed")]
        public static void ProbeBinary()
        {
            PreparedMeshExactStorage.EditOnly();
            SessionState.SetBool("Podz.FortressBedsBinaryProven",false);
            const int key=1;
            string path=MeshPath(key);
            var mesh=StoredMesh(path,key);
            Require(mesh!=null,"probe needs existing Bed_0001");
            var before=PreparedMeshExactStorage.Read(mesh);
            long bytes=new FileInfo(path).Length;
            var stored=ConvertBinary(path,key,mesh);
            var main=AssetDatabase.LoadMainAssetAtPath(path) as PreparedFortressBedMesh;
            var resource=Resources.Load<PreparedFortressBedMesh>(MeshResource(key));
            Require(main!=null&&resource==main&&resource.key==key&&resource.mesh==stored,
                "lazy resource wrapper lookup failed "+path);
            PreparedMeshExactStorage.CompareStorage(before,PreparedMeshExactStorage.Read(stored));
            var source=RHEnvironment.Backdrop.BuildUpperBedForEditor(key);
            try{PreparedMeshExactStorage.CompareIndexed(PreparedMeshExactStorage.Read(source),
                    PreparedMeshExactStorage.Read(stored));}
            finally{Object.DestroyImmediate(source);}
            Require(IsBinaryAsset(path),"probe is not binary");
            SessionState.SetBool("Podz.FortressBedsBinaryProven",true);
            Debug.Log($"[Prepared fortress beds] BINARY_PROBE_PASS key={key}; bytes={bytes}->{new FileInfo(path).Length}; exact storage and source; stable mesh GUID/localID; one lazy wrapper");
        }

        [MenuItem("Tools/Podz/Fortress/Bake prepared upper beds")]
        public static void Bake()
        {
            PreparedMeshExactStorage.EditOnly();
            var stock=Resources.Load<Material>("DungeonRedesign/Atmosphere");
            Require(stock!=null,"source material missing");
            var keys=new List<int>(Keys());
            Require(keys.Count==ExpectedKeys,"unexpected catalogue keys");
            if(!AssetDatabase.IsValidFolder(Folder))
                Require(!string.IsNullOrEmpty(AssetDatabase.CreateFolder(
                    "Assets/Game/Dungeon/Locations/Resources/Locations","PreparedFortressBeds")),"cannot create folder");
            Require(!File.Exists(Folder+"/Meshes.asset"),"legacy aggregate bank present; inspect before migration");
            if(!AssetDatabase.IsValidFolder(MeshFolder))
                Require(!string.IsNullOrEmpty(AssetDatabase.CreateFolder(Folder,"Meshes")),"cannot create mesh folder");
            var existing=new Dictionary<int,Mesh>();
            var legalPaths=new HashSet<string>(StringComparer.Ordinal);
            foreach(int key in keys)
            {
                string path=MeshPath(key);legalPaths.Add(path);
                var mesh=StoredMesh(path,key);
                if(mesh!=null) existing.Add(key,mesh);
                else Require(!File.Exists(path),"unexpected asset type "+path);
            }
            foreach(string path in Directory.GetFiles(MeshFolder,"*.asset"))
                Require(legalPaths.Contains(path.Replace('\\','/')),"unexpected mesh asset "+path);

            // Generate and compare all candidates before changing any persistent file.
            // Only enable conversion of all existing keys after the single-key probe
            // has concretely passed. YAML is still a supported exact-data fallback.
            bool binary=SessionState.GetBool("Podz.FortressBedsBinaryProven",false)&&
                AssetDatabase.LoadMainAssetAtPath(MeshPath(1)) is PreparedFortressBedMesh;
            var candidates=new List<Mesh>(keys.Count);
            var snapshots=new List<PreparedMeshExactStorage.Snapshot>(keys.Count);
            var result=new Row[keys.Count];
            GameObject root=null;
            long bytes=0, triangles=0, vertices=0;
            try
            {
                foreach(int key in keys)
                {
                    var source=RHEnvironment.Backdrop.BuildUpperBedForEditor(key);
                    Mesh saved=null;
                    try
                    {
                        saved=PreparedMeshExactStorage.OptimizeCopy(source);
                        saved.name=MeshName(key);
                        var snap=PreparedMeshExactStorage.Read(saved);
                        PreparedMeshExactStorage.CompareIndexed(PreparedMeshExactStorage.Read(source),snap);
                        PreparedMeshExactStorage.AssertCanonical(saved);
                        candidates.Add(saved);snapshots.Add(snap);saved=null;
                        bytes+=snap.RawBytes;triangles+=snap.Indices.Length/3;vertices+=snap.Count;
                    }
                    finally{Object.DestroyImmediate(source);if(saved!=null)Object.DestroyImmediate(saved);}
                }

                for(int i=0;i<keys.Count;i++)
                {
                    int key=keys[i];
                    var candidate=candidates[i];
                    string path=MeshPath(key);
                    Mesh persistent;
                    if(existing.TryGetValue(key,out persistent))
                    {
                        Require(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(persistent,out string guid,out long id),
                            "cannot identify existing "+path);
                        EditorUtility.CopySerialized(candidate,persistent);persistent.name=candidate.name;
                        EditorUtility.SetDirty(persistent);
                        Require(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(persistent,out string afterGuid,out long afterId)
                            &&guid==afterGuid&&id==afterId,"mesh identity changed "+path);
                    }
                    else
                    {
                        persistent=candidate;AssetDatabase.CreateAsset(persistent,path);
                    }
                    if(binary) persistent=ConvertBinary(path,key,persistent);
                    var actual=PreparedMeshExactStorage.Read(persistent);
                    PreparedMeshExactStorage.CompareStorage(snapshots[i],actual);
                    result[i]=new Row{key=key,resourcePath=MeshResource(key),vertices=actual.Count,
                        triangles=actual.Indices.Length/3,bounds=persistent.bounds,
                        indexedSha=PreparedMeshExactStorage.IndexedSha(actual)};
                }
                root=new GameObject("Prepared fortress upper beds");
                var data=root.AddComponent<PreparedFortressBeds>();
                data.revision=Revision;data.sourceFingerprint=Fingerprint();data.rows=result;
                var template=new GameObject("Upper bearing module");
                template.transform.SetParent(root.transform,false);
                template.AddComponent<MeshFilter>();
                var renderer=template.AddComponent<MeshRenderer>();renderer.sharedMaterial=stock;
                renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
                data.module=template;
                Require(data.Initialize(),"candidate prefab failed validation");
                Require(PrefabUtility.SaveAsPrefabAsset(root,Prefab)!=null,"prefab save failed");
                AssetDatabase.SaveAssets();
                Verify();
                long bankBytes=0;
                foreach(int key in keys) bankBytes+=new FileInfo(MeshPath(key)).Length;
                Debug.Log($"[Prepared fortress beds] BAKE_PASS keys={keys.Count}; triangles={triangles}; vertices={vertices}; rawBytes={bytes}; bankBytes={bankBytes}; lazyMeshAssets={keys.Count}; exact indexed attributes; colliderSlots=0");
            }
            finally
            {
                if(root!=null)Object.DestroyImmediate(root);
                foreach(var mesh in candidates)if(mesh!=null&&!EditorUtility.IsPersistent(mesh))Object.DestroyImmediate(mesh);
            }
        }

        [MenuItem("Tools/Podz/Fortress/Verify prepared upper beds")]
        public static void Verify()
        {
            PreparedMeshExactStorage.EditOnly();
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
            var data=asset==null?null:asset.GetComponent<PreparedFortressBeds>();
            Require(data!=null&&data.Initialize()&&data.sourceFingerprint==Fingerprint(),"catalogue missing/stale");
            Require(!File.Exists(Folder+"/Meshes.asset"),"legacy aggregate mesh bank present");
            foreach(string dependency in AssetDatabase.GetDependencies(Prefab,true))
                Require(!dependency.StartsWith(MeshFolder+"/",StringComparison.Ordinal),
                    "catalogue eagerly references geometry "+dependency);
            var expectedPaths=new HashSet<string>(StringComparer.Ordinal);
            foreach(var row in data.rows)
            {
                string path=MeshPath(row.key);
                Require(expectedPaths.Add(path),"duplicate mesh path "+path);
                var mesh=StoredMesh(path,row.key);
                Require(Matches(row,mesh),"missing/invalid stored Mesh "+path);
                var wrapper=AssetDatabase.LoadMainAssetAtPath(path) as PreparedFortressBedMesh;
                if(wrapper!=null) Require(IsBinaryAsset(path),"wrapper is not binary "+path);
                var snap=PreparedMeshExactStorage.Read(mesh);
                PreparedMeshExactStorage.AssertCanonical(mesh);
                Require(row.indexedSha==PreparedMeshExactStorage.IndexedSha(snap),"mesh payload mismatch "+row.key);
                var source=RHEnvironment.Backdrop.BuildUpperBedForEditor(row.key);
                try { PreparedMeshExactStorage.CompareIndexed(PreparedMeshExactStorage.Read(source),snap); }
                finally { Object.DestroyImmediate(source); }
            }
            var files=Directory.GetFiles(MeshFolder,"*.asset");
            Require(files.Length==ExpectedKeys,"unexpected mesh bank membership");
            foreach(string path in files)
                Require(expectedPaths.Remove(path.Replace('\\','/')),"unexpected mesh path "+path);
            Require(expectedPaths.Count==0,"missing mesh assets");
            Debug.Log("[Prepared fortress beds] VERIFY_PASS 384/384 keys, exact ordered indexed vertex attributes, no collider");
        }
#endif
    }

#if UNITY_EDITOR
    internal sealed class PreparedFortressBedsBuildCheck : IPreprocessBuildWithReport
    {
        public int callbackOrder => -77;
        public void OnPreprocessBuild(BuildReport report)
        {
            try{PreparedFortressBeds.Verify();}
            catch(Exception e){throw new BuildFailedException(e.Message);}
        }
    }
#endif

    internal static partial class RHEnvironment
    {
        internal sealed partial class Backdrop
        {
            PreparedFortressBeds _preparedBeds;
            bool _preparedBedsChecked;

            bool TryMountPreparedFortressBed(RedesignView view,Bounds room,int mask,string label)
            {
                if(_level!=3||_material==null||_host.parent!=_world||
                    _host.localPosition!=Vector3.zero||_host.localRotation!=Quaternion.identity||
                    _host.localScale!=Vector3.one)return false;
#if UNITY_EDITOR
                if(SessionState.GetBool("Podz.SkipPreparedFortressBeds",false))return false;
#endif
                if(!_preparedBedsChecked)
                {
                    _preparedBedsChecked=true;
                    _preparedBeds=PreparedFortressBeds.Load();
                    if(_preparedBeds==null)Debug.LogWarning("[Prepared fortress beds] Missing/stale catalogue; preserving original bearing geometry.");
                }
                if(_preparedBeds==null||!_preparedBeds.TrySelect(room,mask,out var row,out var mesh))return false;

                // Only this eight-tier recipe's final terrain interface is generated.
                var skirt=CollectFortressVisualChunk(()=>EmitFortressRoomBed(room,mask,7,8));
                if(skirt.V.Count==0)return false;
#if UNITY_EDITOR
                if(SessionState.GetBool("Podz.VerifyPreparedFortressBeds",false))
                    VerifyBedSplit(room,mask,mesh,skirt);
#endif
                var node=_preparedBeds.InstantiateModule(_host,mesh,_material,label+" / prepared upper");
                if(node==null)return false;
                var renderer=node.GetComponent<MeshRenderer>();
                BindAtlas(renderer);BindReferenceGrotto(renderer);
                if(!MountFortressVisualChunk(view,label+" / terrain skirt",skirt))
                {
                    node.SetActive(false);Object.Destroy(node);return false;
                }
                // Shared resource asset; never add it to transient view.Meshes.
                view.Triangles+=row.triangles;
                Debug.Log($"[Prepared fortress beds] key={row.key}; baked triangles={row.triangles}; layout-dependent skirt={skirt.V.Count/3}");
                return true;
            }

#if UNITY_EDITOR
            internal static Mesh BuildUpperBedForEditor(int key)
            {
                Bounds room=PreparedFortressBeds.RoomForKey(key,out int mask);
                if(!PreparedFortressBeds.TryKey(room,mask,out int canonical)||canonical!=key)
                    throw new InvalidOperationException("Invalid prepared fortress bed key "+key);
                var dummy=new GameObject("Temporary bed authoring") { hideFlags=HideFlags.HideAndDontSave };
                try
                {
                    var layout=new FloorLayout();layout.Rooms.Add(room);
                    var b=new Backdrop(dummy.transform,dummy.transform,layout,3,Vector3.zero);
                    var chunk=b.CollectFortressVisualChunk(()=>b.EmitFortressRoomBed(room,mask,0,7));
                    return b.CreateVisualMesh(chunk,PreparedFortressBeds.MeshName(key));
                }
                finally{Object.DestroyImmediate(dummy);}
            }

            // A/B on the actual random layout. Chunks can be ordered differently
            // after splitting, so compare exact *ordered vertex records per triangle*
            // as a multiset, preserving all bit-level attributes and winding.
            void VerifyBedSplit(Bounds room,int mask,Mesh upper,Chunk skirt)
            {
                var original=CollectFortressVisualChunk(()=>EmitFortressRoomBed(room,mask));
                var expected=new Dictionary<string,int>(StringComparer.Ordinal);
                string Key(Vector3 a,Vector3 b,Vector3 c,Vector3 na,Vector3 nb,Vector3 nc,Color ca,Color cb,Color cc)
                {
                    using(var stream=new MemoryStream(120))
                    using(var w=new BinaryWriter(stream))
                    {
                        void Write(Vector3 v,Vector3 n,Color color)
                        {
                            w.Write(v.x);w.Write(v.y);w.Write(v.z);w.Write(n.x);w.Write(n.y);w.Write(n.z);
                            w.Write(color.r);w.Write(color.g);w.Write(color.b);w.Write(color.a);
                        }
                        Write(a,na,ca);Write(b,nb,cb);Write(c,nc,cc);
                        w.Flush();return Convert.ToBase64String(stream.ToArray());
                    }
                }
                void Count(string k,int delta)
                {
                    expected.TryGetValue(k,out int n);n+=delta;
                    if(n==0)expected.Remove(k);else expected[k]=n;
                }
                void ChunkCount(Chunk ch,int delta)
                {
                    for(int i=0;i<ch.V.Count;i+=3)
                        Count(Key(ch.V[i],ch.V[i+1],ch.V[i+2],ch.N[i],ch.N[i+1],ch.N[i+2],
                            ch.C[i],ch.C[i+1],ch.C[i+2]),delta);
                }
                ChunkCount(original,1);ChunkCount(skirt,-1);
                var v=upper.vertices;var n=upper.normals;var c=upper.colors;var ix=upper.GetIndices(0);
                for(int i=0;i<ix.Length;i+=3)
                {
                    int a=ix[i],b=ix[i+1],d=ix[i+2];
                    Count(Key(v[a],v[b],v[d],n[a],n[b],n[d],c[a],c[b],c[d]),-1);
                }
                if(expected.Count!=0||original.V.Count!=ix.Length+skirt.V.Count)
                    throw new InvalidOperationException("[Prepared fortress beds] layout split mismatch.");
                Debug.Log($"[Prepared fortress beds] SPLIT_PASS room={room.center}; mask={mask}; exact indexed triangle attributes={original.V.Count/3}; upper={ix.Length/3}; skirt={skirt.V.Count/3}");
            }
#endif
        }
    }
}
