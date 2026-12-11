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
        static Transform _vrPanel;
        public static bool VrMenuOpen => _vrPanel != null;
        public static bool AllowsPress(Pressable button) => !VrMenuOpen || button.transform.IsChildOf(_vrPanel);

        TextMesh _vrStatus;
        float _stickHeld;
        bool _stickConsumed;
        Vector2 _desktopScroll;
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
            if (UnityEditor.SessionState.GetBool(EditorKey, false)) return true;
#endif
            return Array.Exists(Environment.GetCommandLineArgs(), arg => arg == LaunchFlag);
#endif
        }

#if UNITY_EDITOR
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
            button("Восстановить HP", RestoreHealth);
            button("Этаж 1", () => VisitFloor(1));
            button("Этаж 2", () => VisitFloor(2));
            button("Этаж 3", () => VisitFloor(3));
            button("Этаж 4", () => VisitFloor(4));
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

        // Кнопки в существующей F1-панели разработки: только проверка таверны, не порталы этажей.
        void OnGUI()
        {
            if (!ControlHints.DeveloperKeys || ControlHints.XR || !Visible || GameFlow.I == null || GameFlow.I.Save == null) return;
            var gf = GameFlow.I;
            if (PlayerRig.I != null && !PlayerRig.I.IsXR) PlayerRig.I.Capture(false);
            float width = Mathf.Min(420f, Screen.width - 20f);
            GUILayout.BeginArea(new Rect(Mathf.Max(10f, Screen.width - width - 10f), 20f, width, Mathf.Max(200f, Screen.height - 40f)), GUI.skin.box);
            _desktopScroll = GUILayout.BeginScrollView(_desktopScroll);
            GUILayout.Label($"ТЕСТОВЫЙ ПРОФИЛЬ · бессмертие {(Guide.God ? "вкл" : "выкл")} · F1 закрыть");
            bool commandsEnabled = GUI.enabled;
            GUI.enabled = commandsEnabled && CanRun && !HudPanel.ModalOpen;
            DrawCommands((label, action) => { if (GUILayout.Button(label)) action(); });
            GUI.enabled = commandsEnabled;
            GUILayout.Space(8);
            GUILayout.Label("ПРОВЕРКА ЭТАПОВ ТАВЕРНЫ");
            GUILayout.Label("Сейчас: " + GameFlow.StageTitle(gf.TavernStage));
            GUILayout.Label(gf.TavernPreview ? "Временный режим — обычное сохранение отключено" : "Обычная игра — этап определяется покупками");
            GUILayout.Label(gf.PreviewStatus);
            GUILayout.Label("Смена:300с; цели120/350/700; рецепты2/4/6. Поздние VIP/Король только при обычном условии дракона.");
            string blocker = gf.StageSwitchBlocker;
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && blocker.Length == 0;
            for (int stage = 1; stage <= 3; stage++)
                if (GUILayout.Button(GameFlow.StageTitle(stage), GUILayout.Height(34f))) gf.SelectTavernStage(stage);
            if (GUILayout.Button("Вернуться к обычной игре", GUILayout.Height(34f))) gf.SelectTavernStage(0);
            GUI.enabled = enabled;
            if (blocker.Length > 0) GUILayout.Label("Недоступно: " + blocker);
            GUILayout.Label("Без выдачи денег, продуктов и инструментов. Покупки и охота — в обычной игре; перед проверкой заготовь запасы и приобрети нужную утварь.");
            GUILayout.Label("Результаты/расход запасов временные: при возврате восстанавливаются исходные деньги/ледник. Котлы, миски и продукты сначала убери обычными действиями.");
            GUILayout.Label("1: шахтёры/эльфы. 2:+рыцари; компании отсутствуют. 3:+критики; VIP-подача и напитки не готовы. Выбор НЕ подтверждает готовность этапа.");
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void Update()
        {
            if (TestMode) PollVrMenu();
            if (!TestMode || ControlHints.XR)
            {
                Visible = false;
                if (_text != null) _text.gameObject.SetActive(false);
                if (_bg != null) _bg.enabled = false;
                return;
            }
            if (DIn.Down(Key.F1))
            {
                Visible = !Visible;
                if (PlayerRig.I != null && !PlayerRig.I.IsXR) PlayerRig.I.Capture(!Visible);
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
            _text.gameObject.SetActive(Visible);
            _bg.enabled = Visible;
            if (!Visible || Time.unscaledTime < _next) return;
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
