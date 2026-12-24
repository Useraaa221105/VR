using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
#if UNITY_EDITOR
using System.IO;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
#endif

namespace Podz
{
    // Prepared render-only asset; no callbacks, physics or gameplay state.
    public sealed class F1PassagePreparedLayout : MonoBehaviour
    {
        const int Version = 1;
        const string Resource = "DungeonRedesign/F1PassageKit";
        const string Prepared = Resource + "/PreparedRuntime";
        const string OpaqueNode = "F1 Passage combined opaque";
        [SerializeField] int format;
        [SerializeField] string key, sourceHash;
        [SerializeField] MeshRenderer opaque;
        [SerializeField] MeshRenderer[] glass;
        [SerializeField] int opaqueTriangles, allTriangles;

        static string KeyName(string k) => k.Substring(k.LastIndexOf('/') + 1);
        static bool Unit(Transform t) => t.localPosition.Equals(Vector3.zero) &&
            t.localRotation.Equals(Quaternion.identity) && t.localScale.Equals(Vector3.one);
        static int Tris(Mesh m, int sub) => checked((int)m.GetIndexCount(sub) / 3);
        static bool OneMesh(Mesh m) => m != null && m.subMeshCount == 1 &&
            m.GetTopology(0) == MeshTopology.Triangles && m.GetIndexCount(0) != 0 &&
            m.GetIndexCount(0) % 3 == 0 && m.vertexCount > 0 &&
            m.HasVertexAttribute(VertexAttribute.Position) && m.HasVertexAttribute(VertexAttribute.Normal) &&
            m.HasVertexAttribute(VertexAttribute.Color);
        static bool Lamp(string n) => n.StartsWith("Lantern_",StringComparison.Ordinal) &&
            int.TryParse(n.Substring(8),out int i) && i >= 0 && i <= 2;
        static bool RendererOK(MeshRenderer r,Material m) => r != null && r.enabled &&
            r.gameObject.activeSelf && r.sharedMaterials.Length == 1 && r.sharedMaterial == m &&
            r.shadowCastingMode == ShadowCastingMode.Off && r.receiveShadows &&
            r.GetComponent<MeshFilter>() != null;

        bool Valid(string k,Material art,Material pane)
        {
            if (format != Version || key != k || string.IsNullOrEmpty(sourceHash) || sourceHash.Length != 64 ||
                name != KeyName(k) || !Unit(transform) || !gameObject.activeSelf ||
                art == null || pane == null || glass == null || glass.Length > 4 ||
                transform.childCount != glass.Length + 1 ||
                GetComponentsInChildren<Collider>(true).Length != 0 ||
                GetComponentsInChildren<Rigidbody>(true).Length != 0 ||
                GetComponentsInChildren<Light>(true).Length != 0 ||
                GetComponentsInChildren<MonoBehaviour>(true).Length != 1 ||
                GetComponentsInChildren<MeshFilter>(true).Length != glass.Length + 1 ||
                GetComponentsInChildren<MeshRenderer>(true).Length != glass.Length + 1 ||
                !RendererOK(opaque,art) || opaque.name != OpaqueNode || opaque.transform.parent != transform ||
                opaque.transform.childCount != 0 || !Unit(opaque.transform)) return false;
            var mesh = opaque.GetComponent<MeshFilter>().sharedMesh;
            if (!OneMesh(mesh) || Tris(mesh,0) != opaqueTriangles || opaqueTriangles <= 0) return false;
            int total = opaqueTriangles;
            var seen = new HashSet<MeshRenderer>();
            for(int i=0;i<glass.Length;i++)
            {
                var r = glass[i];
                if (!RendererOK(r,pane) || !seen.Add(r) || !Lamp(r.name) || r.transform.parent != transform ||
                    r.transform.childCount != 0 || r.transform.GetSiblingIndex() != i ||
                    !r.transform.localScale.Equals(Vector3.one)) return false;
                var g=r.GetComponent<MeshFilter>().sharedMesh;
                if(!OneMesh(g))return false;
                total+=Tris(g,0);
            }
            return total==allTriangles;
        }

