using System.Collections.Generic;
using UnityEngine;

namespace Podz
{
    /// <summary>
    /// Панель инструментов СПРАВА СВЕРХУ (ПК), вертикальным столбиком: иконка каждого инструмента его цветом, цифра-клавиша,
    /// выбранный — крупнее и в белой рамке. В подземелье — только охотничьи (1–5) и эликсир (6, ×N), на кухне — 1 нож, 2 половник, 3 тесак, 4 молоток (пункт 7: номера по месту, с 1).
    /// Недоступные (не куплен / сломан) — тусклые с короткой пометкой слева на тёмной подложке. Иконки нарисованы плоскими фигурами.
    /// </summary>
    public class Hotbar : MonoBehaviour
    {
        public static Hotbar I;
        public const float NumFont = 0.052f, NameFont = 0.029f;
        public static readonly ToolType[] Order = { ToolType.Spatula, ToolType.Net, ToolType.Cleaver, ToolType.Hammer, ToolType.Shield, ToolType.Knife, ToolType.Ladle };
        public static readonly ToolType[] DungeonSet = { ToolType.Spatula, ToolType.Net, ToolType.Cleaver, ToolType.Hammer, ToolType.Shield };
        public static readonly ToolType[] KitchenSet = { ToolType.Knife, ToolType.Ladle, ToolType.Cleaver, ToolType.Hammer };
        /// <summary>Для автотеста: какой слот подсвечен и сколько слотов доступно.</summary>
        public ToolType? Selected { get; private set; }
        public int AvailableCount { get; private set; }
        public string StateText { get; private set; } = "";
        /// <summary>Какие инструменты сейчас показаны на панели (для автотеста).</summary>
        public string ShownText { get; private set; } = "";
        public bool IsShown(ToolType t) { foreach (var s in _slots) if (!s.Elixir && s.T == t) return s.Visible; return false; }
        static int KeyOf(Slot s) { int.TryParse(s.Elixir ? ElixirKey : Tools.Key(s.T), out var n); return n; }
        /// <summary>Пункт 5: клавиша и видимость слота эликсира, подпись «×N».</summary>
        public const string ElixirKey = "6";
        public bool ElixirShown { get { foreach (var s in _slots) if (s.Elixir) return s.Visible; return false; } }
        public string ElixirText { get { foreach (var s in _slots) if (s.Elixir) return s.Name.text; return ""; } }
        /// <summary>Левая граница панели в координатах HUD (чтобы строка задачи и карточки не налезали).</summary>
        public float LeftEdge { get; private set; }
        /// <summary>Прямоугольник столбика инструментов (x, верх, ширина, высота) в координатах HUD.</summary>
        public Rect Area { get; private set; }

        [System.Serializable]
        class Slot
        {
            public ToolType T; public Transform Root; public Renderer Bg, Frame, NoteBg; public List<Renderer> Icon = new List<Renderer>(); public List<Color> IconCol = new List<Color>();
            public TextMesh Num, Name, Note; [System.NonSerialized] public bool? LastOn; public bool LastSel; public bool Visible = true; public bool Elixir; public int LastCount = -1;
        }
        [SerializeField] List<Slot> _slots = new List<Slot>();
        Transform _root;
        readonly System.Text.StringBuilder _stateTextBuilder = new System.Text.StringBuilder(32);
        [SerializeField] Renderer _back;
        bool _shown = true;
        bool? _dungeon;
        bool _lastXr;
        float _layoutWidth, _layoutHeight;
        const float Size = 0.13f, Step = 0.15f;

        PlayerRig P => PlayerRig.I;

        public static Hotbar Create(Transform camera)
        {
            var template = Application.isPlaying ? SavedDungeonAssets.Active?.ToolBar : null;
            var panel = template != null && template._slots.Count == Order.Length + 1
                ? Instantiate(template) : SavedUi.CreateRoot("Hotbar").AddComponent<Hotbar>();
            panel.AttachTo(camera);
            return panel;
        }

