namespace Podz
{
    // Compatibility for shared input and existing editor-only isolated diagnostics.
    // No panel, shortcuts, launch arguments or game commands remain.
    public static class DebugOverlay
    {
        public static bool TestMode
        {
            get
            {
#if UNITY_EDITOR
                return SaveSystem.VrLabProfileActive && SaveSystem.VrLabProfileCheats;
#else
                return false;
#endif
            }
        }
        internal static bool AutomaticQa => false;
#if UNITY_EDITOR
        internal static bool DesktopEditorTest => false;
#endif
        internal static bool DesktopMenuOpen => false;
        public static bool VrMenuOpen => false;
        internal static bool ClaimsDesktopClick => false;
        public static bool AllowsPress(Pressable button) => true;
    }
}
