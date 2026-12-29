using System.Collections.Generic;
using UnityEngine;

namespace Podz
{
    /// <summary>
    /// Экранный HUD: компактные показатели слева, инструменты справа, подсказки у нижнего края.
    /// Размеры относятся к плоскости камеры; во время XR используются более узкие безопасные границы.
    /// Центр игрового обзора остаётся свободен, а модальные экраны сохраняют приоритет.
    /// </summary>
    public class HudPanel : MonoBehaviour
    {
        public static HudPanel I;
        public const float Z = 1.2f;          // плоскость HUD перед камерой
        public const float Margin = 0.03f;
        public const float TopStrip = 0.085f; // высота строки задачи сверху
        public const float PanelW = 0.62f;
        const float PanelH = 0.235f, RightW = .85f, BarX = .23f, BarW = .375f;
        public const float HpFont = 0.046f;
        public static readonly Color HudTint = new Color(.027f, .022f, .02f, .88f);
        public static float SafeHudHalfW => ComfortExtent.x;
        public static float SafeHudHalfH => ComfortExtent.y;
        // The docked 1.3x Game View can crop the very last pixels; keep a modest edge clearance.
        public static float HorizontalMargin => PlayerRig.I?.Cam?.stereoEnabled==true ? Margin : Mathf.Max(Margin,SafeHudHalfW*.105f);

        static Camera _extentCamera;
        static Vector2 _stereoExtent;
        static float _nextExtent;
        static Vector2 ComfortExtent
        {
            get
            {
                var extent = new Vector2(HalfW, HalfH);
                if (!ControlHints.XR) return extent;
                // The virtual/desktop view uses its actual extent; a real HMD uses both eye frusta below.
                var camera = PlayerRig.I?.Cam;
                // The virtual rig has one render view. Only a live stereo camera is queried per eye.
                if (camera == null || !camera.stereoEnabled) return extent;
                if (_extentCamera != camera || Time.unscaledTime >= _nextExtent)
                {
                    _extentCamera = camera;
                    _nextExtent = Time.unscaledTime + .25f;
                    var left = EyeExtent(camera, Camera.MonoOrStereoscopicEye.Left);
                    var right = EyeExtent(camera, Camera.MonoOrStereoscopicEye.Right);
                    _stereoExtent = Vector2.Min(left, right);
                }
                // Clamp to the common symmetric field, not the wider outer edge of either eye.
                if (_stereoExtent.x > .25f && _stereoExtent.y > .25f)
                    extent = Vector2.Min(extent, _stereoExtent);
                else extent=Vector2.Min(extent,new Vector2(.79f,.57f)); // transient invalid stereo projection
                return extent;
            }
        }

        static Vector2 EyeExtent(Camera camera, Camera.MonoOrStereoscopicEye eye)
        {
            var left = AtHudPlane(camera, eye, .08f, .50f);
            var right = AtHudPlane(camera, eye, .92f, .50f);
            var bottom = AtHudPlane(camera, eye, .50f, .08f);
            var top = AtHudPlane(camera, eye, .50f, .92f);
            return new Vector2(Mathf.Min(-left.x, right.x), Mathf.Min(-bottom.y, top.y));
        }

        static Vector3 AtHudPlane(Camera camera, Camera.MonoOrStereoscopicEye eye, float x, float y)
        {
            var ray = camera.ViewportPointToRay(new Vector3(x, y, 0), eye);
            var origin = camera.transform.InverseTransformPoint(ray.origin);
            var dir = camera.transform.InverseTransformDirection(ray.direction);
            return dir.z > .001f ? origin + dir * ((Z - origin.z) / dir.z) : Vector3.zero;
        }
        /// <summary>Открыт большой экран (карточка монстра, витрина ледника) — второстепенный HUD прячется.</summary>
        public static bool ModalOpen => GameMenu.Blocking || TavernMerchantMenu.IsOpen || DebugOverlay.VrMenuOpen || DebugOverlay.DesktopMenuOpen || BestiaryCard.Open || FridgeScreen.IsOpen || HuntIntro.Open || DungeonSettings.Open || BackpackView.Open || RecipeCardHud.Open || DragonAdventure.I?.DeathOpen == true;

        /// <summary>Половина высоты/ширины видимой области на расстоянии Z (м).</summary>
        public static float HalfH => Mathf.Tan((PlayerRig.I != null && PlayerRig.I.Cam != null ? PlayerRig.I.Cam.fieldOfView : 60f) * 0.5f * Mathf.Deg2Rad) * Z;
        public static float HalfW => HalfH * (PlayerRig.I != null && PlayerRig.I.Cam != null ? PlayerRig.I.Cam.aspect : 16f / 9f);