        public void AttachTo(Transform cam)
        {
            I = this;
            transform.SetParent(cam, false);
            transform.localPosition = new Vector3(0, 0, HudPanel.Z);
            transform.localRotation = Quaternion.identity;
            _root = transform;
            if (_slots.Count > 0)
            {
                SavedDungeonAssets.RestoreText(gameObject, true);
                Prim.SetOverlayColor(_back, HudPanel.HudTint);
                foreach (var slot in _slots)
                {
                    if (slot.Elixir || slot.Root == null) continue;
                    int legacyCount = slot.Icon.Count;
                    if (!DrawApprovedIcon(slot, slot.T)) continue;
                    for (int i = 0; i < legacyCount; i++)
                    {
                        var old = slot.Icon[i];
                        if (old != null && old.transform.IsChildOf(slot.Root)) old.enabled = false;
                    }
                    slot.Icon.RemoveRange(0, legacyCount);
                    slot.IconCol.RemoveRange(0, Mathf.Min(legacyCount, slot.IconCol.Count - 1));
                }
                return;
            }
            _back = Prim.Quad("HotbarBack", _root, new Vector3(0, 0, 0.004f), new Vector2(Size + 0.04f, Step * 5 + 0.03f), new Color(0, 0, 0, 0.85f));
            _back.sortingOrder = 8; Prim.Hud(_back); Prim.SetOverlayColor(_back, HudPanel.HudTint);
            for (int i = 0; i < Order.Length; i++) MakeSlot(Order[i], false);
            MakeSlot(ToolType.Spatula, true); // пункт 5: слот «6 — эликсир ×N» (только в подземелье)
        }

        void MakeSlot(ToolType t, bool elixir)
        {
            {
                var s = new Slot { T = t, Elixir = elixir };
                s.Root = new GameObject(elixir ? "Slot_Elixir" : "Slot_" + t).transform;
                s.Root.SetParent(_root, false);
                s.Frame = Prim.Quad("Frame", s.Root, new Vector3(0, 0, 0.003f), new Vector2(Size + 0.014f, Size + 0.014f), Color.white); s.Frame.sortingOrder = 9; Prim.Hud(s.Frame);
                s.Bg = Prim.Quad("Bg", s.Root, new Vector3(0, 0, 0.002f), new Vector2(Size, Size), new Color(0.08f, 0.07f, 0.06f, 1f)); s.Bg.sortingOrder = 10; Prim.Hud(s.Bg);
                if (elixir) DrawElixir(s); else DrawIcon(s, t, Tools.ColorOf(t));
                s.Num = Prim.Text(s.Root, new Vector3(-Size * 0.5f + 0.01f, Size * 0.5f - 0.004f, 0), elixir ? ElixirKey : Tools.Key(t), NumFont, Color.white, TextAnchor.UpperLeft);
                s.Num.fontStyle = FontStyle.Bold;
                s.Name = Prim.Text(s.Root, new Vector3(0, -Size * 0.5f + 0.004f, 0), elixir ? "×0" : Tools.Name(t), NameFont, Color.white, TextAnchor.LowerCenter);
                if (!elixir && Tools.Name(t).Length > 7) s.Name.characterSize *= 0.8f;
                s.NoteBg = Prim.Quad("NoteBg", s.Root, new Vector3(-Size * 0.5f - 0.075f, 0, 0.002f), new Vector2(0.14f, 0.045f), new Color(0, 0, 0, 0.7f)); s.NoteBg.sortingOrder = 10; Prim.Hud(s.NoteBg); Prim.SetOverlayColor(s.NoteBg, new Color(0, 0, 0, 0.7f));
                s.Note = Prim.Text(s.Root, new Vector3(-Size * 0.5f - 0.012f, 0, 0), "", 0.028f, new Color(1f, 0.6f, 0.5f), TextAnchor.MiddleRight);
                foreach (var tm in new[] { s.Num, s.Name, s.Note }) tm.GetComponent<MeshRenderer>().sortingOrder = 12;
                _slots.Add(s);
            }
        }

