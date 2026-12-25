using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Podz.EditorTools
{
    public static class DungeonStoneCatalogueAuthor
    {
        [MenuItem("Podz/Подземелье/Подготовить исходный каменный материал")]
        public static void Bake()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Bake outside Play Mode");
            string path=PreparedDungeonStoneCatalogue.AssetPath;
            var existing=AssetDatabase.LoadAssetAtPath<PreparedDungeonStoneCatalogue>(path);
            if(existing!=null&&existing.ValidForEditor())
            {
                Debug.Log("[Prepared Dungeon Stone] unchanged catalogue, no duplicate assets");
                return;
            }
            if(existing==null&&AssetDatabase.LoadMainAssetAtPath(path)!=null)
                throw new InvalidOperationException("Unexpected asset at "+path);
            var template=GameAssets.I.lit;
            if(template==null||!EditorUtility.IsPersistent(template))
                throw new InvalidOperationException("Persistent source stone material required");

            Texture2D procedural=DungeonArchitecture.CreateLegacyStoneTextureForEditor();
            Texture2D texture;
            try
            {
                texture=SavedCommonResources.SaveTexture(procedural) as Texture2D;
                if(texture==null||!texture.isReadable||texture.width!=procedural.width||texture.height!=procedural.height||
                    texture.format!=procedural.format||texture.mipmapCount!=procedural.mipmapCount||
                    texture.isDataSRGB!=procedural.isDataSRGB||texture.wrapModeU!=procedural.wrapModeU||
                    texture.wrapModeV!=procedural.wrapModeV||texture.wrapModeW!=procedural.wrapModeW||
                    texture.filterMode!=procedural.filterMode||texture.anisoLevel!=procedural.anisoLevel||
                    texture.mipMapBias!=procedural.mipMapBias||
                    !texture.GetRawTextureData().SequenceEqual(procedural.GetRawTextureData()))
                    throw new InvalidOperationException("Prepared stone pixels/settings differ");
            }
            finally {Object.DestroyImmediate(procedural);}

            var materials=new Material[4];
            for(int i=0;i<4;i++)
                materials[i]=SavedCommonResources.SaveMaterial(DungeonArchitecture.CreateLegacyStoneMaterialForEditor(i+1,texture));
            AssetDatabase.SaveAssets();
            var catalogue=ScriptableObject.CreateInstance<PreparedDungeonStoneCatalogue>();
            try
            {
                catalogue.ConfigureForEditor(template,texture,materials);
                if(!catalogue.ValidForEditor())throw new InvalidOperationException("Stone catalogue timestamp validation failed");
                DungeonPrefabCatalogEditor.Folder(Path.GetDirectoryName(path).Replace('\\','/'));
                if(existing==null)
                {
                    AssetDatabase.CreateAsset(catalogue,path);
                    catalogue=null;
                }
                else
                {
                    EditorUtility.CopySerialized(catalogue,existing);
                    EditorUtility.SetDirty(existing);
                }
                AssetDatabase.SaveAssets();
                Debug.Log("[Prepared Dungeon Stone] exact RGB24 mip chain verified; unique materials="+materials.Distinct().Count()+"; "+path);
            }
            finally {if(catalogue!=null)Object.DestroyImmediate(catalogue);}
        }

        public static void Validate()
        {
            var catalogue=AssetDatabase.LoadAssetAtPath<PreparedDungeonStoneCatalogue>(PreparedDungeonStoneCatalogue.AssetPath);
            if(catalogue==null||!catalogue.ValidForEditor())throw new InvalidOperationException("Prepared stone catalogue missing or stale");
            Debug.Log("[Prepared Dungeon Stone] validation passed");
        }
    }
}
