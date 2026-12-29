using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Podz
{
    /// <summary>
    /// Отладка: F1 — панель (HP, монеты, рюкзак, монстры в реестре/кеше, подписчики событий, память, последний удар);
    /// F2 — аудит кеша монстров; F3 — закончить смену; F4 — +200 монет; F5 — по 3 шт. каждой добычи в ледник;
    /// F6 — монстр перед игроком (в подземелье); F9 — удалить сохранение и начать заново.
    /// </summary>
    public class DebugOverlay : MonoBehaviour
    {
        const string LaunchFlag = "-podz-debug-ui";
        const string EditorKey = "Podz.DebugTestProfile";
        const float StickHoldSeconds = .65f;

        public static bool TestMode { get; private set; }
#if UNITY_EDITOR
        internal static bool AutomaticQa => TestMode && Debug.isDebugBuild &&
            !SaveSystem.VrLabProfileActive &&
            Array.Exists(Environment.GetCommandLineArgs(), arg => arg == "-podz-qa-cheats");
#else
        internal static bool AutomaticQa => false;
#endif
        internal static bool DesktopMenuOpen => TestMode && !ControlHints.XR && Visible;
#if UNITY_EDITOR
        internal static bool DesktopEditorTest => UnityEditor.SessionState.GetBool("Podz.CheatDesktopOnce", false)
            || UnityEditor.SessionState.GetBool("Podz.CheatDesktopRun", false);
#endif
        bool _desktopOpened;
        bool _captureAfterMenu;
        bool _guiF1Held, _guiMHeld;
        bool _openDesktopMenuAfterFade;
        float _lastPhysicalM = -1f, _lastCyrillicMenuText = -1f;
        bool _kitchenToolsPage;
        static readonly ToolType[] HuntKit = { ToolType.Spatula, ToolType.Net, ToolType.Cleaver, ToolType.Hammer, ToolType.Shield };

        static Transform _vrPanel;
        public static bool VrMenuOpen => _vrPanel != null;
        public static bool AllowsPress(Pressable button) => !VrMenuOpen || button.transform.IsChildOf(_vrPanel);

        TextMesh _vrStatus;
        float _stickHeld;
        bool _stickConsumed;
        TextMesh _text;
        Renderer _bg;
        public static bool Visible; // скрыта по умолчанию (F1), чтобы не закрывать игру и скриншоты
        // При каждом запуске Play — снова скрыта (в Unity 6 с выключенной перезагрузкой домена static не сбрасывается сам)
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Visible = false;
            _vrPanel = null;
            TestMode = ReadLaunchMode();
#if UNITY_EDITOR
            var once = UnityEditor.SessionState.GetBool("Podz.CheatDesktopOnce", false);
            if (once) {
                UnityEditor.SessionState.EraseBool("Podz.CheatDesktopOnce");
                UnityEditor.SessionState.SetBool("Podz.CheatDesktopRun", true);
            }
#endif
            Debug.Log(TestMode ? "[Test profile] enabled" : "[Test profile] disabled");
            HintsToggle.Reload();
        }

        static bool ReadLaunchMode()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!Debug.isDebugBuild) return false;
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var intent = activity?.Call<AndroidJavaObject>("getIntent");
                if (intent == null) return false;
                bool enabled = intent.Call<bool>("getBooleanExtra", "podz-debug-ui", false);
                if (enabled) intent.Call("removeExtra", "podz-debug-ui");
                return enabled;
            }
            catch (AndroidJavaException exception)
            {
                Debug.LogWarning("[Test profile] " + exception.Message);
                return false;
            }
#else
#if UNITY_EDITOR
            if (SaveSystem.VrLabProfileActive) return SaveSystem.VrLabProfileCheats;
            if (DesktopEditorTest || UnityEditor.SessionState.GetBool(EditorKey, false)) return true;
#endif
            return Array.Exists(Environment.GetCommandLineArgs(), arg => arg == LaunchFlag);
#endif
        }