        internal static GameObject TryInstantiate(Transform parent,string key)
        {
            if(!Application.isPlaying || parent==null || parent.GetComponentInParent<RedesignView>()==null ||
                Array.IndexOf(Environment.GetCommandLineArgs(),"-podz-f1-passage-unbaked")>=0) return null;
#if UNITY_EDITOR
            if(SessionState.GetBool("Podz.SkipPreparedF1Passages",false))return null;
#endif
            GameObject go=null;
            try
            {
                var prefab=Resources.Load<GameObject>(Prepared+"/"+key);
                if(prefab==null)return null;
                var art=Resources.Load<Material>(Resource+"/PassageArt");
                var pane=Resources.Load<Material>(Resource+"/PassageGlass");
                if(!prefab.TryGetComponent<F1PassagePreparedLayout>(out var info)||!info.Valid(key,art,pane))
                {Debug.LogWarning("[F1 prepared passage] invalid "+key+"; original path.");return null;}
#if UNITY_EDITOR
                if(info.sourceHash!=SourceHash(key))
                {Debug.LogWarning("[F1 prepared passage] source changed "+key+"; original path.");return null;}
#endif
                go=Object.Instantiate(prefab,parent,false);go.name=prefab.name;
                Debug.Log($"[F1 prepared passage] {key}: {info.allTriangles} tris, 1 opaque + {info.glass.Length} glass draws; no runtime combine.");
                return go;
            }
            catch(Exception e)
            {
                if(go!=null){go.SetActive(false);Object.Destroy(go);}
                Debug.LogWarning("[F1 prepared passage] fallback "+key+": "+e.Message);
                return null;
            }
        }

#if UNITY_EDITOR
        const string Dir="Assets/Game/Dungeon/Redesign/Resources/"+Resource;
        const string OutDir=Dir+"/PreparedRuntime";
        const string BankPath=OutDir+"/PassageMeshes.asset";
        static string SourcePath(string k)=>Dir+"/"+k+".prefab";
        static string OutputPath(string k)=>OutDir+"/"+k+".prefab";
        static IEnumerable<string> Keys()
        {
            for(int i=0;i<7;i++)yield return "Bridges/Bridge_"+i;
            for(int i=0;i<4;i++)yield return "Arches/Arch_"+i;
        }
        static readonly Dictionary<string,(Hash128 imported,string portable)> hashCache=new();
        static string SourceHash(string k)
        {
            string path=SourcePath(k);var imported=AssetDatabase.GetAssetDependencyHash(path);
            if(hashCache.TryGetValue(k,out var prior)&&prior.imported.Equals(imported))return prior.portable;
            var files=new SortedSet<string>(AssetDatabase.GetDependencies(path,true),StringComparer.Ordinal){path};
            using var buffer=new MemoryStream();using var sha=SHA256.Create();
            using(var writer=new BinaryWriter(buffer,System.Text.Encoding.UTF8,true))
                foreach(var file in files)
                {
                    if(!file.StartsWith(Dir+"/",StringComparison.Ordinal)||
                       (!file.EndsWith(".prefab",StringComparison.Ordinal)&&!file.EndsWith(".asset",StringComparison.Ordinal)&&!file.EndsWith(".shader",StringComparison.Ordinal)&&!file.EndsWith(".mat",StringComparison.Ordinal)))continue;
                    writer.Write(file);
                    using(var src=File.OpenRead(file))writer.Write(sha.ComputeHash(src));
                    using(var meta=File.OpenRead(file+".meta"))writer.Write(sha.ComputeHash(meta));
                }
            buffer.Position=0;var digest=BitConverter.ToString(sha.ComputeHash(buffer)).Replace("-","");
            hashCache[k]=(imported,digest);return digest;
        }

