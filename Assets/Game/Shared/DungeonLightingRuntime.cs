using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Podz
{
    /// <summary>Область действия настроек ограничена живым RedesignView одного этажа.</summary>
    public sealed class DungeonLightingRuntime : MonoBehaviour
    {
        readonly List<Light> _muted = new List<Light>();
        DungeonLightingProfile _profile;
        DungeonManager _dungeon;
        Camera _camera;
        Color _background, _ambient, _fog;
        SphericalHarmonicsL2 _probe;
        float _far, _start, _end;
        int _room;
        bool _fogEnabled, _installed, _bound, _hasOverrides;
#if UNITY_EDITOR
        int _revision;
#endif

        internal void SwitchLights(bool on)
        {
            // Only restore lamps that this switch itself turned off. A disabled Light
            // in an authored prefab must stay disabled on the first and later entries.
            if (on)
            {
                foreach (var lamp in _muted) if (lamp != null) lamp.enabled = true;
                _muted.Clear();
                return;
            }
            foreach (var lamp in GetComponentsInChildren<Light>(true))
                if (lamp.enabled) { _muted.Add(lamp); lamp.enabled = false; }
        }

        internal static void Mount(GameObject prefab, Transform parent, Vector3 origin)
        {
            if (prefab == null) return;
            var instance = Instantiate(prefab, parent, false);
            instance.transform.localPosition += origin;
        }

        internal void Bind(DungeonLightingProfile profile, DungeonManager dungeon, Camera camera)
        {
            if (_bound) return;
            _dungeon = dungeon;
            _profile = profile;
            _camera = camera;
            _ambient = RenderSettings.ambientLight;
            _probe = RenderSettings.ambientProbe;
            _fog = RenderSettings.fogColor;
            _fogEnabled = RenderSettings.fog;
            _start = RenderSettings.fogStartDistance;
            _end = RenderSettings.fogEndDistance;
            if (_camera != null) { _background = _camera.backgroundColor; _far = _camera.farClipPlane; }
            _bound = true;
            if (!_installed)
            {
                _installed = true;
                if (_dungeon.Level == 1) Mount(profile.AccentLights, transform, Vector3.zero);
                var layout = _dungeon.Layout;
                for (int i = 0; layout != null && i < layout.Rooms.Count && i < _dungeon.RoomTypeList.Count; i++)
                {
                    var room = profile.FindRoom(_dungeon.RoomTypeList[i]);
                    if (room != null && room.ExtraLights != null)
                        Mount(room.ExtraLights, transform, transform.InverseTransformPoint(_dungeon.RoomCenter(i)));
                }
            }
            Refresh();
        }

        void Refresh()
        {
            _hasOverrides = false;
            if (_profile.Rooms != null)
                foreach (var room in _profile.Rooms)
                    if (room != null && room.OverrideEnvironment) { _hasOverrides = true; break; }
            _room = -2;
#if UNITY_EDITOR
            _revision = _profile.Revision;
            enabled = true;
#else
            enabled = _hasOverrides;
#endif
            ApplyAtPlayer();
        }

        void LateUpdate()
        {
            if (!_bound || _profile == null || _dungeon == null || !_dungeon.InDungeon ||
                _dungeon.WorldRoot != transform.parent) return;
#if UNITY_EDITOR
            if (_revision != _profile.Revision) { Refresh(); return; }
#endif
            if (_hasOverrides) ApplyAtPlayer();
        }

        void ApplyAtPlayer()
        {
            int index = _hasOverrides && PlayerRig.I != null ? _dungeon.RoomIndexAt(PlayerRig.I.Feet) : -1;
            if (index == _room) return;
            _room = index;
            var room = index >= 0 && index < _dungeon.RoomTypeList.Count
                ? _profile.FindRoom(_dungeon.RoomTypeList[index]) : null;
            bool useRoom = room != null && room.OverrideEnvironment;
            var preset = useRoom ? room.Environment : _profile.Environment;
            preset.FogStart = Mathf.Max(0, preset.FogStart);
            preset.FogEnd = Mathf.Max(preset.FogStart + .01f, preset.FogEnd);
            WorldLighting.ApplyTo(preset, _camera, useRoom ? room.FogEnabled : _profile.FogEnabled);
            if (_camera != null) _camera.farClipPlane = Mathf.Max(_far, _profile.FarClip);
        }

        internal void Unbind()
        {
            if (!_bound) return;
            _bound = false;
            enabled = false;
            RenderSettings.ambientLight = _ambient;
            RenderSettings.ambientProbe = _probe;
            RenderSettings.fog = _fogEnabled;
            RenderSettings.fogColor = _fog;
            RenderSettings.fogStartDistance = _start;
            RenderSettings.fogEndDistance = _end;
            if (_camera != null) { _camera.backgroundColor = _background; _camera.farClipPlane = _far; }
            _camera = null;
            _dungeon = null;
            _profile = null;
        }
    }
}