#if UNITY_EDITOR
        const string DesktopRestartKey = "Podz.CheatDesktopRestart";
        const string MainScenePath = "Assets/Game/Scenes/Main.unity";

        [UnityEditor.MenuItem("Podz/Запустить Desktop с читами %#m", priority = 1)]
        static void StartDesktopCheats()
        {
            if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)
            {
                if (!UnityEditor.EditorApplication.isPlaying) return;
                if (DesktopEditorTest)
                {
                    FocusCheatGameView();
                    return;
                }
                ConfirmDesktopRestart();
                return;
            }
            if (UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene().path != MainScenePath)
            {
                if (!UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                UnityEditor.SceneManagement.EditorSceneManager.OpenScene(MainScenePath);
            }
            UnityEditor.SessionState.SetBool("Podz.CheatDesktopOnce", true);
            UnityEditor.EditorApplication.playModeStateChanged -= ClearOneShot;
            UnityEditor.EditorApplication.playModeStateChanged += ClearOneShot;
            UnityEditor.EditorApplication.isPlaying = true;
        }

        static void ConfirmDesktopRestart()
        {
            if (!UnityEditor.EditorApplication.isPlaying ||
                UnityEditor.SessionState.GetBool(DesktopRestartKey, false)) return;
            var rig = PlayerRig.I;
            var restoreCapture = rig != null && rig.MouseCaptured;
            if (restoreCapture) rig.Capture(false);
            if (UnityEditor.EditorUtility.DisplayDialog("Запустить Desktop с читами",
                "Сейчас идёт обычная игра или VR-режим. Перезапустить Main в отдельном тестовом профиле? Прогресс и сохранения обычной игры не переносятся в тестовый режим.",
                "Запустить с читами", "Продолжить обычную игру"))
            {
                Debug.Log("[Test profile] Desktop restart confirmed");
                UnityEditor.SessionState.SetBool(DesktopRestartKey, true);
                UnityEditor.EditorApplication.isPlaying = false;
            }
            else if (restoreCapture && rig != null && !DTime.Paused && !HudPanel.ModalOpen)
            {
                rig.Capture(true);
            }
        }

#if UNITY_EDITOR_WIN
        bool _ordinaryCheatPromptQueued;

        bool CanOfferDesktopCheats => !TestMode && !ControlHints.XR && !TavernMerchantMenu.IsOpen && Application.isFocused &&
            GameFlow.I?.Save != null && PlayerRig.I != null &&
            UnityEditor.EditorApplication.isPlaying &&
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().path == MainScenePath;

        static bool GameViewHasFocus =>
            UnityEditor.EditorWindow.focusedWindow?.GetType().FullName == "UnityEditor.GameView";

        void OfferDesktopCheats()
        {
            if (_ordinaryCheatPromptQueued || !CanOfferDesktopCheats) return;
            _ordinaryCheatPromptQueued = true;
            UnityEditor.EditorApplication.delayCall += () =>
            {
                if (this == null) return;
                try
                {
                    if (!CanOfferDesktopCheats) return;
                    Debug.Log("[Test profile] М / Ь requested Desktop cheats from ordinary Game View");
                    ConfirmDesktopRestart();
                }
                finally { _ordinaryCheatPromptQueued = false; }
            };
        }
