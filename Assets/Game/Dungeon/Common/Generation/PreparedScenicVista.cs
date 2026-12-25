using System;
using UnityEngine;
#if UNITY_EDITOR
using System.IO;
using UnityEditor;
#endif
namespace Podz
{
    // One static scenery derivative per fixed authored room; never owns gameplay colliders.
    public sealed class PreparedScenicVista : ScriptableObject
    {
        internal const string CaptureKey="Podz.CapturePreparedScenicVista";
        internal const string Root="Locations/PreparedScenicVista";
        [SerializeField] internal int floor,before,after,extra;
        [SerializeField] internal string sourceDigest;
        [SerializeField] internal Mesh[] originals,cuts,collision;
        [SerializeField] internal Material[] sourceMaterials;
        [SerializeField] internal GameObject scenery;
        internal static bool CaptureRequested {
            get {
#if UNITY_EDITOR
                if(!SessionState.GetBool(CaptureKey,false))return false;
                string path=SaveSystem.VrLabIsolatedSavePath;
                string safe=Path.GetFullPath(Path.Combine(Application.temporaryCachePath,"podz-vr-lab"))+Path.DirectorySeparatorChar;
                if(!Application.isPlaying||!SaveSystem.VrLabProfileActive||!SaveSystem.VrLabProfileCheats||
                    !DebugOverlay.TestMode||string.IsNullOrEmpty(path)||!Path.GetFullPath(path).StartsWith(safe,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Scenic vista capture requires armed isolated cheat profile.");
                return true;
#else
                return false;
#endif
            }
        }
        internal bool Matches(int level,Transform wall,Transform courses)
        {
            if(floor!=level||originals==null||cuts==null||collision==null||sourceMaterials==null||
                originals.Length!=(level==1?1:2)||cuts.Length!=originals.Length||collision.Length!=originals.Length||
                sourceMaterials.Length!=originals.Length||scenery==null||scenery.transform.childCount!=3||
                scenery.GetComponentsInChildren<Collider>(true).Length!=0||scenery.GetComponentsInChildren<Behaviour>(true).Length!=0)return false;
            if(string.IsNullOrEmpty(sourceDigest))return false;
#if UNITY_EDITOR
            if(sourceDigest!=ComputeSourceDigest())return false;
#endif
            var transforms=level==1?new[]{wall}:new[]{wall,courses};
            int b=0,a=0,e=0;
            for(int i=0;i<transforms.Length;i++){
                var t=transforms[i];var mf=t.GetComponent<MeshFilter>();var r=t.GetComponent<MeshRenderer>();
                var c=t.GetComponent<MeshCollider>();
                if(mf.sharedMesh!=originals[i]||r.sharedMaterial!=sourceMaterials[i]||cuts[i]==null||
                   (c!=null?c.sharedMesh:null)!=collision[i]||cuts[i].subMeshCount!=1)return false;
                b+=(int)originals[i].GetIndexCount(0)/3;a+=(int)cuts[i].GetIndexCount(0)/3;
            }
            foreach(var mf in scenery.GetComponentsInChildren<MeshFilter>(true)){
                var m=mf.sharedMesh;var r=mf.GetComponent<MeshRenderer>();
                if(m==null||m.subMeshCount!=1||r==null||r.sharedMaterial==null||
                    r.shadowCastingMode!=UnityEngine.Rendering.ShadowCastingMode.Off||r.receiveShadows)return false;
                e+=(int)m.GetIndexCount(0)/3;
            }
            return b==before&&a==after&&e==extra&&extra<=DungeonScenicVista.ExtraTriangleLimit;
        }

#if UNITY_EDITOR
        internal string ComputeSourceDigest()
        {
            var paths=new System.Collections.Generic.SortedSet<string>(StringComparer.Ordinal);
            void Add(UnityEngine.Object o)
            {
                if(o==null)return;
                string p=AssetDatabase.GetAssetPath(o);
                if(string.IsNullOrEmpty(p))throw new InvalidOperationException("Missing persistent scenic source "+o.name);
                paths.Add(p);
            }
            foreach(var o in originals)Add(o);
            foreach(var o in collision)Add(o);
            foreach(var o in sourceMaterials)Add(o);
            return string.Join("|", System.Linq.Enumerable.Select(paths,p=>p+":"+AssetDatabase.GetAssetDependencyHash(p).ToString()));
        }

        public static void SealExistingCatalogs()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Edit Mode only.");
            foreach(int level in new[]{1,2})
            {
                var d=AssetDatabase.LoadAssetAtPath<PreparedScenicVista>("Assets/Game/Dungeon/Locations/Resources/"+Root+"/Floor_"+level+"/Catalog.asset");
                if(d==null||d.floor!=level||d.originals==null||d.cuts==null||d.scenery==null||!string.IsNullOrEmpty(d.sourceDigest))
                    throw new InvalidOperationException("Missing/newly sealed scenic catalog "+level);
                d.sourceDigest=d.ComputeSourceDigest();
                EditorUtility.SetDirty(d);
            }
            AssetDatabase.SaveAssets();
        }

        sealed class BuildGuard : UnityEditor.Build.IPreprocessBuildWithReport
        {
            public int callbackOrder=>0;
            public void OnPreprocessBuild(UnityEditor.Build.Reporting.BuildReport report)
            {
                foreach(int level in new[]{1,2})
                {
                    var d=AssetDatabase.LoadAssetAtPath<PreparedScenicVista>("Assets/Game/Dungeon/Locations/Resources/"+Root+"/Floor_"+level+"/Catalog.asset");
                    if(d==null||string.IsNullOrEmpty(d.sourceDigest)||d.sourceDigest!=d.ComputeSourceDigest())
                        throw new UnityEditor.Build.BuildFailedException("Prepared scenic source changed; recapture floor "+level+" before build.");
                }
            }
        }
#endif
    }