        /// <summary>Компактный столбик в безопасной правой части кадра, без клавиш ПК в VR.</summary>
        void Layout(bool dungeon)
        {
            var set = dungeon ? DungeonSet : KitchenSet;
            bool xr = ControlHints.XR;
            float hw = _layoutWidth = HudPanel.SafeHudHalfW, hh = _layoutHeight = HudPanel.SafeHudHalfH;
            float sc = Mathf.Min(xr ? .68f : .71f, 2f * hh / 1.24f);
            float width = (Size + .04f) * sc, step = Step * sc;
            float x = hw - HudPanel.HorizontalMargin - width * .5f;
            float top = hh - HudPanel.Margin - .22f;
            int k = 0;
            var names = new System.Text.StringBuilder();
            // пункт 7: цифры — по текущему месту, столбик сверху вниз по возрастанию номера
            var sorted = new List<Slot>(_slots);
            sorted.Sort((a, b) => KeyOf(a).CompareTo(KeyOf(b)));
            foreach (var s in sorted)
            {
                s.Visible = s.Elixir ? dungeon : System.Array.IndexOf(set, s.T) >= 0;
                s.Root.gameObject.SetActive(s.Visible && _shown);
                if (!s.Visible) continue;
                s.Num.text = s.Elixir ? ElixirKey : Tools.Key(s.T);
                s.Num.gameObject.SetActive(!xr);
                s.Root.localScale = Vector3.one * sc;
                s.Note.gameObject.SetActive(!xr);
                s.NoteBg.gameObject.SetActive(!xr && !string.IsNullOrEmpty(s.Note.text));
                s.Root.localPosition = new Vector3(x, top - 0.015f * sc - Size * sc * 0.5f - k * step, 0);
                names.Append(s.Elixir ? ElixirKey : Tools.Key(s.T)).Append(' ');
                k++;
            }
            float height = step * k + .012f * sc;
            _back.transform.localScale = new Vector3(width, height, 1f);
            _back.transform.localPosition = new Vector3(x, top - height * .5f, .004f);
            LeftEdge = x - width * .5f;
            Area = _shown ? new Rect(LeftEdge, top, width, height) : Rect.zero;
            ShownText = names.ToString().TrimEnd();
        }

        // ---------- иконки из плоских фигур ----------
        Renderer Q(Slot s, float x, float y, float w, float h, float rot, Color c)
        {
            var r = Prim.Quad("Ico", s.Root, new Vector3(x, y + 0.014f, 0.001f), new Vector2(w, h), c);
            r.transform.localRotation = Quaternion.Euler(0, 0, rot);
            r.sortingOrder = 11; Prim.Hud(r); s.Icon.Add(r); s.IconCol.Add(c);
            return r;
        }
        void D(Slot s, float x, float y, float d, Color c, int order = 11)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.name = "IcoDisc";
            go.transform.SetParent(s.Root, false);
            go.transform.localPosition = new Vector3(x, y + 0.014f, 0.001f);
            go.transform.localRotation = Quaternion.Euler(90, 0, 0);
            go.transform.localScale = new Vector3(d, 0.0005f, d);
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = Prim.HudMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.sortingOrder = order;
            Prim.SetOverlayColor(r, c);
            s.Icon.Add(r); s.IconCol.Add(c);
        }

        static readonly string[] ApprovedIconKeys =
        {
            "T01_Spatula", "T02_Net", "T03_Cleaver", "T04_Hammer", "T05_Shield"
        };
        readonly Texture2D[] _approvedIcons = new Texture2D[5];
        readonly bool[] _approvedIconLoaded = new bool[5];

        bool DrawApprovedIcon(Slot s, ToolType t)
        {
            int index = (int)t;
            if ((uint)index >= (uint)ApprovedIconKeys.Length) return false;
            if (!_approvedIconLoaded[index])
            {
                _approvedIcons[index] = Resources.Load<Texture2D>("ApprovedToolIcons/" + ApprovedIconKeys[index] + "_Icon");
                _approvedIconLoaded[index] = true;
            }
            var texture = _approvedIcons[index];
            if (texture == null) return false;
            var renderer = Q(s, 0, 0, .073f, .073f, 0, Color.white);
            var properties = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(properties);
            properties.SetTexture("_MainTex", texture);
            renderer.SetPropertyBlock(properties);
            return true;
        }

