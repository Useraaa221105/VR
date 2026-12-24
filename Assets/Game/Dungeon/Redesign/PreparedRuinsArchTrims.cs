using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;
#if UNITY_EDITOR
using UnityEditor;
using System.IO;
#endif

namespace Podz
{
    // F2 only: mounted source assets unchanged, exact trimmed derivative stored separately.
    public sealed class PreparedRuinsArchTrims : ScriptableObject
    {
        internal const string Resource="Locations/PreparedRuinsArches/TrimCatalog";
        internal const string CaptureKey="Podz.CaptureRuinsArchTrims";
        [Serializable] internal struct State
        {
            public Mesh mesh;
            public Matrix4x4 matrix;
            public string path;
            public bool eligible,hasCollider;
            public int vertices,indices;
            internal bool Same(State b)=>mesh==b.mesh&&matrix.Equals(b.matrix)&&path==b.path&&
                eligible==b.eligible&&hasCollider==b.hasCollider&&vertices==b.vertices&&indices==b.indices;
        }
        [Serializable] internal struct Trim
        { public int slot,removed; public Mesh mesh; }
        [SerializeField] internal string layoutKey;
        [SerializeField] internal State[] surfaces,arches;
        [SerializeField] internal int[] rooms;
        [SerializeField] internal bool[] replace;
        [SerializeField] internal Trim[] trims;
        [SerializeField] internal Mesh connectedArch;
#if UNITY_EDITOR
        [SerializeField] string[] dependencyPaths,dependencyHashes;
        internal static Mesh[] StorageTrimMeshes()
        {
            const string asset="Assets/Game/Dungeon/Locations/Resources/Locations/PreparedRuinsArches/TrimCatalog.asset";
            var data=AssetDatabase.LoadAssetAtPath<PreparedRuinsArchTrims>(asset);
            if(data==null||data.trims==null||data.trims.Length==0||data.connectedArch==null||
                data.surfaces==null||!data.DependenciesMatch())
                throw new InvalidOperationException("F2 arch trim catalog is missing or stale.");
            var members=new HashSet<Mesh>();
            foreach(var item in AssetDatabase.LoadAllAssetsAtPath(asset))if(item is Mesh m)members.Add(m);
            if(members.Count!=data.trims.Length+1||!members.Remove(data.connectedArch))
                throw new InvalidOperationException("F2 arch trim bank membership mismatch.");
            var result=new Mesh[data.trims.Length];var slots=new HashSet<int>();
            for(int i=0;i<result.Length;i++){
                var t=data.trims[i];
                if(t.slot<0||t.slot>=data.surfaces.Length||!slots.Add(t.slot)||!members.Remove(t.mesh)||
                    t.mesh==null||AssetDatabase.GetAssetPath(t.mesh)!=asset||t.removed<=0||
                    t.mesh.subMeshCount!=1||t.mesh.GetTopology(0)!=MeshTopology.Triangles||
                    (long)t.mesh.GetIndexCount(0)+3L*t.removed!=data.surfaces[t.slot].indices)
                    throw new InvalidOperationException("F2 arch invalid trim index "+i);
                result[i]=t.mesh;
            }
            return result;
        }
        internal void SaveDependencies()
        {
            var paths=new SortedSet<string>(StringComparer.Ordinal);
            foreach(var list in new[]{surfaces,arches})foreach(var x in list){
                if(x.mesh==null||!EditorUtility.IsPersistent(x.mesh))throw new InvalidOperationException("Nonpersistent source "+x.path);
                string p=AssetDatabase.GetAssetPath(x.mesh);
                if(string.IsNullOrEmpty(p))throw new InvalidOperationException("Missing source "+x.path);
                paths.Add(p);
            }
            dependencyPaths=new string[paths.Count];paths.CopyTo(dependencyPaths);
            dependencyHashes=new string[dependencyPaths.Length];
            for(int i=0;i<dependencyPaths.Length;i++)dependencyHashes[i]=AssetDatabase.GetAssetDependencyHash(dependencyPaths[i]).ToString();
        }
        internal bool DependenciesMatch()
        {
            if(dependencyPaths==null||dependencyHashes==null||dependencyPaths.Length!=dependencyHashes.Length)return false;
            for(int i=0;i<dependencyPaths.Length;i++)
                if(AssetDatabase.GetAssetDependencyHash(dependencyPaths[i]).ToString()!=dependencyHashes[i])return false;
            return true;
        }
#endif
        internal static bool CaptureRequested
        {
            get {
#if UNITY_EDITOR
                if(!SessionState.GetBool(CaptureKey,false))return false;
                string path=SaveSystem.VrLabIsolatedSavePath;
                string safe=Path.GetFullPath(Path.Combine(Application.temporaryCachePath,"podz-vr-lab"))+Path.DirectorySeparatorChar;
                if(!Application.isPlaying||!SaveSystem.VrLabProfileActive||!SaveSystem.VrLabProfileCheats||
                    !DebugOverlay.TestMode||string.IsNullOrEmpty(path)||!Path.GetFullPath(path).StartsWith(safe,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("F2 arch capture requires armed isolated cheat profile.");
                return true;
#else
                return false;
#endif
            }
        }
    }

    internal static partial class RHEnvironment
    {
        internal sealed partial class Backdrop
        {
            // Generated chunks may contain supplemental visual arch triangles. If ANY
            // such geometry exists, decline the prepared path and preserve original scan.
            bool ArchTrimNoChunks()
            {
                foreach(var ch in _chunks.Values)if(ch.V.Count>0)return false;
                return true;
            }
            sealed class RuinsArchInputs
            {
                internal MeshFilter[] filters;
                internal PreparedRuinsArchTrims.State[] surfaces,arches;
                internal int[] rooms;
            }
            static string ArchTrimPath(Transform t,Transform root)
            {
                var parts=new Stack<string>();
                while(t!=root&&t!=null){parts.Push(t.GetSiblingIndex()+":"+t.name);t=t.parent;}
                return t==null?null:string.Join("/",parts);
            }
            PreparedRuinsArchTrims.State ArchTrimState(MeshFilter f,Transform localRoot,bool surface,string prefix)
            {
                var m=f.sharedMesh;
                var r=f.GetComponent<MeshRenderer>();
                return new PreparedRuinsArchTrims.State {
                    mesh=m,matrix=_world.worldToLocalMatrix*f.transform.localToWorldMatrix,
                    path=prefix+ArchTrimPath(f.transform,localRoot),
                    eligible=surface ? (m!=null&&m.isReadable&&m.subMeshCount==1&&m.GetTopology(0)==MeshTopology.Triangles&&
                        r!=null&&r.enabled&&r.sharedMaterial==_mountedSurface.Atmosphere) :
                        f.name=="ArchVoussoirs"&&f.transform.parent?.name=="OldMasonryArch",
                    hasCollider=f.GetComponent<Collider>()!=null,
                    vertices=m!=null?m.vertexCount:0,
                    indices=m!=null&&m.subMeshCount==1?checked((int)m.GetIndexCount(0)):0
                };
            }
            RuinsArchInputs GetRuinsArchInputs(List<MeshFilter> arches,List<int> room)
            {
                if(_level!=2||_mountedSurface==null||!ArchTrimNoChunks())return null;
                string preparedName="Prepared atlas props "+PreparedAtlasProps.Id(2,false);
                Transform props=null;
                foreach(Transform child in _host)if(child.name==preparedName&&child.gameObject.activeSelf&&child.TryGetComponent<PreparedAtlasProps>(out _)){
                    if(props!=null)return null;props=child;
                }
                if(props==null)return null;
                var fs=new List<MeshFilter>();var states=new List<PreparedRuinsArchTrims.State>();
                void Add(Transform root,string prefix){
                    foreach(var f in root.GetComponentsInChildren<MeshFilter>(false)){
                        fs.Add(f);states.Add(ArchTrimState(f,root,true,prefix));
                    }
                }
                Add(_mountedSurface.transform,"surface/");Add(props,"props/");
                var a=new PreparedRuinsArchTrims.State[arches.Count];
                for(int i=0;i<a.Length;i++)a[i]=ArchTrimState(arches[i],_world,false,"arch/");
                return new RuinsArchInputs{filters=fs.ToArray(),surfaces=states.ToArray(),arches=a,rooms=room.ToArray()};
            }
            static bool SameArchStates(PreparedRuinsArchTrims.State[] a,PreparedRuinsArchTrims.State[] b)
            {
                if(a==null||b==null||a.Length!=b.Length)return false;
                for(int i=0;i<a.Length;i++)if(!a[i].Same(b[i]))return false;
                return true;
            }
            bool TryMountRuinsArchTrims(RedesignView view,List<MeshFilter> arches,List<int> rooms,HashSet<MeshFilter> ready)
            {
                if(_level!=2||PreparedRuinsArchTrims.CaptureRequested)return false;
                var s=Resources.Load<PreparedRuinsArchTrims>(PreparedRuinsArchTrims.Resource);
                if(s==null)return false;
                var inputs=GetRuinsArchInputs(arches,rooms);
                if(inputs==null||s.layoutKey!=_propsKey||!SameArchStates(s.surfaces,inputs.surfaces)||
                    !SameArchStates(s.arches,inputs.arches)||s.rooms==null||s.rooms.Length!=rooms.Count||
                    s.replace==null||s.replace.Length!=arches.Count||s.trims==null||s.trims.Length==0||
                    s.connectedArch==null)return false;
#if UNITY_EDITOR
                if(!s.DependenciesMatch())return false;
#endif
                for(int n=0;n<rooms.Count;n++)if(s.rooms[n]!=rooms[n])return false;
                var used=new HashSet<int>();
                // Atomic validation of entire catalog BEFORE assigning any derived meshes.
                foreach(var t in s.trims){
                    if(t.slot<0||t.slot>=inputs.filters.Length||!used.Add(t.slot)||t.mesh==null||
                        !inputs.surfaces[t.slot].eligible||t.removed<=0||
                        t.mesh.subMeshCount!=1||t.mesh.GetTopology(0)!=MeshTopology.Triangles||
                        (long)t.mesh.GetIndexCount(0)+3L*t.removed!=inputs.surfaces[t.slot].indices)return false;
                }
                int removed=0;
                foreach(var t in s.trims){
                    inputs.filters[t.slot].sharedMesh=t.mesh;view.Triangles-=t.removed;removed+=t.removed;
                }
                // Same per-arch renderer/material and same physics construction as original.
                // Persistent assets are NOT members of view.Meshes (that collection is destroyed).
                _ruinArchModule=s.connectedArch;
                for(int n=0;n<arches.Count;n++)if(s.replace[n]){
                    EmitConnectedRuinArch(view,arches[n],rooms[n],n);ready.Add(arches[n]);
                }
                Debug.Log($"[Prepared F2 arch trims] MOUNT_PASS filters={s.trims.Length}, removed={removed}, modules={ready.Count}/{arches.Count}; physics unchanged.");
                return true;
            }
#if UNITY_EDITOR
            const string ArchTrimFolder="Assets/Game/Dungeon/Locations/Resources/Locations/PreparedRuinsArches";
            const string ArchTrimFile=ArchTrimFolder+"/TrimCatalog.asset";
            static void EnsureArchTrimFolder(string folder)
            {
                if(AssetDatabase.IsValidFolder(folder))return;
                string parent=Path.GetDirectoryName(folder).Replace('\\','/');
                EnsureArchTrimFolder(parent);
                if(string.IsNullOrEmpty(AssetDatabase.CreateFolder(parent,Path.GetFileName(folder))))throw new IOException(folder);
            }
            void CaptureRuinsArchTrimResult(RuinsArchInputs inputs,List<MeshFilter> arches,HashSet<MeshFilter> ready)
            {
                if(!PreparedRuinsArchTrims.CaptureRequested||inputs==null||_ruinArchModule==null)
                    throw new InvalidOperationException("F2 arch capture requires mounted surface+props and no generated chunks.");
                if(File.Exists(ArchTrimFile))throw new IOException("F2 arch catalog already exists; preserve its GUID and review before re-baking.");
                var data=ScriptableObject.CreateInstance<PreparedRuinsArchTrims>();
                data.layoutKey=_propsKey;data.surfaces=inputs.surfaces;data.arches=inputs.arches;data.rooms=inputs.rooms;
                data.replace=new bool[arches.Count];for(int i=0;i<arches.Count;i++)data.replace[i]=ready.Contains(arches[i]);
                data.SaveDependencies();
                var changed=new List<(int slot,Mesh mesh,int removed)>();
                for(int i=0;i<inputs.filters.Length;i++){
                    var before=inputs.surfaces[i];var after=inputs.filters[i].sharedMesh;
                    if(after==before.mesh)continue;
                    if(!before.eligible||after==null||after.subMeshCount!=1||after.GetTopology(0)!=MeshTopology.Triangles)
                        throw new InvalidOperationException("Unexpected F2 trim "+before.path);
                    int removed=(before.indices-(int)after.GetIndexCount(0))/3;
                    if(removed<=0)throw new InvalidOperationException("Non-removing arch trim "+before.path);
                    changed.Add((i,after,removed));
                }
                if(changed.Count==0||ready.Count==0)throw new InvalidOperationException("No F2 arch replacement captured.");
                // Validate exact indexed mesh bytes on clones; never touch originals.
                Mesh Clone(Mesh mesh,string name){
                    var copy=name=="ConnectedArch"?Object.Instantiate(mesh):PreparedMeshExactStorage.OptimizeCopy(mesh);copy.name=name;
                    var a=PreparedMeshExactStorage.IndexedSha(PreparedMeshExactStorage.Read(mesh));
                    var b=PreparedMeshExactStorage.IndexedSha(PreparedMeshExactStorage.Read(copy));
                    if(a!=b)throw new InvalidOperationException("Exact F2 arch clone failed: "+name);
                    return copy;
                }
                var copies=new List<Mesh>();var records=new List<PreparedRuinsArchTrims.Trim>();
                long tris=0;int removedTotal=0;
                foreach(var x in changed){
                    var m=Clone(x.mesh,x.slot.ToString("D3")+"_Trimmed_"+x.mesh.name);
                    copies.Add(m);records.Add(new PreparedRuinsArchTrims.Trim{slot=x.slot,mesh=m,removed=x.removed});
                    tris+=(long)m.GetIndexCount(0)/3;removedTotal+=x.removed;
                }
                var common=Clone(_ruinArchModule,"ConnectedArch");
                copies.Add(common);data.connectedArch=common;data.trims=records.ToArray();
                EnsureArchTrimFolder(ArchTrimFolder);
                AssetDatabase.CreateAsset(data,ArchTrimFile);
                foreach(var m in copies)AssetDatabase.AddObjectToAsset(m,data);
                EditorUtility.SetDirty(data);AssetDatabase.SaveAssets();
                Debug.Log($"[Prepared F2 arch trims] CAPTURE_PASS filters={records.Count}, triangles={tris}, removed={removedTotal}, modules={ready.Count}/{arches.Count}, shared={common.GetIndexCount(0)/3}");
            }
#endif
        }
    }
}


