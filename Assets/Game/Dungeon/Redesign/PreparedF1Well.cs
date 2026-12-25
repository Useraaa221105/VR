using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
using System.IO;
using System.Security.Cryptography;
#endif

namespace Podz
{
    // Persistent replacement for the existing well's render mesh only. The well owns gameplay and lifetime.
    public sealed class PreparedF1Well : ScriptableObject
    {
        const string Resource="Locations/PreparedF1Well/Catalog";
        const string Asset="Assets/Game/Dungeon/Locations/Resources/"+Resource+".asset";
        internal const string CaptureKey="Podz.CapturePreparedF1Well";
        [SerializeField] string signature,sourceHash,indexedHash;
        [SerializeField] Mesh originalAnchor,visual;
        [SerializeField] int triangles;
        internal static bool CaptureRequested
        {
            get {
#if UNITY_EDITOR
                bool requested=SessionState.GetBool(CaptureKey,false)||F1PreparedRoomDecor.CaptureRequested;
                if(requested&&(!Application.isPlaying||!SaveSystem.VrLabProfileExpected||string.IsNullOrEmpty(SaveSystem.VrLabIsolatedSavePath)))
                    throw new InvalidOperationException("F1 well capture requires armed isolated Play");
                return requested;
#else
                return false;
#endif
            }
        }
        internal static string Signature(Transform world,Transform well,List<MeshRenderer> stones,List<MeshRenderer> frame)
        {
            if(world==null||well==null||stones.Count!=12||frame.Count!=3)return null;
            var b=new StringBuilder("F1-well-anchor-v1");
            void F(float x)=>b.Append('/').Append(BitConverter.SingleToInt32Bits(x));
            void V(Vector3 v){F(v.x);F(v.y);F(v.z);}
            void Mat(Matrix4x4 m){for(int i=0;i<16;i++)F(m[i]);}
            Mat(world.worldToLocalMatrix*well.localToWorldMatrix);
            foreach(var list in new[]{stones,frame})foreach(var r in list)
            {
                if(r==null||!r.TryGetComponent<MeshFilter>(out var f)||f.sharedMesh==null)return null;
                var m=f.sharedMesh;
                b.Append('|').Append(r.name).Append('/').Append(m.name).Append('/').Append(m.vertexCount).Append('/').Append(m.subMeshCount);
                for(int i=0;i<m.subMeshCount;i++)b.Append('/').Append(m.GetIndexCount(i));
                V(m.bounds.center);V(m.bounds.extents);
                Mat(world.worldToLocalMatrix*r.transform.localToWorldMatrix);
                foreach(var c in r.GetComponents<Collider>())
                {
                    b.Append('/').Append(c.GetType().Name).Append('/').Append(c.enabled).Append('/').Append(c.isTrigger);
                    if(c is BoxCollider box){V(box.center);V(box.size);}
                }
            }
            return b.ToString();
        }
        internal static Mesh TryGet(string key,Mesh anchor)
        {
            if(string.IsNullOrEmpty(key)||anchor==null||CaptureRequested)return null;
#if UNITY_EDITOR
            if(SessionState.GetBool("Podz.SkipPreparedF1Well",false))return null;
#endif
            var data=Resources.Load<PreparedF1Well>(Resource);
            if(data==null||data.signature!=key||data.originalAnchor!=anchor||data.visual==null||
                data.triangles<=0||data.visual.subMeshCount!=1||data.visual.GetIndexCount(0)!=3L*data.triangles)return null;
#if UNITY_EDITOR
            if(data.sourceHash!=(_playSourceHash??=Fingerprint(anchor)))return null;
#endif
            return data.visual;
        }
#if UNITY_EDITOR
        static string _playSourceHash;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSourceHash()=>_playSourceHash=null;
        static string Fingerprint(Mesh anchor)
        {
            var paths=new SortedSet<string>(StringComparer.Ordinal);
            foreach(var p in new[]{
                "Assets/Game/Dungeon/Redesign/RHEnvironment.ReferenceGrotto.cs",
                "Assets/Game/Dungeon/Redesign/PreparedF1Well.cs",
                "Assets/Game/Dungeon/Common/Generation/HealPickup.cs",
                "Assets/Game/Dungeon/Common/Generation/HealingWellVariants.cs",
                "Assets/_Project/Configs/Original/Well_F1.asset",
                "Assets/Game/Dungeon/Common/Objects/Well_Floor1_Generated/Well.prefab",
                "Assets/Game/Dungeon/Locations/Resources/Locations/HealingWell/HealingWell.prefab",
                "ProjectSettings/ProjectVersion.txt"})
            {
                if(string.IsNullOrEmpty(p)||!File.Exists(p))throw new InvalidOperationException("Missing well source "+p);
                paths.Add(p);if(p.StartsWith("Assets/",StringComparison.Ordinal))foreach(var q in AssetDatabase.GetDependencies(p,true))if(q.StartsWith("Assets/")&&File.Exists(q))paths.Add(q);
            }
            string anchorPath=AssetDatabase.GetAssetPath(anchor);
            if(!string.IsNullOrEmpty(anchorPath)&&anchorPath.StartsWith("Assets/")&&File.Exists(anchorPath))paths.Add(anchorPath);
            using var sha=SHA256.Create();using var buf=new MemoryStream();using var writer=new BinaryWriter(buf);
            writer.Write(anchor.name);writer.Write(anchor.vertexCount);writer.Write(anchor.subMeshCount);writer.Write(anchorPath??"");
            foreach(var p in paths){writer.Write(p);using var f=File.OpenRead(p);writer.Write(sha.ComputeHash(f));}
            writer.Flush();buf.Position=0;return Convert.ToBase64String(sha.ComputeHash(buf));
        }
        internal static void Bake(string key,Mesh anchor,Mesh actual)
        {
            if(!CaptureRequested||anchor==null||actual==null||string.IsNullOrEmpty(key)||!EditorUtility.IsPersistent(anchor))
                throw new InvalidOperationException("Invalid F1 well capture");
            string fp=Fingerprint(anchor);var copy=PreparedMeshExactStorage.OptimizeCopy(actual);
            try
            {
                PreparedMeshExactStorage.CompareIndexed(PreparedMeshExactStorage.Read(actual),PreparedMeshExactStorage.Read(copy));
                const string folder="Assets/Game/Dungeon/Locations/Resources/Locations";
                if(!AssetDatabase.IsValidFolder(folder+"/PreparedF1Well"))AssetDatabase.CreateFolder(folder,"PreparedF1Well");
                var data=AssetDatabase.LoadAssetAtPath<PreparedF1Well>(Asset);
                if(data==null)
                {
                    data=CreateInstance<PreparedF1Well>();data.name="PreparedF1Well";
                    AssetDatabase.CreateAsset(data,Asset);copy.name=actual.name;AssetDatabase.AddObjectToAsset(copy,data);data.visual=copy;
                }
                else
                {
                    if(data.visual==null||!EditorUtility.IsPersistent(data.visual)||AssetDatabase.GetAssetPath(data.visual)!=Asset)
                        throw new InvalidOperationException("Invalid existing well derivative");
                    if(!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(data.visual,out string g,out long id)||id==0)throw new InvalidOperationException("Well ID missing");
                    EditorUtility.CopySerialized(copy,data.visual);EditorUtility.SetDirty(data.visual);
                    if(!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(data.visual,out string gg,out long ii)||g!=gg||id!=ii)throw new InvalidOperationException("Well derivative ID shifted");
                }
                var stored=PreparedMeshExactStorage.Read(data.visual);
                PreparedMeshExactStorage.CompareStorage(PreparedMeshExactStorage.Read(copy),stored);
                data.signature=key;data.originalAnchor=anchor;data.sourceHash=fp;
                data.indexedHash=PreparedMeshExactStorage.IndexedSha(stored);data.triangles=stored.Indices.Length/3;
                EditorUtility.SetDirty(data);AssetDatabase.SaveAssets();Verify();
                Debug.Log("[Prepared F1 well] CAPTURE_PASS triangles="+data.triangles);
            }
            finally{if(copy!=null&&!EditorUtility.IsPersistent(copy))DestroyImmediate(copy);}
        }
        [MenuItem("Podz/F1/Verify prepared well mesh")]
        public static void Verify()
        {
            var data=AssetDatabase.LoadAssetAtPath<PreparedF1Well>(Asset);
            if(data==null||data.originalAnchor==null||data.visual==null||AssetDatabase.GetAssetPath(data.visual)!=Asset||
                string.IsNullOrEmpty(data.signature)||data.sourceHash!=Fingerprint(data.originalAnchor))throw new InvalidOperationException("F1 well missing/stale");
            var s=PreparedMeshExactStorage.Read(data.visual);PreparedMeshExactStorage.AssertCanonical(data.visual);
            if(data.indexedHash!=PreparedMeshExactStorage.IndexedSha(s)||data.triangles!=s.Indices.Length/3)throw new InvalidOperationException("F1 well mesh mismatch");
            Debug.Log("[Prepared F1 well] VERIFY_PASS triangles="+data.triangles);
        }
#endif
    }
}
