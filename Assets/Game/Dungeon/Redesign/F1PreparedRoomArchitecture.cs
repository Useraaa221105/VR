using System;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
#endif

namespace Podz
{
    // Fixed F1 room architecture only; bridge masks, physics and saved arches remain in their normal path.
    public sealed class F1PreparedRoomArchitecture : MonoBehaviour
    {
        const string Resource="Locations/PreparedRoomDecor/Floor_01/RoomArchitecture";
        const string Asset="Assets/Game/Dungeon/Locations/Resources/"+Resource;
        [Serializable] internal sealed class Row
        {
            public Mesh mesh;
            public Vector4[] lamps;
            public string indexedHash;
            public int vertices,triangles;
        }
        [SerializeField] string layoutKey,fingerprint;
        [SerializeField] Material atmosphere;
        [SerializeField] Row[] rows;
        internal Row[] Rows=>rows;
        internal static F1PreparedRoomArchitecture Load()
        {
            var p=Resources.Load<GameObject>(Resource);
            return p==null?null:p.GetComponent<F1PreparedRoomArchitecture>();
        }
        internal bool Matches(string key,string fp,Material mat)
        {
            if(string.IsNullOrEmpty(layoutKey)||key!=layoutKey||string.IsNullOrEmpty(fingerprint)||(fp!=null&&fp!=fingerprint)||
                atmosphere==null||atmosphere!=mat||rows==null||rows.Length!=8||transform.childCount!=8||
                transform.localPosition!=Vector3.zero||transform.localRotation!=Quaternion.identity||transform.localScale!=Vector3.one||
                GetComponentsInChildren<Collider>(true).Length!=0||GetComponentsInChildren<Behaviour>(true).Length!=1)return false;
            for(int i=0;i<8;i++)
            {
                var a=rows[i];var t=transform.GetChild(i);
                if(a==null||a.mesh==null||a.lamps==null||a.lamps.Length>4||a.mesh.subMeshCount!=1||a.mesh.GetTopology(0)!=MeshTopology.Triangles||
                    a.mesh.vertexCount!=a.vertices||a.mesh.GetIndexCount(0)!=3L*a.triangles||string.IsNullOrEmpty(a.indexedHash)||
                    t.name!=$"F1 necropolis architecture - room {i:00}"||t.childCount!=0||
                    t.localPosition!=Vector3.zero||t.localRotation!=Quaternion.identity||t.localScale!=Vector3.one||
                    t.GetComponents<Component>().Length!=3||!t.TryGetComponent<MeshFilter>(out var f)||f.sharedMesh!=a.mesh||
                    !t.TryGetComponent<MeshRenderer>(out var r)||r.sharedMaterials.Length!=1||r.sharedMaterial!=atmosphere||
                    !r.enabled||r.shadowCastingMode!=ShadowCastingMode.Off||r.receiveShadows)return false;
            }
            return true;
        }
#if UNITY_EDITOR
        internal static void Verify()
        {
            var p=AssetDatabase.LoadAssetAtPath<GameObject>(Asset+".prefab");
            var a=p?p.GetComponent<F1PreparedRoomArchitecture>():null;
            var room=Resources.Load<GameObject>(F1PreparedRoomDecor.ResourcePath(0));
            var source=room?room.GetComponent<F1PreparedRoomDecor>():null;
            if(a==null||source==null||string.IsNullOrEmpty(a.layoutKey)||!source.LayoutKey.StartsWith(a.layoutKey+"/",StringComparison.Ordinal)||!a.Matches(a.layoutKey,F1PreparedRoomDecor.SourceFingerprint(),source.Material))
                throw new InvalidOperationException("Prepared F1 architecture stale/missing");
            for(int i=0;i<8;i++)
            {
                var row=a.rows[i];if(AssetDatabase.GetAssetPath(row.mesh)!=Asset+"_Meshes.asset"||
                    row.indexedHash!=PreparedMeshExactStorage.IndexedSha(PreparedMeshExactStorage.Read(row.mesh)))
                    throw new InvalidOperationException("F1 architecture indexed mesh mismatch "+i);
                PreparedMeshExactStorage.AssertCanonical(row.mesh);
            }
            Debug.Log("[Prepared F1 room architecture] VERIFY_PASS 8/8");
        }
        internal static void Bake(string key,string fp,Material mat,Row[] capture)
        {
            if(string.IsNullOrEmpty(key)||fp!=F1PreparedRoomDecor.SourceFingerprint()||capture==null||capture.Length!=8)
                throw new InvalidOperationException("Invalid architecture capture");
            foreach(var r in capture)
            {
                if(r==null||r.mesh==null||r.lamps==null||r.lamps.Length>4)throw new InvalidOperationException("Incomplete architecture capture");
                PreparedMeshExactStorage.AssertCanonical(r.mesh);
            }
            var prior=Load();var bank=AssetDatabase.LoadMainAssetAtPath(Asset+"_Meshes.asset");
            if((prior==null)!=(bank==null))throw new InvalidOperationException("Partial architecture bank");
            if(prior!=null&&(!prior.Matches(key,null,mat)||Array.FindAll(AssetDatabase.LoadAllAssetsAtPath(Asset+"_Meshes.asset"),x=>x is Mesh).Length!=8))
                throw new InvalidOperationException("Incompatible architecture bank");
            var persistent=new Row[8];
            for(int i=0;i<8;i++)
            {
                var src=capture[i].mesh;src.name=$"F1 necropolis architecture - room {i:00}";
                Mesh m=src;
                if(prior!=null)
                {
                    m=prior.rows[i].mesh;
                    if(!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(m,out string guid,out long id)||id==0)throw new InvalidOperationException("Architecture ID unavailable");
                    EditorUtility.CopySerialized(src,m);EditorUtility.SetDirty(m);
                    if(!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(m,out string g,out long lid)||g!=guid||lid!=id)throw new InvalidOperationException("Architecture ID shifted");
                }
                else if(i==0)AssetDatabase.CreateAsset(m,Asset+"_Meshes.asset");
                else AssetDatabase.AddObjectToAsset(m,Asset+"_Meshes.asset");
                var snap=PreparedMeshExactStorage.Read(m);
                PreparedMeshExactStorage.CompareStorage(PreparedMeshExactStorage.Read(src),snap);
                persistent[i]=new Row{mesh=m,lamps=capture[i].lamps,indexedHash=PreparedMeshExactStorage.IndexedSha(snap),vertices=snap.Count,triangles=snap.Indices.Length/3};
            }
            var node=new GameObject("Prepared F1 room architecture");
            try
            {
                var data=node.AddComponent<F1PreparedRoomArchitecture>();
                data.layoutKey=key;data.fingerprint=fp;data.atmosphere=mat;data.rows=persistent;
                for(int i=0;i<persistent.Length;i++)
                {
                    var row=persistent[i];var child=new GameObject($"F1 necropolis architecture - room {i:00}");child.transform.SetParent(node.transform,false);
                    child.AddComponent<MeshFilter>().sharedMesh=row.mesh;var r=child.AddComponent<MeshRenderer>();r.sharedMaterial=mat;
                    r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
                }
                if(!data.Matches(key,fp,mat)||PrefabUtility.SaveAsPrefabAsset(node,Asset+".prefab")==null)
                    throw new InvalidOperationException("Architecture prefab save failed");
                AssetDatabase.SaveAssets();Verify();
                Debug.Log("[Prepared F1 room architecture] CAPTURE_PASS 8/8");
            }
            finally{UnityEngine.Object.DestroyImmediate(node);}
        }
#endif
    }
#if UNITY_EDITOR
    public sealed class F1PreparedRoomArchitectureBuildCheck:IPreprocessBuildWithReport
    {
        public int callbackOrder=>-47;
        public void OnPreprocessBuild(BuildReport r){try{F1PreparedRoomArchitecture.Verify();}catch(Exception e){throw new BuildFailedException(e.Message);}}
    }
#endif
    internal static partial class RHEnvironment
    {
        internal sealed partial class Backdrop
        {
            bool TryMountF1RoomArchitecture(RedesignView view)
            {
                string fp=null;
#if UNITY_EDITOR
                fp=F1PreparedRoomDecor.CurrentPlayFingerprint();
#endif
                var source=F1PreparedRoomArchitecture.Load();
                if(source==null||!source.Matches(_propsKey,fp,_mountedSurface.Atmosphere))return false;
                var mount=UnityEngine.Object.Instantiate(source.gameObject,_host,false);
                var data=mount.GetComponent<F1PreparedRoomArchitecture>();
                for(int i=0;i<8;i++)
                {
                    var r=mount.transform.GetChild(i).GetComponent<MeshRenderer>();
                    var c=_world.TransformPoint(Rooms[i].center);
                    var box=new Vector4(c.x,c.z,Rooms[i].extents.x+1.25f,Rooms[i].extents.z+1.25f);
                    BindF1ArchitectureShader(r,box,i,data.Rows[i].lamps);
                    view.Triangles+=data.Rows[i].triangles;
                }
                Debug.Log("[Prepared F1 room architecture] MOUNT_PASS 8/8");return true;
            }
        }
    }
}