        // для автотеста
        public string HpText => _hp != null ? _hp.text : "";
        public string CoinsText => _coins != null ? _coins.text : "";
        public string PlaceText => _place != null ? _place.text : "";
        public Color BarColor { get; private set; }
        public float BarFrac { get; private set; }
        /// <summary>Прямоугольник панели HP в координатах HUD (x, y — левый верхний угол; w, h).</summary>
        public Rect Area { get; private set; }

        [SerializeField] Transform _root;
        Transform _rightRoot;
        Renderer _rightBg;
        GameObject _immortalityIndicator;
        [SerializeField] Renderer _bg, _barBg, _bar, _coin, _coinIn;
        [SerializeField] TextMesh _hpLabel, _hp, _coins, _place;

        public static HudPanel Create(Transform camera)
        {
            var template = Application.isPlaying ? SavedDungeonAssets.Active?.Hud : null;
            var panel = template != null ? Instantiate(template) :
                SavedUi.CreateRoot("HudPanel").AddComponent<HudPanel>();
            panel.AttachTo(camera);
            return panel;
        }
        float _next, _lastHp = -1f;

        PlayerRig P => PlayerRig.I;

        public void AttachTo(Transform cam)
        {
            I = this;
            transform.SetParent(cam, false);
            transform.localPosition = new Vector3(0, 0, Z);
            transform.localRotation = Quaternion.identity;
            if (_root == null) Build();
            else SavedDungeonAssets.RestoreText(gameObject, true);
            if (_hpLabel != null) { _hpLabel.text = "Здоровье"; Prim.FitWidth(_hpLabel, .20f); }
            // Apply identical text bounds to the saved HUD prefab and the fallback builder.
            _bg.transform.localPosition = new Vector3(PanelW * .5f, -PanelH * .5f, .004f);
            _bg.transform.localScale = new Vector3(PanelW, PanelH, 1f);
            _barBg.transform.localPosition = new Vector3(BarX + BarW * .5f, -.052f, .003f);
            _barBg.transform.localScale = new Vector3(BarW, .062f, 1f);
            _hp.transform.localPosition = new Vector3(BarX + BarW * .5f, -.052f, 0f);
            if (_rightRoot == null)
            {
                _rightRoot = new GameObject("HudRight").transform;
                _rightRoot.SetParent(transform, false);
                _place.transform.SetParent(_rightRoot, false);
                _place.transform.localPosition = new Vector3(-.02f, -.02f, 0);
                _place.anchor = TextAnchor.UpperRight;
                _place.alignment = TextAlignment.Right;
                _rightBg = Prim.Quad("PlaceBg", _rightRoot, new Vector3(-RightW * .5f, -PanelH*.5f, .004f), new Vector2(RightW, PanelH), HudTint);
                Prim.Hud(_rightBg); Prim.SetOverlayColor(_rightBg, HudTint);
                _rightBg.sortingOrder = 1;
            }
            Prim.SetOverlayColor(_bg, HudTint);
            MenuStyle.Texture(_bg,"ButtonLeather");MenuStyle.Texture(_rightBg,"ButtonLeather");
            if(GameMenu.AllTools && _immortalityIndicator==null)
            {
                var root=new GameObject("AllToolsImmortalityIndicator").transform;
                root.SetParent(_root,false); root.localPosition=Vector3.zero;
                var icon=MenuStyle.ShieldIcon(root,new Vector3(.045f,-.187f,.001f),.055f);
                icon.sortingOrder=4; MenuStyle.ShieldTint(icon,true);
                var text=Prim.Text(root,new Vector3(.085f,-.187f,0),"Бессмертие",.034f,new Color(1f,.79f,.25f),TextAnchor.MiddleLeft);
                text.GetComponent<MeshRenderer>().sortingOrder=6;Prim.FitWidth(text,.515f);
                _immortalityIndicator=root.gameObject;
                _immortalityIndicator.SetActive(GameMenu.AllToolsImmortality);
            }
            Layout();
#if UNITY_EDITOR
            if (Application.isPlaying) QueueGameViewPresentation();
#endif
        }

