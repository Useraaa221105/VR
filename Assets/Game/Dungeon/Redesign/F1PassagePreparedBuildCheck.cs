#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace Podz
{
    // A missing prepared kit preserves the source fallback; a stale kit must not ship.
    public sealed class F1PassagePreparedBuildCheck : IPreprocessBuildWithReport
    {
        public int callbackOrder => -49;
        public void OnPreprocessBuild(BuildReport report)
        {
            const string folder = "Assets/Game/Dungeon/Redesign/Resources/DungeonRedesign/F1PassageKit/PreparedRuntime";
            if (!AssetDatabase.IsValidFolder(folder)) return;
            F1PassagePreparedLayout.Verify();
        }
    }
}
#endif
