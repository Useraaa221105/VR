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
    // Static panorama derivative: original selection and rigid placement remain dynamic;
    // geometry is pre-batched by region, variant visibility and 25 m source chunk.
    // Original panorama remains the edit source and owner of the authored shaft mesh.
    public sealed class PreparedFortressPanorama : MonoBehaviour
    {
        internal const string ResourcePath="Locations/PreparedFortressPanorama/PreparedFortressPanorama";
        internal const string SourcePath="Assets/Game/Dungeon/Locations/Resources/Locations/FortressPanorama/FortressPanorama.prefab";
        [SerializeField] string sourceFingerprint;
        [SerializeField] Material atmosphere;
        [SerializeField] int[] visibilityMasks, regions, triangleCounts;
        internal string Fingerprint=>sourceFingerprint;
        internal int TriangleCount(int variant)=>triangleCounts[variant];
        internal bool Valid(Material material)
        {
            if(string.IsNullOrEmpty(sourceFingerprint)||atmosphere==null||material!=atmosphere||
               regions==null||visibilityMasks==null||regions.Length!=visibilityMasks.Length||
               regions.Length==0||regions.Length!=transform.childCount||triangleCounts==null||triangleCounts.Length!=9||
               GetComponentsInChildren<Collider>(true).Length!=0)return false;
            var totals=new int[9];
            for(int i=0;i<regions.Length;i++)
            {
                var node=transform.GetChild(i);int mask=visibilityMasks[i];
                if(mask<=0||mask>511||regions[i]<0||regions[i]>=6||node.childCount!=0||
                   node.localPosition!=Vector3.zero||node.localRotation!=Quaternion.identity||node.localScale!=Vector3.one||
                   !node.TryGetComponent<MeshFilter>(out var f)||f.sharedMesh==null||f.sharedMesh.subMeshCount!=1||
                   f.sharedMesh.GetTopology(0)!=MeshTopology.Triangles||
                   !node.TryGetComponent<MeshRenderer>(out var r)||r.sharedMaterial!=atmosphere)return false;
                uint indices=f.sharedMesh.GetIndexCount(0);if(indices==0||indices%3!=0)return false;
                for(int v=0;v<9;v++)if((mask&(1<<v))!=0)totals[v]+=checked((int)(indices/3));
            }
            for(int v=0;v<9;v++)if(totals[v]<=0||totals[v]!=triangleCounts[v])return false;
            return true;
        }
        internal void Place(int variant,Vector3[] offsets)
        {
            if(variant<0||variant>=9||offsets==null||offsets.Length!=6)throw new ArgumentOutOfRangeException(nameof(variant));
            int bit=1<<variant;
            for(int i=0;i<regions.Length;i++)
            {
                var node=transform.GetChild(i);node.localPosition=offsets[regions[i]];
                node.gameObject.SetActive((visibilityMasks[i]&bit)!=0);
            }
        }
#if UNITY_EDITOR
        internal void Configure(string source,Material material,int[] masks,int[] region,int[] counts)
        {sourceFingerprint=source;atmosphere=material;visibilityMasks=masks;regions=region;triangleCounts=counts;}
        internal static string CurrentFingerprint()
        {
            using var sha=SHA256.Create();using var stream=new MemoryStream();using var writer=new BinaryWriter(stream);
            writer.Write("PreparedFortressPanorama-v1");
            writer.Write(AssetDatabase.GetAssetDependencyHash(SourcePath).ToString());
            foreach(var name in new[]{"RHEnvironment.cs","RHEnvironment.AuthoredProps.cs","FortressPanorama.cs","PreparedMeshExactStorage.cs","PreparedFortressPanorama.cs"})
            {var bytes=File.ReadAllBytes("Assets/Game/Dungeon/Redesign/"+name);writer.Write(bytes.Length);writer.Write(bytes);}
            writer.Flush();return BitConverter.ToString(sha.ComputeHash(stream.ToArray())).Replace("-","");
        }
#endif
    }
    internal static partial class RHEnvironment
    {
        internal sealed partial class Backdrop
        {
            bool TryMountPreparedFortressPanorama(int variant,Vector3[] offsets)
            {
#if UNITY_EDITOR
                if(SessionState.GetBool("Podz.UseLegacyFortressPanoramaAppend",false))return false;
#endif
                var source=Resources.Load<GameObject>(PreparedFortressPanorama.ResourcePath);
                var view=_host.GetComponent<RedesignView>();
                if(view==null||source==null||!source.TryGetComponent<PreparedFortressPanorama>(out var data)||!data.Valid(_material))return false;
#if UNITY_EDITOR
                if(data.Fingerprint!=PreparedFortressPanorama.CurrentFingerprint())return false;
#endif
                var mounted=UnityEngine.Object.Instantiate(data,_host,false);
                mounted.name="Prepared fortress panorama";
                mounted.Place(variant,offsets);
                foreach(var renderer in mounted.GetComponentsInChildren<MeshRenderer>(false))
                {BindAtlas(renderer);BindReferenceGrotto(renderer);}
                view.Triangles+=data.TriangleCount(variant);
                Debug.Log($"[Prepared fortress panorama] variant={variant}, triangles={data.TriangleCount(variant)}, no runtime mesh append");
                return true;
            }
#if UNITY_EDITOR
            const string PreparedPanoramaFolder="Assets/Game/Dungeon/Locations/Resources/Locations/PreparedFortressPanorama";
            static void EnsurePreparedPanoramaFolder()
            {
                if(AssetDatabase.IsValidFolder(PreparedPanoramaFolder))return;
                int p=PreparedPanoramaFolder.LastIndexOf('/');
                if(string.IsNullOrEmpty(AssetDatabase.CreateFolder(PreparedPanoramaFolder.Substring(0,p),PreparedPanoramaFolder.Substring(p+1))))
                    throw new InvalidOperationException("Cannot create panorama output folder");
            }
            internal static void BakePreparedFortressPanorama()
            {
                PreparedMeshExactStorage.EditOnly();EnsurePreparedPanoramaFolder();
                var sourceGo=AssetDatabase.LoadAssetAtPath<GameObject>(PreparedFortressPanorama.SourcePath);
                if(sourceGo==null||!sourceGo.TryGetComponent<FortressPanorama>(out var source)||source.Preview==null||source.Shaft==null)
                    throw new InvalidOperationException("Missing panorama source/shaft");
                var stage=new GameObject("PreparedFortressPanorama");var transient=new List<Mesh>();
                try
                {
                    var builder=new Backdrop(stage.transform,stage.transform,null,3,Vector3.zero);
                    if(!builder.Ready)throw new InvalidOperationException("Missing panorama atmosphere");
                    // Probe Offset with unique markers to derive the exact region selected
                    // by the original implementation, never infer from object names.
                    var probes=new Vector3[6];for(int i=0;i<6;i++)probes[i]=new Vector3(i+1,0,0);
                    var groups=new SortedDictionary<(int region,int mask),HashSet<Transform>>();
                    int included=0;
                    foreach(var f in source.GetComponentsInChildren<MeshFilter>(true))
                    {
                        int mask=0;for(int variant=0;variant<9;variant++)if(source.Includes(f.transform,variant))mask|=1<<variant;
                        if(mask==0)continue; // authored shaft is intentionally excluded from opaque preview
                        if(f.sharedMesh==null||!f.sharedMesh.isReadable||f.sharedMesh.subMeshCount!=1||
                           !f.TryGetComponent<MeshRenderer>(out var r)||!r.enabled||r.sharedMaterials.Length!=1||r.sharedMaterial!=source.Preview)
                            throw new InvalidOperationException("Unexpected panorama source mesh/material "+f.name);
                        int region=Array.IndexOf(probes,source.Offset(f.transform,probes));
                        if(region<0||region>=6)throw new InvalidOperationException("Unresolved panorama offset region "+f.name);
                        var key=(region,mask);if(!groups.TryGetValue(key,out var list))groups.Add(key,list=new HashSet<Transform>());
                        list.Add(f.transform);included++;
                    }
                    if(included==0||groups.Count==0)throw new InvalidOperationException("Empty panorama source");
                    var regions=new List<int>();var masks=new List<int>();var counts=new int[9];
                    void Clear(){builder._chunks.Clear();builder._materialChunks.Clear();builder._activeChunks=null;}
                    int Triangles(){int n=0;foreach(var cell in builder._chunks.Values)n+=cell.V.Count/3;return n;}
                    foreach(var group in groups)
                    {
                        Clear();int placed=builder.AppendPrefabMeshes(source.transform,source.Preview,Vector3.zero,t=>group.Value.Contains(t));
                        if(placed!=group.Value.Count||builder._materialChunks.Count!=0)throw new InvalidOperationException("Panorama source/material mismatch");
                        // Preserve the old 25m spatial-cell culling granularity; each region
                        // moves rigidly as before, but cells are prepared in source-local space.
                        var cells=new List<Vector2Int>(builder._chunks.Keys);cells.Sort((a,b)=>a.x==b.x?a.y.CompareTo(b.y):a.x.CompareTo(b.x));
                        foreach(var cell in cells)
                        {
                            var c=builder._chunks[cell];if(c.V.Count==0||c.V.Count%3!=0)throw new InvalidOperationException("Invalid panorama cell");
                            string label=$"Region_{group.Key.region}_Mask_{group.Key.mask:X3}_Cell_{cell.x}_{cell.y}";
                            var mesh=builder.CreateVisualMesh(c,label);
                            mesh=PreparedMeshExactStorage.CompactAndDestroyTransient(mesh);
                            transient.Add(mesh);
                            var node=new GameObject(label);node.transform.SetParent(stage.transform,false);
                            node.AddComponent<MeshFilter>().sharedMesh=mesh;
                            var renderer=node.AddComponent<MeshRenderer>();renderer.sharedMaterial=builder._material;
                            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
                            masks.Add(group.Key.mask);regions.Add(group.Key.region);
                            for(int v=0;v<9;v++)if((group.Key.mask&(1<<v))!=0)counts[v]+=c.V.Count/3;
                        }
                    }
                    // Independent legacy pass across all nine variants. Zero region offsets
                    // prove geometry selection; LayoutOffsets translations remain unchanged.
                    for(int variant=0;variant<9;variant++)
                    {
                        Clear();int test=variant;
                        builder.AppendPrefabMeshes(source.transform,source.Preview,Vector3.zero,t=>source.Includes(t,test));
                        if(builder._materialChunks.Count!=0||Triangles()!=counts[variant])
                            throw new InvalidOperationException($"Panorama variant {variant}: {Triangles()} != {counts[variant]}");
                    }
                    Clear();var marker=stage.AddComponent<PreparedFortressPanorama>();
                    marker.Configure(PreparedFortressPanorama.CurrentFingerprint(),builder._material,masks.ToArray(),regions.ToArray(),counts);
                    if(!marker.Valid(builder._material))throw new InvalidOperationException("Invalid panorama bake stage");
                    string bank=PreparedPanoramaFolder+"/Meshes.asset";
                    var existing=new Dictionary<string,Mesh>(StringComparer.Ordinal);
                    if(AssetDatabase.LoadMainAssetAtPath(bank)!=null)
                        foreach(var obj in AssetDatabase.LoadAllAssetsAtPath(bank))if(obj is Mesh saved)existing.Add(saved.name,saved);
                    if(existing.Count!=0)
                    {
                        if(existing.Count!=transient.Count)throw new InvalidOperationException("Panorama group set changed; review migration");
                        foreach(var mesh in transient)if(!existing.ContainsKey(mesh.name))throw new InvalidOperationException("Panorama group name changed");
                    }
                    for(int i=0;i<transient.Count;i++)
                    {
                        var mesh=transient[i];var filter=stage.transform.GetChild(i).GetComponent<MeshFilter>();
                        if(existing.TryGetValue(mesh.name,out var saved))
                        {EditorUtility.CopySerialized(mesh,saved);EditorUtility.SetDirty(saved);filter.sharedMesh=saved;UnityEngine.Object.DestroyImmediate(mesh);}
                        else if(i==0){AssetDatabase.CreateAsset(mesh,bank);filter.sharedMesh=mesh;}
                        else{AssetDatabase.AddObjectToAsset(mesh,bank);filter.sharedMesh=mesh;}
                    }
                    AssetDatabase.SaveAssets();
                    if(PrefabUtility.SaveAsPrefabAsset(stage,PreparedPanoramaFolder+"/PreparedFortressPanorama.prefab")==null)
                        throw new InvalidOperationException("Save prepared fortress panorama failed");
                    AssetDatabase.SaveAssets();
                    Debug.Log($"[Prepared fortress panorama] {included} source meshes; {regions.Count} region/variant/cell groups; all nine variants parity: {string.Join(",",counts)}");
                }
                finally
                {
                    foreach(var mesh in transient)if(mesh!=null&&!EditorUtility.IsPersistent(mesh))UnityEngine.Object.DestroyImmediate(mesh);
                    UnityEngine.Object.DestroyImmediate(stage);
                }
                ValidatePreparedFortressPanorama();
            }
            internal static void ValidatePreparedFortressPanorama()
            {
                var material=Resources.Load<Material>("DungeonRedesign/Atmosphere");
                var go=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Dungeon/Locations/Resources/"+PreparedFortressPanorama.ResourcePath+".prefab");
                if(go==null||!go.TryGetComponent<PreparedFortressPanorama>(out var marker)||!marker.Valid(material)||
                   marker.Fingerprint!=PreparedFortressPanorama.CurrentFingerprint())
                    throw new InvalidOperationException("Missing/stale prepared fortress panorama");
                Debug.Log("[Prepared fortress panorama] nine variants validated");
            }
#endif
        }
    }
#if UNITY_EDITOR
    internal sealed class PreparedFortressPanoramaBuildCheck : UnityEditor.Build.IPreprocessBuildWithReport
    {
        public int callbackOrder=>-78;
        public void OnPreprocessBuild(UnityEditor.Build.Reporting.BuildReport report)=>RHEnvironment.Backdrop.ValidatePreparedFortressPanorama();
        [MenuItem("Tools/Podz/Fortress/Bake prepared static panorama")]
        internal static void Bake()=>RHEnvironment.Backdrop.BakePreparedFortressPanorama();
        [MenuItem("Tools/Podz/Fortress/Validate prepared static panorama")]
        internal static void Check()=>RHEnvironment.Backdrop.ValidatePreparedFortressPanorama();
    }
#endif
}