        void Build()
        {
            _root = new GameObject("HudLeft").transform;
            _root.SetParent(transform, false);
            _bg = Q("Bg", new Vector3(PanelW * 0.5f, -0.125f, 0.004f), new Vector2(PanelW, 0.25f), new Color(0.02f, 0.015f, 0.01f, 1f), 1); // непрозрачная: при 0.97 надписи мира (доска рецептов) ещё слегка просвечивали
            _hpLabel = T(new Vector3(0.02f, -0.052f, 0), "Здоровье", 0.05f, new Color(1f, 0.85f, 0.8f), TextAnchor.MiddleLeft);
            _hpLabel.fontStyle = FontStyle.Bold;
            _barBg = Q("BarBg", new Vector3(0.1f + 0.25f, -0.052f, 0.003f), new Vector2(0.5f, 0.062f), new Color(0.15f, 0.05f, 0.05f, 0.95f), 2);
            _bar = Q("Bar", new Vector3(0.1f + 0.25f, -0.052f, 0.002f), new Vector2(0.49f, 0.052f), Color.green, 3);
            _hp = T(new Vector3(0.35f, -0.052f, 0), "", HpFont, Color.white, TextAnchor.MiddleCenter);
            _hp.fontStyle = FontStyle.Bold;
            _coin = Disc(new Vector3(0.045f, -0.125f, 0.002f), 0.05f, new Color(0.75f, 0.5f, 0.1f, 1f), 3);
            _coinIn = Disc(new Vector3(0.045f, -0.125f, 0.001f), 0.036f, new Color(1f, 0.82f, 0.25f, 1f), 4);
            _coins = T(new Vector3(0.085f, -0.125f, 0), "", HpFont, new Color(1f, 0.88f, 0.4f), TextAnchor.MiddleLeft);
            _coins.fontStyle = FontStyle.Bold;
            _place = T(new Vector3(0.02f, -0.19f, 0), "", 0.032f, new Color(0.85f, 0.93f, 1f), TextAnchor.MiddleLeft);
        }

        Renderer Q(string n, Vector3 p, Vector2 s, Color c, int order)
        {
            var r = Prim.Quad(n, _root, p, s, c);
            r.sortingOrder = order; Prim.Hud(r); Prim.SetOverlayColor(r, c);
            return r;
        }
        Renderer Disc(Vector3 p, float d, Color c, int order)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.name = "Coin";
            go.transform.SetParent(_root, false);
            go.transform.localPosition = p;
            go.transform.localRotation = Quaternion.Euler(90, 0, 0);
            go.transform.localScale = new Vector3(d, 0.0005f, d);
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = Prim.HudMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.sortingOrder = order;
            Prim.SetOverlayColor(r, c);
            return r;
        }
        TextMesh T(Vector3 p, string s, float h, Color c, TextAnchor a)
        {
            var t = Prim.Text(_root, p, s, h, c, a);
            t.GetComponent<MeshRenderer>().sortingOrder = 6;
            return t;
        }

        void Layout()
        {
            float scale = (ControlHints.XR ? .90f : .85f) * Mathf.Min(1f, 2f * SafeHudHalfW / 1.65f);
            _root.localScale = Vector3.one * scale;
            float x = -SafeHudHalfW + HorizontalMargin, y = SafeHudHalfH - Margin;
            _root.localPosition = new Vector3(x, y, 0);
            _rightRoot.localScale = Vector3.one * scale;
            _rightRoot.localPosition = new Vector3(SafeHudHalfW - HorizontalMargin, y, 0);
            Area = new Rect(x, y, PanelW * scale, PanelH * scale);
        }

        float _nextSort;
        static readonly List<Renderer> _rs = new List<Renderer>();
        /// <summary>Порядок сортировки в Unity важнее очереди шейдера: таблички в мире с sortingOrder 5 рисовались поверх подложек HUD.
        /// Всё, что висит на камере (HUD, плашки, вспышка урона, предмет в руке), поднимается на +1000 — относительный порядок внутри HUD сохраняется.</summary>
        public static void LiftHudSorting(Transform cam)
        {
            if (cam == null) return;
            cam.GetComponentsInChildren(true, _rs);
            foreach (var r in _rs)
                if (r != null && r.sortingOrder < 1000 && r.name != "Overlay") r.sortingOrder += 1000; // «Overlay» — вспышка урона/статуса: не поверх карточек
            _rs.Clear();
        }

        /// <summary>Ширина текста TextMesh в метрах (по метрикам шрифта) — чтобы подогнать подложку и не налезать на соседей.</summary>
        public static float TextWidth(TextMesh t, string s = null)
        {
            s = s ?? t.text;
            if (string.IsNullOrEmpty(s) || t.font == null) return 0f;
            int size = t.fontSize > 0 ? t.fontSize : 64;
            t.font.RequestCharactersInTexture(s, size, t.fontStyle);
            float w = 0, best = 0;
            foreach (var ch in s)
            {
                if (ch == '\n') { best = Mathf.Max(best, w); w = 0; continue; }
                if (t.font.GetCharacterInfo(ch, out var ci, size, t.fontStyle)) w += ci.advance;
                else w += size * 0.5f;
            }
            best = Mathf.Max(best, w);
            return best * t.characterSize * 0.1f;
        }

