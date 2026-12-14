using UnityEditor;
using UnityEngine;

namespace Podz.EditorTools
{
    internal static class FortressEdgeProfileEditor
    {
        const string Path = "Assets/Game/Dungeon/Locations/Resources/Locations/FortressEdgeProfile.asset";

        [MenuItem("Podz/Окружение/Профиль видимых стыков крепости")]
        static void Open() => Selection.activeObject=Build();

        public static FortressEdgeProfile Build()
        {
            var existing=AssetDatabase.LoadAssetAtPath<FortressEdgeProfile>(Path);
            if(existing!=null)return existing;
            var profile=ScriptableObject.CreateInstance<FortressEdgeProfile>();
            AssetDatabase.CreateAsset(profile,Path);
            AssetDatabase.SaveAssets();
            return profile;
        }
    }
}
