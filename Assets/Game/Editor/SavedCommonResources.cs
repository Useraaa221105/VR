using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;
namespace Podz.EditorTools
{
    /// <summary>Content-addressed shared baked materials/textures. Never overwrite an existing edited asset.</summary>
    internal static class SavedCommonResources
    {
        const string Root="Assets/Game/Dungeon/Common/GeneratedResources";
        static string Hash(byte[] bytes){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();}
        static string Hash(string text)=>Hash(Encoding.UTF8.GetBytes(text));
        static string N(float value)=>value.ToString("R",CultureInfo.InvariantCulture);
        static string V(Vector4 v)=>N(v.x)+","+N(v.y)+","+N(v.z)+","+N(v.w);
        static string TextureKey(Texture value)
        {
            if(value==null)return "none";
            string path=AssetDatabase.GetAssetPath(value);
            if(!string.IsNullOrEmpty(path))return "asset:"+AssetDatabase.AssetPathToGUID(path)+":"+path;
            if(!(value is Texture2D texture) || !texture.isReadable)throw new InvalidOperationException("Нельзя сохранить временную нечитаемую текстуру: "+value.name);
            return "generated:"+texture.width+":"+texture.height+":"+texture.format+":"+texture.mipmapCount+":"+texture.wrapModeU+":"+texture.wrapModeV+":"+texture.wrapModeW+":"+texture.filterMode+":"+texture.anisoLevel+":"+N(texture.mipMapBias)+":"+texture.isDataSRGB+":"+Hash(texture.GetRawTextureData());
        }
        public static Texture SaveTexture(Texture source)
        {
            if(EditorUtility.IsPersistent(source))return source;
            string key=TextureKey(source),path=Root+"/Texture_"+Hash(key)+".asset";
            DungeonPrefabCatalogEditor.Folder(Root);
            var existing=AssetDatabase.LoadAssetAtPath<Texture>(path);
            if(existing!=null)
            {
                // Existing textures are persistent: compare actual pixels/settings rather than their GUID.
                var clone=Object.Instantiate(existing);
                try {if(TextureKey(clone)==key)return existing;}finally{Object.DestroyImmediate(clone);}
                path=AssetDatabase.GenerateUniqueAssetPath(path);
            }
            var saved=Object.Instantiate(source);saved.name=source.name;AssetDatabase.CreateAsset(saved,path);return saved;
        }
        static string MaterialKey(Material material)
        {
            var text=new StringBuilder(material.shader.name+"|"+material.renderQueue+"|"+material.enableInstancing+"|"+material.doubleSidedGI+"|"+material.globalIlluminationFlags);
            var keywords=(string[])material.shaderKeywords.Clone();Array.Sort(keywords,StringComparer.Ordinal);text.Append("|"+string.Join(",",keywords));
            for(int i=0;i<material.shader.GetPropertyCount();i++)
            {
                string name=material.shader.GetPropertyName(i);var type=material.shader.GetPropertyType(i);text.Append("|"+name+":"+(type==UnityEngine.Rendering.ShaderPropertyType.Texture ? "TexEnv" : type.ToString())+":");
                if(type==UnityEngine.Rendering.ShaderPropertyType.Texture) {text.Append(TextureKey(material.GetTexture(name)));var a=material.GetTextureScale(name);var b=material.GetTextureOffset(name);text.Append(V(new Vector4(a.x,a.y,b.x,b.y)));}
                else if(type==UnityEngine.Rendering.ShaderPropertyType.Color) {var c=material.GetColor(name);text.Append(V(new Vector4(c.r,c.g,c.b,c.a)));}
                else if(type==UnityEngine.Rendering.ShaderPropertyType.Vector)text.Append(V(material.GetVector(name)));
                else if(type.ToString()=="Int")text.Append(material.GetInt(name));
                else text.Append(N(material.GetFloat(name)));
            }
            return text.ToString();
        }
        public static Material SaveMaterial(Material candidate)
        {
            DungeonPrefabCatalogEditor.Folder(Root);
            var key=MaterialKey(candidate);
            // Keep the existing F3 heraldic solid material shared when rebaking
            // variants. Never reuse it just by name: all shader properties and flags must match.
            if (candidate.name.StartsWith("Reference_cloth-solid",StringComparison.Ordinal))
            {
                var heraldic=AssetDatabase.LoadAssetAtPath<Material>(Root+"/HeraldicSolidCloth.mat");
                if(heraldic!=null && MaterialKey(heraldic)==key)
                {
                    if(heraldic!=candidate)Object.DestroyImmediate(candidate);
                    return heraldic;
                }
            }
            var stem="Material_"+Hash(key);
            var path=Root+"/"+stem+".mat";
            var existing=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(existing!=null && MaterialKey(existing)==key)
            {
                if(existing!=candidate)Object.DestroyImmediate(candidate);
                return existing;
            }

            // The first asset can have been hand-edited. Reuse an identical numbered fallback
            // instead of creating " 67", " 68", ... forever. Never merge an asset by its name only.
            foreach(var file in Directory.EnumerateFiles(Root,stem+" *.mat").OrderBy(p=>p,StringComparer.Ordinal))
            {
                var label=Path.GetFileNameWithoutExtension(file);
                if(label.Length<=stem.Length+1 || !int.TryParse(label.Substring(stem.Length+1),NumberStyles.None,CultureInfo.InvariantCulture,out _))
                    continue;
                var saved=AssetDatabase.LoadAssetAtPath<Material>(Root+"/"+Path.GetFileName(file));
                if(saved==null||MaterialKey(saved)!=key)continue;
                if(saved!=candidate)Object.DestroyImmediate(candidate);
                return saved;
            }
            if(existing!=null||File.Exists(path))path=AssetDatabase.GenerateUniqueAssetPath(path);
            AssetDatabase.CreateAsset(candidate,path);
            return candidate;
        }
    }
}
