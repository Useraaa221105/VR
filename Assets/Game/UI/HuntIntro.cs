using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace Podz
{
    /// <summary>
    /// Пункт 8: экран «Как охотиться» в начале подземелья (пауза): светофор монстра и клавиши. Кнопка «Понятно (Enter)».
    /// Открывается исключительно вручную по F1. Автоматического показа нет.
    /// </summary>
    public class HuntIntro : MonoBehaviour
    {
        static HuntIntro _i;
        public static bool Open => _i != null;
        public static int Shown;
        public static string LastText = "";
        /// <summary>В автотесте сам не открывается (его открывает этап теста).</summary>
        public static bool AutoShow = false;
                [SerializeField, TextArea] string _summary;
        float _openedAt;
        Edge _a, _x; bool armedA,armedX;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Shown = 0; AutoShow = false; }

        public static void Poll()
        {
            var P = PlayerRig.I;
            if (P == null || P.IsXR || ControlHints.DeveloperKeys) return;
            if (DIn.Down(UnityEngine.InputSystem.Key.F1))
            {
                if (Open) ForceClose();
                else ShowNow();
            }

        }

        public static void ShowNow()
        {
            var P = PlayerRig.I;
            if (P == null || HudPanel.ModalOpen) return;
            Shown++;
            var cam = P.Cam.transform;
            var config = SavedDungeonAssets.Active;
            var template = P.IsXR ? config?.HuntIntroVr : config?.HuntIntroPc;
            _i = template != null ? Instantiate(template).GetComponent<HuntIntro>() : BuildVisual(P.IsXR);
            var go = _i.gameObject;
            var fwd = Prim.PanelForward(cam, P.transform, .35f);
            go.transform.position = cam.position + fwd * 1.4f + Vector3.up * 0.05f;
            go.transform.rotation = Quaternion.LookRotation(fwd, Vector3.up);
            go.transform.localScale = Vector3.one * 0.88f;
            _i._openedAt = Time.unscaledTime;
            SavedDungeonAssets.RestoreText(go);
            if (P.IsXR) _i.RefreshVrCopy();
            _i.RefreshReadableCopy();
            LastText = _i._summary;
            Prim.OnTop(go.transform);
            DTime.Paused = true;
            Sfx.Play(SfxId.Card);
        }

        const string ToolLine = "Пояс: Grip взять, рядом отпустить. X: выбор стиком, Grip взять.";
        const string MotionLine = "Левый стик: идти. Правый: повернуть. Пригнись.";
        const string MenuLine = "Y: бестиарий. A: мешочек. Удержание A: пауза. Стик/курок: меню.";
        const string BagLine = "Возьми добычу и поднеси к магическому мешочку на поясе.";

        static string ReadableCopy(string s) => (s ?? "")
            .Replace("Смотри на свет монстра — он подсказывает, когда бить", "Свет монстра подсказывает, когда бить")
            .Replace("ЗЕЛЁНЫЙ — бить НЕЛЬЗЯ: лут испортится", "ЗЕЛЁНЫЙ: не бей, испортишь добычу")
            .Replace("ЖЁЛТЫЙ — можно бить нужным инструментом", "ЖЁЛТЫЙ: бей нужным инструментом")
            .Replace("КРАСНЫЙ — сейчас ударит", "КРАСНЫЙ: сейчас ударит")
            .Replace("Grip у крепления: взять. Отпусти рядом: убрать.", "Хват у крепления: взять. Отпусти рядом: убрать.")
            .Replace("Левый стик — идти · правый — повернуть · пригнись", "Левый стик: идти. Правый: повернуть. Пригнись.")
            .Replace("Y — бестиарий · A — настройки · Trigger — кнопки", "Y: бестиарий. A: настройки. Курок: кнопки.")
            .Replace("Grip: возьми рюкзак", "A: мешочек на поясе")
            .Replace("B — открыть бестиарий вручную; F2 — пауза", "B: бестиарий. F2: пауза.")
            .Replace("F1 — открыть этот экран снова", "F1: открыть этот экран")
            .Replace("Клавиши: 1–6 — инструменты, B — бестиарий, F2 — настройки, C — присесть, E — схватить, ЛКМ — бить", "Клавиши: 1-6 инструменты, B бестиарий, F2 настройки, C присесть, E схватить, ЛКМ удар");

        void RefreshReadableCopy()
        {
            foreach (var label in GetComponentsInChildren<TextMesh>(true))
            {
                var text = ReadableCopy(label.text);
                if (text == label.text) continue;
                label.text = text;
                Prim.FitWidth(label, 1.43f);
            }
            _summary = ReadableCopy(_summary ?? "");
        }

        void RefreshVrCopy()
        {
            foreach (var label in GetComponentsInChildren<TextMesh>(true))
            {
                float y = label.transform.localPosition.y;
                string copy = null;
                if (Mathf.Abs(y + .1f) < .01f) copy = ToolLine;
                if (Mathf.Abs(y + .21f) < .01f) copy = MotionLine;
                if (Mathf.Abs(y + .3f) < .01f) copy = MenuLine;
                if (Mathf.Abs(y + .4f) < .01f) copy = "Понятно (A / X)";
                if (Mathf.Abs(y + .465f) < .01f) copy = BagLine;
                if (copy == null) continue;
                label.text = copy;
                label.characterSize = Mathf.Max(label.characterSize, .043f * 10f / 64f);
                Prim.FitWidth(label, 1.43f);
            }
            _summary = string.Join("\n", ToolLine, MotionLine, MenuLine, BagLine);
        }

        public static HuntIntro BuildVisual(bool xr)
        {
            var screen = SavedUi.CreateRoot("HuntIntro").AddComponent<HuntIntro>();
            screen._summary = Build(screen.transform, xr);
            return screen;
        }

        static TextMesh T(Transform p, Vector3 pos, string s, float h, Color c, TextAnchor a = TextAnchor.MiddleLeft)
        { var t = Prim.Text(p, pos, s, h, c, a); t.GetComponent<MeshRenderer>().sortingOrder = 6; return t; }
        static void Q(Transform p, Vector3 pos, Vector2 size, Color c, int order = 3)
        { var q = Prim.Quad("Q", p, pos, size, c); q.sortingOrder = order; }
        static void Key(Transform p, Vector3 pos, string k, float w = 0.09f)
        {
            Q(p, pos + new Vector3(0, 0, 0.003f), new Vector2(w, 0.08f), new Color(0.75f, 0.72f, 0.68f), 3);
            Q(p, pos + new Vector3(0, 0.003f, 0.002f), new Vector2(w - 0.014f, 0.064f), new Color(0.95f, 0.93f, 0.9f), 4);
            var t = T(p, pos + new Vector3(0, 0.003f, 0), k, 0.045f, Color.black, TextAnchor.MiddleCenter); t.fontStyle = FontStyle.Bold;
        }

        static string Build(Transform root, bool xr)
        {
            var sb = new System.Text.StringBuilder();
            var gold = new Color(1f, 0.82f, 0.35f);
            Prim.Cube("Frame", root, new Vector3(0, 0, 0.03f), new Vector3(1.62f, 1.08f, 0.02f), gold * 0.7f, false);
            Prim.Cube("Panel", root, new Vector3(0, 0, 0.018f), new Vector3(1.58f, 1.04f, 0.02f), new Color(0.11f, 0.075f, 0.05f), false);
            T(root, new Vector3(0, 0.45f, 0), "КАК ОХОТИТЬСЯ", 0.08f, gold, TextAnchor.MiddleCenter);
            sb.AppendLine("КАК ОХОТИТЬСЯ");
            T(root, new Vector3(0, 0.37f, 0), "Смотри на свет монстра — он подсказывает, когда бить", 0.034f, Color.white, TextAnchor.MiddleCenter);
            float x = -0.7f;
            MonsterCard.Lamp(root, new Vector3(x, 0.27f, -0.004f), 0.08f, new Color(0.15f, 0.9f, 0.3f));
            T(root, new Vector3(x + 0.07f, 0.27f, 0), "ЗЕЛЁНЫЙ — бить НЕЛЬЗЯ: лут испортится", 0.042f, new Color(0.55f, 1f, 0.6f));
            MonsterCard.Lamp(root, new Vector3(x, 0.17f, -0.004f), 0.08f, new Color(1f, 0.85f, 0.1f));
            T(root, new Vector3(x + 0.07f, 0.17f, 0), "ЖЁЛТЫЙ — можно бить нужным инструментом", 0.042f, new Color(1f, 0.9f, 0.45f));
            T(root, new Vector3(x + 0.07f, 0.115f, 0), "(оглушён, устал, клюв или меч застрял, треснул, перегрев)", 0.028f, new Color(1f, 0.9f, 0.6f, 0.85f));
            MonsterCard.Lamp(root, new Vector3(x, 0.05f, -0.004f), 0.08f, new Color(1f, 0.15f, 0.1f));
            T(root, new Vector3(x + 0.07f, 0.05f, 0), "КРАСНЫЙ — сейчас ударит: шагни вбок", 0.042f, new Color(1f, 0.6f, 0.55f));
            sb.AppendLine("ЗЕЛЁНЫЙ — бить НЕЛЬЗЯ: лут испортится; ЖЁЛТЫЙ — можно бить нужным инструментом; КРАСНЫЙ — сейчас ударит");
            Q(root, new Vector3(0, -0.02f, 0.007f), new Vector2(1.5f, 0.004f), new Color(0.5f, 0.4f, 0.3f));
            // клавиши
            float y1 = -0.1f, y2 = -0.21f;
            if (!xr)
            {
                for (int i = 1; i <= 6; i++) Key(root, new Vector3(-0.72f + (i - 1) * 0.1f, y1, 0), i.ToString());
                T(root, new Vector3(-0.1f, y1, 0), "инструменты (лопатка, сачок, тесак, молоток, щит…)", 0.03f, Color.white);
                Key(root, new Vector3(-0.72f, y2, 0), "B"); T(root, new Vector3(-0.66f, y2, 0), "бестиарий", 0.032f, Color.white);
                Key(root, new Vector3(-0.38f, y2, 0), "F2"); T(root, new Vector3(-0.32f, y2, 0), "подсказки", 0.032f, Color.white);
                Key(root, new Vector3(0.0f, y2, 0), Tools.CrouchKey.Split(' ')[0]); T(root, new Vector3(0.06f, y2, 0), "присесть", 0.032f, Color.white);
                Key(root, new Vector3(0.28f, y2, 0), "E"); T(root, new Vector3(0.34f, y2, 0), "схватить", 0.032f, Color.white);
                Key(root, new Vector3(0.55f, y2, 0), "ЛКМ", 0.12f); T(root, new Vector3(0.625f, y2, 0), "бить", 0.032f, Color.white);
                sb.AppendLine("Клавиши: 1–6 — инструменты, B — бестиарий, F2 — настройки, C — присесть, E — схватить, ЛКМ — бить");
            }
            else
            {
                T(root, new Vector3(-0.72f, y1, 0), ToolLine, 0.03f, Color.white);
                T(root, new Vector3(-0.72f, y2, 0), MotionLine, 0.03f, Color.white);
                sb.AppendLine(ToolLine).AppendLine(MotionLine).AppendLine(MenuLine).AppendLine(BagLine);
            }
            T(root, new Vector3(0, -0.3f, 0), xr ? MenuLine : "B — открыть бестиарий вручную; F2 — пауза", 0.03f, new Color(0.8f, 0.9f, 1f), TextAnchor.MiddleCenter);
            Q(root, new Vector3(0, -0.4f, 0.004f), new Vector2(0.5f, 0.085f), new Color(0.2f, 0.55f, 0.25f), 3);
            T(root, new Vector3(0, -0.4f, 0), xr ? "Понятно (A)" : "Понятно (Enter)", 0.048f, Color.white, TextAnchor.MiddleCenter);
            T(root, new Vector3(0, -0.465f, 0), xr ? BagLine : "F1 — открыть этот экран снова", 0.024f, new Color(1, 1, 1, 0.6f), TextAnchor.MiddleCenter);
            sb.AppendLine(xr ? "Понятно (A / X)" : "Понятно (Enter)");
            return sb.ToString();
        }

        void Update()
        {
            var p=PlayerRig.I;
            bool a=ControlHints.XR&&p!=null&&p.Right.CurrentTrackingAvailable;
            bool x=ControlHints.XR&&p!=null&&p.Left.CurrentTrackingAvailable;
            bool ra=a&&XRIn.Primary(XRNode.RightHand),rx=x&&XRIn.Primary(XRNode.LeftHand);
            if(!a)armedA=false;else if(!ra)armedA=true;
            if(!x)armedX=false;else if(!rx)armedX=true;
            _a.Update(ra); _x.Update(rx);
            if (Time.unscaledTime - _openedAt < 0.3f) return;
            if (DIn.Down(UnityEngine.InputSystem.Key.Enter) || DIn.Down(UnityEngine.InputSystem.Key.NumpadEnter) || DIn.Down(UnityEngine.InputSystem.Key.Space) || (_a.Down&&armedA) || (_x.Down&&armedX)) Close();
        }

        public static void ForceClose() { if (_i != null) _i.Close(); }
        void Close()
        {
            if (_i != this) return;
            _i = null;
            DTime.Paused = false;
            gameObject.SetActive(false); Destroy(gameObject);
        }
        void OnDestroy() { if (_i == this) { _i = null; DTime.Paused = false; } }
    }
}