        sealed class Source
        {
            internal GameObject Root;
            internal readonly List<MeshFilter> Solid=new(), Lamps=new();
            internal int Opaque, Glass;
        }
        static Source Inspect(string key,Material art,Material pane)
        {
            var root=AssetDatabase.LoadAssetAtPath<GameObject>(SourcePath(key));
            if(root==null||!Unit(root.transform)||root.name!=KeyName(key)||!root.activeSelf||root.layer!=0||
               root.GetComponentsInChildren<Collider>(true).Length!=0||
               root.GetComponentsInChildren<Rigidbody>(true).Length!=0||
               root.GetComponentsInChildren<Light>(true).Length!=0||
               root.GetComponentsInChildren<MonoBehaviour>(true).Length!=0)
                throw new InvalidOperationException("Unrecognized source passage "+key);
            var s=new Source{Root=root};
            var filters=root.GetComponentsInChildren<MeshFilter>(false);
            if(filters.Length!=root.GetComponentsInChildren<MeshFilter>(true).Length||
               filters.Length!=root.GetComponentsInChildren<MeshRenderer>(true).Length)
                throw new InvalidOperationException("Unexpected inactive/nonmesh renderer "+key);
            foreach(var f in filters)
            {
                var r=f.GetComponent<MeshRenderer>();var m=f.sharedMesh;
                if(r==null||m==null||!m.isReadable||!r.enabled||f.gameObject.layer!=0||
                   r.shadowCastingMode!=ShadowCastingMode.Off||!r.receiveShadows||
                   r.probeAnchor!=null||r.lightProbeProxyVolumeOverride!=null||
                   m.normals.Length!=m.vertexCount||m.colors.Length!=m.vertexCount||
                   (m.uv.Length!=0&&m.uv.Length!=m.vertexCount))
                    throw new InvalidOperationException("Unsupported source part "+key+"/"+f.name);
                var block=new MaterialPropertyBlock();r.GetPropertyBlock(block);
                if(!block.isEmpty)throw new InvalidOperationException("Source MPB "+f.name);
                var mats=r.sharedMaterials;
                for(int i=0;i<mats.Length;i++)
                {block.Clear();r.GetPropertyBlock(block,i);if(!block.isEmpty)throw new InvalidOperationException("Source submesh MPB "+f.name);}
                for(int i=0;i<m.subMeshCount;i++)
                    if(m.GetTopology(i)!=MeshTopology.Triangles||m.GetIndexCount(i)==0||m.GetIndexCount(i)%3!=0)
                        throw new InvalidOperationException("Source topology "+f.name);
                var matrix=root.transform.worldToLocalMatrix*f.transform.localToWorldMatrix;
                var x=matrix.MultiplyVector(Vector3.right);var y=matrix.MultiplyVector(Vector3.up);var z=matrix.MultiplyVector(Vector3.forward);
                if(matrix.determinant<=0||x.sqrMagnitude<=0.000001f||
                   Mathf.Abs(x.magnitude-y.magnitude)>.0001f||Mathf.Abs(x.magnitude-z.magnitude)>.0001f||
                   Mathf.Abs(Vector3.Dot(x.normalized,y.normalized))>.0001f||Mathf.Abs(Vector3.Dot(x.normalized,z.normalized))>.0001f||
                   Mathf.Abs(Vector3.Dot(y.normalized,z.normalized))>.0001f)
                    throw new InvalidOperationException("Unsupported source transform "+f.name);
                if(m.subMeshCount==1&&mats.Length==1&&mats[0]==art)s.Solid.Add(f);
                else if(m.subMeshCount==2&&mats.Length==2&&mats[0]==art&&mats[1]==pane&&Lamp(f.name)&&
                    f.transform.parent==root.transform&&f.transform.childCount==0&&f.transform.localScale.Equals(Vector3.one))
                {s.Lamps.Add(f);s.Glass+=Tris(m,1);}
                else throw new InvalidOperationException("Unexpected material/lantern hierarchy "+f.name);
                s.Opaque+=Tris(m,0);
            }
            var anchors=new List<Transform>();
            foreach(var t in root.GetComponentsInChildren<Transform>(true))if(Lamp(t.name))anchors.Add(t);
            if(s.Solid.Count<2||s.Lamps.Count>4||anchors.Count!=s.Lamps.Count)throw new InvalidOperationException("Part/anchor count "+key);
            for(int i=0;i<anchors.Count;i++)if(anchors[i]!=s.Lamps[i].transform)throw new InvalidOperationException("Anchor order "+key);
            return s;
        }

