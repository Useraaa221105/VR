using System.Collections.Generic;
using UnityEngine;

namespace Podz
{
    /// <summary>Два кухонных крепления на поясе. Один предмет и для клавиши, и для хвата в VR.</summary>
    [DefaultExecutionOrder(90)] // после привязки пояса HunterAvatar
    internal sealed class KitchenToolBelt : MonoBehaviour
    {
        PlayerRig _rig;
        Transform _belt;
        Tool _knife, _ladle;
        bool _inTavern;
        readonly List<Appearance> _art = new List<Appearance>(4);

        internal static KitchenToolBelt Equip(PlayerRig rig)
        {
            var belt = rig.gameObject.AddComponent<KitchenToolBelt>();
            belt._rig = rig;
            belt._belt = new GameObject("KitchenBelt").transform;
            belt._belt.SetParent(rig.Body, false);
            belt._belt.localPosition = new Vector3(0, .88f, -.085f);
            belt._knife = belt.Mount(ToolType.Knife, .126f);
            belt._ladle = belt.Mount(ToolType.Ladle, -.126f);
            belt.SetAvailable(!ToolRules.InDungeon);
            return belt;
        }

        Tool Mount(ToolType type, float x)
        {
            var home = new GameObject(type + "Home").transform;
            home.SetParent(_belt, false);
            home.SetLocalPositionAndRotation(new Vector3(x, .185f, .197f), Quaternion.Euler(90f, 0f, 0f));
            // Петля охватывает рукоять, но не добавляет коллайдеров рядом с рукой.
            var leather = new Color(.34f, .17f, .095f);
            var trim = new Color(.58f, .32f, .16f);
            Prim.Cube("LoopBack", home, new Vector3(0, -.046f, .082f), new Vector3(.056f, .065f, .071f), leather, false);
            for (int side = -1; side <= 1; side += 2)
                Prim.Cube("LoopSide", home, new Vector3(side * .023f, 0, .083f), new Vector3(.009f, .05f, .04f), leather, false);
            Prim.Cube("LoopFront", home, new Vector3(0, .021f, .083f), new Vector3(.056f, .01f, .04f), trim, false);
            Prim.Cube("Stud", home, new Vector3(0, .028f, .083f), Vector3.one * .009f, new Color(.93f, .69f, .32f), false);
            // Старые обращения Tool.FindWorldTool остаются рабочими для ножа и половника.
            var tool = Tool.Create(type, home, true);
            Dress(tool);
            return tool;
        }

        internal void Dress(Tool tool)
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
            // Встроенный поиск NearbyEquipment видит те же экземпляры только в таверне.
            if (available)
            {
                _rig.Tools[ToolType.Knife] = _knife;
                _rig.Tools[ToolType.Ladle] = _ladle;
            }
            else
            {
                _knife.ReturnHome();
                _ladle.ReturnHome();
                _rig.Tools.Remove(ToolType.Knife);
                _rig.Tools.Remove(ToolType.Ladle);
            }
            _belt.gameObject.SetActive(available);
            foreach (var appearance in _art) appearance.Show(available);
        }

        void LateUpdate()
        {
            bool tavern = Kitchen.I != null && !ToolRules.InDungeon;
            if (_inTavern != tavern) SetAvailable(tavern);
            if (!tavern) return;

            // Следуем за талией, а не за взглядом. Оставляем запасной якорь без аватара.
            var avatar = _rig.Avatar;
            if (avatar != null && avatar.isActiveAndEnabled && avatar.useAvatarMounts && avatar.waist != null)
                _belt.SetPositionAndRotation(avatar.waist.position, avatar.waist.rotation);
            else
                _belt.SetLocalPositionAndRotation(new Vector3(0, .88f, -.085f), Quaternion.identity);

            foreach (var appearance in _art) appearance.Show(true);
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
