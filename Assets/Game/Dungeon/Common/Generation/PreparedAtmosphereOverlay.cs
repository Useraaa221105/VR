using System;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using System.IO;
using System.Security.Cryptography;
using UnityEditor;
#endif
namespace Podz
{
    // Fixed-floor persistent legacy detail overlay. F3 and a changed/missing
    // catalog keep the original builder; this never owns collision or gameplay.
    public sealed class PreparedAtmosphereOverlay : ScriptableObject
    {
        internal const string CaptureKey="Podz.CapturePreparedAtmosphereOverlay";
        internal const string Root="Locations/PreparedAtmosphereOverlay";
        const string VisualName="Three opaque same-scene detail layers";
        static readonly string[] Names={"Structure","Local accents","Edges and inlays"};
        [SerializeField] int floor,roomAccents,passageAccents,triangles;
        [SerializeField] string layoutSignature,sourceDigest;
        [SerializeField] Material sourceStock;
        [SerializeField] GameObject visual;
        [SerializeField] Mesh[] meshes;
        [SerializeField] Material[] materials;
        [SerializeField] Bounds[] meshBounds;
        [SerializeField] int[] vertexCounts,indexCounts;
        internal static bool FixedFloor(int level)=>level==1||level==2||level==4;
        static string ResourcePath(int level)=>Root+"/Floor_"+level+"/Catalog";

        // Match exactly the data consumed by the generator, in its order.
        // The first eight eligible passages and their actual local transform
        // matter. No layout or random state is modified by this signature.
        internal static string Signature(Transform world,FloorLayout layout,int level,DragonArenaLayout arena)
        {
            if(world==null||!FixedFloor(level))return null;
            var b=new StringBuilder("atmosphere-v1/").Append(level);
            void F(float x)=>b.Append('/').Append(BitConverter.SingleToInt32Bits(x).ToString("X8",System.Globalization.CultureInfo.InvariantCulture));
            void V(Vector3 v){F(v.x);F(v.y);F(v.z);}
            void Q(Quaternion q){F(q.x);F(q.y);F(q.z);F(q.w);}
            if(level<4)
            {
                if(layout==null)return null;
                b.Append("/rooms/").Append(layout.Rooms.Count);
                for(int i=0;i<layout.Rooms.Count;i++)
                {
                    var room=layout.Rooms[i];
                    V(world.InverseTransformPoint(new Vector3(room.center.x,room.min.y,room.center.z)));
                    V(room.size);
                }
                int count=0;
                foreach(Transform t in world)
                {
                    if(count>=8)break;
                    string n=t.name;
                    if(!(n.StartsWith("CavePassage_",StringComparison.Ordinal)||
                         n.StartsWith("RuinsPassage_",StringComparison.Ordinal)||
                         n.StartsWith("Corridor_",StringComparison.Ordinal)))continue;
                    if(Vector3.Dot(t.up,Vector3.up)<.99f)continue;
                    float s=count%2==0?1f:-1f;
                    b.Append("/passage/").Append(n);
                    Q(Quaternion.Inverse(world.rotation)*t.rotation);
                    V(world.InverseTransformPoint(t.TransformPoint(new Vector3(s*1.14f,2.19f,0))));
                    count++;
                }
                b.Append("/passages/").Append(count);
            }
            else
            {
                if(arena==null)return null;
                V(world.InverseTransformPoint(arena.transform.position));
                F(arena.InteriorSize);F(arena.WallHeight);
            }
            return b.ToString();
        }

        static bool Identity(Transform t)=>t.localPosition.Equals(Vector3.zero)&&
            t.localRotation.Equals(Quaternion.identity)&&t.localScale.Equals(Vector3.one);