#endif

        [UnityEditor.InitializeOnLoadMethod]
        static void RegisterEditorCleanup()
        {
            UnityEditor.EditorApplication.playModeStateChanged -= ClearOneShot;
            UnityEditor.EditorApplication.playModeStateChanged += ClearOneShot;
        }

        static void FocusCheatGameView()
        {
            if (!UnityEditor.EditorApplication.isPlaying || !DesktopEditorTest) return;
            var gameView = typeof(UnityEditor.EditorWindow).Assembly.GetType("UnityEditor.GameView");
            if (gameView != null) UnityEditor.EditorWindow.GetWindow(gameView).Focus();
        }

        static void ClearOneShot(UnityEditor.PlayModeStateChange state)
        {
            if (state == UnityEditor.PlayModeStateChange.EnteredPlayMode && DesktopEditorTest)
                UnityEditor.EditorApplication.delayCall += FocusCheatGameView;
            if (state != UnityEditor.PlayModeStateChange.EnteredEditMode) return;
            UnityEditor.EditorApplication.delayCall -= FocusCheatGameView;
            UnityEditor.SessionState.EraseBool("Podz.CheatDesktopRun");
            UnityEditor.SessionState.EraseBool("Podz.CheatDesktopOnce");
            if (UnityEditor.SessionState.GetBool(DesktopRestartKey, false))
            {
                UnityEditor.SessionState.EraseBool(DesktopRestartKey);
                UnityEditor.EditorApplication.delayCall += StartDesktopCheats;
            }
        }

        const string EditorMenu = "Podz/Тестовый профиль (следующий Play)";

        [UnityEditor.MenuItem(EditorMenu)]
        static void ToggleEditorProfile()
        {
            bool enabled = !UnityEditor.SessionState.GetBool(EditorKey, false);
            UnityEditor.SessionState.SetBool(EditorKey, enabled);
            Debug.Log(enabled ? "[Test profile] Включён для следующего Play." : "[Test profile] Следующий Play использует обычный профиль.");
        }

        [UnityEditor.MenuItem(EditorMenu, true)]
        static bool ValidateEditorProfile()
        {
            UnityEditor.Menu.SetChecked(EditorMenu, UnityEditor.SessionState.GetBool(EditorKey, false));
            return !UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode;
        }