        void DrawIcon(Slot s, ToolType t, Color c)
        {
            if (DrawApprovedIcon(s, t)) return;
            var wood = new Color(0.65f, 0.42f, 0.22f);
            var dark = new Color(0.08f, 0.07f, 0.06f, 1f);
            switch (t)
            {
                case ToolType.Spatula:
                    Q(s, -.018f, -.018f, .013f, .045f, -39, wood);
                    Q(s, .013f, .016f, .045f, .034f, -28, new Color(.73f, .74f, .72f));
                    for (int j = -1; j <= 1; j++) Q(s, .014f + j * .010f, .017f + j * .003f, .003f, .019f, -28, dark);
                    break;
                case ToolType.Net:
                    Q(s, -.019f, -.021f, .009f, .052f, -34, wood);
                    D(s, .012f, .013f, .056f, new Color(.82f, .65f, .39f));
                    D(s, .012f, .013f, .044f, dark, 12);
                    for (int j = -1; j <= 1; j++)
                    {
                        Q(s, .011f + j*.010f, .012f, .002f, .032f, 35, c).sortingOrder = 13;
                        Q(s, .011f + j*.010f, .012f, .002f, .032f, -35, c).sortingOrder = 13;
                    }
                    break;
                case ToolType.Cleaver:
                    Q(s, -.027f, -.01f, .030f, .011f, 0, wood);
                    Q(s, .012f, .005f, .046f, .033f, 0, new Color(.44f, .46f, .45f));
                    Q(s, .013f, -.012f, .048f, .008f, 0, new Color(.85f, .84f, .78f));
                    break;
                case ToolType.Hammer:
                    Q(s, -.003f, -.014f, .014f, .046f, -8, wood);
                    Q(s, .003f, .017f, .059f, .027f, -8, new Color(.68f, .45f, .24f));
                    Q(s, -.016f, .014f, .006f, .032f, -8, c);
                    Q(s, .023f, .020f, .006f, .032f, -8, c);
                    break;
                case ToolType.Shield:
                    Q(s, -.030f, .008f, .015f, .017f, -25, wood);
                    Q(s, .030f, .008f, .015f, .017f, 25, wood);
                    D(s, 0, .002f, .063f, new Color(.61f, .54f, .41f));
                    D(s, 0, .002f, .052f, new Color(.29f, .30f, .30f), 12);
                    break;
                case ToolType.Knife: Q(s, -0.02f, -0.02f, 0.01f, 0.03f, 45, wood); Q(s, 0.01f, 0.01f, 0.012f, 0.05f, 45, c); break;
                default: Q(s, -0.012f, 0.008f, 0.01f, 0.055f, 30, wood); D(s, 0.012f, -0.018f, 0.032f, c); break;
            }
        }

        /// <summary>Можно ли сейчас взять инструмент и почему нет (короткая пометка над слотом).</summary>
        public static bool Available(ToolType t, out string note)
        {
            note = "";
            var p = PlayerRig.I;
            if (p == null) return false;
            if (!ToolRules.AllowedForDisplay(t, out note)) return false;
            if (t == ToolType.Knife || t == ToolType.Ladle) { if (Tool.FindWorldTool(t) == null) { note = "кухня"; return false; } return true; }
            if (!p.Tools.TryGetValue(t, out var tool)) { note = "не куплен"; return false; }
            if (tool.Broken) { note = "сломан"; return false; }
            return true;
        }