        bool ValidVisual()
        {
            if(!FixedFloor(floor)||string.IsNullOrEmpty(layoutSignature)||string.IsNullOrEmpty(sourceDigest)||
               sourceStock==null||visual==null||!visual.activeSelf||visual.transform.childCount!=3||
               !Identity(visual.transform)||visual.GetComponentsInChildren<Collider>(true).Length!=0||
               visual.GetComponentsInChildren<MonoBehaviour>(true).Length!=0||
               visual.GetComponentsInChildren<MeshFilter>(true).Length!=3||
               visual.GetComponentsInChildren<Renderer>(true).Length!=3||
               meshes==null||materials==null||meshBounds==null||vertexCounts==null||indexCounts==null||
               meshes.Length!=3||materials.Length!=3||meshBounds.Length!=3||vertexCounts.Length!=3||indexCounts.Length!=3)
                return false;
            int count=0;
            for(int i=0;i<3;i++)
            {
                var child=visual.transform.GetChild(i);
                if(child.name!=Names[i]||child.childCount!=0||!child.gameObject.activeSelf||!Identity(child)||
                   !child.TryGetComponent<MeshFilter>(out var filter)||!child.TryGetComponent<MeshRenderer>(out var r)||
                   !r.enabled||r.forceRenderingOff||r.shadowCastingMode!=ShadowCastingMode.Off||r.receiveShadows||
                   r.lightProbeUsage!=LightProbeUsage.Off||r.reflectionProbeUsage!=ReflectionProbeUsage.Off||
                   meshes[i]==null||materials[i]==null||filter.sharedMesh!=meshes[i]||r.sharedMaterial!=materials[i]||
                   meshes[i].name!="Atmosphere/"+Names[i]||meshes[i].subMeshCount!=1||
                   meshes[i].GetTopology(0)!=MeshTopology.Triangles||meshes[i].vertexCount!=vertexCounts[i]||
                   meshes[i].GetIndexCount(0)!=(uint)indexCounts[i]||indexCounts[i]<=0||indexCounts[i]%3!=0||
                   !meshes[i].bounds.Equals(meshBounds[i])||materials[i].shader!=sourceStock.shader)return false;
                count+=indexCounts[i]/3;
            }
            return count==triangles&&count>0&&count<=DungeonAtmosphereOverlay.TriangleLimit;
        }

        internal static bool TryMount(int level,string key,Material stock,Transform host,
            out Transform mounted,out int rooms,out int passages,out int triangleCount)
        {
            mounted=null;rooms=passages=triangleCount=0;
            if(!FixedFloor(level)||string.IsNullOrEmpty(key)||stock==null||host==null)return false;
            var d=Resources.Load<PreparedAtmosphereOverlay>(ResourcePath(level));
            if(d==null||d.floor!=level||d.layoutSignature!=key||d.sourceStock!=stock||!d.ValidVisual())return false;
#if UNITY_EDITOR
            if(SessionState.GetBool("Podz.SkipPreparedAtmosphereOverlay",false)||!d.SourceCurrent())return false;
#endif
            mounted=Instantiate(d.visual,host,false).transform;
            // Redesign masks the exact old hierarchy; legacy control can show it.
            mounted.name=VisualName;
            rooms=d.roomAccents;passages=d.passageAccents;triangleCount=d.triangles;
            Debug.Log($"[Prepared atmosphere] MOUNT_PASS floor={level}, renderers=3, triangles={triangleCount}");
            return true;
        }

        internal static bool CaptureRequested(int level)
        {
#if UNITY_EDITOR
            if(!FixedFloor(level)||!SessionState.GetBool(CaptureKey,false))return false;
            string path=SaveSystem.VrLabIsolatedSavePath;
            string safe=Path.GetFullPath(Path.Combine(Application.temporaryCachePath,"podz-vr-lab"))+Path.DirectorySeparatorChar;
            if(!Application.isPlaying||!SaveSystem.VrLabProfileExpected||!SaveSystem.VrLabProfileActive||
               !SaveSystem.VrLabProfileCheats||!DebugOverlay.TestMode||string.IsNullOrEmpty(path)||
               !Path.GetFullPath(path).StartsWith(safe,StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Atmosphere capture requires armed isolated cheat Play.");
            return true;
#else
            return false;
#endif
        }

#if UNITY_EDITOR
        const string AssetRoot="Assets/Game/Dungeon/Locations/Resources/";
        const string ScriptRoot="Assets/Game/Dungeon/Common/Generation/";
        static string AssetFolder(int level)=>AssetRoot+Root+"/Floor_"+level;
        public static void ArmCapture()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling)
                throw new InvalidOperationException("Arm atmosphere capture in idle Edit Mode.");
            SessionState.SetBool(CaptureKey,true);
        }
        public static void DisarmCapture()=>SessionState.EraseBool(CaptureKey);

        static void Folder(string p)
        {
            if(AssetDatabase.IsValidFolder(p))return;
            string parent=Path.GetDirectoryName(p).Replace('\\','/');
            Folder(parent);
            if(string.IsNullOrEmpty(AssetDatabase.CreateFolder(parent,Path.GetFileName(p))))throw new IOException(p);
        }