        static List<MeshFilter> OpaqueParts(Source s){var parts=new List<MeshFilter>(s.Solid);parts.AddRange(s.Lamps);return parts;}
        static Mesh MakeOpaque(Source s)
        {
            var parts=OpaqueParts(s);var ci=new CombineInstance[parts.Count];
            for(int i=0;i<parts.Count;i++)
            {ci[i].mesh=parts[i].sharedMesh;ci[i].subMeshIndex=0;ci[i].transform=s.Root.transform.worldToLocalMatrix*parts[i].transform.localToWorldMatrix;}
            var mesh=new Mesh{name=s.Root.name+" combined opaque",indexFormat=IndexFormat.UInt32};
            try
            {
                mesh.CombineMeshes(ci,true,true,false);
                if(mesh.subMeshCount!=1||Tris(mesh,0)!=s.Opaque)throw new InvalidOperationException("Opaque triangle count.");
                return PreparedMeshExactStorage.CompactAndDestroyTransient(mesh);
            }
            catch{Object.DestroyImmediate(mesh);throw;}
        }
        static void GlassChannels(Mesh mesh)
        {
            var expected=new[]{new VertexAttributeDescriptor(VertexAttribute.Position,VertexAttributeFormat.Float32,3,0),
                new VertexAttributeDescriptor(VertexAttribute.Normal,VertexAttributeFormat.Float32,3,0),
                new VertexAttributeDescriptor(VertexAttribute.Color,VertexAttributeFormat.Float32,4,0),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0,VertexAttributeFormat.Float32,2,0)};
            Equal(expected,mesh.GetVertexAttributes(),"Glass channel descriptors");
            if(mesh.blendShapeCount!=0||mesh.bindposes.Length!=0)throw new InvalidOperationException("Skinned glass.");
        }

        static int[] GlassIndices(Mesh src,out List<int> keep)
        {
            GlassChannels(src);
            keep=new List<int>();var remap=new Dictionary<int,int>();var ix=src.GetTriangles(1);
            for(int i=0;i<ix.Length;i++)
            {
                int old=ix[i];
                if(old<0||old>=src.vertexCount)throw new InvalidOperationException("Glass index out of range.");
                if(!remap.TryGetValue(old,out int next)){next=keep.Count;remap.Add(old,next);keep.Add(old);}
                ix[i]=next;
            }
            return ix;
        }

        static T[] SelectVertices<T>(T[] src,List<int> keep)
        {
            var vals=new T[keep.Count];
            for(int i=0;i<vals.Length;i++)vals[i]=src[keep[i]];
            return vals;
        }

        static Mesh MakeGlass(Mesh src)
        {
            var ix=GlassIndices(src,out var keep);
            var mesh=new Mesh{name=src.name+" glass-only",indexFormat=src.indexFormat};
            try
            {
                mesh.vertices=SelectVertices(src.vertices,keep);
                mesh.normals=SelectVertices(src.normals,keep);
                mesh.colors=SelectVertices(src.colors,keep);
                mesh.uv=SelectVertices(src.uv,keep);
                mesh.subMeshCount=1;mesh.SetTriangles(ix,0,false);
                // Keep original full local bounds, including removed opaque vertices, for sorting/culling.
                mesh.bounds=src.bounds;
                VerifyGlass(src,mesh);
                return mesh;
            }
            catch{Object.DestroyImmediate(mesh);throw;}
        }

