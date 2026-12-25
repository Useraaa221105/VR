using System;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Podz
{
    /// <summary>Exact copy of the old stone material and texture; shared asset references at runtime.</summary>
    public sealed class PreparedDungeonStoneCatalogue : ScriptableObject
    {
        public const string ResourcePath="Locations/PreparedDungeonStone/Catalog";
        public const string AssetPath="Assets/Game/Dungeon/Locations/Resources/"+ResourcePath+".asset";
        public const string LegacySwitch="Podz.UseLegacyDungeonStoneSurface";
        const int Version=1;
        [SerializeField] int version;
        [SerializeField] Material source;
        [SerializeField] Texture2D texture;
        [SerializeField] Material[] materials;
        [SerializeField] string[] fingerprints;

        static PreparedDungeonStoneCatalogue loaded;
        static bool checkedCatalogue;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCatalogue(){loaded=null;checkedCatalogue=false;}

        internal static bool TryGet(int level,out Material material)
        {
            material=null;
            if(!Application.isPlaying||level<1||level>4)return false;
#if UNITY_EDITOR
            if(SessionState.GetBool(LegacySwitch,false))return false;
#endif
            if(!checkedCatalogue)
            {
                checkedCatalogue=true;
                var candidate=Resources.Load<PreparedDungeonStoneCatalogue>(ResourcePath);
                if(candidate!=null&&candidate.Valid(GameAssets.I.lit)
#if UNITY_EDITOR
                    &&candidate.ValidForEditor()
#endif
                    )
                {
                    loaded=candidate;
                    Debug.Log("[Prepared Dungeon Stone] exact prepared catalogue loaded");
                }
            }
            if(loaded==null||loaded.source!=GameAssets.I.lit)return false;
            material=loaded.materials[level-1];
            return material!=null;
        }

        bool Valid(Material current)
        {
            if(version!=Version||source==null||source!=current||texture==null||
                texture.width!=256||texture.height!=256||texture.format!=TextureFormat.RGB24||
                texture.mipmapCount!=9||texture.wrapMode!=TextureWrapMode.Repeat||
                materials==null||materials.Length!=4)return false;
            for(int i=0;i<4;i++)
            {
                var m=materials[i];
                if(m==null||m.shader!=source.shader||!m.HasProperty("_BaseMap")||!m.HasProperty("_Smoothness")||
                    m.GetTexture("_BaseMap")!=texture||m.GetFloat("_Smoothness")!=(i==0?.24f:.08f))return false;
                if(m.HasProperty("_MainTex")&&m.GetTexture("_MainTex")!=texture)return false;
            }
            return true;
        }

#if UNITY_EDITOR
        static string Fingerprint(UnityEngine.Object asset)
        {
            string path=AssetDatabase.GetAssetPath(asset);
            return string.IsNullOrEmpty(path)?null:AssetDatabase.GetAssetDependencyHash(path).ToString();
        }
        public bool ValidForEditor()
        {
            if(!Valid(GameAssets.I.lit)||fingerprints==null||fingerprints.Length!=6)return false;
            if(fingerprints[0]!=Fingerprint(source)||fingerprints[1]!=Fingerprint(texture))return false;
            for(int i=0;i<4;i++)if(fingerprints[i+2]!=Fingerprint(materials[i]))return false;
            return true;
        }
        public void ConfigureForEditor(Material template,Texture2D preparedTexture,Material[] preparedMaterials)
        {
            version=Version;source=template;texture=preparedTexture;materials=preparedMaterials;
            if(!Valid(template))throw new InvalidOperationException("Invalid prepared stone catalogue");
            fingerprints=new string[6];
            fingerprints[0]=Fingerprint(source);fingerprints[1]=Fingerprint(texture);
            for(int i=0;i<4;i++)fingerprints[i+2]=Fingerprint(materials[i]);
            foreach(var fingerprint in fingerprints)
                if(string.IsNullOrEmpty(fingerprint))throw new InvalidOperationException("Stone catalogue must reference persistent assets");
        }
#endif
    }
}
