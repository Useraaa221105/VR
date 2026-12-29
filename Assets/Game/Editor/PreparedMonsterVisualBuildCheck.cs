using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Podz.EditorTools
{
    // Do not silently enter procedural generation in a normal build.
    public sealed class PreparedMonsterVisualBuildCheck : IPreprocessBuildWithReport
    {
        public int callbackOrder => -20;
        const string Root = "Assets/Game/ModelPlaytest/Resources/PreparedVisuals/";
        public void OnPreprocessBuild(BuildReport report)
        {
            Validate();
        }

        [MenuItem("Podz/Monsters/Validate prepared visuals")]
        public static void Validate()
        {
            foreach (var kind in new[] { MonsterKind.Basilisk, MonsterKind.Armor, MonsterKind.Mimic, MonsterKind.Dragon })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + kind + ".prefab");
                if (!prefab || !prefab.TryGetComponent<global::ModelPlaytestBones>(out _)
                    || prefab.GetComponentsInChildren<MeshFilter>(true).Length == 0
                    || prefab.GetComponentsInChildren<Collider>(true).Length != 0)
                    throw new BuildFailedException("Prepared monster visual missing/invalid: " + kind);
                SavedModelResources.Validate(prefab);
            }
            Debug.Log("[Prepared monster visual] VALIDATE_PASS 4/4; runtime prefabs are persistent render-only geometry.");
        }
    }
}
