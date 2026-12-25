using System;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif
namespace Podz
{
    // Keep the source 48-triangle pilot untouched: PreparedRuinsArches also references it.
    public sealed class PreparedRuinsPilotCorner : ScriptableObject
    {
        const string Resource="Locations/PreparedRuinsContinuity/PilotCorner";
        const string Asset="Assets/Game/Dungeon/Locations/Resources/"+Resource+".asset";
        const string Source="Assets/Game/Dungeon/Locations/Resources/Locations/FloorSurfaces/Floor_02/Rooms/RuinGardenCorner_Pilot.asset";
        [SerializeField] Mesh original,trim;
        [SerializeField] string sourceHash,indexedHash;
        internal static Mesh TryGet(Mesh source)
        {
            #if UNITY_EDITOR
            if(SessionState.GetBool("Podz.SkipPreparedRuinsPilotCorner",false))return null;
#endif
            var d=Resources.Load<PreparedRuinsPilotCorner>(Resource);
            if(d==null||d.original!=source||d.trim==null||d.trim.vertexCount!=144||d.trim.subMeshCount!=1||d.trim.GetIndexCount(0)!=72)return null;
#if UNITY_EDITOR
            if(d.sourceHash!=AssetDatabase.GetAssetDependencyHash(Source).ToString()||
                d.indexedHash!=PreparedMeshExactStorage.IndexedSha(PreparedMeshExactStorage.Read(d.trim)))return null;
#endif
            return d.trim;
        }
#if UNITY_EDITOR
        static Mesh Make(Mesh source)
        {
            if(source==null||!source.isReadable||source.name!="RuinGardenCorner_Pilot"||
               source.subMeshCount!=1||source.vertexCount!=144||source.GetIndexCount(0)!=144)
                throw new InvalidOperationException("Unexpected original pilot mesh");
            var old=source.GetIndices(0);
            if(old[71]!=71||old[72]!=72||old[143]!=143)throw new InvalidOperationException("Pilot indices changed");
            var copy=Instantiate(source);copy.name=source.name+" (corner retained)";
            var indices=new int[72];Array.Copy(old,indices,indices.Length);
            copy.SetIndices(indices,MeshTopology.Triangles,0,false);
            var vertices=source.vertices;var bounds=new Bounds(vertices[indices[0]],Vector3.zero);
            foreach(var i in indices)bounds.Encapsulate(vertices[i]);copy.bounds=bounds;
            return copy;
        }
        [MenuItem("Podz/F2/Bake prepared garden pilot corner")]
        public static void Bake()
        {
            PreparedMeshExactStorage.EditOnly();
            var source=AssetDatabase.LoadAssetAtPath<Mesh>(Source);var copy=Make(source);
            try
            {
                var d=AssetDatabase.LoadAssetAtPath<PreparedRuinsPilotCorner>(Asset);
                if(d==null)
                {
                    d=CreateInstance<PreparedRuinsPilotCorner>();d.name="PreparedRuinsPilotCorner";
                    AssetDatabase.CreateAsset(d,Asset);AssetDatabase.AddObjectToAsset(copy,d);d.trim=copy;
                }
                else
                {
                    if(d.trim==null||AssetDatabase.GetAssetPath(d.trim)!=Asset)throw new InvalidOperationException("Invalid prior pilot derivative");
                    if(!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(d.trim,out string g,out long id)||id==0)throw new InvalidOperationException("Pilot ID missing");
                    EditorUtility.CopySerialized(copy,d.trim);EditorUtility.SetDirty(d.trim);
                    if(!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(d.trim,out string gg,out long ii)||g!=gg||id!=ii)throw new InvalidOperationException("Pilot ID changed");
                }
                PreparedMeshExactStorage.CompareStorage(PreparedMeshExactStorage.Read(copy),PreparedMeshExactStorage.Read(d.trim));
                d.original=source;d.sourceHash=AssetDatabase.GetAssetDependencyHash(Source).ToString();
                d.indexedHash=PreparedMeshExactStorage.IndexedSha(PreparedMeshExactStorage.Read(d.trim));
                EditorUtility.SetDirty(d);AssetDatabase.SaveAssets();Verify();
                Debug.Log("[Prepared F2 pilot corner] BAKE_PASS 24/24 tris; source retained");
            }
            finally{if(copy!=null&&!EditorUtility.IsPersistent(copy))DestroyImmediate(copy);}
        }
        [MenuItem("Podz/F2/Verify prepared garden pilot corner")]
        public static void Verify()
        {
            var d=AssetDatabase.LoadAssetAtPath<PreparedRuinsPilotCorner>(Asset);
            var source=AssetDatabase.LoadAssetAtPath<Mesh>(Source);
            if(d==null||source==null||d.original!=source||d.trim==null||AssetDatabase.GetAssetPath(d.trim)!=Asset||
                d.sourceHash!=AssetDatabase.GetAssetDependencyHash(Source).ToString())throw new InvalidOperationException("Pilot missing/stale");
            var expected=Make(source);
            try
            {
                var a=PreparedMeshExactStorage.Read(expected);var b=PreparedMeshExactStorage.Read(d.trim);
                PreparedMeshExactStorage.CompareStorage(a,b);
                if(d.indexedHash!=PreparedMeshExactStorage.IndexedSha(b))throw new InvalidOperationException("Pilot hash mismatch");
            }finally{DestroyImmediate(expected);}
            Debug.Log("[Prepared F2 pilot corner] VERIFY_PASS 24 triangles exact");
        }
#endif
    }
}
