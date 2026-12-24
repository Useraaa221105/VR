#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Podz
{
    // Prevent a released player from silently mounting a stale prepared derivative.
    // No prepared asset means legacy fallback; stale or incomplete generated content
    // is a build error until that specific derivative is rebuilt/reviewed.
    public sealed class PreparedAtlasPropsBuildCheck : IPreprocessBuildWithReport
    {
        public int callbackOrder => -50;
        public void OnPreprocessBuild(BuildReport report)
        {
            foreach (int floor in new[] {1, 2, 4})
            {
                Check(floor, false);
                if (floor == 1) Check(floor, true);
            }
        }
        static void Check(int floor, bool onlyProtected)
        {
            string path = "Assets/Game/Dungeon/Locations/Resources/" +
                PreparedAtlasProps.ResourcePath(floor, onlyProtected) + ".prefab";
            var candidate = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (candidate == null) return;
            string sourcePath = $"Assets/Game/Dungeon/Locations/Resources/Locations/AtlasProps/Floor_{floor:00}/Floor_{floor:00}.prefab";
            var sourcePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
            if (sourcePrefab == null || !sourcePrefab.TryGetComponent<AuthoredFloorProps>(out var expected) ||
                !candidate.TryGetComponent<PreparedAtlasProps>(out var marker) ||
                !marker.Matches(expected, expected.LayoutKey, onlyProtected))
                throw new BuildFailedException("Prepared AtlasProps are stale or invalid: " + path +
                    ". Review and regenerate this derived prefab, or remove only its generated derivative " +
                    "after checking references to restore the original runtime fallback.");
            foreach(var filter in candidate.GetComponentsInChildren<MeshFilter>(true))
            {
                var material=filter.GetComponent<MeshRenderer>().sharedMaterial;
                if(material!=null&&material.shader!=null&&material.shader.name=="Podz/Redesign Atmosphere")
                    PreparedMeshExactStorage.AssertCanonical(filter.sharedMesh);
            }
        }
    }
}
#endif