        static string ComputeSourceDigest(Material stock)
        {
            if(stock==null||!EditorUtility.IsPersistent(stock))return null;
            string material=AssetDatabase.GetAssetPath(stock);
            if(string.IsNullOrEmpty(material))return null;
            using var sha=SHA256.Create();
            string FileHash(string path)=>BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path)));
            return FileHash(ScriptRoot+"DungeonAtmosphereOverlay.cs")+"|"+
                FileHash(ScriptRoot+"PreparedAtmosphereOverlay.cs")+"|"+
                material+":"+AssetDatabase.GetAssetDependencyHash(material).ToString();
        }
        bool SourceCurrent()
        {
            try{return !string.IsNullOrEmpty(sourceDigest)&&sourceDigest==ComputeSourceDigest(sourceStock);}
            catch{return false;}
        }

        static void Require(bool ok,string what)
        {if(!ok)throw new InvalidOperationException("Prepared atmosphere: "+what);}

        static void ExactMesh(Mesh before,Mesh after)
        {
            Require(before!=null&&after!=null&&before.isReadable&&after.isReadable&&before.subMeshCount==1&&
                after.subMeshCount==1&&before.GetTopology(0)==after.GetTopology(0)&&before.bounds.Equals(after.bounds),"mesh/bounds mismatch");
            var av=before.vertices;var bv=after.vertices;var an=before.normals;var bn=after.normals;
            var a=before.GetIndices(0);var b=after.GetIndices(0);
            Require(a.Length==b.Length&&av.Length==bv.Length&&an.Length==bn.Length,"mesh counts changed");
            for(int i=0;i<a.Length;i++)Require(a[i]==b[i],"index changed "+i);
            for(int i=0;i<av.Length;i++)Require(av[i].Equals(bv[i]),"vertex changed "+i);
            for(int i=0;i<an.Length;i++)Require(an[i].Equals(bn[i]),"normal changed "+i);
            // Draw() authored only positions/normals and triangle indices; check
            // no unexpected streams appeared in a copied mesh.
            Require(before.vertexAttributeCount==after.vertexAttributeCount,"vertex stream count changed");
            for(int i=0;i<before.vertexAttributeCount;i++)
                Require(before.GetVertexAttribute(i).Equals(after.GetVertexAttribute(i)),"vertex stream changed "+i);
        }

        internal static void Bake(int level,string key,Material stock,Transform source,int rooms,int passages,int triangleCount)
        {
            if(!CaptureRequested(level))return;
            Require(!string.IsNullOrEmpty(key)&&source!=null&&source.childCount==3&&stock!=null&&EditorUtility.IsPersistent(stock),
                "capture requires persistent stock and 3 children");
            string dir=AssetFolder(level),path=dir+"/Catalog.asset",prefab=dir+"/Overlay.prefab";
            var existing=AssetDatabase.LoadAssetAtPath<PreparedAtmosphereOverlay>(path);
            if(existing!=null)
            {
                // Re-capture an owned catalog in place, preserving native local IDs.
                Require(existing.floor==level&&existing.ValidVisual()&&AssetDatabase.GetAssetPath(existing.visual)==prefab,
                    "existing catalog malformed; refuse arbitrary overwrite");
                for(int i=0;i<3;i++)
                    Require(AssetDatabase.GetAssetPath(existing.meshes[i])==path&&AssetDatabase.GetAssetPath(existing.materials[i])==path,
                        "existing subasset outside owned catalog");
            }
            else Require(!File.Exists(path)&&!File.Exists(prefab),"unexpected existing output");
            var stagedMeshes=new Mesh[3];var stagedMaterials=new Material[3];
            var vertex=new int[3];var counts=new int[3];var boxes=new Bounds[3];
            GameObject clone=null;var d=existing;int measured=0;
            try{
                for(int i=0;i<3;i++)
                {
                    var t=source.GetChild(i);var f=t.GetComponent<MeshFilter>();var r=t.GetComponent<MeshRenderer>();
                    Require(t.name==Names[i]&&t.childCount==0&&Identity(t)&&f!=null&&r!=null,"source tree "+i);
                    Require(f.sharedMesh!=null&&f.sharedMesh.isReadable&&f.sharedMesh.subMeshCount==1&&
                        f.sharedMesh.GetTopology(0)==MeshTopology.Triangles&&r.sharedMaterial!=null&&
                        r.shadowCastingMode==ShadowCastingMode.Off&&!r.receiveShadows&&r.lightProbeUsage==LightProbeUsage.Off&&
                        r.reflectionProbeUsage==ReflectionProbeUsage.Off,"source mesh/renderer "+i);
                    stagedMeshes[i]=Instantiate(f.sharedMesh);stagedMeshes[i].name=f.sharedMesh.name;
                    stagedMaterials[i]=new Material(r.sharedMaterial){name=r.sharedMaterial.name};
                    ExactMesh(f.sharedMesh,stagedMeshes[i]);
                    vertex[i]=f.sharedMesh.vertexCount;counts[i]=(int)f.sharedMesh.GetIndexCount(0);boxes[i]=f.sharedMesh.bounds;
                    measured+=counts[i]/3;
                }
                Require(measured==triangleCount&&measured>0&&measured<=DungeonAtmosphereOverlay.TriangleLimit,"triangle count mismatch");
                string digest=ComputeSourceDigest(stock);Require(!string.IsNullOrEmpty(digest),"source hash missing");
                clone=Instantiate(source.gameObject);clone.name=VisualName;
                clone.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);clone.transform.localScale=Vector3.one;
                clone.SetActive(true);Folder(dir);
                bool first=d==null;
                if(first)
                {
                    d=CreateInstance<PreparedAtmosphereOverlay>();d.floor=level;
                    d.meshes=new Mesh[3];d.materials=new Material[3];AssetDatabase.CreateAsset(d,path);
                }
                for(int i=0;i<3;i++)
                {
                    if(first)
                    {
                        d.meshes[i]=stagedMeshes[i];d.materials[i]=stagedMaterials[i];
                        AssetDatabase.AddObjectToAsset(d.meshes[i],d);AssetDatabase.AddObjectToAsset(d.materials[i],d);
                    }
                    else
                    {
                        EditorUtility.CopySerialized(stagedMeshes[i],d.meshes[i]);EditorUtility.SetDirty(d.meshes[i]);
                        EditorUtility.CopySerialized(stagedMaterials[i],d.materials[i]);EditorUtility.SetDirty(d.materials[i]);
                    }
                    var child=clone.transform.GetChild(i);
                    child.GetComponent<MeshFilter>().sharedMesh=d.meshes[i];
                    child.GetComponent<MeshRenderer>().sharedMaterial=d.materials[i];
                    ExactMesh(source.GetChild(i).GetComponent<MeshFilter>().sharedMesh,d.meshes[i]);
                }
                d.layoutSignature=key;d.sourceDigest=digest;d.sourceStock=stock;
                d.roomAccents=rooms;d.passageAccents=passages;d.triangles=triangleCount;
                d.vertexCounts=vertex;d.indexCounts=counts;d.meshBounds=boxes;
                d.visual=PrefabUtility.SaveAsPrefabAsset(clone,prefab);
                EditorUtility.SetDirty(d);AssetDatabase.SaveAssets();
                Require(d.ValidVisual()&&d.SourceCurrent(),"saved catalog verification");
                Debug.Log($"[Prepared atmosphere] CAPTURE_PASS floor={level}, renderers=3, triangles={triangleCount}");
            }
            finally{
                if(clone!=null)DestroyImmediate(clone);
                foreach(var m in stagedMeshes)if(m!=null&&!EditorUtility.IsPersistent(m))DestroyImmediate(m);
                foreach(var m in stagedMaterials)if(m!=null&&!EditorUtility.IsPersistent(m))DestroyImmediate(m);
            }
        }

        public static string VerifyCatalogs()
        {
            var lines=new System.Collections.Generic.List<string>();
            foreach(int level in new[]{1,2,4})
            {
                string p=AssetFolder(level)+"/Catalog.asset";
                var d=AssetDatabase.LoadAssetAtPath<PreparedAtmosphereOverlay>(p);
                Require(d!=null&&d.floor==level&&d.ValidVisual()&&d.SourceCurrent(),"missing/stale catalog "+level);
                for(int i=0;i<3;i++)Require(AssetDatabase.GetAssetPath(d.meshes[i])==p&&AssetDatabase.GetAssetPath(d.materials[i])==p,"subasset path "+level+"/"+i);
                lines.Add($"floor={level}; renderers=3; triangles={d.triangles}; rooms={d.roomAccents}; passages={d.passageAccents}; PASS");
            }
            return string.Join("\n",lines);
        }

        sealed class BuildGuard : UnityEditor.Build.IPreprocessBuildWithReport
        {
            public int callbackOrder=>0;
            public void OnPreprocessBuild(UnityEditor.Build.Reporting.BuildReport report)
            {
                // Missing catalog keeps the legacy fallback, but a stale
                // persistent one may not silently enter a release.
                foreach(int level in new[]{1,2,4})
                {
                    var d=AssetDatabase.LoadAssetAtPath<PreparedAtmosphereOverlay>(AssetFolder(level)+"/Catalog.asset");
                    if(d!=null&&(!d.ValidVisual()||!d.SourceCurrent()))
                        throw new UnityEditor.Build.BuildFailedException("Prepared atmosphere source changed; recapture floor "+level);
                }
            }
        }
#endif
    }
}
