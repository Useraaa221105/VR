#if UNITY_EDITOR
namespace Podz
{
    // Legacy authoring validation, deliberately not a permanent-floor build hook.
    internal static class PreparedFortressPassageBuildCheck
    {
        internal static void ValidateLegacy() => RHEnvironment.Backdrop.ValidatePreparedFortressPassages(false);
    }
}
#endif