    public sealed partial class DungeonScenicVista
    {
        bool MountPreparedScenic(int level,Transform wall,Transform courses)
        {
            if(PreparedScenicVista.CaptureRequested)return false;
            var baked=Resources.Load<PreparedScenicVista>(PreparedScenicVista.Root+"/Floor_"+level+"/Catalog");
            if(baked==null||!baked.Matches(level,wall,courses))return false;
            var targets=level==1?new[]{wall}:new[]{wall,courses};
            for(int i=0;i<targets.Length;i++){
                var f=targets[i].GetComponent<MeshFilter>();_edits.Add((f,f.sharedMesh,baked.cuts[i]));
            }
            _scenery=Instantiate(baked.scenery,transform,false).transform;
            _scenery.name=level==1?"Beyond the flooded cleft":"Beyond the high arcade"; // preserve authored surface-mask path
            _scenery.gameObject.SetActive(false);
            RenderShellTrianglesBefore=baked.before;RenderShellTrianglesAfter=baked.after;ExtraTriangles=baked.extra;
            Debug.Log($"[Prepared scenic vista] MOUNT_PASS floor={level}, cuts={_edits.Count}, scenery={ExtraRenderers}, triangles={ExtraTriangles}");
            return true;
        }

#if UNITY_EDITOR
        static void ScenicFolder(string p)
        {
            if(AssetDatabase.IsValidFolder(p))return;
            string parent=Path.GetDirectoryName(p).Replace('\\','/');
            ScenicFolder(parent);
            if(string.IsNullOrEmpty(AssetDatabase.CreateFolder(parent,Path.GetFileName(p))))throw new IOException(p);
        }
        void CapturePreparedScenic(int level)
        {
            if(!PreparedScenicVista.CaptureRequested)return;
            string folder="Assets/Game/Dungeon/Locations/Resources/"+PreparedScenicVista.Root+"/Floor_"+level;
            string catalog=folder+"/Catalog.asset";
            if(File.Exists(catalog))throw new IOException("Scenic vista catalog already exists; preserve identities.");
            if(_edits.Count!=(level==1?1:2)||_scenery.childCount!=3||_scenery.GetComponentsInChildren<Collider>(true).Length!=0)
                throw new InvalidOperationException("Invalid scenic vista visual tree.");
            var d=ScriptableObject.CreateInstance<PreparedScenicVista>();d.floor=level;
            d.before=RenderShellTrianglesBefore;d.after=RenderShellTrianglesAfter;d.extra=ExtraTriangles;
            d.originals=new Mesh[_edits.Count];d.cuts=new Mesh[_edits.Count];d.collision=new Mesh[_edits.Count];d.sourceMaterials=new Material[_edits.Count];
            for(int i=0;i<_edits.Count;i++){
                var e=_edits[i];d.originals[i]=e.original;d.sourceMaterials[i]=e.filter.GetComponent<MeshRenderer>().sharedMaterial;
                var c=e.filter.GetComponent<MeshCollider>();d.collision[i]=c!=null?c.sharedMesh:null;
                if(!EditorUtility.IsPersistent(d.originals[i])||!EditorUtility.IsPersistent(d.sourceMaterials[i])||
                    (d.collision[i]!=null&&!EditorUtility.IsPersistent(d.collision[i])))
                    throw new InvalidOperationException("Scenic vista capture requires original authored source assets.");
            }
            Mesh CopyMesh(Mesh original,string name){
                var m=PreparedMeshExactStorage.OptimizeCopy(original);m.name=name;
                PreparedMeshExactStorage.CompareIndexed(PreparedMeshExactStorage.Read(original),PreparedMeshExactStorage.Read(m));return m;
            }
            d.sourceDigest=d.ComputeSourceDigest();
            // Stage and verify all mesh copies before writing any asset.
            for(int i=0;i<_edits.Count;i++)d.cuts[i]=CopyMesh(_edits[i].cut,"Cut_"+i);
            var fs=_scenery.GetComponentsInChildren<MeshFilter>(true);if(fs.Length!=3)throw new InvalidOperationException("Scenic mesh count");
            var meshes=new Mesh[3];var mats=new Material[3];
            for(int i=0;i<3;i++){
                var r=fs[i].GetComponent<MeshRenderer>();
                meshes[i]=CopyMesh(fs[i].sharedMesh,"Scenery_"+i);
                mats[i]=new Material(r.sharedMaterial){name="SceneryMaterial_"+i};
            }
            ScenicFolder(folder);AssetDatabase.CreateAsset(d,catalog);
            foreach(var m in d.cuts)AssetDatabase.AddObjectToAsset(m,d);
            for(int i=0;i<3;i++){AssetDatabase.AddObjectToAsset(meshes[i],d);AssetDatabase.AddObjectToAsset(mats[i],d);}
            var clone=Instantiate(_scenery.gameObject);clone.name=_scenery.name;
            clone.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);clone.transform.localScale=Vector3.one;
            try {
                var copyFilters=clone.GetComponentsInChildren<MeshFilter>(true);
                for(int i=0;i<3;i++){copyFilters[i].sharedMesh=meshes[i];copyFilters[i].GetComponent<MeshRenderer>().sharedMaterial=mats[i];}
                d.scenery=PrefabUtility.SaveAsPrefabAsset(clone,folder+"/Scenery.prefab");
                EditorUtility.SetDirty(d);AssetDatabase.SaveAssets();
                if(d.scenery==null||!d.Matches(level,_edits[0].filter.transform,level==1?null:_edits[1].filter.transform))
                    throw new InvalidOperationException("Scenic vista saved asset verification failed.");
                Debug.Log($"[Prepared scenic vista] CAPTURE_PASS floor={level}, cuts={d.cuts.Length}, scenery=3, triangles={d.extra}");
            }finally{DestroyImmediate(clone);}
        }
#endif
    }
}

