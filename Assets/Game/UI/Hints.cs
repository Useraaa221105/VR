using System.Collections.Generic;
using UnityEngine;

namespace Podz
{
    internal static class ControlHints
    {
        public static bool XR => PlayerRig.I?.IsXR == true;
        public static string ForMode(string desktop, string vr) => XR ? vr : desktop;

        public static bool DeveloperKeys => DebugOverlay.TestMode;
    }

    /// <summary>Camera-local bottom HUD lanes; persistent task, temporary hints, then loot.</summary>
    internal static class HudBottom
    {
        public const float TaskInset = .07f, HintInset = .18f, NoticeInset = .32f;
        public static Vector2 Extent => new Vector2(HudPanel.SafeHudHalfW, HudPanel.SafeHudHalfH);

        public static float Y(Vector2 extent, float inset) => -extent.y + Mathf.Min(inset, extent.y * .55f);

        public static float Width(Vector2 extent, float cap) =>
            Mathf.Max(.065f, Mathf.Min(cap, 2f * (extent.x - HudPanel.Margin)));

        public static Vector2 Fit(TextMesh text, Vector2 extent, float cap, float font, float wPad = .045f)
        {
            float max = Width(extent, cap);
            float pad = Mathf.Min(wPad, max * .35f);
            text.characterSize = font * 10f / 64f;
            float width = HudPanel.TextWidth(text);
            if (width > max - pad) text.characterSize *= (max - pad) / width;
            int lines = 1;
            foreach (char ch in text.text) if (ch == '\n') lines++;
            return new Vector2(Mathf.Clamp(Mathf.Min(width, max - pad) + pad, Mathf.Min(.12f, max), max),
                .024f + lines * .038f);
        }

        public static void PlaceHint(Transform root, Renderer bg, TextMesh text, Vector2 extent)
        {
            var size = Fit(text, extent, ControlHints.XR ? 1.19f : 1.48f, ControlHints.XR ? .037f : .035f);
            bg.transform.localScale = new Vector3(size.x, size.y, 1f);
            root.localPosition = new Vector3(0, Y(extent, HintInset), HudPanel.Z);
        }
    }

    public enum HintPri { Tutorial = 0, Action = 1, Window = 2, Error = 3, Danger = 4 }

    /// <summary>Одна подсказка за раз, по приоритету. Одинаковая — не чаще раза в 8 с.</summary>
    public class Hints : MonoBehaviour
    {
        public static Hints I;
        TextMesh _text;
        Renderer _bg;
        float _hideAt;
        Vector2 _extent;
        HintPri _cur;
        readonly Dictionary<string, float> _lastShown = new Dictionary<string, float>();

        /// <summary>Последняя подсказка (для отчёта автотеста).</summary>
        public static string Last = "";
        /// <summary>Сколько подсказок не показано, потому что подсказки выключены (H).</summary>
        public static int Suppressed;

        public static void Show(string msg, HintPri pri = HintPri.Action, float duration = 3f)
        {
            Last = msg;
            if (I != null) I.ShowInternal(msg, pri, duration, false);
            if (I == null) Debug.Log("[Hint] " + msg);
        }

        /// <summary>Короткая ЗЕЛЁНАЯ надпись об успехе («Вода налита!», «Желе добавлено!»).</summary>
        public static void Good(string msg, float duration = 1.6f)
        {
            Last = msg;
            Banner.Show(true, msg, "", "");
            Last = msg;
            if (I == null) Debug.Log("[Hint] " + msg);
        }

        /// <summary>Пункт 6: убрать текущую подсказку (смерть, возврат в таверну) — чтобы «Не смотри ему в глаза!» не висела после.</summary>
        public static int Cleared;
        public static void Clear()
        {
            Cleared++;
            if (I == null) return;
            I._hideAt = 0; I._cur = HintPri.Tutorial;
            I._lastShown.Clear();
            I.SetVisible(false);
        }

        public void AttachTo(Transform cam)
        {
            transform.SetParent(cam, false);
            transform.localPosition = new Vector3(0, HudBottom.Y(HudBottom.Extent, HudBottom.HintInset), HudPanel.Z);
            transform.localRotation = Quaternion.identity;
            _bg = Prim.Quad("HintBg", transform, new Vector3(0, 0, 0.01f), new Vector2(1.0f, 0.09f), new Color(0, 0, 0, 0.72f));
            _bg.sortingOrder = 1; Prim.Hud(_bg); Prim.SetOverlayColor(_bg, HudPanel.HudTint);
            _text = Prim.Text(transform, Vector3.zero, "", 0.05f, new Color(1f, 0.93f, 0.75f));
            _text.GetComponent<MeshRenderer>().sortingOrder = 6;
            SetVisible(false);
        }

        void ShowInternal(string msg, HintPri pri, float duration, bool good)
        {
            if (string.IsNullOrEmpty(msg) || _text == null || HudPanel.ModalOpen) return;
            if (!good && Tools.InDungeon && !HintsToggle.On && pri < HintPri.Error) { Suppressed++; return; } // пункт 10: подсказки выключены (H); ошибки, опасность и зелёные «готово» — остаются
            bool visible = Visible && Time.unscaledTime < _hideAt;
            if (visible && pri < _cur) return;
            if (_lastShown.TryGetValue(msg, out var t) && Time.unscaledTime - t < 8f && pri < HintPri.Danger) return;
            _lastShown[msg] = Time.unscaledTime;
            if (_lastShown.Count > 64) _lastShown.Clear(); // кеш подсказок не растёт бесконечно
            _cur = pri;
            string shown = msg;
            if (msg.Length > 60)
            {   // длинная подсказка — в две строки по ближайшему пробелу к середине
                int mid = msg.Length / 2, cut = msg.LastIndexOf(' ', mid);
                int cut2 = msg.IndexOf(' ', mid);
                if (cut2 > 0 && (cut < 0 || cut2 - mid < mid - cut)) cut = cut2;
                if (cut > 0) shown = msg.Substring(0, cut) + "\n" + msg.Substring(cut + 1);
            }
            _text.text = shown;
            _text.color = good ? new Color(0.45f, 1f, 0.45f) : pri >= HintPri.Error ? new Color(1f, 0.55f, 0.5f) : pri == HintPri.Window ? new Color(1f, 0.85f, 0.3f) : new Color(1f, 0.93f, 0.75f);
            _extent = HudBottom.Extent;
            HudBottom.PlaceHint(transform, _bg, _text, _extent);
            _hideAt = Time.unscaledTime + duration;
            SetVisible(true);
        }

        /// <summary>Где сейчас подсказка на экране (координаты HUD, для проверки «не налезает»).</summary>
        public static Rect Area => I == null || I._bg == null || !I._bg.gameObject.activeSelf ? Rect.zero :
            new Rect(-I._bg.transform.localScale.x * 0.5f, I.transform.localPosition.y + I._bg.transform.localScale.y * 0.5f, I._bg.transform.localScale.x, I._bg.transform.localScale.y);
        public static bool Visible => I != null && I._bg != null && I._bg.gameObject.activeSelf;

        void Update()
        {
            if (!Visible) return;
            if (Time.unscaledTime >= _hideAt || HudPanel.ModalOpen) { SetVisible(false); return; }
            var extent = HudBottom.Extent;
            if (_extent == extent) return;
            _extent = extent;
            HudBottom.PlaceHint(transform, _bg, _text, extent);
        }

        void SetVisible(bool v)
        {
            if (_text != null) _text.gameObject.SetActive(v);
            if (_bg != null) _bg.gameObject.SetActive(v);
        }
    }
}
