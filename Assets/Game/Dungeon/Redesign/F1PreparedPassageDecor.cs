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
    // One static render-only mesh per existing passage; null denotes an intentionally empty group.
    public sealed class F1PreparedPassageDecor : MonoBehaviour
    {
        const string Resource="Locations/PreparedRoomDecor/Floor_01/PassageDetails";
        internal const string Asset="Assets/Game/Dungeon/Locations/Resources/"+Resource;
        [SerializeField] string layoutKey, fingerprint;
        [SerializeField] Material atmosphere;
        [SerializeField] Mesh[] meshes;
        [SerializeField] Bounds[] boxes;
        [SerializeField] string[] indexedHashes;
        [SerializeField] int[] vertices, triangles;
        internal static F1PreparedPassageDecor Load()
        {
            var p=Resources.Load<GameObject>(Resource);
            return p==null?null:p.GetComponent<F1PreparedPassageDecor>();
        }
        internal bool Matches(string key,string fp,Material mat)
        {
            if(string.IsNullOrEmpty(layoutKey)||layoutKey!=key||string.IsNullOrEmpty(fingerprint)||(fp!=null&&fp!=fingerprint)||
                atmosphere==null||atmosphere!=mat||meshes==null||meshes.Length!=7||boxes==null||boxes.Length!=7||
                indexedHashes==null||indexedHashes.Length!=7||vertices==null||vertices.Length!=7||triangles==null||triangles.Length!=7||
                GetComponentsInChildren<Collider>(true).Length!=0||GetComponentsInChildren<Behaviour>(true).Length!=1||
                transform.localPosition!=Vector3.zero||transform.localRotation!=Quaternion.identity||transform.localScale!=Vector3.one)
                return false;
            int k=0;
            for(int i=0;i<7;i++)
            {
                var m=meshes[i];
                if(m==null){if(vertices[i]!=0||triangles[i]!=0||!string.IsNullOrEmpty(indexedHashes[i]))return false;continue;}
                if(k>=transform.childCount||m.subMeshCount!=1||m.GetTopology(0)!=MeshTopology.Triangles||
                    m.vertexCount!=vertices[i]||m.GetIndexCount(0)!=3L*triangles[i]||string.IsNullOrEmpty(indexedHashes[i]))return false;
                var t=transform.GetChild(k++);
                if(t.name!=$"UpperCaves interior details - passage {i:00}"||t.childCount!=0||
                    t.localPosition!=Vector3.zero||t.localRotation!=Quaternion.identity||t.localScale!=Vector3.one||
                    t.GetComponents<Component>().Length!=3||!t.TryGetComponent<MeshFilter>(out var f)||f.sharedMesh!=m||
                    !t.TryGetComponent<MeshRenderer>(out var r)||r.sharedMaterials.Length!=1||r.sharedMaterial!=atmosphere||
                    !r.enabled||r.shadowCastingMode!=ShadowCastingMode.Off||r.receiveShadows)return false;
            }
            return k==transform.childCount&&k>0;
        }
        internal int Apply(Transform world,AuthoredFloorSurfaces surface)
        {
            int k=0,total=0;
            for(int i=0;i<7;i++)
            {
                if(meshes[i]==null)continue;
                var r=transform.GetChild(k++).GetComponent<MeshRenderer>();
                surface.ApplyShaderState(r);
                var b=boxes[i];var c=world.TransformPoint(b.center);
                var props=new MaterialPropertyBlock();r.GetPropertyBlock(props);
                props.SetFloat("_F1InteriorRemaster",1f);props.SetFloat("_F1InteriorMood",-1f);
                props.SetVector("_F1RemasterBounds",new Vector4(c.x,c.z,b.extents.x,b.extents.z));
                r.SetPropertyBlock(props);total+=triangles[i];
            }
            return total;
        }
#if UNITY_EDITOR
        internal static void Verify()
        {
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(Asset+".prefab"); var p=asset==null?null:asset.GetComponent<F1PreparedPassageDecor>();
            var room=Resources.Load<GameObject>(F1PreparedRoomDecor.ResourcePath(0));
            var source=room==null?null:room.GetComponent<F1PreparedRoomDecor>();
            if(p==null||source==null||!p.Matches(source.LayoutKey,F1PreparedRoomDecor.SourceFingerprint(),source.Material))
                throw new InvalidOperationException("Prepared F1 passage details missing/stale");
            for(int i=0;i<7;i++)if(p.meshes[i]!=null)
            {
                var m=p.meshes[i];
                if(AssetDatabase.GetAssetPath(m)!=Asset+"_Meshes.asset"||
                    p.indexedHashes[i]!=PreparedMeshExactStorage.IndexedSha(PreparedMeshExactStorage.Read(m)))
                    throw new InvalidOperationException("Passage exact indexed hash/path mismatch "+i);
                PreparedMeshExactStorage.AssertCanonical(m);
            }
            Debug.Log("[Prepared F1 passage decor] VERIFY_PASS 7/7");
        }
        internal static void Bake(string key,string fp,Material mat,Mesh[] staged,Bounds[] bounds)
        {
            if(staged.Length!=7||bounds.Length!=7||key==null||fp!=F1PreparedRoomDecor.SourceFingerprint())
                throw new InvalidOperationException("Passage capture stale/incomplete");
            var prior=Load();var bank=AssetDatabase.LoadMainAssetAtPath(Asset+"_Meshes.asset");
            if((prior==null)!=(bank==null))throw new InvalidOperationException("Partial prior passage assets");
            int count=0;foreach(var m in staged)if(m!=null){PreparedMeshExactStorage.AssertCanonical(m);count++;}
            if(count==0)throw new InvalidOperationException("All passage detail groups empty");
            if(prior!=null)
            {
                if(!prior.Matches(key,null,mat)||Array.FindAll(AssetDatabase.LoadAllAssetsAtPath(Asset+"_Meshes.asset"),x=>x is Mesh).Length!=count)
                    throw new InvalidOperationException("Incompatible existing passage bank; targeted review required");
                for(int i=0;i<7;i++)if((prior.meshes[i]==null)!=(staged[i]==null))
                    throw new InvalidOperationException("Passage occupancy changed "+i);
            }
            var persistent=new Mesh[7];bool first=true;
            for(int i=0;i<7;i++)if(staged[i]!=null)
            {
                var m=staged[i];m.name=$"UpperCaves interior details - passage {i:00}";
                if(prior!=null)
                {
                    var old=prior.meshes[i];
                    if(!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(old,out string guid,out long id)||id==0)
                        throw new InvalidOperationException("Prior mesh ID unavailable");
                    EditorUtility.CopySerialized(m,old);EditorUtility.SetDirty(old);persistent[i]=old;
                    if(!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(old,out string g,out long lid)||g!=guid||lid!=id)
                        throw new InvalidOperationException("Mesh ID changed");
                }
                else
                {
                    persistent[i]=m;
                    if(first){AssetDatabase.CreateAsset(m,Asset+"_Meshes.asset");first=false;}
                    else AssetDatabase.AddObjectToAsset(m,Asset+"_Meshes.asset");
                }
                PreparedMeshExactStorage.CompareStorage(PreparedMeshExactStorage.Read(m),PreparedMeshExactStorage.Read(persistent[i]));
            }
            var node=new GameObject("Prepared passage details");
            try
            {
                var data=node.AddComponent<F1PreparedPassageDecor>();
                data.layoutKey=key;data.fingerprint=fp;data.atmosphere=mat;data.meshes=persistent;data.boxes=bounds;
                data.indexedHashes=new string[7];data.vertices=new int[7];data.triangles=new int[7];
                for(int i=0;i<7;i++)if(persistent[i]!=null)
                {
                    var m=persistent[i];var child=new GameObject($"UpperCaves interior details - passage {i:00}");child.transform.SetParent(node.transform,false);
                    child.AddComponent<MeshFilter>().sharedMesh=m;var r=child.AddComponent<MeshRenderer>();r.sharedMaterial=mat;
                    r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
                    var snap=PreparedMeshExactStorage.Read(m);
                    data.indexedHashes[i]=PreparedMeshExactStorage.IndexedSha(snap);data.vertices[i]=snap.Count;data.triangles[i]=snap.Indices.Length/3;
                }
                if(!data.Matches(key,fp,mat)||PrefabUtility.SaveAsPrefabAsset(node,Asset+".prefab")==null)
                    throw new InvalidOperationException("Prepared passage prefab save failed");
                AssetDatabase.SaveAssets();Verify();
                Debug.Log("[Prepared F1 passage decor] CAPTURE_PASS 7/7; nonempty="+count);
            }
            finally{UnityEngine.Object.DestroyImmediate(node);}
        }
#endif
    }
