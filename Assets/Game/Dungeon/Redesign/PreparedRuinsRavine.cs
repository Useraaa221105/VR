using System;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using System.IO;
using System.Security.Cryptography;
#endif

namespace Podz
{
    // Four fixed raw ravine quadrants, with source vertex order deliberately preserved:
    // PreparedRuinsVista.RavineHash reads the exact vertex arrays, not only expanded triangle geometry.
    public sealed class PreparedRuinsRavine : MonoBehaviour
    {
        const string Resource="Locations/PreparedRuinsRavine/Ravine";
        const string Asset="Assets/Game/Dungeon/Locations/Resources/"+Resource;
        [SerializeField] string layoutKey,sourceHash;
        [SerializeField] Material atmosphere;
        [SerializeField] Mesh[] meshes;
        [SerializeField] string[] rawHashes;
        [SerializeField] int[] vertices,triangles;
        internal static string Name(int i)=>$"Ruins ravine - {i/2}{i%2}";
        internal static PreparedRuinsRavine Load()
        {
            var p=Resources.Load<GameObject>(Resource);
            return p==null?null:p.GetComponent<PreparedRuinsRavine>();
        }
        internal bool Matches(string key,string hash,Material mat)
        {
            if(string.IsNullOrEmpty(layoutKey)||key!=layoutKey||string.IsNullOrEmpty(sourceHash)||(hash!=null&&hash!=sourceHash)||
                atmosphere==null||mat!=atmosphere||meshes==null||meshes.Length!=4||rawHashes==null||rawHashes.Length!=4||
                vertices==null||vertices.Length!=4||triangles==null||triangles.Length!=4||
                transform.childCount!=4||transform.localPosition!=Vector3.zero||transform.localRotation!=Quaternion.identity||transform.localScale!=Vector3.one||
                GetComponentsInChildren<Collider>(true).Length!=0||GetComponentsInChildren<Behaviour>(true).Length!=1)return false;
            for(int i=0;i<4;i++)
            {
                var t=transform.GetChild(i);var m=meshes[i];
                if(m==null||!m.isReadable||m.vertexCount!=vertices[i]||m.subMeshCount!=1||m.GetTopology(0)!=MeshTopology.Triangles||
                    m.GetIndexCount(0)!=3L*triangles[i]||string.IsNullOrEmpty(rawHashes[i])||
                    t.name!=Name(i)||t.localPosition!=Vector3.zero||t.localRotation!=Quaternion.identity||t.localScale!=Vector3.one||
                    t.childCount!=0||t.GetComponents<Component>().Length!=3||
                    !t.TryGetComponent<MeshFilter>(out var f)||f.sharedMesh!=m||
                    !t.TryGetComponent<MeshRenderer>(out var r)||r.sharedMaterials.Length!=1||r.sharedMaterial!=atmosphere||
                    r.shadowCastingMode!=ShadowCastingMode.Off||r.receiveShadows||!r.enabled)return false;
            }
            return true;
        }
        internal int Apply(AuthoredFloorSurfaces surface)
        {
            int n=0;
            for(int i=0;i<4;i++){surface.ApplyShaderState(transform.GetChild(i).GetComponent<MeshRenderer>());n+=triangles[i];}
            return n;
        }
#if UNITY_EDITOR
        internal static string Fingerprint()
        {
            using var sha=SHA256.Create();using var buf=new MemoryStream();using var writer=new BinaryWriter(buf);
            foreach(var p in new[]{"RHEnvironment.RuinsConnectivity.cs","RHEnvironment.AuthoredProps.cs","RHEnvironment.cs","PreparedRuinsRavine.cs"})
            {
                writer.Write(p);using var input=File.OpenRead("Assets/Game/Dungeon/Redesign/"+p);writer.Write(sha.ComputeHash(input));
            }
            writer.Flush();buf.Position=0;return Convert.ToBase64String(sha.ComputeHash(buf));
        }
        static string RawHash(PreparedMeshExactStorage.Snapshot s)
        {
            using var sha=SHA256.Create();using var buf=new MemoryStream();using var w=new BinaryWriter(buf);
            w.Write(s.Count);w.Write(s.Stride);w.Write((int)s.Format);w.Write(s.LodCount);
            foreach(var a in s.Attr){w.Write((int)a.attribute);w.Write((int)a.format);w.Write(a.dimension);w.Write(a.stream);}
            foreach(int o in s.Offsets)w.Write(o);
            w.Write((int)s.Sub.topology);w.Write(s.Sub.indexStart);w.Write(s.Sub.indexCount);w.Write(s.Sub.baseVertex);w.Write(s.Sub.firstVertex);w.Write(s.Sub.vertexCount);
            void V(Vector3 v){w.Write(v.x);w.Write(v.y);w.Write(v.z);}V(s.Bounds.center);V(s.Bounds.extents);V(s.Sub.bounds.center);V(s.Sub.bounds.extents);
            foreach(var i in s.Indices)w.Write(i);w.Write(s.Bytes);w.Flush();buf.Position=0;return Convert.ToBase64String(sha.ComputeHash(buf));
        }
        internal static void Verify()
        {
            var p=AssetDatabase.LoadAssetAtPath<GameObject>(Asset+".prefab");
            var a=p?p.GetComponent<PreparedRuinsRavine>():null;
            var old=Resources.Load<GameObject>("Locations/AtlasProps/Floor_02/Floor_02");
            var authored=old?old.GetComponent<AuthoredFloorProps>():null;
            var surface=Resources.Load<GameObject>("Locations/FloorSurfaces/Floor_02/Floor_02");
            var s=surface?surface.GetComponent<AuthoredFloorSurfaces>():null;
            if(a==null||authored==null||s==null||!a.Matches(authored.LayoutKey,Fingerprint(),s.Atmosphere))
                throw new InvalidOperationException("Prepared F2 ravine missing/stale");
            for(int i=0;i<4;i++)
            {
                if(AssetDatabase.GetAssetPath(a.meshes[i])!=Asset+"_Meshes.asset"||
                    a.rawHashes[i]!=RawHash(PreparedMeshExactStorage.Read(a.meshes[i])))
                    throw new InvalidOperationException("F2 ravine raw mesh mismatch "+i);
            }
            Debug.Log("[Prepared F2 ravine] VERIFY_PASS 4/4");
        }
        internal static void Bake(string key,Material mat,Mesh[] staged)
        {
            if(string.IsNullOrEmpty(key)||staged==null||staged.Length!=4)throw new InvalidOperationException("Invalid ravine capture");
            foreach(var m in staged)if(m==null)throw new InvalidOperationException("Incomplete ravine quadrants");
            const string parent="Assets/Game/Dungeon/Locations/Resources/Locations",folder=parent+"/PreparedRuinsRavine";
            if(!AssetDatabase.IsValidFolder(folder))AssetDatabase.CreateFolder(parent,"PreparedRuinsRavine");
            var p=AssetDatabase.LoadAssetAtPath<GameObject>(Asset+".prefab");
            var prior=p?p.GetComponent<PreparedRuinsRavine>():null;
            var bank=AssetDatabase.LoadMainAssetAtPath(Asset+"_Meshes.asset");
            if((prior==null)!=(bank==null))throw new InvalidOperationException("Partial ravine bank");
            if(prior!=null&&(!prior.Matches(key,null,mat)||Array.FindAll(AssetDatabase.LoadAllAssetsAtPath(Asset+"_Meshes.asset"),a=>a is Mesh).Length!=4))
                throw new InvalidOperationException("Incompatible ravine bank");
            var persistent=new Mesh[4];var hashes=new string[4];var verts=new int[4];var tris=new int[4];
            for(int i=0;i<4;i++)
            {
                var src=staged[i];var old=PreparedMeshExactStorage.Read(src);Mesh m=src;
                if(prior!=null)
                {
                    m=prior.meshes[i];
                    if(!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(m,out string guid,out long id)||id==0)throw new InvalidOperationException("Ravine ID unavailable");
                    EditorUtility.CopySerialized(src,m);EditorUtility.SetDirty(m);
                    if(!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(m,out string g,out long lid)||g!=guid||lid!=id)throw new InvalidOperationException("Ravine ID shifted");
                }
                else if(i==0)AssetDatabase.CreateAsset(m,Asset+"_Meshes.asset");
                else AssetDatabase.AddObjectToAsset(m,Asset+"_Meshes.asset");
                var actual=PreparedMeshExactStorage.Read(m);
                PreparedMeshExactStorage.CompareStorage(old,actual);
                if(RawHash(old)!=RawHash(actual))throw new InvalidOperationException("Ravine exact layout/order mismatch");
                persistent[i]=m;hashes[i]=RawHash(actual);verts[i]=actual.Count;tris[i]=actual.Indices.Length/3;
            }
            var node=new GameObject("Prepared F2 ravine");
            try
            {
                var data=node.AddComponent<PreparedRuinsRavine>();
                data.layoutKey=key;data.sourceHash=Fingerprint();data.atmosphere=mat;
                data.meshes=persistent;data.rawHashes=hashes;data.vertices=verts;data.triangles=tris;
                for(int i=0;i<4;i++)
                {
                    var child=new GameObject(Name(i));child.transform.SetParent(node.transform,false);
                    child.AddComponent<MeshFilter>().sharedMesh=persistent[i];var r=child.AddComponent<MeshRenderer>();r.sharedMaterial=mat;
                    r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
                }
                if(!data.Matches(key,data.sourceHash,mat)||PrefabUtility.SaveAsPrefabAsset(node,Asset+".prefab")==null)
                    throw new InvalidOperationException("Prepared ravine prefab save failed");
                AssetDatabase.SaveAssets();Verify();Debug.Log("[Prepared F2 ravine] CAPTURE_PASS 4/4");
            }
            finally{UnityEngine.Object.DestroyImmediate(node);}
        }
#endif
    }
#if UNITY_EDITOR
    public sealed class PreparedRuinsRavineBuildCheck:IPreprocessBuildWithReport
    {
        public int callbackOrder=>-46;
        public void OnPreprocessBuild(BuildReport r){try{PreparedRuinsRavine.Verify();}catch(Exception e){throw new BuildFailedException(e.Message);}}
    }
#endif
    internal static partial class RHEnvironment
    {
        internal sealed partial class Backdrop
        {
            bool TryMountRuinsRavine(RedesignView view)
            {
                if(_mountedSurface==null)return false;
                string hash=null;
#if UNITY_EDITOR
                hash=PreparedRuinsRavine.Fingerprint();
#endif
                var source=PreparedRuinsRavine.Load();
                if(source==null||!source.Matches(_propsKey,hash,_mountedSurface.Atmosphere))return false;
                var node=UnityEngine.Object.Instantiate(source.gameObject,_host,false);
                view.Triangles+=node.GetComponent<PreparedRuinsRavine>().Apply(_mountedSurface);
                Debug.Log("[Prepared F2 ravine] MOUNT_PASS 4/4");return true;
            }
        }
    }
}
