using System.Collections.Generic;
using UnityEngine;

namespace Podz
{
    /// <summary>Стационарная стойка над специями; здесь висят сами инструменты, а не копии.</summary>
    [DefaultExecutionOrder(90)]
    internal sealed class KitchenToolRack : MonoBehaviour
    {
        // Tool local +Z runs down the grip. Roll around it to show the blade face / ladle bowl.
        static readonly ToolType[] Types = { ToolType.Knife, ToolType.Ladle, ToolType.Cleaver, ToolType.Hammer };
        static readonly float[] X = { -.39f, -.13f, .13f, .39f };
        static readonly float[] Roll = { 90f, 180f, -90f, 165f };
        readonly Transform[] _homes = new Transform[4];
        readonly Tool[] _tools = new Tool[4];
        readonly List<Appearance> _art = new List<Appearance>(4);
        PlayerRig _rig;
        Transform _station;
        bool _inTavern;

        internal static Transform BuildStation(Transform kitchen)
        {
            var station = new GameObject("KitchenToolRack").transform;
            station.SetParent(kitchen, false);
            station.localPosition = new Vector3(.95f, .90f, 2.74f);
            var prefab = Resources.Load<GameObject>("PodzKitchenArt/KitchenToolRack");
            if (prefab != null)
            {
                var model = Instantiate(prefab, station, false);
                model.name = "Art_KitchenToolRack";
                KitchenArt.PrepareModel(model);
            }
            else Debug.LogWarning("Не найдена модель KitchenToolRack, крепления инструментов доступны.", station);

            for (int i = 0; i < Types.Length; i++)
            {
                var home = new GameObject(Types[i] + "Home").transform;
                home.SetParent(station, false);
                home.SetLocalPositionAndRotation(new Vector3(X[i], .70f, -.105f),
                    Quaternion.Euler(90f, 0f, 0f) * Quaternion.AngleAxis(Roll[i], Vector3.forward));
            }
            return station;
        }

        internal static KitchenToolRack Equip(PlayerRig rig, Transform station)
        {
            if (station == null) return null;
            var rack = rig.gameObject.AddComponent<KitchenToolRack>();
            rack._rig = rig;
            rack._station = station;
            for (int i = 0; i < Types.Length; i++)
                rack._homes[i] = station.Find(Types[i] + "Home");
            // The PC shortcuts and cooking queries use the very same world tools as both XR hands.
            for (int i = 0; i < 2; i++)
            {
                rack._tools[i] = Tool.Create(Types[i], rack._homes[i], true);
                rack.Dress(rack._tools[i]);
            }
            rack.SetAvailable(!ToolRules.InDungeon);
            return rack;
        }

        internal void RegisterPurchase(Tool tool)
        {
            int i = tool.Type == ToolType.Cleaver ? 2 : tool.Type == ToolType.Hammer ? 3 : -1;
            if (i < 0 || _tools[i] == tool) return;
            _tools[i] = tool; // ownership remains with PlayerRig.Tools
            Dress(tool);
            if (_inTavern) tool.SetKitchenHome(_homes[i]);
        }

        void Dress(Tool tool)
        {
            if (!ToolRules.IsKitchenTool(tool.Type) && tool.Type != ToolType.Cleaver && tool.Type != ToolType.Hammer)
                return;
            var name = "Kitchen" + tool.Type;
            var prefab = Resources.Load<GameObject>("PodzKitchenArt/" + name);
            if (prefab == null || prefab.GetComponentInChildren<MeshRenderer>(true) == null) return;
            var original = tool.GetComponentsInChildren<MeshRenderer>(true);
            var art = Instantiate(prefab, tool.transform, false);
            art.name = "Art_" + name;
            KitchenArt.PrepareModel(art);
            art.SetActive(false);
            var appearance = new Appearance(tool, original, art);
            _art.Add(appearance);
            appearance.Show(_inTavern);
        }

        void SetAvailable(bool available)
        {
            _inTavern = available;
            if (available) _station.gameObject.SetActive(true);
            for (int i = 0; i < _tools.Length; i++)
            {
                var tool = _tools[i];
                if (tool == null) continue; // locked slot: bracket only
                tool.SetKitchenHome(available ? _homes[i] : null);
                if (i >= 2) continue; // bought hunting tools stay owned in both rooms
                if (available) _rig.Tools[Types[i]] = tool;
                else _rig.Tools.Remove(Types[i]);
            }
            if (!available && _station != null) _station.gameObject.SetActive(false);
            foreach (var appearance in _art) appearance.Show(available);
        }

        internal void SyncRoom()
        {
            bool tavern = _station != null && Kitchen.I != null && !ToolRules.InDungeon;
            if (_inTavern != tavern) SetAvailable(tavern);
        }

        void LateUpdate()
        {
            SyncRoom();
            if (_inTavern)
                foreach (var appearance in _art) appearance.Show(true);
        }

        void OnDestroy()
        {
            // A replacement rig must not inherit the previous rig's independent/rack-parented objects.
            foreach (var tool in _tools)
                if (tool != null && !tool.transform.IsChildOf(transform))
                    Destroy(tool.gameObject);
        }

        // Меняем только видимые детали, не сам Tool, его Tip, коллайдеры или профиль хвата.
        sealed class Appearance
        {
            readonly Tool _tool;
            readonly MeshRenderer[] _original;
            readonly bool[] _enabled;
            readonly GameObject _art;

            public Appearance(Tool tool, MeshRenderer[] original, GameObject art)
            {
                _tool = tool;
                _original = original;
                _enabled = new bool[original.Length];
                _art = art;
            }

            public void Show(bool tavern)
            {
                if (_tool == null) return;
                // Сломанный инструмент использует штатную индикацию.
                bool show = tavern && !_tool.Broken;
                if (_art.activeSelf == show) return;
                for (int i = 0; i < _original.Length; i++)
                {
                    var r = _original[i];
                    if (r == null) continue;
                    if (show) _enabled[i] = r.enabled;
                    r.enabled = !show && _enabled[i];
                }
                _art.SetActive(show);
            }
        }
    }
}