        void Update()
        {
            if (P == null || _root == null) return;
            if(_immortalityIndicator!=null && _immortalityIndicator.activeSelf!=GameMenu.AllToolsImmortality)
                _immortalityIndicator.SetActive(GameMenu.AllToolsImmortality);
            bool hide = ModalOpen && !GameMenu.GearOpen; // большой экран ледника — HUD не налезает на него
            if (_root.gameObject.activeSelf == hide) _root.gameObject.SetActive(!hide);
            if (_rightRoot != null && _rightRoot.gameObject.activeSelf == hide) _rightRoot.gameObject.SetActive(!hide);
            if (Time.unscaledTime < _next && Mathf.Approximately(_lastHp, P.Health.HP)) return;
            _lastHp = P.Health.HP;
            _next = Time.unscaledTime + 0.1f;
            if (Time.unscaledTime >= _nextSort) { _nextSort = Time.unscaledTime + 0.5f; LiftHudSorting(P.Cam != null ? P.Cam.transform : transform.parent); } // 10 раз в секунду, без строк в каждом кадре
            Layout();
            float hp = P.Health.HP, max = PlayerHealth.Max;
            float f = Mathf.Clamp01(hp / Mathf.Max(1f, max));
            BarFrac = f;
            BarColor = f > 0.6f ? new Color(0.25f, 0.85f, 0.3f) : f > 0.3f ? new Color(1f, 0.82f, 0.15f) : new Color(1f, 0.25f, 0.2f);
            _bar.transform.localScale = new Vector3((BarW - .01f) * Mathf.Max(0.001f, f), 0.052f, 1f);
            _bar.transform.localPosition = new Vector3(BarX + .005f + (BarW - .01f) * f * .5f, -0.052f, 0.002f);
            Prim.SetOverlayColor(_bar, BarColor);
            string hpS = $"{hp:0} / {max:0}";
            if (_hp.text != hpS) _hp.text = hpS;
            string c = $"Монеты {Wallet.Coins}";
            if (_coins.text != c) _coins.text = c;
            var dm = DungeonManager.I;
            string floorName = dm != null && dm.InDungeon ? DungeonManager.FloorDisplayName(dm.Level) : "Таверна";
            string place = $"{floorName}\nМешочек {Inventory.Backpack.Total}/{Inventory.Backpack.Capacity}";
            if (dm != null && dm.InDungeon && P.IsXR) place += $"\nX: набор   A: мешочек   B: {Elixirs.Count}   Y: книга";
            if (_place.text != place)
            {
                _place.characterSize = 0.042f * 10f / 64f;
                _place.text = place;
                float w = TextWidth(_place);
                if (w > RightW - .04f) _place.characterSize *= (RightW - .04f) / w;
            }
        }

#if UNITY_EDITOR
        static double _gameViewPresentationUntil, _nextGameViewUpdate;

        static void QueueGameViewPresentation()
        {
            // Game View can be recreated by Play Focused after the scene has already built its HUD.
            _gameViewPresentationUntil = UnityEditor.EditorApplication.timeSinceStartup + 4;
            _nextGameViewUpdate = 0;
            UnityEditor.EditorApplication.update -= HideGameViewGizmos;
            UnityEditor.EditorApplication.update += HideGameViewGizmos;
        }

        static void HideGameViewGizmos()
        {
            double now = UnityEditor.EditorApplication.timeSinceStartup;
            if (!UnityEditor.EditorApplication.isPlaying || now > _gameViewPresentationUntil)
            {
                UnityEditor.EditorApplication.update -= HideGameViewGizmos;
                return;
            }
            if (now < _nextGameViewUpdate ||
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().path != "Assets/Game/Scenes/Main.unity") return;
            _nextGameViewUpdate = now + .25;
            // Only editor markers in the played view: never turn off the sources, lights or collision components.
            var type = typeof(UnityEditor.EditorWindow).Assembly.GetType("UnityEditor.GameView");
            var property = type?.GetProperty("showGizmos", System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
            if (property == null || !property.CanWrite) return;
            // GameView reapplies its toolbar flag to showGizmos on every repaint.
            var toolbarFlag = type.GetField("m_Gizmos", System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic);
            foreach (var view in Resources.FindObjectsOfTypeAll(type))
            {
                bool visible = property.GetValue(view) is bool on && on;
                bool toolbarVisible = toolbarFlag?.GetValue(view) is bool enabled && enabled;
                if (!visible && !toolbarVisible) continue;
                if (toolbarFlag?.FieldType == typeof(bool)) toolbarFlag.SetValue(view, false);
                property.SetValue(view, false);
                if (view is UnityEditor.EditorWindow window) window.Repaint();
            }
        }
#endif

        void OnDestroy() { if (I == this) I = null; }
    }
}