        static void GlassState(MeshRenderer to,MeshRenderer from,Material pane)
        {
            to.sharedMaterial=pane;to.shadowCastingMode=from.shadowCastingMode;to.receiveShadows=from.receiveShadows;
            to.lightProbeUsage=from.lightProbeUsage;to.reflectionProbeUsage=from.reflectionProbeUsage;
            to.motionVectorGenerationMode=from.motionVectorGenerationMode;to.renderingLayerMask=from.renderingLayerMask;
            to.rendererPriority=from.rendererPriority;to.sortingLayerID=from.sortingLayerID;to.sortingOrder=from.sortingOrder;
            to.allowOcclusionWhenDynamic=from.allowOcclusionWhenDynamic;to.probeAnchor=from.probeAnchor;
            to.lightProbeProxyVolumeOverride=from.lightProbeProxyVolumeOverride;
        }
        static bool SameGlassState(MeshRenderer a, MeshRenderer b) =>
            a.shadowCastingMode==b.shadowCastingMode && a.receiveShadows==b.receiveShadows &&
            a.lightProbeUsage==b.lightProbeUsage && a.reflectionProbeUsage==b.reflectionProbeUsage &&
            a.motionVectorGenerationMode==b.motionVectorGenerationMode && a.renderingLayerMask==b.renderingLayerMask &&
            a.rendererPriority==b.rendererPriority && a.sortingLayerID==b.sortingLayerID && a.sortingOrder==b.sortingOrder &&
            a.allowOcclusionWhenDynamic==b.allowOcclusionWhenDynamic && a.probeAnchor==b.probeAnchor &&
            a.lightProbeProxyVolumeOverride==b.lightProbeProxyVolumeOverride;
        static void VerifyOpaque(Source s,Mesh mesh)
        {
            // Independently compare indexed shader-visible source attributes;
            // preserve direction of normals through the same positive uniform TRS.
            var p=mesh.vertices;var n=mesh.normals;var c=mesh.colors;var u=mesh.uv;var ix=mesh.GetTriangles(0);
            if(p.Length!=n.Length||p.Length!=c.Length||p.Length!=u.Length)throw new InvalidOperationException("Combined attributes.");
            int j=0;
            foreach(var part in OpaqueParts(s))
            {
                var src=part.sharedMesh;var sp=src.vertices;var sn=src.normals;var sc=src.colors;var su=src.uv;
                var m=s.Root.transform.worldToLocalMatrix*part.transform.localToWorldMatrix;var nt=m.inverse.transpose;
                foreach(int id in src.GetTriangles(0))
                {
                    if(j>=ix.Length)throw new InvalidOperationException("Short opaque stream.");
                    int ord=ix[j++];var ep=m.MultiplyPoint3x4(sp[id]);var en=nt.MultiplyVector(sn[id]).normalized;
                    var eu=su.Length==sp.Length?su[id]:Vector2.zero;
                    if((p[ord]-ep).sqrMagnitude>0.00000004f||(n[ord].normalized-en).sqrMagnitude>0.00000004f||
                       !c[ord].Equals(sc[id])||!u[ord].Equals(eu))throw new InvalidOperationException("Opaque attributes differ "+part.name+" index "+(j-1));
                }
            }
            if(j!=ix.Length)throw new InvalidOperationException("Extra opaque indices.");
        }
        static void Equal<T>(T[] a,T[] b,string label)
        {
            if(a.Length!=b.Length)throw new InvalidOperationException(label+" length");
            var cmp=EqualityComparer<T>.Default;
            for(int i=0;i<a.Length;i++)if(!cmp.Equals(a[i],b[i]))throw new InvalidOperationException(label+" index "+i);
        }
        static void VerifyGlass(Mesh src,Mesh dst)
        {
            var expected=GlassIndices(src,out var keep);GlassChannels(dst);
            if(!src.bounds.Equals(dst.bounds))throw new InvalidOperationException("Glass sort bounds.");
            if(dst.vertexCount!=keep.Count||dst.indexFormat!=src.indexFormat)throw new InvalidOperationException("Glass compact count/format.");
            Equal(expected,dst.GetTriangles(0),"Glass indices");
            Equal(SelectVertices(src.vertices,keep),dst.vertices,"Glass pos");
            Equal(SelectVertices(src.normals,keep),dst.normals,"Glass normals");
            Equal(SelectVertices(src.colors,keep),dst.colors,"Glass colors");
            Equal(SelectVertices(src.uv,keep),dst.uv,"Glass UV");
            Equal(src.tangents,dst.tangents,"Glass tangents");
        }