#if UNITY_EDITOR
    public sealed class F1PreparedPassageDecorBuildCheck:IPreprocessBuildWithReport
    {
        public int callbackOrder=>-48;
        public void OnPreprocessBuild(BuildReport r){try{F1PreparedPassageDecor.Verify();}catch(Exception e){throw new BuildFailedException(e.Message);}}
    }
#endif
    internal static partial class RHEnvironment
    {
        internal sealed partial class Backdrop
        {
            bool TryMountF1StaticPassageDecor(RedesignView view,string key)
            {
                if(_mountedSurface==null||key==null)return false;
                string fp=null;
#if UNITY_EDITOR
                fp=F1PreparedRoomDecor.CurrentPlayFingerprint();
#endif
                var source=F1PreparedPassageDecor.Load();
                if(source==null||!source.Matches(key,fp,_mountedSurface.Atmosphere))return false;
                var mount=UnityEngine.Object.Instantiate(source.gameObject,_host,false);
                try{view.Triangles+=mount.GetComponent<F1PreparedPassageDecor>().Apply(_world,_mountedSurface);
                    Debug.Log("[Prepared F1 passage decor] MOUNT_PASS 7/7");return true;}
                catch{mount.SetActive(false);UnityEngine.Object.Destroy(mount);throw;}
            }
#if UNITY_EDITOR
            Mesh CaptureF1StaticPassageMesh(int i,int previous)
            {
                int count=_host.childCount-previous;
                if(count==0)return null;
                if(count!=1)throw new InvalidOperationException("Unexpected passage group children "+i);
                var t=_host.GetChild(previous);
                if(t.name!=$"UpperCaves interior details - passage {i:00}"||t.childCount!=0||t.GetComponents<Component>().Length!=3||
                    t.localPosition!=Vector3.zero||t.localRotation!=Quaternion.identity||t.localScale!=Vector3.one||
                    !t.TryGetComponent<MeshFilter>(out var f)||f.sharedMesh==null||
                    !t.TryGetComponent<MeshRenderer>(out var r)||r.sharedMaterials.Length!=1||r.sharedMaterial!=_mountedSurface.Atmosphere||
                    r.shadowCastingMode!=ShadowCastingMode.Off||r.receiveShadows)
                    throw new InvalidOperationException("Passage group not render-only "+i);
                return PreparedMeshExactStorage.OptimizeCopy(f.sharedMesh);
            }
#endif
        }
    }
}