        void Update()
        {
            if (P == null || _root == null) return;
            ToolRules.Tick(P);
            bool xr = P.IsXR, show = !HudPanel.ModalOpen && !(P.IsXR && Tools.InDungeon);
            bool dungeon = DungeonManager.I != null && DungeonManager.I.InDungeon;
            if (_shown != show) { _shown = show; _back.gameObject.SetActive(show); _dungeon = null; }
            if (_dungeon != dungeon || _lastXr != xr || !Mathf.Approximately(_layoutWidth, HudPanel.SafeHudHalfW) ||
                !Mathf.Approximately(_layoutHeight, HudPanel.SafeHudHalfH))
            {
                _dungeon = dungeon; _lastXr = xr; Layout(dungeon);
            }
            ToolType? sel = P.Right.HeldTool != null ? P.Right.HeldTool.Type : (ToolType?)null;
            ToolType? left = P.Left.HeldTool != null ? P.Left.HeldTool.Type : (ToolType?)null;
            Selected = sel;
            int avail = 0;
            var sb = _stateTextBuilder;
            sb.Clear();
            foreach (var s in _slots)
            {
                if (s.Elixir) { UpdateElixir(s); continue; }
                bool on = Available(s.T, out var note);
                if (on && s.Visible) avail++;
                bool isSel = sel == s.T || (left == s.T && (xr || s.T == ToolType.Shield));
                sb.Append(Tools.Key(s.T)).Append(isSel ? "*" : on ? "+" : "-").Append(' ');
                if (s.LastOn == on && s.LastSel == isSel && s.Note.text == note) continue;
                s.LastOn = on; s.LastSel = isSel;
                var col = Tools.ColorOf(s.T);
                float a = on ? 1f : 0.3f;
                Prim.SetOverlayColor(s.Frame, isSel ? new Color(1f, 1f, 1f, 1f) : new Color(col.r, col.g, col.b, on ? 0.55f : 0.15f));
                Prim.SetOverlayColor(s.Bg, isSel ? new Color(col.r * 0.45f, col.g * 0.45f, col.b * 0.45f, 1f) : new Color(0.08f, 0.07f, 0.06f, 1f));
                for (int i = 0; i < s.Icon.Count; i++) { var c = s.IconCol[i]; c.a *= a; Prim.SetOverlayColor(s.Icon[i], c); }
                s.Num.color = isSel ? new Color(1f, 0.95f, 0.5f) : new Color(1, 1, 1, on ? 0.95f : 0.45f);
                s.Name.color = new Color(1, 1, 1, isSel ? 1f : on ? 0.8f : 0.4f);
                s.Note.text = note;
                s.NoteBg.gameObject.SetActive(!xr && !string.IsNullOrEmpty(note));
                if (!string.IsNullOrEmpty(note))
                {
                    float w = HudPanel.TextWidth(s.Note) + 0.02f;
                    s.NoteBg.transform.localScale = new Vector3(w, 0.045f, 1f);
                    s.NoteBg.transform.localPosition = new Vector3(-Size * 0.5f - 0.012f - w * 0.5f + 0.01f, 0, 0.002f);
                }
                // The selected tool changes its rim and colour, never its position or size.
            }
            AvailableCount = avail;
            PublishStateText(sb);
        }

        void PublishStateText(System.Text.StringBuilder state)
        {
            // The producer appends exactly one trailing separator after the last non-elixir slot.
            if (state.Length > 0) state.Length--;
            if (StateText.Length == state.Length)
            {
                int i = 0;
                while (i < state.Length && StateText[i] == state[i]) i++;
                if (i == state.Length) return;
            }
            StateText = state.ToString();
        }

        void DrawElixir(Slot s)
        {
            var c = Elixirs.Col;
            D(s, 0, -0.006f, 0.05f, c);
            Q(s, 0, 0.026f, 0.016f, 0.02f, 0, new Color(0.85f, 0.9f, 0.95f));
            Q(s, 0, 0.04f, 0.02f, 0.008f, 0, new Color(0.6f, 0.42f, 0.22f));
        }

        void UpdateElixir(Slot s)
        {
            bool on = Elixirs.Count > 0;
            bool isSel = P.Right.ElixirOut;
            if (s.LastOn == on && s.LastSel == isSel && s.LastCount == Elixirs.Count) return;
            s.LastOn = on; s.LastSel = isSel; s.LastCount = Elixirs.Count;
            var col = Elixirs.Col;
            Prim.SetOverlayColor(s.Frame, isSel ? Color.white : new Color(col.r, col.g, col.b, on ? 0.55f : 0.15f));
            Prim.SetOverlayColor(s.Bg, isSel ? new Color(col.r * 0.45f, col.g * 0.45f, col.b * 0.45f, 1f) : new Color(0.08f, 0.07f, 0.06f, 1f));
            for (int i = 0; i < s.Icon.Count; i++) { var c = s.IconCol[i]; c.a *= on ? 1f : 0.3f; Prim.SetOverlayColor(s.Icon[i], c); }
            s.Num.color = isSel ? new Color(1f, 0.95f, 0.5f) : new Color(1, 1, 1, on ? 0.95f : 0.45f);
            s.Name.text = "×" + Elixirs.Count;
            s.Name.color = on ? new Color(1f, 0.8f, 0.9f) : new Color(1, 1, 1, 0.4f);
            s.Note.text = ""; s.NoteBg.gameObject.SetActive(false);
        }

        void OnDestroy() { if (I == this) I = null; }
    }
}
