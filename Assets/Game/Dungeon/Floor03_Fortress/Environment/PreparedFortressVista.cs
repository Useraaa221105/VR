using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
using System.IO;
using System.Security.Cryptography;
#endif
namespace Podz
{
    // Exact finite watch-window variants. Only render assets are persisted; Pick and original wall collider remain live.
    public sealed class PreparedFortressVista : ScriptableObject
    {
        const string Resource="Locations/PreparedFortressVista/Catalog";
        const string Asset="Assets/Game/Dungeon/Locations/Resources/"+Resource+".asset";
        internal const string SkipKey="Podz.SkipPreparedFortressVista";
        [Serializable] internal sealed class FrameRow { public string key; public Mesh mesh; }
        [Serializable] internal sealed class SceneryRow
        { public float width; public Material stock; public string signature; public Texture[] stockTextures; public Mesh[] meshes; public Material[] materials; public string[] expectedMaterialSignatures; }
        [SerializeField] string sourceHash;
        [SerializeField] FrameRow[] frames;
        [SerializeField] SceneryRow[] scenery;
        internal static string FrameKey(float width,Transform host,Transform wall)
        {
            var b=new StringBuilder("FortressVistaFrame-v1").Append('/').Append(BitConverter.SingleToInt32Bits(width));
            void M(Matrix4x4 m){for(int i=0;i<16;i++)b.Append('/').Append(BitConverter.SingleToInt32Bits(m[i]));}
            M(host.localToWorldMatrix);M(wall.worldToLocalMatrix);return b.ToString();
        }
        internal static string MaterialSignature(Material m,out Texture[] textures)
        {
            textures=Array.Empty<Texture>();if(m==null||m.shader==null)return null;
            var t=new List<Texture>();var b=new StringBuilder(m.shader.name);
            void F(float x)=>b.Append('/').Append(BitConverter.SingleToInt32Bits(x));
            void V(Vector4 x){F(x.x);F(x.y);F(x.z);F(x.w);}
            b.Append('/').Append(m.renderQueue).Append('/').Append(m.enableInstancing).Append('/').Append(m.doubleSidedGI).Append('/').Append((int)m.globalIlluminationFlags);
            var keywords=m.shaderKeywords;Array.Sort(keywords,StringComparer.Ordinal);foreach(var k in keywords)b.Append('|').Append(k);
            var shader=m.shader;
            for(int i=0;i<shader.GetPropertyCount();i++)
            {
                string n=shader.GetPropertyName(i);var ty=shader.GetPropertyType(i);b.Append('|').Append(n).Append('/').Append((int)ty);
                if(ty==ShaderPropertyType.Texture)
                {
                    t.Add(m.GetTexture(n));var s=m.GetTextureScale(n);var o=m.GetTextureOffset(n);F(s.x);F(s.y);F(o.x);F(o.y);
                }
                else if(ty==ShaderPropertyType.Color)V(m.GetColor(n));
                else if(ty==ShaderPropertyType.Vector)V(m.GetVector(n));
                else if(ty==ShaderPropertyType.Float||ty==ShaderPropertyType.Range)F(m.GetFloat(n));
                else if(ty.ToString()=="Int")b.Append('/').Append(m.GetInteger(n));
                else return null; // No assumptions on unsupported material properties.
            }
            textures=t.ToArray();return b.ToString();
        }
        static bool TexturesSame(Texture[] a,Texture[] b)
        {
            if(a==null||b==null||a.Length!=b.Length)return false;
            for(int i=0;i<a.Length;i++)if(a[i]!=b[i])return false;return true;
        }
        // URP import synchronizes obsolete _Color to _BaseColor and may drop _EMISSION.
        // Accept no other change. Restore _Color per renderer and clone only when the keyword differs.
        internal static bool MaterialCompatibility(string expected,string actual,out bool clone,out bool overrideColor)
        {
            clone=false;overrideColor=false;
            if(string.IsNullOrEmpty(expected)||string.IsNullOrEmpty(actual))return false;
            var e=expected.Split('|');var a=actual.Split('|');
            int k=0;
            for(int i=0;i<e.Length;i++)
            {
                if(e[i]=="_EMISSION"&&(k>=a.Length||a[k]!="_EMISSION")){clone=true;continue;}
                if(k>=a.Length)return false;
                if(e[i]!=a[k])
                {
                    if(!e[i].StartsWith("_Color/",StringComparison.Ordinal)||!a[k].StartsWith("_Color/",StringComparison.Ordinal))return false;
                    // Specifically require URP's observed legacy mirror, not arbitrary color drift.
                    string mirror=Array.Find(a,v=>v.StartsWith("_BaseColor/",StringComparison.Ordinal));
                    if(mirror==null)return false; var mc=mirror.Split('/'); var ac=a[k].Split('/'); if(mc.Length!=6||ac.Length!=6||mc[1]!=ac[1])return false; for(int c=2;c<6;c++){if(!long.TryParse(mc[c],out var mb)||!long.TryParse(ac[c],out var ab)||Math.Abs(mb-ab)>4)return false;} // URP gamma roundtrip: alias is restored exactly below.
                    overrideColor=true;
                }
                k++;
            }
            return k==a.Length;
        }
        internal static bool PreparedMaterial(SceneryRow row,int index,out bool clone,out bool overrideColor)
        {
            clone=false;overrideColor=false;
            if(row.expectedMaterialSignatures==null||row.expectedMaterialSignatures.Length!=3)return false;
            var actual=MaterialSignature(row.materials[index],out var tex);
            return TexturesSame(row.stockTextures,tex)&&MaterialCompatibility(row.expectedMaterialSignatures[index],actual,out clone,out overrideColor);
        }
        internal static bool TryGet(float width,Transform host,Transform wall,Material stock,out Mesh frame,out SceneryRow row)
        {
            frame=null;row=null;
#if UNITY_EDITOR
            if(SessionState.GetBool(SkipKey,false))return false;
#endif
            var data=Resources.Load<PreparedFortressVista>(Resource);
            if(data==null||data.frames==null||data.scenery==null)return false;
#if UNITY_EDITOR
            if(data.sourceHash!=(_playSourceHash??=Fingerprint()))return false;
#endif
            var key=FrameKey(width,host,wall);
            foreach(var r in data.frames)if(r.key==key){frame=r.mesh;break;}
            if(frame==null||frame.subMeshCount!=1||frame.GetIndexCount(0)!=288)return false;
            var sig=MaterialSignature(stock,out var tex);
            foreach(var s in data.scenery)
                if(s.width==width&&s.stock==stock&&sig!=null&&s.signature==sig&&TexturesSame(s.stockTextures,tex))
                {row=s;break;}
            if(row==null||row.meshes==null||row.materials==null||row.meshes.Length!=3||row.materials.Length!=3)return false;
            for(int i=0;i<3;i++)if(row.meshes[i]==null||row.materials[i]==null||row.meshes[i].subMeshCount!=1||!PreparedMaterial(row,i,out _,out _))return false;
            return true;
        }
#if UNITY_EDITOR
        static string _playSourceHash;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSourceHash()=>_playSourceHash=null;
        const string RuntimeAssets="Assets/_Project/Configs/Original/RuntimeAssets.asset";
        static string Fingerprint()
        {
            var paths=new SortedSet<string>(StringComparer.Ordinal);
            foreach(var p in new[]{
                "Assets/Game/Dungeon/Floor03_Fortress/Environment/FortressVista.cs",
                "Assets/Game/Dungeon/Floor03_Fortress/Environment/PreparedFortressVista.cs",
                "Assets/Game/Dungeon/Common/Generation/FloorGenerator.cs",
                "Assets/Game/Dungeon/Common/Monsters/ReferenceMesh.cs"})
                paths.Add(p);
            // Do not fingerprint the shared runtime config's kitchen graph. Only the 45 fortress room sources.
            var runtime=AssetDatabase.LoadAssetAtPath<SavedDungeonAssets>(RuntimeAssets);
            if(runtime==null||runtime.FortressRooms==null||runtime.FortressRooms.Length!=45)throw new InvalidOperationException("Missing fortress shell catalog");
            foreach(var room in runtime.FortressRooms)
            {
                string p=AssetDatabase.GetAssetPath(room);if(string.IsNullOrEmpty(p))throw new InvalidOperationException("Missing room source");
                paths.Add(p);foreach(var q in AssetDatabase.GetDependencies(p,true))if(q.StartsWith("Assets/")&&File.Exists(q))paths.Add(q);
            }
            using var sha=SHA256.Create();using var buf=new MemoryStream();using var w=new BinaryWriter(buf);
            foreach(var p in paths){w.Write(p);using var f=File.OpenRead(p);w.Write(sha.ComputeHash(f));}
            w.Flush();buf.Position=0;return Convert.ToBase64String(sha.ComputeHash(buf));
        }
        static void MaterialExact(Material a,Material b)
        {
            if(MaterialSignature(a,out var ta)!=MaterialSignature(b,out var tb)||!TexturesSame(ta,tb))
                throw new InvalidOperationException("Fortress vista material mismatch");
        }
        static void MeshExact(Mesh a,Mesh b)=>PreparedMeshExactStorage.CompareStorage(PreparedMeshExactStorage.Read(a),PreparedMeshExactStorage.Read(b));
        static T Persist<T>(T src,T prior,PreparedFortressVista catalog) where T:UnityEngine.Object
        {
            if(prior==null){AssetDatabase.AddObjectToAsset(src,catalog);return src;}
            if(AssetDatabase.GetAssetPath(prior)!=Asset||!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(prior,out string guid,out long id)||id==0)
                throw new InvalidOperationException("Vista prior derivative invalid");
            EditorUtility.CopySerialized(src,prior);EditorUtility.SetDirty(prior);
            if(!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(prior,out string g,out long lid)||g!=guid||lid!=id)throw new InvalidOperationException("Vista ID shifted");
            return prior;
        }
        [MenuItem("Podz/F3/Bake prepared watch window and vista")]
        public static void Bake()
        {
            PreparedMeshExactStorage.EditOnly();
            var runtime=AssetDatabase.LoadAssetAtPath<SavedDungeonAssets>(RuntimeAssets);
            if(runtime==null||runtime.FortressRooms==null||runtime.FortressRooms.Length!=45)throw new InvalidOperationException("Fortress source missing");
            var f=new List<FrameRow>();var s=new List<SceneryRow>();
            try
            {
                FortressVista.CollectPreparedVariants(runtime,f,s);
                if(f.Count==0||s.Count==0)throw new InvalidOperationException("No vista variants");
                var d=AssetDatabase.LoadAssetAtPath<PreparedFortressVista>(Asset);
                if(d!=null&&(d.frames.Length!=f.Count||d.scenery.Length!=s.Count))throw new InvalidOperationException("Vista variant set changed; review first");
                if(d!=null)
                {
                    for(int i=0;i<f.Count;i++)if(d.frames[i].key!=f[i].key)throw new InvalidOperationException("Frame key changed");
                    for(int i=0;i<s.Count;i++)if(d.scenery[i].width!=s[i].width||d.scenery[i].stock!=s[i].stock)throw new InvalidOperationException("Scenery key changed");
                }
                else
                {
                    const string parent="Assets/Game/Dungeon/Locations/Resources/Locations";
                    if(!AssetDatabase.IsValidFolder(parent+"/PreparedFortressVista"))AssetDatabase.CreateFolder(parent,"PreparedFortressVista");
                    d=CreateInstance<PreparedFortressVista>();AssetDatabase.CreateAsset(d,Asset);
                }
                var saved=new FrameRow[f.Count];var art=new SceneryRow[s.Count];
                for(int i=0;i<f.Count;i++)
                {
                    var src=f[i];src.mesh.name="WatchWindow_"+i.ToString("D3");
                    var m=Persist(src.mesh,d.frames!=null?d.frames[i].mesh:null,d);MeshExact(src.mesh,m);
                    saved[i]=new FrameRow{key=src.key,mesh=m};
                }
                for(int i=0;i<s.Count;i++)
                {
                    var src=s[i];var old=d.scenery!=null?d.scenery[i]:null;
                    var row=new SceneryRow{width=src.width,stock=src.stock,signature=src.signature,stockTextures=src.stockTextures,meshes=new Mesh[3],materials=new Material[3],expectedMaterialSignatures=new string[3]};
                    for(int j=0;j<3;j++)
                    {
                        row.meshes[j]=Persist(src.meshes[j],old?.meshes[j],d);MeshExact(src.meshes[j],row.meshes[j]);
                        row.expectedMaterialSignatures[j]=MaterialSignature(src.materials[j],out var tx);
                        if(!TexturesSame(tx,row.stockTextures))throw new InvalidOperationException("Vista scenic textures changed");
                        row.materials[j]=Persist(src.materials[j],old?.materials[j],d);
                        if(!PreparedMaterial(row,j,out _,out _))throw new InvalidOperationException("Vista material persistence mismatch");
                    }
                    art[i]=row;
                }
                d.frames=saved;d.scenery=art;d.sourceHash=Fingerprint();EditorUtility.SetDirty(d);AssetDatabase.SaveAssets();
                Debug.Log($"[Prepared F3 watch vista] BAKE_PASS frames={saved.Length}, scenery={art.Length}");
            }
            finally{Dispose(f,s);}
        }
        static void Dispose(List<FrameRow> f,List<SceneryRow> s)
        {
            foreach(var x in f)if(x.mesh!=null&&!EditorUtility.IsPersistent(x.mesh))DestroyImmediate(x.mesh);
            foreach(var x in s){foreach(var m in x.meshes)if(m!=null&&!EditorUtility.IsPersistent(m))DestroyImmediate(m);foreach(var m in x.materials)if(m!=null&&!EditorUtility.IsPersistent(m))DestroyImmediate(m);}
        }
        [MenuItem("Podz/F3/Verify prepared watch window and vista")]
        public static void Verify()
        {
            PreparedMeshExactStorage.EditOnly();var d=AssetDatabase.LoadAssetAtPath<PreparedFortressVista>(Asset);
            if(d==null||d.sourceHash!=Fingerprint())throw new InvalidOperationException("Vista missing/stale");
            var f=new List<FrameRow>();var s=new List<SceneryRow>();
            try
            {
                FortressVista.CollectPreparedVariants(AssetDatabase.LoadAssetAtPath<SavedDungeonAssets>(RuntimeAssets),f,s);
                if(d.frames.Length!=f.Count||d.scenery.Length!=s.Count)throw new InvalidOperationException("Vista count mismatch");
                for(int i=0;i<f.Count;i++){if(d.frames[i].key!=f[i].key)throw new InvalidOperationException("Frame key mismatch");MeshExact(d.frames[i].mesh,f[i].mesh);}
                for(int i=0;i<s.Count;i++)
                {
                    var a=d.scenery[i];var b=s[i];
                    if(a.width!=b.width||a.stock!=b.stock||a.signature!=b.signature||!TexturesSame(a.stockTextures,b.stockTextures))throw new InvalidOperationException("Vista stock mismatch");
                    for(int j=0;j<3;j++)
                    {
                        MeshExact(a.meshes[j],b.meshes[j]);
                        string live=MaterialSignature(b.materials[j],out var textures);
                        if(a.expectedMaterialSignatures==null||a.expectedMaterialSignatures[j]!=live||!TexturesSame(a.stockTextures,textures)||
                            !PreparedMaterial(a,j,out bool clone,out bool color))throw new InvalidOperationException("Vista material mismatch outside known import normalization");
                        if(clone)
                        {
                            var restored=FortressVista.CreateSceneryMaterialForIndex(a.materials[j].name,a.stock,j);
                            try{MaterialExact(restored,b.materials[j]);}finally{DestroyImmediate(restored);}
                        }
                        else if(color)
                        {
                            var mpb=new MaterialPropertyBlock();mpb.SetVector("_Color",(Vector4)a.stock.GetColor("_Color"));
                            if(!mpb.GetVector("_Color").Equals((Vector4)b.materials[j].GetColor("_Color")))throw new InvalidOperationException("Vista legacy color override mismatch");
                        }
                        if(clone||color)Debug.Log($"[Prepared F3 watch vista] MATERIAL_IMPORT_RESTORE row={i}/{j} clone={clone} legacyColor={color}");
                    }
                }
                Debug.Log($"[Prepared F3 watch vista] VERIFY_PASS frames={f.Count}, scenery={s.Count}");
            }finally{Dispose(f,s);}
        }
#endif
    }
}
