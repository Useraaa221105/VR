using UnityEngine;

namespace Podz
{
    /// <summary>Запускает мировые системы и подключает сохранённые игровые ресурсы.</summary>
    [DefaultExecutionOrder(-1000)]
    public class GameBootstrap : MonoBehaviour
    {
        [SerializeField] Transform tavernArchitecture;
        [SerializeField] SavedDungeonAssets savedWorld;
        [SerializeField] SavedMonsterPrefabs savedMonsters = new SavedMonsterPrefabs();
        [SerializeField] GameObject xrSimulatorPrefab;

        void WarnIfReferencesAreMissing()
        {
            var missing = new System.Collections.Generic.List<string>();
            if (tavernArchitecture == null) missing.Add(nameof(tavernArchitecture));
            if (savedWorld == null) missing.Add(nameof(savedWorld));

            foreach (MonsterKind kind in System.Enum.GetValues(typeof(MonsterKind)))
            {
                if (savedMonsters?.Get(kind) == null)
                    missing.Add($"{nameof(savedMonsters)}.{kind}");
            }

            if (missing.Count > 0)
                Debug.LogWarning($"[GameBootstrap] {gameObject.scene.name}: отсутствуют или непригодны обязательные ссылки ({string.Join(", ", missing)}). Возможна загрузка резервных объектов.", this);
        }

        void Awake()
        {
#if UNITY_EDITOR
            if (!SaveSystem.AllowEditorVrLabPlay()) { enabled = false; return; }
#endif
            WarnIfReferencesAreMissing();
            GameMenu.BeginScene();
            DTime.Paused = false;
            Application.targetFrameRate = 90;
            QualitySettings.vSyncCount = 0;
            SavedDungeonAssets.Active = savedWorld;
            Recipes.ApplyTuning(savedWorld?.RecipeParameters);
            var kitchen = Kitchen.Create(tavernArchitecture);
            ApprovedToolDisplays.Apply(kitchen);
            var rig = PlayerRig.Create(kitchen.Spawn, 0f);
            var hints = new GameObject("Hints").AddComponent<Hints>();
            Hints.I = hints;
            hints.AttachTo(rig.Cam.transform);
            var banner = new GameObject("Banner").AddComponent<Banner>();
            Banner.I = banner;
            banner.AttachTo(rig.Cam.transform);
            var fader = new GameObject("Fader").AddComponent<Fader>();
            Fader.I = fader;
            fader.AttachTo(rig.Cam.transform);
            var systems = new GameObject("Systems");
            var gameMenu=systems.AddComponent<GameMenu>();
#if UNITY_EDITOR || DEBUG
            if (DebugOverlay.TestMode) systems.AddComponent<VrMotionDiagnostics>();
#endif
            systems.AddComponent<Sfx>(); // звуки, сгенерированные кодом
            systems.AddComponent<DungeonManager>().SavedMonsters = savedMonsters;
            systems.AddComponent<GuestManager>();
            systems.AddComponent<GameFlow>();
            systems.AddComponent<DebugOverlay>().AttachTo(rig.Cam.transform);
            Guide.Create(rig.Cam.transform);
            HuntCoach.Create(rig.Cam.transform); // пункт 3: шаги охоты крупно по центру + контур цели
            KitchenCoach.Create(rig.Cam.transform); // баг-лист, пункт 6: тренер на кухне
            new GameObject("HintsToggle").AddComponent<HintsToggle>().AttachTo(rig.Cam.transform);
            BackpackView.Create(rig); // представление прежнего Inventory.Backpack
            HudPanel.Create(rig.Cam.transform); // слева сверху: HP, монеты, место
            Hotbar.Create(rig.Cam.transform); // справа сверху: инструменты
            new GameObject("ClickToPlay").AddComponent<ClickToPlay>().AttachTo(rig.Cam.transform); // «Щёлкни по игре, чтобы управлять»
            WorldLighting.Apply(WorldLighting.Tavern);
            GameFlow.I.Init();
            GuestManager.I.Init();
            gameMenu.AfterBootstrap();
#if UNITY_EDITOR || UNITY_STANDALONE_WIN
            // Only the explicitly selected simulator mode creates virtual XR devices.
            if (XRIn.Mode == XRIn.LaunchMode.Simulator)
            {
                var sim = xrSimulatorPrefab;
#if UNITY_EDITOR
                if (sim == null)
                    sim = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Samples/XR Interaction Toolkit/3.0.11/XR Device Simulator/XR Device Simulator.prefab");
#endif
                if (sim != null) Instantiate(sim).name = "XR Device Simulator";
                else Debug.LogError("[Podz XR] XR Device Simulator sample prefab is missing.");
            }
#endif
        }

        float _nextDiagnostic;

        System.Collections.IEnumerator Start() => XRIn.StartLink();

        void OnDestroy() { XRIn.StopLink(); }

        void Update()
        {
            DTime.Tick();
            if (!XRIn.Diagnostics || Time.unscaledTime < _nextDiagnostic) return;
            _nextDiagnostic = Time.unscaledTime + 5f;
            float fps = 1f / Mathf.Max(0.0001f, Time.unscaledDeltaTime);
            Debug.Log($"[Podz XR] {XRIn.DiagnosticStatus()} FPS(inst)={fps:F0}");
        }
    }
}