#endif

        bool CanRun => TestMode && PlayerRig.I != null && !PlayerRig.I.Health.IsDead &&
            GameFlow.I?.Save != null && !GameFlow.I.TavernPreview && Fader.I?.Busy != true;

        void AddCoins() { if (CanRun) { Wallet.Add(200); Hints.Show("Отладка: +200 монет", HintPri.Action); } }
        void GiveKit() { if (CanRun) Guide.DemoKit(); }

        void ToggleGod()
        {
            if (!CanRun) return;
            Guide.God = !Guide.God;
            Hints.Show(Guide.God ? "Бессмертие включено" : "Бессмертие выключено", HintPri.Action);
        }

        void RestoreHealth()
        {
            if (!CanRun) return;
            PlayerRig.I.Health.ResetAll();
            Hints.Show("Здоровье восстановлено", HintPri.Action);
        }

        void VisitFloor(int level)
        {
            var dungeon = DungeonManager.I;
            if (!CanRun || dungeon == null) return;
            CloseVrMenu();
            if (!DungeonManager.CanEnter(level, false)) Guide.DemoKit(false);
            dungeon.Enter(level);
        }

        void ReturnToTavern()
        {
            if (!CanRun || DungeonManager.I?.InDungeon != true) return;
            CloseVrMenu();
            DungeonManager.I.Exit(false);
        }

        void RecallTools()
        {
            if (!CanRun) return;
            foreach (var tool in PlayerRig.I.Tools.Values)
                if (tool != null && tool.Holder == null && !tool.IsHome) tool.ReturnHome();
            Hints.Show("Потерянные инструменты возвращены на крепления", HintPri.Action);
        }

        void DrawCommands(Action<string, Action> button)
        {
            button("+200 монет", AddCoins);
            button("Инструменты и +1000", GiveKit);
            button("Бессмертие", ToggleGod);
            button("Восстановить здоровье", RestoreHealth);
            button(DungeonManager.FloorDisplayName(1), () => VisitFloor(1));
            button(DungeonManager.FloorDisplayName(2), () => VisitFloor(2));
            button(DungeonManager.FloorDisplayName(3), () => VisitFloor(3));
            button(DungeonManager.FloorDisplayName(4), () => VisitFloor(4));
            button("В таверну", ReturnToTavern);
            button("Вернуть инструменты", RecallTools);
        }

        void PollVrMenu()
        {
            if (VrMenuOpen && (!CanRun || !ControlHints.XR)) CloseVrMenu();
            if (!ControlHints.XR) return;

            if (!XRIn.StickClick(UnityEngine.XR.XRNode.LeftHand))
            {
                _stickHeld = 0f;
                _stickConsumed = false;
            }
            else if (!_stickConsumed && (VrMenuOpen || (CanRun && !DTime.Paused && !HudPanel.ModalOpen)))
            {
                _stickHeld += Time.unscaledDeltaTime;
                if (_stickHeld >= StickHoldSeconds)
                {
                    _stickConsumed = true;
                    if (VrMenuOpen) CloseVrMenu(); else OpenVrMenu();
                }
            }
            else if (!VrMenuOpen) _stickHeld = 0f;

            if (_vrStatus == null) return;
            string status = $"{Wallet.Coins} монет · HP {PlayerRig.I.Health.HP:0} · бессмертие {(Guide.God ? "вкл" : "выкл")}";
            if (_vrStatus.text != status) _vrStatus.text = status;
        }

        void OpenVrMenu()
        {
            var camera = PlayerRig.I.Cam.transform;
            var facing = Prim.PanelForward(camera, PlayerRig.I.transform, .22f);

            var panel = new GameObject("Меню разработчика VR").transform;
            panel.SetPositionAndRotation(camera.position + facing.normalized * 1.18f,
                Quaternion.LookRotation(facing, Vector3.up));
            _vrPanel = panel;
            Prim.Cube("Panel", panel, Vector3.zero, new Vector3(.98f, .76f, .035f), new Color(.09f,.14f,.16f), false);
            Prim.Text(panel, new Vector3(0,.316f,-.025f), "ТЕСТОВЫЙ ПРОФИЛЬ", .049f, Color.white);
            _vrStatus = Prim.Text(panel, new Vector3(0,.246f,-.025f), "", .031f, new Color(.64f,.87f,.85f));

            int index = 0;
            DrawCommands((label, action) =>
            {
                float x = index % 2 == 0 ? -.237f : .237f;
                float y = .15f - index / 2 * .079f;
                Pressable.Create(label, panel, new Vector3(x,y,-.04f), new Color(.18f,.34f,.37f),
                    action, new Vector3(.446f,.07f,.03f), .029f);
                index++;
            });
            Pressable.Create("Закрыть", panel, new Vector3(0,-.254f,-.04f), new Color(.30f,.34f,.37f),
                CloseVrMenu, new Vector3(.34f,.068f,.03f), .031f);
            Prim.Text(panel, new Vector3(0,-.333f,-.025f), "Курок · выбрать     Левый стик (удержать) · закрыть", .023f, Color.white);
            Prim.OnTop(panel);
            DTime.Paused = true;
        }

        static void CloseVrMenu()
        {
            if (!VrMenuOpen) return;
            var panel = _vrPanel;
            _vrPanel = null;
            panel.gameObject.SetActive(false);
            Destroy(panel.gameObject);
            DTime.Paused = false;
        }

        void OnDestroy() => CloseVrMenu();
        float _next;
        string _audit = "";

        public void AttachTo(Transform cam)
        {
            if (!TestMode) return;
            var root = new GameObject("DebugOverlay").transform;
            root.SetParent(cam, false);
            root.localPosition = new Vector3(-0.3f, 0.2f, 1.0f); // по центру слева — не на месте HP/задачи/инструментов
            _bg = Prim.Quad("Bg", root, new Vector3(0.37f, -0.13f, 0.005f), new Vector2(0.76f, 0.29f), new Color(0, 0, 0, 0.8f));
            _bg.sortingOrder = 20; Prim.Hud(_bg); Prim.SetOverlayColor(_bg, new Color(0, 0, 0, 0.8f));
            _text = Prim.Text(root, Vector3.zero, "", 0.017f, new Color(0.7f, 1f, 0.7f), TextAnchor.UpperLeft);
            _text.GetComponent<MeshRenderer>().sortingOrder = 21;
        }

        static Rect PanelRect => new Rect(Mathf.Max(8, Screen.width - 446), 18,
            Mathf.Min(430, Screen.width - 16), Mathf.Min(404, Screen.height - 26));
        static Rect LauncherRect => new Rect(Mathf.Max(8, Screen.width - 195), 14, 176, 30);
        internal static Rect DesktopButtonRect(int index)
        {
            var p = PanelRect;
            var row = index / 2;
            var h = Mathf.Min(40f, (p.height - 106f) / 6f);
            return new Rect(p.x + 12 + (index % 2) * ((p.width - 30) * .5f + 6),
                p.y + 72 + row * h, (p.width - 30) * .5f, h - 4);
        }

        bool DesktopReady => TestMode && !ControlHints.XR && !TavernMerchantMenu.IsOpen && GameFlow.I?.Save != null && PlayerRig.I != null;
        internal static bool ClaimsDesktopClick
        {
            get
            {
                if (!TestMode || ControlHints.XR) return false;
                if (Visible) return true;
                if (PlayerRig.I == null || PlayerRig.I.MouseCaptured || Mouse.current == null) return false;
                var pos = Mouse.current.position.ReadValue();
                return LauncherRect.Contains(new Vector2(pos.x, Screen.height - pos.y));
            }
        }

        void SetDesktopVisible(bool value, bool launched = false)
        {
            if (Visible == value) return;
            if (value && (HudPanel.ModalOpen || DTime.Paused || Fader.I?.Busy == true)) return;
            var rig = PlayerRig.I;
            if (value) _captureAfterMenu = launched || (rig != null && rig.MouseCaptured);
            Visible = value;
            if (!value) _kitchenToolsPage = false;
            if (DesktopReady)
                rig.Capture(!value && _captureAfterMenu && Application.isFocused &&
                    !HudPanel.ModalOpen && !DTime.Paused);
            Debug.Log("[B Cheats UI] " + (value ? "open" : "close"));
        }

        void MenuKey(KeyCode key)
        {
            if (!Visible && Fader.I?.Busy == true)
            {
                // A transition owns this frame, but an intentional toggle should not be lost.
                _openDesktopMenuAfterFade = !_openDesktopMenuAfterFade;
                Debug.Log("[B Cheats key] " + key + ": " + (_openDesktopMenuAfterFade ? "open after fade" : "cancel deferred open"));
                return;
            }
            SetDesktopVisible(!Visible);
        }

        static KeyCode DesktopMenuGuiKey(KeyCode physical, char character)
        {
            if (physical == KeyCode.F1 || physical == KeyCode.M) return physical;
            return character == 'ь' || character == 'Ь' || character == 'm' || character == 'M'
                ? KeyCode.M : KeyCode.None;
        }

        void MenuGuiKeys(Event input, bool ordinary = false)
        {
            if (input.type != EventType.KeyDown && input.type != EventType.KeyUp) return;
            if (input.alt || input.control || input.command) return;
            var key = DesktopMenuGuiKey(input.keyCode, input.character);
            if (key == KeyCode.None || (ordinary && key != KeyCode.M)) return;
            bool down = input.type == EventType.KeyDown;
            var keyboard = Keyboard.current;
            if (key == KeyCode.M && input.keyCode != KeyCode.M)
            {
                // Russian text can arrive as an IMGUI character in addition to the physical M key.
                // Keep the text-only fallback, never reuse the physical edge as another toggle.
                bool cyrillic = input.character == 'ь' || input.character == 'Ь';
                var m = keyboard?.mKey;
                float now = Time.realtimeSinceStartup;
                if (down && cyrillic && (ordinary || _desktopOpened) &&
                    m?.isPressed != true && m?.wasPressedThisFrame != true && m?.wasReleasedThisFrame != true &&
                    now - _lastPhysicalM >= .20f && now - _lastCyrillicMenuText >= .20f)
                {
                    _lastCyrillicMenuText = now;
                    RouteDesktopMenuKey(key, ordinary);
                }
                input.Use();
                return;
            }

            bool f1 = key == KeyCode.F1;
            bool held = f1 ? _guiF1Held : _guiMHeld;
            if (f1) _guiF1Held = down; else _guiMHeld = down;
            if (key == KeyCode.M && down) _lastPhysicalM = Time.realtimeSinceStartup;
            if (down && !held && (ordinary || _desktopOpened)) RouteDesktopMenuKey(key, ordinary);
            input.Use();
        }

        void RouteDesktopMenuKey(KeyCode key, bool ordinary)
        {
#if UNITY_EDITOR_WIN
            if (ordinary) { OfferDesktopCheats(); return; }
#endif
            MenuKey(key);
        }

        static bool DesktopMenuModifierHeld =>
            DIn.Held(Key.LeftCtrl) || DIn.Held(Key.RightCtrl) ||
            DIn.Held(Key.LeftAlt) || DIn.Held(Key.RightAlt);

        void OnApplicationFocus(bool focused)
        {
            if (!focused)
            {
                _guiF1Held = _guiMHeld = false;
                _openDesktopMenuAfterFade = false;
            }
            else if (DesktopReady && Visible) PlayerRig.I.Capture(false);
        }

        void GiveAllTools()
        {
            if (!CanRun) return;
            Guide.DemoKit(false); // Hunting equipment and progression permissions.
            foreach (var t in new[] { ToolType.Knife, ToolType.Ladle })
                if (!PlayerRig.I.Has(t)) PlayerRig.I.GiveTool(t);
            Hints.Show("Все инструменты выданы", HintPri.Action);
        }

        bool CanDesktopButton(int i)
        {
            if (i == 9) return true; // Close must always respond.
            if (i == 8 && _kitchenToolsPage) return true; // Back.
            if (i == 8) return DungeonManager.I?.InDungeon == true && CanRun;
            if (i == 10) return !DungeonManager.I.InDungeon;
            return CanRun;
        }

        string DesktopLabel(int i)
        {
            if (_kitchenToolsPage)
            {
                if (i == 0) return GameFlow.StageTitle(1);
                if (i == 1) return GameFlow.StageTitle(2);
                if (i == 2) return GameFlow.StageTitle(3);
                if (i == 3) return "Выйти из предпросмотра";
                if (i == 8) return "Назад к читам";
                if (i == 9) return "Закрыть";
                return null;
            }
            switch (i)
            {
                case 0: return "+1000 монет";
                case 1: return "Все инструменты";
                case 2: return "Бессмертие: " + (Guide.God ? "ВКЛ" : "ВЫКЛ");
                case 3: return "Восстановить здоровье";
                case 4: case 5: case 6: case 7: return DungeonManager.FloorDisplayName(i - 3);
                case 8: return "В таверну";
                case 9: return "Закрыть";
                case 10: return "Проверка этапов кухни";
                default: return null;
            }
        }

        bool ButtonEnabled(int i)
        {
            if (_kitchenToolsPage && i < 4) return GameFlow.I.StageSwitchBlocker.Length == 0;
            return CanDesktopButton(i);
        }

        void RunDesktopButton(int i)
        {
            if (!DesktopReady || !ButtonEnabled(i)) return;
            Debug.Log("[B Cheats button] " + i + " " + DesktopLabel(i));
            if (i == 9) { SetDesktopVisible(false); return; }
            if (_kitchenToolsPage)
            {
                if (i == 8) _kitchenToolsPage = false;
                else if (i < 4) GameFlow.I.SelectTavernStage(i == 3 ? 0 : i + 1);
                return;
            }
            switch (i)
            {
                case 0: Wallet.Add(1000); Hints.Show("+1000 монет", HintPri.Action); break;
                case 1: GiveAllTools(); break;
                case 2: ToggleGod(); break;
                case 3: RestoreHealth(); break;
                case 4: case 5: case 6: case 7: SetDesktopVisible(false); VisitFloor(i - 3); break;
                case 8: SetDesktopVisible(false); ReturnToTavern(); break;
                case 10: _kitchenToolsPage = true; break;
            }
        }

        void OnGUI()
        {
            if(GameMenu.Blocking) return;
#if UNITY_EDITOR_WIN
            if (CanOfferDesktopCheats && GameViewHasFocus)
            {
                MenuGuiKeys(Event.current, ordinary: true);
                return;
            }
#endif
            if (!DesktopReady) return;
            MenuGuiKeys(Event.current);
            var old = GUI.color;
            var oldEnabled = GUI.enabled;
            var oldDepth = GUI.depth;
            GUI.depth = -100;
            try
            {
                if (!Visible)
                {
                    if (_desktopOpened && GUI.Button(LauncherRect, "Читы · M / Ь · F1") && !AutomaticQa)
                        SetDesktopVisible(true);
                    return;
                }
                var p = PanelRect;
                GUI.color = new Color(.07f,.12f,.17f,.97f);
                GUI.DrawTexture(p, Texture2D.whiteTexture);
                GUI.color = Color.white;
                GUI.Label(new Rect(p.x + 12, p.y + 7, p.width - 24, 24), "ТЕСТОВЫЙ ПРОФИЛЬ B · обычный прогресс не меняется");
                var dm = DungeonManager.I;
                var rig = PlayerRig.I;
                var status = dm != null && dm.InDungeon ? DungeonManager.FloorDisplayName(dm.Level) : "Таверна";
                GUI.Label(new Rect(p.x + 12, p.y + 33, p.width - 24, 24),
                    $"{status}. Монеты {Wallet.Coins}. Здоровье {rig.Health.HP:0}. Инструменты {rig.Tools.Count}/7");
                for (int i = 0; i <= 10; i++)
                {
                    var label = DesktopLabel(i);
                    if (label == null) continue;
                    GUI.enabled = oldEnabled && ButtonEnabled(i);
                    if (GUI.Button(DesktopButtonRect(i), label) && !AutomaticQa)
                    {
                        RunDesktopButton(i);
                        // Close/sub-page changes the control tree after this event.
                        return;
                    }
                }
                GUI.enabled = oldEnabled;
                GUI.Label(new Rect(p.x + 12, p.yMax - 28, p.width - 24, 23),
                    _kitchenToolsPage ? "Темп и правила кухни не изменены" : "M / Ь или F1 — меню · Esc освобождает курсор");
            }
            finally
            {
                GUI.depth = oldDepth;
                GUI.enabled = oldEnabled;
                GUI.color = old;
            }
        }

        void Update()
        {
            if(GameMenu.Blocking) return;
#if UNITY_EDITOR_WIN
            if (CanOfferDesktopCheats && GameViewHasFocus && !DesktopMenuModifierHeld &&
                Keyboard.current?.mKey.wasPressedThisFrame == true)
            {
                _lastPhysicalM = Time.realtimeSinceStartup;
                OfferDesktopCheats();
            }
#endif
            if (TestMode) PollVrMenu();
            if (!TestMode || ControlHints.XR)
            {
                Visible = false;
                if (_text != null) _text.gameObject.SetActive(false);
                if (_bg != null) _bg.enabled = false;
                return;
            }
            if (DesktopReady)
            {
                if (!_desktopOpened)
                {
                    SetDesktopVisible(true, launched: true);
                    _desktopOpened = Visible;
#if UNITY_EDITOR
                    if (AutomaticQa && _desktopOpened) StartCoroutine(CheatUiQa.Run(this));
#endif
                }
                else
                {
                    if (_openDesktopMenuAfterFade && Fader.I?.Busy != true)
                    {
                        _openDesktopMenuAfterFade = false;
                        if (!Visible) SetDesktopVisible(true);
                    }
#if UNITY_EDITOR
                    // Native desktop keys arrive through Game View IMGUI; injected keys are headless QA only.
                    if (AutomaticQa && DIn.Down(Key.F1)) MenuKey(KeyCode.F1);
                    else if (AutomaticQa && DIn.Down(Key.M) && !DesktopMenuModifierHeld)
                    {
                        _lastPhysicalM = Time.realtimeSinceStartup;
                        MenuKey(KeyCode.M);
                    }
#endif
                }

#if UNITY_EDITOR
                // Legacy headless QA uses virtual Input System devices which do not
                // generate native IMGUI pointer events. Never poll this path in play.
                if (AutomaticQa && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                {
                    var pos = Mouse.current.position.ReadValue();
                    var top = new Vector2(pos.x, Screen.height - pos.y);
                    if (!Visible && !PlayerRig.I.MouseCaptured && LauncherRect.Contains(top)) SetDesktopVisible(true);
                    else if (Visible)
                        for (int i = 0; i <= 10; i++)
                            if (DesktopLabel(i) != null && DesktopButtonRect(i).Contains(top))
                            { RunDesktopButton(i); break; }
                }
#endif
                if (Visible && PlayerRig.I.MouseCaptured) PlayerRig.I.Capture(false);
            }
            if (DIn.Down(Key.F2)) { _audit = MonsterRegistry.Audit(); Debug.Log("[Audit] " + _audit); Hints.Show(_audit, HintPri.Window, 5f); }
            if (DIn.Down(Key.F3) && GameFlow.I != null) GameFlow.I.EndDayNow();
            if (DIn.Down(Key.F4)) AddCoins();
            if (DIn.Down(Key.F7)) GiveKit();
            if (DIn.Down(Key.F8)) ToggleGod();
            if (DIn.Down(Key.F10))
            {
                var dungeon = DungeonManager.I;
                if (CanRun && dungeon != null)
                {
                    Guide.DemoKit(false);
                    VisitFloor(dungeon.InDungeon ? Mathf.Min(4, dungeon.Level + 1) : 1);
                }
            }
            if (DIn.Down(Key.F5)) { foreach (var id in Items.MonsterItems) Inventory.Fridge.Add(id, 3); Hints.Show("Отладка: ледник пополнен", HintPri.Action); }
            if (DIn.Down(Key.F6) && DungeonManager.I != null) DungeonManager.I.DebugSpawnInFront();
            if (DIn.Down(Key.F9) && GameFlow.I != null) GameFlow.I.NewGame();
            if (_text == null) return;
            _text.gameObject.SetActive(false);
            _bg.enabled = false;
            if (Time.unscaledTime < _next || !Visible) return;
            _next = Time.unscaledTime + 0.25f;
            var P = PlayerRig.I;
            var dm = DungeonManager.I;
            string bp = $"{Inventory.Backpack.Total}/{Inventory.Backpack.Capacity}";
            string hit = Time.time - Tool.LastHitTime < 5f ? Tool.LastHit.ToString() : "—";
            _text.text =
                $"[F1] ОТЛАДКА   FPS {1f / Mathf.Max(Time.smoothDeltaTime, 0.0001f):0}\n" +
                $"HP {(P != null ? P.Health.HP : 0):0}  Монеты {Wallet.Coins}  Рюкзак {bp}  Ледник {Inventory.Fridge.Total}\n" +
                $"Где: {(dm != null && dm.InDungeon ? DungeonManager.GetBiome(dm.Level).Name : "таверна")}\n" +
                $"Монстры: живых {MonsterRegistry.AliveCount}  кеш(словарь) {MonsterRegistry.CacheCount}  список этажа {(dm != null ? dm.LocalCount : 0)}\n" +
                $"Создано {MonsterRegistry.TotalSpawned}  удалено {MonsterRegistry.TotalRemoved}\n" +
                $"Кеш монстров: записей {MonsterCache.EntryCount}  коллайдеров {MonsterCache.ColliderCount}  очищено {MonsterCache.Released}  кулдаунов {Tool.CooldownEntries}\n" +
                $"Подписчики: PlayerDied {GameEvents.PlayerDiedSubscribers}  MonsterDied {GameEvents.MonsterDiedSubscribers}\n" +
                $"Продукты {Ingredient.All.Count}  миски {Bowl.All.Count}  гости {(GuestManager.I != null ? GuestManager.I.Guests.Count : 0)}\n" +
                $"Память (managed) {GC.GetTotalMemory(false) / 1048576f:0.0} МБ\n" +
                $"Удар: {hit}\n" +
                $"F2 аудит · F3 конец смены · F4 +200 · F5 ледник · F6 монстр · F9 сброс\n{_audit}";
        }
    }
}