        // Upgrade only the three existing generated glass subassets, retaining their local IDs,
        // prefab references, original full bounds, source meshes, opaque meshes, and materials.
        public static void CompactExistingGlass()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Edit Mode required.");
            var art=AssetDatabase.LoadAssetAtPath<Material>(Dir+"/PassageArt.mat");
            var pane=AssetDatabase.LoadAssetAtPath<Material>(Dir+"/PassageGlass.mat");
            var pairs=new Dictionary<Mesh,Mesh>();
            var replacements=new Dictionary<Mesh,Mesh>();
            try
            {
                foreach(var key in Keys())
                {
                    var source=Inspect(key,art,pane);var root=AssetDatabase.LoadAssetAtPath<GameObject>(OutputPath(key));
                    if(root==null||!root.TryGetComponent<F1PassagePreparedLayout>(out var data)||!data.Valid(key,art,pane)||
                       data.sourceHash!=SourceHash(key)||data.glass.Length!=source.Lamps.Count)
                        throw new InvalidOperationException("Invalid passage "+key);
                    for(int i=0;i<data.glass.Length;i++)
                    {
                        var src=source.Lamps[i].sharedMesh;var dst=data.glass[i].GetComponent<MeshFilter>().sharedMesh;
                        if(AssetDatabase.GetAssetPath(dst)!=BankPath||dst==src)throw new InvalidOperationException("Glass bank.");
                        if(pairs.TryGetValue(dst,out var prior)){if(src!=prior)throw new InvalidOperationException("Conflicting source.");continue;}
                        // Validate the original clone exactly, before preparing any modifications.
                        GlassChannels(src);GlassChannels(dst);
                        if(!src.bounds.Equals(dst.bounds)||src.indexFormat!=dst.indexFormat)throw new InvalidOperationException("Glass original bounds/format.");
                        Equal(src.GetTriangles(1),dst.GetTriangles(0),"Original indices");
                        Equal(src.vertices,dst.vertices,"Original positions");
                        Equal(src.normals,dst.normals,"Original normals");
                        Equal(src.colors,dst.colors,"Original colors");
                        Equal(src.uv,dst.uv,"Original UV");
                        pairs.Add(dst,src);var replacement=MakeGlass(src);replacement.name=dst.name;
                        replacements.Add(dst,replacement);
                    }
                }
                if(pairs.Count!=3)throw new InvalidOperationException("Unexpected glass bank count "+pairs.Count);
                // All replacements have now passed attribute/order/bounds verification.
                foreach(var pair in replacements)
                {
                    int before=pair.Key.vertexCount;
                    EditorUtility.CopySerialized(pair.Value,pair.Key);
                    VerifyGlass(pairs[pair.Key],pair.Key);EditorUtility.SetDirty(pair.Key);
                    Debug.Log($"[F1 compact glass] {pair.Key.name} vertices {before}->{pair.Key.vertexCount}");
                }
                AssetDatabase.SaveAssets();
                Verify();
            }
            finally
            {
                foreach(var mesh in replacements.Values)Object.DestroyImmediate(mesh);
            }
        }

        static void Ensure(string path)
        {
            if(AssetDatabase.IsValidFolder(path))return;int i=path.LastIndexOf('/');
            Ensure(path.Substring(0,i));if(string.IsNullOrEmpty(AssetDatabase.CreateFolder(path.Substring(0,i),path.Substring(i+1))))throw new IOException(path);
        }

        [MenuItem("Podz/Environment/Bake prepared F1 passage variants")]
        public static void Bake()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Edit Mode required.");
            if(AssetDatabase.IsValidFolder(OutDir)||Directory.Exists(OutDir))throw new InvalidOperationException("Refusing overwrite "+OutDir);
            var art=AssetDatabase.LoadAssetAtPath<Material>(Dir+"/PassageArt.mat");
            var pane=AssetDatabase.LoadAssetAtPath<Material>(Dir+"/PassageGlass.mat");
            if(art==null||pane==null||art.shader.name!="Podz/F1 Passage Art"||pane.shader.name!="Podz/F1 Passage Glass")
                throw new InvalidOperationException("Passage materials missing.");
            var scene=EditorSceneManager.NewPreviewScene();bool created=false;
            try
            {
                Ensure(OutDir);created=true;Ensure(OutDir+"/Bridges");Ensure(OutDir+"/Arches");
                AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<FloorSurfaceMeshBank>(),BankPath);
                var cache=new Dictionary<Mesh,Mesh>();
                foreach(var key in Keys())
                {
                    var s=Inspect(key,art,pane);var root=new GameObject(s.Root.name);SceneManager.MoveGameObjectToScene(root,scene);
                    try
                    {
                        var panes=new List<MeshRenderer>();
                        foreach(var f in s.Lamps)
                        {
                            var sourceMesh=f.sharedMesh;
                            if(!cache.TryGetValue(sourceMesh,out var gm))
                            {gm=MakeGlass(sourceMesh);VerifyGlass(sourceMesh,gm);AssetDatabase.AddObjectToAsset(gm,BankPath);cache[sourceMesh]=gm;}
                            var lamp=new GameObject(f.name);SceneManager.MoveGameObjectToScene(lamp,scene);lamp.transform.SetParent(root.transform,false);
                            lamp.transform.localPosition=f.transform.localPosition;lamp.transform.localRotation=f.transform.localRotation;lamp.transform.localScale=f.transform.localScale;
                            lamp.AddComponent<MeshFilter>().sharedMesh=gm;
                            var r=lamp.AddComponent<MeshRenderer>();GlassState(r,f.GetComponent<MeshRenderer>(),pane);panes.Add(r);
                        }
                        var batch=MakeOpaque(s);try{VerifyOpaque(s,batch);}catch{Object.DestroyImmediate(batch);throw;}
                        AssetDatabase.AddObjectToAsset(batch,BankPath);
                        var node=new GameObject(OpaqueNode);SceneManager.MoveGameObjectToScene(node,scene);node.transform.SetParent(root.transform,false);
                        node.AddComponent<MeshFilter>().sharedMesh=batch;var mr=node.AddComponent<MeshRenderer>();
                        // Exactly matches old CombinePassageArt-created renderer.
                        mr.sharedMaterial=art;mr.shadowCastingMode=ShadowCastingMode.Off;mr.receiveShadows=true;
                        var data=root.AddComponent<F1PassagePreparedLayout>();
                        data.format=Version;data.key=key;data.sourceHash=SourceHash(key);data.opaque=mr;data.glass=panes.ToArray();
                        data.opaqueTriangles=s.Opaque;data.allTriangles=s.Opaque+s.Glass;
                        AssetDatabase.SaveAssets();
                        if(PrefabUtility.SaveAsPrefabAsset(root,OutputPath(key),out bool saved)==null||!saved)throw new IOException(OutputPath(key));
                    }
                    finally{Object.DestroyImmediate(root);}
                }
                AssetDatabase.SaveAssets();Verify();
            }
            catch{if(created)AssetDatabase.DeleteAsset(OutDir);throw;}
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }
        [MenuItem("Podz/Environment/Compact prepared F1 opaque meshes exactly")]
        public static void CompactExistingOpaque()
        {
            PreparedMeshExactStorage.EditOnly();
            var art=AssetDatabase.LoadAssetAtPath<Material>(Dir+"/PassageArt.mat");
            var pane=AssetDatabase.LoadAssetAtPath<Material>(Dir+"/PassageGlass.mat");
            var bank=new HashSet<Mesh>();
            foreach(var asset in AssetDatabase.LoadAllAssetsAtPath(BankPath))if(asset is Mesh m)bank.Add(m);
            if(bank.Count!=14)throw new InvalidOperationException("Unexpected prepared F1 bank");
            var used=new HashSet<Mesh>();var originals=new HashSet<Mesh>();
            var plans=new List<PreparedMeshExactStorage.Replacement>();
            try
            {
                foreach(var key in Keys())
                {
                    var s=Inspect(key,art,pane);var root=AssetDatabase.LoadAssetAtPath<GameObject>(OutputPath(key));
                    if(root==null||!root.TryGetComponent<F1PassagePreparedLayout>(out var data)||!data.Valid(key,art,pane)||
                       data.sourceHash!=SourceHash(key)||data.glass.Length!=s.Lamps.Count||
                       data.opaqueTriangles!=s.Opaque||data.allTriangles!=s.Opaque+s.Glass)
                        throw new InvalidOperationException("Prepared F1 source fingerprint/markers stale "+key);
                    Mesh old=data.opaque.GetComponent<MeshFilter>().sharedMesh;
                    if(!bank.Contains(old)||!originals.Add(old)||!used.Add(old))throw new InvalidOperationException("Opaque mesh ownership "+key);
                    VerifyOpaque(s,old);
                    for(int i=0;i<data.glass.Length;i++)
                    {
                        var src=s.Lamps[i];var r=data.glass[i];var gm=r.GetComponent<MeshFilter>().sharedMesh;
                        if(!bank.Contains(gm)||originals.Contains(gm))throw new InvalidOperationException("Glass ownership "+key);
                        used.Add(gm);VerifyGlass(src.sharedMesh,gm);
                        if(!SameGlassState(r,src.GetComponent<MeshRenderer>())||r.name!=src.name||!r.transform.localPosition.Equals(src.transform.localPosition)||
                           !r.transform.localRotation.Equals(src.transform.localRotation)||!r.transform.localScale.Equals(src.transform.localScale))
                            throw new InvalidOperationException("Glass anchor mismatch "+key);
                    }
                    Mesh replacement=null, rebake=null;
                    try
                    {
                        replacement=PreparedMeshExactStorage.OptimizeCopy(old);
                        rebake=MakeOpaque(s);
                        // Independently regenerate the authored parts with the updated bake;
                        // require the same canonical storage, not merely tolerance of the shader fields.
                        PreparedMeshExactStorage.CompareStorage(PreparedMeshExactStorage.Read(replacement),PreparedMeshExactStorage.Read(rebake));
                        VerifyOpaque(s,replacement);
                        plans.Add(PreparedMeshExactStorage.Prepare(old,replacement));replacement=null;
                    }
                    finally
                    {
                        if(replacement!=null)Object.DestroyImmediate(replacement);
                        if(rebake!=null)Object.DestroyImmediate(rebake);
                    }
                }
                if(originals.Count!=11||!bank.SetEquals(used)||plans.Count!=11)
                    throw new InvalidOperationException("Unexpected prepared mesh ownership.");
                PreparedMeshExactStorage.ApplyPrepared(plans);
                Verify();
            }
            finally { PreparedMeshExactStorage.DisposeReplacements(plans); }
        }


        [MenuItem("Podz/Environment/Verify prepared F1 passage variants")]
        public static void Verify()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Edit Mode required.");
            var art=AssetDatabase.LoadAssetAtPath<Material>(Dir+"/PassageArt.mat");
            var pane=AssetDatabase.LoadAssetAtPath<Material>(Dir+"/PassageGlass.mat");
            var bank=new HashSet<Mesh>();foreach(var asset in AssetDatabase.LoadAllAssetsAtPath(BankPath))if(asset is Mesh m)bank.Add(m);
            var used=new HashSet<Mesh>();int variants=0,oldParts=0,newParts=0,oldDraws=0,newDraws=0,triangles=0;
            foreach(var key in Keys())
            {
                var s=Inspect(key,art,pane);var root=AssetDatabase.LoadAssetAtPath<GameObject>(OutputPath(key));
                if(root==null||!root.TryGetComponent<F1PassagePreparedLayout>(out var data)||!data.Valid(key,art,pane)||
                   data.sourceHash!=SourceHash(key)||data.glass.Length!=s.Lamps.Count||
                   data.opaqueTriangles!=s.Opaque||data.allTriangles!=s.Opaque+s.Glass)throw new InvalidOperationException("Prepared metadata mismatch "+key);
                var mesh=data.opaque.GetComponent<MeshFilter>().sharedMesh;
                if(!bank.Contains(mesh)||!used.Add(mesh))throw new InvalidOperationException("Opaque bank.");
                VerifyOpaque(s,mesh);
                PreparedMeshExactStorage.AssertCanonical(mesh);
                for(int i=0;i<data.glass.Length;i++)
                {
                    var src=s.Lamps[i];var r=data.glass[i];var gm=r.GetComponent<MeshFilter>().sharedMesh;
                    if(!bank.Contains(gm))throw new InvalidOperationException("Glass bank.");used.Add(gm);VerifyGlass(src.sharedMesh,gm);
                    if(!SameGlassState(r,src.GetComponent<MeshRenderer>())||r.name!=src.name||!r.transform.localPosition.Equals(src.transform.localPosition)||
                       !r.transform.localRotation.Equals(src.transform.localRotation)||!r.transform.localScale.Equals(src.transform.localScale))
                        throw new InvalidOperationException("Lantern anchor transform "+key);
                    var anchor=F1PassageLantern.LightAnchor(int.Parse(r.name.Substring(8)));
                    if((r.transform.TransformPoint(anchor)-src.transform.TransformPoint(anchor)).sqrMagnitude>0.0000000001f)
                        throw new InvalidOperationException("Lantern anchor position "+key);
                }
                variants++;oldParts+=s.Solid.Count+s.Lamps.Count+1;newParts+=1+s.Lamps.Count;
                oldDraws+=1+2*s.Lamps.Count;newDraws+=1+s.Lamps.Count;triangles+=data.allTriangles;
                Debug.Log($"[F1 prepared passage] verified {key}: tris={data.allTriangles}, anchors={data.glass.Length}, potential draws={1+2*s.Lamps.Count}->{1+s.Lamps.Count}");
            }
            if(!bank.SetEquals(used))throw new InvalidOperationException("Orphan prepared bank meshes.");
            Debug.Log($"[F1 prepared passage] PASS variants={variants}, assets={bank.Count}, tris={triangles}, rendererComponents={oldParts}->{newParts}, potential submesh draws={oldDraws}->{newDraws} (11 source variants, not frame measurement).");
        }
#endif
    }
}
