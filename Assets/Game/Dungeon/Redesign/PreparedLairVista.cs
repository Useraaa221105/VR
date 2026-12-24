using System;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
#endif
namespace Podz
{
    // Fixed F4 additive background only. No physics, scripts, lights, particles or animated objects are baked here.
    public sealed class PreparedLairVista : MonoBehaviour
    {
        const string ResourcePath="Locations/PreparedLairVista/Exterior";
        internal const string CaptureKey="Podz.CapturePreparedLairVista";
        const int Revision=1, ExpectedMeshes=12, ExpectedTriangles=11581;
        [SerializeField] int revision, triangles;
        [SerializeField] bool[] siteDecisions;
        [SerializeField] Mesh[] meshes;
        [SerializeField] Material preview;
        internal static bool CaptureRequested
        {
            get {
#if UNITY_EDITOR
                if(!SessionState.GetBool(CaptureKey,false))return false;
                if(!Application.isPlaying||!SaveSystem.VrLabProfileActive||!SaveSystem.VrLabProfileCheats||!DebugOverlay.TestMode||string.IsNullOrEmpty(SaveSystem.VrLabIsolatedSavePath))throw new InvalidOperationException("F4 vista capture requires armed isolated cheat profile");
                return true;
#else
                return false;
#endif
            }
        }
        bool Validate(bool[] decisions)
        {
            if(revision!=Revision||triangles!=ExpectedTriangles||siteDecisions==null||siteDecisions.Length!=13||decisions==null||!siteDecisions.SequenceEqual(decisions)||meshes==null||meshes.Length!=ExpectedMeshes||preview==null||transform.localPosition!=Vector3.zero||transform.localRotation!=Quaternion.identity||transform.localScale!=Vector3.one||!gameObject.activeSelf||GetComponentsInChildren<Collider>(true).Length!=0||GetComponentsInChildren<Light>(true).Length!=0||GetComponentsInChildren<ParticleSystem>(true).Length!=0||GetComponentsInChildren<Behaviour>(true).Length!=1)return false;
            var fs=GetComponentsInChildren<MeshFilter>(true);if(fs.Length!=ExpectedMeshes||GetComponentsInChildren<MeshRenderer>(true).Length!=ExpectedMeshes||transform.childCount!=ExpectedMeshes)return false;
            int sum=0;
            for(int i=0;i<fs.Length;i++){
                var f=fs[i];var m=meshes[i];if(m==null||f.sharedMesh!=m||m.subMeshCount!=1||m.GetTopology(0)!=MeshTopology.Triangles||!f.gameObject.activeSelf||f.transform.localPosition!=Vector3.zero||f.transform.localRotation!=Quaternion.identity||f.transform.localScale!=Vector3.one||!f.TryGetComponent<MeshRenderer>(out var r)||r.sharedMaterial!=preview||!r.enabled||r.shadowCastingMode!=ShadowCastingMode.Off||r.receiveShadows||r.lightProbeUsage!=LightProbeUsage.Off||r.reflectionProbeUsage!=ReflectionProbeUsage.Off||r.motionVectorGenerationMode!=MotionVectorGenerationMode.ForceNoMotion)return false;
                sum+=checked((int)m.GetIndexCount(0)/3);
            }
            return sum==triangles;
        }
        internal static bool TryMount(Transform host, Material material,bool[] decisions)
        {
            var prefab=Resources.Load<GameObject>(ResourcePath);if(prefab==null||!prefab.TryGetComponent<PreparedLairVista>(out var data)||!data.Validate(decisions)||material==null)return false;
            GameObject mounted=null;
            try{
                mounted=UnityEngine.Object.Instantiate(prefab,host,false);mounted.name="Prepared F4 fixed vista";
                foreach(var r in mounted.GetComponentsInChildren<MeshRenderer>(true))r.sharedMaterial=material;
                Debug.Log($"[Prepared F4 vista] mounted {ExpectedMeshes} persistent meshes, {ExpectedTriangles} tris; 13 protected site decisions matched; no runtime generation.");
                return true;
            }catch(Exception e){if(mounted!=null){mounted.SetActive(false);UnityEngine.Object.Destroy(mounted);}Debug.LogWarning("[Prepared F4 vista] mount failed: "+e.Message);return false;}
        }
#if UNITY_EDITOR
        internal static void Capture(Transform host,Material material,bool[] decisions,int count)
        {
            if(!CaptureRequested)throw new InvalidOperationException("F4 vista capture not armed");SessionState.EraseBool(CaptureKey);
            const string dir="Assets/Game/Dungeon/Locations/Resources/Locations/PreparedLairVista";
            if(AssetDatabase.IsValidFolder(dir))throw new InvalidOperationException("Fresh bake folder required, existing assets never overwritten");
            var sources=host.GetComponentsInChildren<MeshFilter>(true);if(sources.Length!=ExpectedMeshes||count!=ExpectedTriangles||decisions==null||decisions.Length!=13||host.GetComponentsInChildren<Collider>(true).Length!=0||host.GetComponentsInChildren<Light>(true).Length!=0||host.GetComponentsInChildren<ParticleSystem>(true).Length!=0)throw new InvalidOperationException($"F4 vista differs from measured baseline: {sources.Length}/{count}");
            if(string.IsNullOrEmpty(AssetDatabase.CreateFolder("Assets/Game/Dungeon/Locations/Resources/Locations","PreparedLairVista")))throw new InvalidOperationException("Create F4 vista bake folder failed");
            var root=new GameObject("Exterior");
            try{
                var mat=new Material(material){name="F4 Vista preview"};AssetDatabase.CreateAsset(mat,dir+"/Preview.mat");
                var bank=new Mesh[ExpectedMeshes];
                for(int i=0;i<sources.Length;i++){
                    var src=sources[i];var sr=src.GetComponent<MeshRenderer>();if(sr==null||sr.sharedMaterial!=material||src.sharedMesh==null||!src.sharedMesh.isReadable)throw new InvalidOperationException("Invalid live vista renderer "+src.name);
                    var m=UnityEngine.Object.Instantiate(src.sharedMesh);m.name=src.sharedMesh.name;AssetDatabase.CreateAsset(m,dir+"/Mesh_"+i.ToString("00")+".asset");bank[i]=m;
                    var a=PreparedMeshExactStorage.Read(src.sharedMesh);var b=PreparedMeshExactStorage.Read(m);
                    if(a.Count!=b.Count||!a.Bytes.SequenceEqual(b.Bytes)||!a.Indices.SequenceEqual(b.Indices))throw new InvalidOperationException("Mesh byte mismatch "+src.name);
                    var g=new GameObject(src.name);g.transform.SetParent(root.transform,false);g.transform.SetLocalPositionAndRotation(src.transform.localPosition,src.transform.localRotation);g.transform.localScale=src.transform.localScale;g.layer=src.gameObject.layer;g.AddComponent<MeshFilter>().sharedMesh=m;
                    var r=g.AddComponent<MeshRenderer>();r.sharedMaterial=mat;r.shadowCastingMode=sr.shadowCastingMode;r.receiveShadows=sr.receiveShadows;r.lightProbeUsage=sr.lightProbeUsage;r.reflectionProbeUsage=sr.reflectionProbeUsage;r.motionVectorGenerationMode=sr.motionVectorGenerationMode;
                }
                var data=root.AddComponent<PreparedLairVista>();data.revision=Revision;data.triangles=count;data.siteDecisions=(bool[])decisions.Clone();data.meshes=bank;data.preview=mat;
                if(!data.Validate(decisions))throw new InvalidOperationException("Invalid generated vista prefab");
                var saved=PrefabUtility.SaveAsPrefabAsset(root,dir+"/Exterior.prefab",out bool ok);if(!ok||saved==null)throw new InvalidOperationException("Save F4 vista prefab failed");AssetDatabase.SaveAssets();
                Debug.Log($"[Prepared F4 vista] CAPTURE_PASS: {ExpectedMeshes} exact mesh assets, {ExpectedTriangles} triangles, 13 site decisions, zero collider/light/particle objects.");
            }finally{UnityEngine.Object.DestroyImmediate(root);}
        }
#endif
    }
}
