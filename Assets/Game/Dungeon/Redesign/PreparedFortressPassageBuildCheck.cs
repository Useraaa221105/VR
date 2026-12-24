#if UNITY_EDITOR
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace Podz
{
    // Missing prepared assets use the legacy branch; existing stale or altered
    // derivatives fail build validation instead of silently shipping old art.
    public sealed class PreparedFortressPassageBuildCheck : IPreprocessBuildWithReport
    {
        public int callbackOrder => -49;
        public void OnPreprocessBuild(BuildReport report)
        {
            try { RHEnvironment.Backdrop.ValidatePreparedFortressPassages(false); }
            catch (System.Exception e)
            {
                throw new BuildFailedException("Prepared fortress passage validation failed: " + e.Message +
                    ". Review/rebuild only the derived asset, or use the original runtime fallback.");
            }
        }
    }
}
#endif