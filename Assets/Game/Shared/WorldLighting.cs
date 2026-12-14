using UnityEngine;
using UnityEngine.Rendering;

namespace Podz
{
    [System.Serializable]
    public struct LightPreset
    {
        public Color Ambient, Fog, Background;
        public float FogStart, FogEnd;
    }

    public static class WorldLighting
    {
        public static readonly LightPreset Tavern = new LightPreset
        {
            Ambient = new Color(0.42f, 0.33f, 0.24f), Fog = new Color(0.12f, 0.08f, 0.05f), Background = new Color(0.08f, 0.05f, 0.03f), FogStart = 15, FogEnd = 40
        };

        public static void Apply(LightPreset p) => ApplyTo(p, PlayerRig.I != null ? PlayerRig.I.Cam : null, true);

        internal static void ApplyTo(LightPreset p, Camera camera, bool fogEnabled)
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = p.Ambient;
            var sh = new SphericalHarmonicsL2();
            sh.AddAmbientLight(p.Ambient);
            RenderSettings.ambientProbe = sh;
            RenderSettings.fog = fogEnabled;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = p.Fog;
            RenderSettings.fogStartDistance = p.FogStart;
            RenderSettings.fogEndDistance = p.FogEnd;
            if (camera != null)
            {
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = p.Background;
            }
        }

        static DungeonLightingProfile Profile(int level) =>
            Resources.Load<DungeonLightingProfile>(DungeonLightingProfile.Key(level));

        // A missing profile uses the legacy lighting; an empty group in a profile
        // means the artist explicitly removed those lamps.
        internal static bool TryMountAccents(int level, Transform host, Vector3 hall, Bounds[] rooms)
        {
            var profile = Profile(level);
            if (profile == null || level < 2 || level > 4) return false;
            DungeonLightingRuntime.Mount(profile.AccentLights, host, level == 4 ? Vector3.zero : hall);
            if (level == 2 && rooms != null && rooms.Length == 8)
                DungeonLightingRuntime.Mount(profile.RuinsColumnLights, host, rooms[4].center);
            return true;
        }

        static DungeonLightingRuntime Driver(Transform host)
        {
            var runtime = host.GetComponent<DungeonLightingRuntime>();
            return runtime != null ? runtime : host.gameObject.AddComponent<DungeonLightingRuntime>();
        }

        internal static void SwitchLights(Transform host, bool on)
        {
            if (on) host.GetComponent<DungeonLightingRuntime>()?.SwitchLights(true);
            else Driver(host).SwitchLights(false);
        }

        internal static void BindDungeon(int level, Transform host, Camera camera)
        {
            var dungeon = DungeonManager.I;
            if (dungeon == null || !dungeon.InDungeon || dungeon.Level != level ||
                dungeon.WorldRoot != host.parent) return;
            var profile = Profile(level);
            if (profile != null) Driver(host).Bind(profile, dungeon, camera);
        }

        internal static void UnbindDungeon(Transform host) => host.GetComponent<DungeonLightingRuntime>()?.Unbind();
    }
}
