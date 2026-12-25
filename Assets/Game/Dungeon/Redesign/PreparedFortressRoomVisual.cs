using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
using System.IO;
using System.Security.Cryptography;
#endif

namespace Podz
{
    // Runtime derivative of the editable FortressRoomVisual geometry. One baked
    // mesh per distinct visibility signature over the 15 legal doorway masks;
    // no runtime concatenation, normals recalculation, cloning or generated Mesh.
    public sealed class PreparedFortressRoomVisual : MonoBehaviour
    {
        internal const string ResourceRoot="Locations/PreparedFortressRooms";
        [SerializeField] string key, sourceFingerprint;
        [SerializeField] int[] visibilityMasks, triangleCountsByOpening;
        [SerializeField] Material atmosphere;
        internal string Key=>key;
        internal string Fingerprint=>sourceFingerprint;
        internal Material Atmosphere=>atmosphere;
        internal static string PathFor(string id)=>ResourceRoot+"/"+id+"/"+id;
        internal static string SourcePath(string id)=>"Assets/Game/Dungeon/Locations/Resources/Locations/FortressRooms/"+id+"/"+id+".prefab";
        internal int TriangleCount(int opening)=>triangleCountsByOpening[opening-1];
        internal bool Valid(string id,Material material)
        {
            if(key!=id||string.IsNullOrEmpty(sourceFingerprint)||atmosphere==null||atmosphere!=material||
               visibilityMasks==null||visibilityMasks.Length==0||visibilityMasks.Length!=transform.childCount||
               triangleCountsByOpening==null||triangleCountsByOpening.Length!=15||
               GetComponentsInChildren<Collider>(true).Length!=0)return false;
            var unique=new HashSet<int>();var counts=new int[15];
            for(int i=0;i<visibilityMasks.Length;i++)
            {
                int mask=visibilityMasks[i];var node=transform.GetChild(i);
                if(mask<=0||mask>0x7fff||!unique.Add(mask)||node.childCount!=0||
                   node.localPosition!=Vector3.zero||node.localRotation!=Quaternion.identity||node.localScale!=Vector3.one||
                   !node.TryGetComponent<MeshFilter>(out var f)||f.sharedMesh==null||f.sharedMesh.subMeshCount!=1||
                   f.sharedMesh.GetTopology(0)!=MeshTopology.Triangles||
                   !node.TryGetComponent<MeshRenderer>(out var r)||r.sharedMaterial!=atmosphere)return false;
                uint indices=f.sharedMesh.GetIndexCount(0);if(indices==0||indices%3!=0)return false;
                for(int n=0;n<15;n++)if((mask&(1<<n))!=0)counts[n]+=checked((int)(indices/3));
            }
            for(int n=0;n<15;n++)if(counts[n]<=0||counts[n]!=triangleCountsByOpening[n])return false;
            return true;
        }
        internal void Select(int opening)
        {
            if(opening<1||opening>15)throw new ArgumentOutOfRangeException(nameof(opening));
            int bit=1<<(opening-1);
            for(int i=0;i<visibilityMasks.Length;i++)transform.GetChild(i).gameObject.SetActive((visibilityMasks[i]&bit)!=0);
        }
#if UNITY_EDITOR
        internal int EditorMask(int i)=>visibilityMasks[i];
        internal void Configure(string id,string fingerprint,Material material,int[] masks,int[] counts)
        {key=id;sourceFingerprint=fingerprint;atmosphere=material;visibilityMasks=masks;triangleCountsByOpening=counts;}
        internal static string CurrentFingerprint(string id)
        {
            // Include the actual authoring prefab dependency hash and the exact batch
            // algorithm inputs. Material/geometry changes require an explicit rebake.
            string paths=AssetDatabase.GetAssetDependencyHash(SourcePath(id)).ToString();
            using var sha=SHA256.Create();using var stream=new MemoryStream();using var writer=new BinaryWriter(stream);
            writer.Write("PreparedFortressRoomVisual-v1");writer.Write(paths);
            foreach(var name in new[]{"RHEnvironment.cs","RHEnvironment.AuthoredProps.cs","FortressRoomVisual.cs","RHEnvironment.WholeAtlasFort.cs","PreparedMeshExactStorage.cs","PreparedFortressRoomVisual.cs"})
            {var bytes=File.ReadAllBytes("Assets/Game/Dungeon/Redesign/"+name);writer.Write(bytes.Length);writer.Write(bytes);}
            writer.Flush();return BitConverter.ToString(sha.ComputeHash(stream.ToArray())).Replace("-","");
        }
        internal static IEnumerable<string> Keys()
        {
            var plan = DungeonSourcePlan.Read(3, 0, 8);
            if (plan.Rooms.Count != 8 || plan.Edges.Count != 8)
                throw new InvalidOperationException("Wrong fixed fortress plan.");
            var keys = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < plan.Rooms.Count; i++)
            {
                var size = plan.Rooms[i].size;
                string id = FortressRoomVisual.Id(Mathf.RoundToInt(size.x), Mathf.RoundToInt(size.z), plan.RoomTypes[i]);
                if (!keys.Add(id)) throw new InvalidOperationException("Duplicate fixed room source " + id);
                yield return id;
            }
        }
#endif
    }

    internal static partial class RHEnvironment
    {
        internal sealed partial class Backdrop
        {
            bool TryMountPreparedFortressRoom(RedesignView view,FortressRoomVisual source,Bounds room,int openings)
            {
                if(source==null||openings<1||openings>15)return false;
#if UNITY_EDITOR
                if(SessionState.GetBool("Podz.UseLegacyFortressRoomAppend",false))return false;
#endif
                var prefab=Resources.Load<GameObject>(PreparedFortressRoomVisual.PathFor(source.Key));
                if(prefab==null||!prefab.TryGetComponent<PreparedFortressRoomVisual>(out var data)||!data.Valid(source.Key,_material))return false;
#if UNITY_EDITOR
                if(data.Fingerprint!=PreparedFortressRoomVisual.CurrentFingerprint(source.Key))return false;
#endif
                var mounted=UnityEngine.Object.Instantiate(data,_host,false);
                mounted.name="Prepared fortress room "+source.Key;
                mounted.transform.localPosition=room.center;
                mounted.transform.localRotation=Quaternion.identity;mounted.transform.localScale=Vector3.one;
                mounted.Select(openings);
                foreach(var renderer in mounted.GetComponentsInChildren<MeshRenderer>(false))
                {BindAtlas(renderer);BindReferenceGrotto(renderer);}
                view.Triangles+=data.TriangleCount(openings);
                return true;
            }

#if UNITY_EDITOR
            const string PreparedRoomFolder="Assets/Game/Dungeon/Locations/Resources/"+PreparedFortressRoomVisual.ResourceRoot;
            static void EnsureFortressRoomFolder(string path)
            {
                if(AssetDatabase.IsValidFolder(path))return;
                string parent=path.Substring(0,path.LastIndexOf('/'));
                EnsureFortressRoomFolder(parent);
                if(string.IsNullOrEmpty(AssetDatabase.CreateFolder(parent,path.Substring(path.LastIndexOf('/')+1))))
                    throw new InvalidOperationException("Cannot create prepared room folder "+path);
            }
            // Called from Edit Mode only. The same source AppendPrefabMeshes/CaveTriangle
            // functions as the old runtime are used in each equivalence group.
            internal static void BakePreparedFortressRooms()
            {
                PreparedMeshExactStorage.EditOnly();
                EnsureFortressRoomFolder(PreparedRoomFolder);
                foreach(string id in PreparedFortressRoomVisual.Keys())BakeRoom(id);
                AssetDatabase.SaveAssets();AssetDatabase.Refresh();
                ValidatePreparedFortressRooms();
            }
            static void BakeRoom(string id)
            {
                var sourceGo=AssetDatabase.LoadAssetAtPath<GameObject>(PreparedFortressRoomVisual.SourcePath(id));
                if(sourceGo==null||!sourceGo.TryGetComponent<FortressRoomVisual>(out var source)||source.Key!=id||source.Preview==null)
                    throw new InvalidOperationException("Missing fortress source "+id);
                var stage=new GameObject(id);var transient=new List<Mesh>();
                try
                {
                    var builder=new Backdrop(stage.transform,stage.transform,null,3,Vector3.zero);
                    if(!builder.Ready)throw new InvalidOperationException("Missing fortress atmosphere");
                    // Source parts grouped by EXACT same selection across all 15 masks.
                    // Index dependence exists only for foundations, which the legacy route
                    // excludes: prove no other part depends on room index before baking.
                    var groups=new SortedDictionary<int,HashSet<Transform>>();
                    foreach(var f in source.GetComponentsInChildren<MeshFilter>(true))
                    {
                        if(source.IsLegacyFoundation(f.transform))continue;
                        if(f.sharedMesh==null||!f.sharedMesh.isReadable||
                           !f.TryGetComponent<MeshRenderer>(out var r)||!r.enabled)continue;
                        if(r.sharedMaterials.Length!=1||r.sharedMaterial!=source.Preview||f.sharedMesh.subMeshCount!=1)
                            throw new InvalidOperationException("Unexpected material/submesh "+id+"/"+f.name);
                        int signature=0;
                        for(int mask=1;mask<16;mask++)
                        {
                            bool included=source.Includes(f.transform,mask,0);
                            if(included!=source.Includes(f.transform,mask,3)||included!=source.Includes(f.transform,mask,6))
                                throw new InvalidOperationException("Unexpected index-dependent nonfoundation part "+id+"/"+f.name);
                            if(included)signature|=1<<(mask-1);
                        }
                        if(signature==0)continue;
                        if(!groups.TryGetValue(signature,out var list))groups.Add(signature,list=new HashSet<Transform>());
                        list.Add(f.transform);
                    }
                    if(groups.Count==0)throw new InvalidOperationException("No fortress visible groups "+id);
                    var masks=new List<int>();var counts=new int[15];
                    void Clear()
                    {builder._chunks.Clear();builder._materialChunks.Clear();builder._activeChunks=null;}
                    int Triangles()
                    {int total=0;foreach(var cell in builder._chunks.Values)total+=cell.V.Count/3;return total;}
                    foreach(var group in groups)
                    {
                        Clear();
                        int placed=builder.AppendPrefabMeshes(source.transform,source.Preview,Vector3.zero,t=>group.Value.Contains(t));
                        if(placed!=group.Value.Count||builder._materialChunks.Count!=0)
                            throw new InvalidOperationException("Prepared room source/material mismatch "+id);
                        var combined=new Chunk();
                        foreach(var cell in builder._chunks.Values)
                        {combined.V.AddRange(cell.V);combined.N.AddRange(cell.N);combined.C.AddRange(cell.C);}
                        if(combined.V.Count==0||combined.V.Count%3!=0)throw new InvalidOperationException("Empty group "+id);
                        string label=$"Visibility_{group.Key:X4}";
                        var mesh=builder.CreateVisualMesh(combined,id+"-"+label);
                        mesh=PreparedMeshExactStorage.CompactAndDestroyTransient(mesh);
                        transient.Add(mesh);
                        var node=new GameObject(label);node.transform.SetParent(stage.transform,false);
                        node.AddComponent<MeshFilter>().sharedMesh=mesh;
                        var renderer=node.AddComponent<MeshRenderer>();renderer.sharedMaterial=builder._material;
                        renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
                        masks.Add(group.Key);
                        for(int m=0;m<15;m++)if((group.Key&(1<<m))!=0)counts[m]+=combined.V.Count/3;
                    }
                    // Independent complete old-path pass for every legal mask: no omitted or
                    // duplicated source triangles. Both paths use the exact same indexed
                    // geometry conversion. Normal/tint/raw vertex records are verified by the
                    // exact compaction routine before any persistent asset update.
                    for(int opening=1;opening<16;opening++)
                    {
                        Clear();int capture=opening;
                        builder.AppendPrefabMeshes(source.transform,source.Preview,Vector3.zero,
                            t=>source.Includes(t,capture,0)&&!source.IsLegacyFoundation(t));
                        if(builder._materialChunks.Count!=0||Triangles()!=counts[opening-1])
                            throw new InvalidOperationException($"Prepared fortress {id}, mask {opening}: geometry {Triangles()} != {counts[opening-1]}");
                    }
                    Clear();
                    var marker=stage.AddComponent<PreparedFortressRoomVisual>();
                    marker.Configure(id,PreparedFortressRoomVisual.CurrentFingerprint(id),builder._material,masks.ToArray(),counts);
                    if(!marker.Valid(id,builder._material))throw new InvalidOperationException("Invalid stage "+id);
                    string folder=PreparedRoomFolder+"/"+id;EnsureFortressRoomFolder(folder);
                    string bank=folder+"/Meshes.asset";
                    string prefabPath=folder+"/"+id+".prefab";
                    var existing=ExistingPreparedStaticBank(bank);
                    var oldRoot=AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                    if(AssetDatabase.LoadMainAssetAtPath(bank)!=null||oldRoot!=null||File.Exists(bank)||File.Exists(prefabPath))
                    {
                        if(oldRoot==null||!oldRoot.TryGetComponent<PreparedFortressRoomVisual>(out var old)||
                           !old.Valid(id,builder._material)||existing.Count!=transient.Count||oldRoot.transform.childCount!=stage.transform.childCount)
                            throw new InvalidOperationException("Prepared room group set changed; review migration "+id);
                        for(int n=1;n<=15;n++)if(old.TriangleCount(n)!=counts[n-1])throw new InvalidOperationException("Room old/new opening triangle count differs "+id+"/"+n);
                        var slots=new Dictionary<int,Transform>();
                        for(int i=0;i<oldRoot.transform.childCount;i++)slots.Add(old.EditorMask(i),oldRoot.transform.GetChild(i));
                        for(int i=0;i<stage.transform.childCount;i++)
                        {
                            if(!slots.TryGetValue(masks[i],out var previous))throw new InvalidOperationException("Prepared room visibility mask changed "+id+"/"+masks[i]);
                            slots.Remove(masks[i]);CheckPreparedStaticGroup(previous,stage.transform.GetChild(i),bank,existing);
                        }
                        if(slots.Count!=0||existing.Count!=0)throw new InvalidOperationException("Room old group or subasset unconsumed "+id);
                        RefreshPreparedStaticFingerprint(oldRoot,old,marker.Fingerprint,bank,m=>m.Fingerprint,
                            m=>m.Valid(id,builder._material)&&m.Fingerprint==PreparedFortressRoomVisual.CurrentFingerprint(id));
                        return; // exact existing bank remains byte-for-byte untouched
                    }
                    for(int i=0;i<transient.Count;i++)
                    {
                        var mesh=transient[i];
                        if(i==0)AssetDatabase.CreateAsset(mesh,bank);
                        else AssetDatabase.AddObjectToAsset(mesh,bank);
                    }
                    var savedPrefab=PrefabUtility.SaveAsPrefabAsset(stage,folder+"/"+id+".prefab");
                    if(savedPrefab==null)throw new InvalidOperationException("Save prepared fortress failed "+id);
                    Debug.Log($"[Prepared fortress rooms] {id}: {groups.Count} visibility groups; all 15 opening masks parity; triangles {string.Join(",",counts)}");
                }
                finally
                {
                    foreach(var mesh in transient)if(mesh!=null&&!EditorUtility.IsPersistent(mesh))UnityEngine.Object.DestroyImmediate(mesh);
                    UnityEngine.Object.DestroyImmediate(stage);
                }
            }
            internal static void ValidatePreparedFortressRooms()
            {
                var material=Resources.Load<Material>("DungeonRedesign/Atmosphere");int count=0;
                foreach(string id in PreparedFortressRoomVisual.Keys())
                {
                    var go=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Dungeon/Locations/Resources/"+PreparedFortressRoomVisual.PathFor(id)+".prefab");
                    if(go==null||!go.TryGetComponent<PreparedFortressRoomVisual>(out var marker)||
                       !marker.Valid(id,material)||marker.Fingerprint!=PreparedFortressRoomVisual.CurrentFingerprint(id))
                        throw new InvalidOperationException("Missing or stale prepared fortress room "+id);
                    count++;
                }
                if (count != 8) throw new InvalidOperationException("Expected eight fixed source keys.");
                Debug.Log($"[Legacy prepared fortress room derivative] {count}/8 fixed source keys, legacy 15-mask storage per source; not required by fixed runtime");
            }
#endif
        }
    }
#if UNITY_EDITOR
    internal static class PreparedFortressRoomLegacyAuthor
    {
        [MenuItem("Tools/Podz/Fortress/Legacy only/Bake optional visibility derivatives")]
        internal static void Bake()=>RHEnvironment.Backdrop.BakePreparedFortressRooms();
        [MenuItem("Tools/Podz/Fortress/Legacy only/Validate optional visibility derivatives")]
        internal static void Check()=>RHEnvironment.Backdrop.ValidatePreparedFortressRooms();
    }
#endif
}
