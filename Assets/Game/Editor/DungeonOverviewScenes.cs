using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Podz.EditorTools
{
    // Linked edit-mode views, not levels loaded by Main. No prefab is unpacked or saved here.
    public static class DungeonOverviewScenes
    {
        public const string Folder = "Assets/Game/Scenes/DungeonOverview";
        const string Main = "Assets/Game/Scenes/Main.unity";
        const string Assets = "Assets/Game/Dungeon/Locations/Resources/";
        const string Menu = "Podz/Редактирование игры/Обзор этажей/";
        const int FortressSeed = 14122026;
        const int FortressRooms = 8;
        const string DomainLabel = "Подземелье";
        const string ShellsName = "03 · Игровые блоки и точки появления";
        const string LookoutName = "Обзорная камера";
        const string AccessName = "05 · Порталы, двери, лестницы и колодец";
        const string OldAccessName = "05 · Порталы, двери и колодец";
        const string StairAnchor = "Привязка лестницы";
        const string OldStairAnchor = "Привязка лестницы · ступени строятся в Main";
        const string StairAsset = Assets + "Locations/StairVisuals/StairVisuals.prefab";
        const string PlanMenu = Menu + "План без дальнего фона";
        static readonly string[] FloorNames = { "Верхние пещеры", "Заросшие руины", "Крепость", "Логово дракона" };
        static string ScenePath(int floor) => $"{Folder}/Floor_{floor:00}_Overview.unity";
        static string FloorAsset(string family, int floor) => $"{Assets}Locations/{family}/Floor_{floor:00}/Floor_{floor:00}.prefab";

        [MenuItem(Menu + "01 Верхние пещеры")] static void Open1() => Open(1);
        [MenuItem(Menu + "02 Заросшие руины")] static void Open2() => Open(2);
        [MenuItem(Menu + "03 Крепость")] static void Open3() => Open(3);
        [MenuItem(Menu + "04 Логово дракона")] static void Open4() => Open(4);
        [MenuItem(Menu + "Открыть исходный префаб выделенного")] static void OpenSource()
        {
            var selected = Selection.activeGameObject;
            var path = selected == null ? null : PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(selected);
            if (string.IsNullOrEmpty(path))
            {
                Debug.LogWarning("[Обзор этажей] Выберите объект внутри экземпляра префаба, не папку сцены.");
                return;
            }
            PrefabStageUtility.OpenPrefab(path);
        }

        [MenuItem(PlanMenu)]
        static void TogglePlan()
        {
            RequireEdit();
            var scene = SceneManager.GetActiveScene();
            int floor = OverviewFloor(scene);
            if (floor == 0) return;
            var key = PlanStateKey(scene);
            var hidden = EditorPrefs.GetString(key, "");
            if (hidden.Length != 0)
            {
                ShowPlan(scene, hidden);
                EditorPrefs.DeleteKey(key);
            }
            else
            {
                var next = PlanObjects(scene, floor).Where(o => !SceneVisibilityManager.instance.IsHidden(o));
                HidePlan(scene, next, key);
                var root = scene.GetRootGameObjects().Single(o => o.name.StartsWith(DomainLabel, StringComparison.Ordinal));
                var view = SceneView.lastActiveSceneView;
                if (view != null)
                {
                    var bounds = PlanBounds(root, floor);
                    view.LookAt(bounds.center, Quaternion.Euler(84f, 0, 0),
                        Mathf.Max(bounds.extents.x, bounds.extents.z) + 5f, true);
                }
            }
            SceneView.RepaintAll();
        }

        [MenuItem(PlanMenu, true)]
        static bool CanTogglePlan()
        {
            var scene = SceneManager.GetActiveScene();
            bool valid = !EditorApplication.isPlayingOrWillChangePlaymode &&
                PrefabStageUtility.GetCurrentPrefabStage() == null && OverviewFloor(scene) != 0;
            UnityEditor.Menu.SetChecked(PlanMenu, valid && EditorPrefs.HasKey(PlanStateKey(scene)));
            return valid;
        }

        [MenuItem(Menu + "Создать отсутствующие сцены")] public static void BuildAll() => Debug.Log(BuildMissing());
        [MenuItem(Menu + "Проверить ссылки всех четырёх сцен")] public static void CheckAll() => Debug.Log(Verify());
        [MenuItem(Menu + "Подключить сохранённые лестницы к существующим сценам")]
        public static void LinkStairsMenu() => Debug.Log(LinkMissingStairs());

        static void Open(int floor)
        {
            RequireEdit();
            var path = ScenePath(floor);
            if (!File.Exists(path)) BuildMissing();
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(path);
            var camera = scene.GetRootGameObjects().Single(o => o.name == LookoutName).GetComponent<Camera>();
            var shell = scene.GetRootGameObjects().Single(o => o.name.StartsWith(DomainLabel, StringComparison.Ordinal))
                .transform.Find(ShellsName);
            var view = SceneView.lastActiveSceneView;
            if (view != null)
            {
                var positions = new Bounds(shell.GetChild(0).position, Vector3.zero);
                foreach (Transform room in shell) positions.Encapsulate(room.position);
                view.LookAt(positions.center, camera.transform.rotation, camera.orthographicSize, true);
            }
        }

        public static string BuildMissing()
        {
            RequireEdit();
            var registry = RequireRegistry();
            var previous = SceneManager.GetActiveScene();
            var result = new List<string>();
            DungeonPrefabCatalogEditor.Folder(Folder);
            foreach (int floor in new[] { 1, 2, 3, 4 })
            {
                string path = ScenePath(floor);
                if (File.Exists(path))
                {
                    result.Add($"F{floor} сохранена, без перезаписи");
                    continue;
                }
                // Scope all objects, settings and serialization to the new scene only.
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                try
                {
                    var assembly = new AssemblyView(scene, floor);
                    assembly.Build(registry);
                    var report = Inspect(scene, floor);
                    if (!EditorSceneManager.SaveScene(scene, path)) throw new IOException("Не удалось сохранить " + path);
                    // An unsaved additive Editor scene cannot always become active (e.g. headless Unity).
                    // Nothing above depends on the active scene. Apply render settings only to this saved scene.
                    if (SceneManager.GetActiveScene() != scene) SceneManager.SetActiveScene(scene);
                    if (SceneManager.GetActiveScene() == scene)
                    {
                        assembly.ApplyAmbient();
                        if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Не удалось сохранить свет обзора: " + path);
                    }
                    else Debug.LogWarning("[DungeonOverview] Камера и лампы сохранены; не удалось настроить окружающий свет " + path);
                    result.Add(report);
                }
                finally
                {
                    if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
            return "[DungeonOverview] " + string.Join("; ", result);
        }

        public static string Verify()
        {
            RequireEdit();
            var previous = SceneManager.GetActiveScene();
            var result = new List<string>();
            foreach (int floor in new[] { 1, 2, 3, 4 })
            {
                var path = ScenePath(floor);
                var scene = SceneManager.GetSceneByPath(path);
                bool openForAudit = !scene.IsValid() || !scene.isLoaded;
                if (openForAudit) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                try { result.Add(Inspect(scene, floor)); }
                finally
                {
                    if (previous.IsValid() && previous.isLoaded && SceneManager.GetActiveScene() != previous)
                        SceneManager.SetActiveScene(previous);
                    if (openForAudit) EditorSceneManager.CloseScene(scene, true);
                }
            }
            return "[DungeonOverview] verified Edit Mode: " + string.Join("; ", result);
        }

        public static string LinkMissingStairs()
        {
            RequireEdit();
            var library = Load(StairAsset);
            var previous = SceneManager.GetActiveScene();
            var updated = new List<int>();
            for (int floor = 1; floor <= 3; floor++)
            {
                var path = ScenePath(floor);
                var scene = SceneManager.GetSceneByPath(path);
                bool openForEdit = !scene.IsValid() || !scene.isLoaded;
                if (openForEdit) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                try
                {
                    var root = scene.GetRootGameObjects().Single(o => o.name.StartsWith(DomainLabel, StringComparison.Ordinal));
                    var access = root.transform.Find(AccessName) ?? root.transform.Find(OldAccessName);
                    if (access == null) throw new InvalidOperationException("В обзоре нет группы переходов: " + path);
                    var anchor = access.Find(StairAnchor) ?? access.Find(OldStairAnchor);
                    if (anchor == null) throw new InvalidOperationException("В обзоре нет привязки лестницы: " + path);
                    if (anchor.GetComponentInChildren<DungeonStairVisuals>(true) != null) continue;
                    if (anchor.childCount != 0 || scene.isDirty)
                        throw new InvalidOperationException("Обзор с ручными изменениями не изменён: " + path);
                    var door = access.Find($"Дверь на −{floor + 1}");
                    if (door == null || door.GetComponentInChildren<TransitionDoor>(true) == null)
                        throw new InvalidOperationException("В обзоре нет нижней двери: " + path);
                    MountStairs(scene, anchor, door.localRotation, floor, library);
                    anchor.name = StairAnchor;
                    access.name = AccessName;
                    Inspect(scene, floor);
                    if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Не удалось сохранить ссылку лестницы: " + path);
                    updated.Add(floor);
                }
                finally
                {
                    if (previous.IsValid() && previous.isLoaded && SceneManager.GetActiveScene() != previous)
                        SceneManager.SetActiveScene(previous);
                    if (openForEdit) EditorSceneManager.CloseScene(scene, true);
                }
            }
            return $"[DungeonOverview] добавлены связи лестниц: {updated.Count}; этажи [{string.Join(", ", updated)}]";
        }

        static void MountStairs(Scene scene, Transform anchor, Quaternion yaw, int floor, GameObject library)
        {
            var prefab = library.GetComponent<DungeonStairVisuals>();
            if (prefab == null || prefab.ForFloor(floor) == null)
                throw new InvalidOperationException("Нет сохранённого варианта ступеней −" + floor);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(library, scene);
            try
            {
                instance.transform.SetParent(anchor, false);
                instance.transform.SetLocalPositionAndRotation(Vector3.zero, yaw);
                var variants = instance.GetComponent<DungeonStairVisuals>();
                foreach (int variant in new[] { 1, 2, 3 })
                {
                    var node = variants.ForFloor(variant);
                    if (node == null) continue;
                    bool active = floor == variant;
                    if (node.gameObject.activeSelf != active)
                    {
                        node.gameObject.SetActive(active);
                        PrefabUtility.RecordPrefabInstancePropertyModifications(node.gameObject);
                    }
                    if (!active) continue;
                    node.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(node);
                }
                PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);
            }
            catch
            {
                UnityEngine.Object.DestroyImmediate(instance);
                throw;
            }
        }

        static int OverviewFloor(Scene scene)
        {
            for (int floor = 1; floor <= 4; floor++)
                if (scene.path == ScenePath(floor)) return floor;
            return 0;
        }

        static string PlanStateKey(Scene scene) => "Podz.OverviewHidden.v1." +
            Hash128.Compute(Application.dataPath + "|" + scene.path);

        internal static Bounds PlanBounds(GameObject root, int floor)
        {
            if (floor == 4) return new Bounds(root.transform.TransformPoint(new Vector3(0, 0, -3)),
                new Vector3(36, 0, 43)); // Include the connected entrance.
            var shell = root.transform.Find(ShellsName);
            var result = new Bounds(shell.GetChild(0).position, Vector3.zero);
            foreach (Transform t in shell)
            {
                Vector3 size = t.TryGetComponent<DungeonBlock>(out var block) ? block.Footprint.size :
                    t.TryGetComponent<FortressGeometryBlock>(out var room) ? new Vector3(room.RoomSize.x, 0, room.RoomSize.y) : Vector3.zero;
                result.Encapsulate(new Bounds(t.position, Ground(size)));
            }
            return result;
        }

        static GameObject[] PlanObjects(Scene scene, int floor)
        {
            var root = scene.GetRootGameObjects().Single(o => o.name.StartsWith(DomainLabel, StringComparison.Ordinal));
            var inner = PlanBounds(root, floor);
            inner.Expand(new Vector3(6, 0, 6));
            var panorama = root.GetComponentInChildren<FortressPanorama>();
            return root.GetComponentsInChildren<MeshRenderer>().Where(r =>
            {
                if (!r.enabled) return false;
                if (panorama != null && r.transform.IsChildOf(panorama.transform)) return true;
                var b = r.bounds;
                bool overhead = b.min.y - root.transform.position.y > (floor == 3 ? 4.35f : 3.25f);
                if (overhead) return true;
                bool distant = b.min.x > inner.max.x || b.max.x < inner.min.x ||
                    b.min.z > inner.max.z || b.max.z < inner.min.z;
                // Never hide nearby foreground/corridor chunks merely because their group is called Background.
                return distant && !r.name.StartsWith("Water", StringComparison.Ordinal);
            }).Select(r => r.gameObject).Distinct().ToArray();
        }

        static void HidePlan(Scene scene, IEnumerable<GameObject> objects, string key)
        {
            var assetId = AssetDatabase.AssetPathToGUID(scene.path);
            var pairs = objects.Select(o => (item: o, id: GlobalObjectId.GetGlobalObjectIdSlow(o)))
                .Where(p => p.id.targetObjectId != 0 && p.id.assetGUID.ToString() == assetId).ToArray();
            if (pairs.Length == 0) return;
            // Store only newly hidden items so restoration never reveals something the user previously hid.
            EditorPrefs.SetString(key, string.Join("\n", pairs.Select(p => p.id.ToString())));
            SceneVisibilityManager.instance.Hide(pairs.Select(p => p.item).ToArray(), false);
        }

        static void ShowPlan(Scene scene, string data)
        {
            var selected = new List<GameObject>();
            foreach (string entry in data.Split('\n'))
                if (GlobalObjectId.TryParse(entry, out var id) &&
                    GlobalObjectId.GlobalObjectIdentifierToObjectSlow(id) is GameObject go && go.scene == scene)
                    selected.Add(go);
            if (selected.Count != 0) SceneVisibilityManager.instance.Show(selected.ToArray(), false);
        }

        public static string VerifyPlanVisibility()
        {
            RequireEdit();
            var prior = SceneManager.GetActiveScene();
            var log = new List<string>();
            foreach (int floor in new[] { 1, 2, 3, 4 })
            {
                var scene = SceneManager.GetSceneByPath(ScenePath(floor));
                bool opened = !scene.IsValid() || !scene.isLoaded;
                if (opened) scene = EditorSceneManager.OpenScene(ScenePath(floor), OpenSceneMode.Additive);
                var state = SceneVisibilityManager.instance;
                string auditKey = PlanStateKey(scene) + ".Audit";
                GameObject manuallyHidden = null;
                var outside = Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt)
                    .Where(s => s != scene && s.isLoaded).SelectMany(s => s.GetRootGameObjects())
                    .ToDictionary(o => o, o => state.IsHidden(o));
                bool wasDirty = scene.isDirty;
                try
                {
                    var targets = PlanObjects(scene, floor).Where(g => !state.IsHidden(g)).ToArray();
                    if (targets.Length < 2) throw new InvalidOperationException($"Нет достаточной выборки плана −{floor}.");
                    manuallyHidden = targets[0];
                    state.Hide(manuallyHidden, false);
                    HidePlan(scene, targets.Skip(1), auditKey);
                    if (targets.Any(o => !state.IsHidden(o))) throw new InvalidOperationException("План не скрывает внекадровый декор.");
                    ShowPlan(scene, EditorPrefs.GetString(auditKey, ""));
                    if (!state.IsHidden(manuallyHidden) || targets.Skip(1).Any(o => state.IsHidden(o)))
                        throw new InvalidOperationException("План восстановил не ту видимость.");
                    if (scene.isDirty != wasDirty || outside.Any(x => state.IsHidden(x.Key) != x.Value))
                        throw new InvalidOperationException("Обзор изменил состояние другой сцены либо пометил сохранённую сцену изменённой.");
                    log.Add($"F{floor} hidden/restored={targets.Length - 1}; previous hidden preserved; scene clean");
                }
                finally
                {
                    ShowPlan(scene, EditorPrefs.GetString(auditKey, ""));
                    EditorPrefs.DeleteKey(auditKey);
                    if (manuallyHidden != null) state.Show(manuallyHidden, false);
                    if (prior.IsValid() && prior.isLoaded) SceneManager.SetActiveScene(prior);
                    if (opened) EditorSceneManager.CloseScene(scene, true);
                }
            }
            return "[DungeonOverview] visibility in Edit Mode: " + string.Join("; ", log);
        }

        static void RequireEdit()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new InvalidOperationException("Выйдите из Play и Prefab Mode. Сцены открываются в главном редакторе.");
        }

        static SavedDungeonAssets RequireRegistry()
        {
            var registries = AssetDatabase.GetDependencies(Main, false)
                .Select(AssetDatabase.LoadAssetAtPath<SavedDungeonAssets>).Where(a => a != null).ToArray();
            if (registries.Length != 1) throw new InvalidOperationException("Не найден единственный каталог Dungeon, подключённый в Main.");
            return registries[0];
        }

        static GameObject Load(string path) => AssetDatabase.LoadAssetAtPath<GameObject>(path) ??
            throw new IOException("Нет игрового префаба: " + path);

        static Vector3 Ground(Vector3 p) => new Vector3(p.x, 0, p.z);

        sealed class AssemblyView
        {
            readonly Scene scene;
            readonly int floor;
            readonly DungeonSourcePlan plan;
            readonly Bounds bounds;
            readonly Transform root, surfaces, art, shells, lights, entry;
            readonly Dictionary<string, Transform> runtimeNames = new();
            Vector3 hall;
            DungeonLightingProfile lighting;

            internal AssemblyView(Scene scene, int floor)
            {
                this.scene = scene;
                this.floor = floor;
                plan = DungeonSourcePlan.Read(floor, FortressSeed, floor == 3 ? FortressRooms : 0);
                bounds = plan.Rooms.Aggregate(new Bounds(Ground(plan.Rooms[0].center), Ground(plan.Rooms[0].size)),
                    (box, next) => { box.Encapsulate(new Bounds(Ground(next.center), Ground(next.size))); return box; });
                string seed = floor == 3 ? $" · образец seed {FortressSeed}" : "";
                root = Group(null, $"{DomainLabel} −{floor} · {FloorNames[floor - 1]}{seed}");
                root.position = DungeonManager.Origin; // Matches the world-space coordinates baked into the atlas material.
                surfaces = Group(root, "01 · Рельеф, вода и дальний план");
                art = Group(root, "02 · Отдельные модели декора");
                shells = Group(root, ShellsName);
                lights = Group(root, "04 · Светильники из игрового профиля");
                entry = Group(root, AccessName);
                hall = floor switch { 2 => Room(6), 3 => Room(plan.RoomTypes.IndexOf(3)), 4 => new Vector3(0, 0, 9), _ => bounds.center };
            }

            Transform Group(Transform parent, string name)
            {
                var go = new GameObject(name);
                if (parent != null) go.transform.SetParent(parent, false);
                else if (go.scene != scene) SceneManager.MoveGameObjectToScene(go, scene);
                return go.transform;
            }

            GameObject Place(GameObject prefab, Transform parent, Vector3 pos, Quaternion rotation, string label = null)
            {
                if (prefab == null || !PrefabUtility.IsPartOfPrefabAsset(prefab))
                    throw new InvalidOperationException("Пустая ссылка на рабочий префаб: " + label);
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                instance.transform.SetParent(parent, false);
                instance.transform.SetLocalPositionAndRotation(pos, rotation);
                PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);
                if (label != null && instance.name != label)
                {
                    instance.name = label;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(instance);
                }
                return instance;
            }

            Vector3 Room(int i) => Ground(plan.Rooms[i].center);

            internal void Build(SavedDungeonAssets registry)
            {
                if (floor == 3) BuildFortress(registry);
                else BuildFixed(registry);
                BuildAccess(registry);
                var camera = Group(null, LookoutName).gameObject.AddComponent<Camera>();
                camera.orthographic = true;
                camera.orthographicSize = Mathf.Max(22, Mathf.Max(bounds.size.x * .6f, bounds.size.z * .56f));
                camera.transform.SetPositionAndRotation(root.TransformPoint(bounds.center + new Vector3(0, 75, -50)),
                    Quaternion.LookRotation(new Vector3(0, -75, 50), Vector3.up));
                camera.nearClipPlane = .15f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                lighting = AssetDatabase.LoadAssetAtPath<DungeonLightingProfile>($"{Assets}{DungeonLightingProfile.Key(floor)}.asset");
                if (lighting == null) throw new InvalidOperationException("Нет профиля света для −" + floor);
                camera.farClipPlane = Mathf.Max(200, lighting.FarClip);
                camera.backgroundColor = lighting.Environment.Background;
                Lamp(lighting.AccentLights, floor is 1 or 4 ? Vector3.zero : hall);
                if (floor == 2) Lamp(lighting.RuinsColumnLights, Room(4));
                for (int i = 0; i < plan.Rooms.Count; i++)
                {
                    if (floor == 4) break; // Main has no FloorLayout on the arena.
                    var preset = lighting.Rooms?.FirstOrDefault(p => p != null && p.Type == plan.RoomTypes[i]);
                    if (preset != null) Lamp(preset.ExtraLights, Room(i));
                }
            }

            internal void ApplyAmbient()
            {
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = lighting.Environment.Ambient;
                RenderSettings.skybox = null;
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fog = lighting.FogEnabled;
                RenderSettings.fogColor = lighting.Environment.Fog;
                RenderSettings.fogStartDistance = lighting.Environment.FogStart;
                RenderSettings.fogEndDistance = lighting.Environment.FogEnd;
            }

            void Lamp(GameObject prefab, Vector3 offset)
            {
                if (prefab != null)
                    Place(prefab, lights, offset + prefab.transform.localPosition, prefab.transform.localRotation);
            }

            void BuildFixed(SavedDungeonAssets a)
            {
                var catalog = floor == 1 ? a.Caves : floor == 2 ? a.Ruins : a.Lair;
                if (catalog == null || catalog.Floor != floor) throw new InvalidOperationException($"Нет каталога −{floor}");
                if (floor == 4) AddBlock(catalog.Blocks.Single(), Vector3.zero, Quaternion.identity, "Арена дракона");
                else
                {
                    var names = floor == 1 ? UpperCaves.Names : OvergrownRuins.Names;
                    for (int i = 0; i < plan.Rooms.Count; i++)
                        AddBlock(FindBlock(plan.Key(false, i)), Room(i), Quaternion.identity, $"{i + 1:00} · {names[i]}");
                    for (int i = 0; i < plan.Edges.Count; i++)
                    {
                        var edge = plan.Edges[i];
                        AddBlock(FindBlock(plan.Key(true, i)), plan.PassageCenter(i),
                            Quaternion.LookRotation(Room(edge.y) - Room(edge.x)), $"Проход {edge.x + 1:00}↔{edge.y + 1:00}");
                    }
                }
                var surface = Place(Load(FloorAsset("FloorSurfaces", floor)), surfaces, Vector3.zero, Quaternion.identity);
                var data = surface.GetComponent<AuthoredFloorSurfaces>();
                foreach (string path in data.ReplacedRenderers)
                {
                    var parts = path.Split('/');
                    if (parts.Length > 1 && parts[1] == "AstaScenicVista:0") continue;
                    string first = Uri.UnescapeDataString(parts[0]);
                    int split = first.LastIndexOf(':');
                    string name = first.Substring(0, split);
                    // Generated old overlays do not exist in this scene. Only resolve paths on linked blocks.
                    if (!runtimeNames.TryGetValue(name, out var target)) continue;
                    for (int i = 1; i < parts.Length && target != null; i++)
                    {
                        string part = parts[i];
                        int separator = part.LastIndexOf(':');
                        int ordinal = int.Parse(part.Substring(separator + 1));
                        string childName = Uri.UnescapeDataString(part.Substring(0, separator));
                        target = target.Cast<Transform>().Where(t => t.name == childName).Skip(ordinal).FirstOrDefault();
                    }
                    if (target == null || !target.TryGetComponent<Renderer>(out var renderer))
                        throw new InvalidOperationException($"Префаб −{floor} и маска рельефа расходятся: {path}");
                    Hide(renderer);
                }
                Place(Load(FloorAsset("AtlasProps", floor)), art, Vector3.zero, Quaternion.identity);
                GameObject FindBlock(string key) => catalog.Blocks.Single(o => o != null &&
                    o.TryGetComponent<DungeonBlock>(out var block) && block.SourceKey == key);
                void AddBlock(GameObject prefab, Vector3 pos, Quaternion yaw, string label)
                {
                    var instance = Place(prefab, shells, pos, yaw, label);
                    runtimeNames.Add(prefab.name + "(Clone)", instance.transform);
                }
            }

            void BuildFortress(SavedDungeonAssets a)
            {
                for (int i = 0; i < plan.Rooms.Count; i++)
                {
                    var size = plan.Rooms[i].size;
                    int type = plan.RoomTypes[i];
                    int openings = 0;
                    foreach (var dir in plan.Exits(i)) openings |= dir.z > .5f ? 1 : dir.x > .5f ? 2 : dir.z < -.5f ? 4 : 8;
                    var geometry = a.FortressRooms.Single(r => r != null && r.RoomSize == new Vector2(size.x, size.z) && r.Openings == openings);
                    string label = $"{i + 1:00} · {RoomTypes.Names[3][type]}";
                    var shell = Place(geometry.gameObject, shells, Room(i), Quaternion.identity, label);
                    Disable(shell.transform.Find("Pillar"));
                    Disable(shell.transform.Find("StonePillarBase"));
                    foreach (var r in shell.GetComponentsInChildren<MeshRenderer>())
                        if (r.name is "Wall" or "Lintel" or "VaultStone" or "Ceiling" or "StoneVaultRib") Hide(r);
                    string key = FortressRoomVisual.Id((int)size.x, (int)size.z, type);
                    var visual = Place(Load($"{FortressRoomAuthoring.Folder}/{key}/{key}.prefab"), art, Room(i), Quaternion.identity, label)
                        .GetComponent<FortressRoomVisual>();
                    visual.ApplyPreview(openings, i);
                    foreach (var part in visual.GetComponentsInChildren<Transform>(true))
                        if (PrefabUtility.IsPartOfPrefabInstance(part))
                            PrefabUtility.RecordPrefabInstancePropertyModifications(part.gameObject);
                    Place(a.FindFortressDecor(type, size), art, Room(i), Quaternion.identity, label + " · мебель");
                }
                for (int i = 0; i < plan.Edges.Count; i++)
                {
                    int index = i;
                    var edge = plan.Edges[i];
                    var module = a.FortressPassages.Single(p => p != null && Mathf.Abs(p.PassageLength - plan.Length(index)) < .001f);
                    var shell = Place(module.gameObject, shells, plan.PassageCenter(i),
                        Quaternion.LookRotation(Room(edge.y) - Room(edge.x)), $"Проход {edge.x + 1:00}↔{edge.y + 1:00}");
                    foreach (var r in shell.GetComponentsInChildren<MeshRenderer>())
                        if (r.name is "VaultStone" or "StoneVaultRib" or "Ceiling") Hide(r);
                }
                var panorama = Place(Load(Assets + FortressPanorama.Path + ".prefab"), surfaces, Vector3.zero, Quaternion.identity)
                    .GetComponent<FortressPanorama>();
                panorama.PlaceOverview(bounds, Room(0) + Vector3.back, hall);
            }

            static void Hide(Renderer r)
            {
                if (!r.enabled) return;
                r.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(r);
            }

            static void Disable(Transform node)
            {
                if (node == null || !node.gameObject.activeSelf) return;
                node.gameObject.SetActive(false);
                PrefabUtility.RecordPrefabInstancePropertyModifications(node.gameObject);
            }

            void BuildAccess(SavedDungeonAssets a)
            {
                Vector3 well = floor switch
                {
                    1 => Room(3) + Vector3.back * 2.8f,
                    2 => Room(6) + Vector3.back * 1.8f,
                    3 => Room(plan.RoomTypes.IndexOf(6)) + Vector3.forward * 2.5f,
                    _ => new Vector3(-13, 0, -13)
                };
                var wellPrefab = Load($"{Assets}Locations/HealingWell/HealingWell.prefab");
                var wellInstance = Place(wellPrefab, entry, well, Quaternion.identity, "Колодец");
                var variants = new SerializedObject(wellInstance.GetComponent<HealingWellVariants>());
                string current = floor == 1 ? "_caves" : floor == 2 ? "_ruins" : "_stone";
                foreach (string field in new[] { "_caves", "_ruins", "_stone" })
                {
                    var option = variants.FindProperty(field).objectReferenceValue as HealPickup;
                    if (field != current && option != null) Disable(option.transform);
                }

                if (floor == 4)
                {
                    var arena = shells.GetComponentInChildren<DragonArenaLayout>();
                    if (arena == null || arena.VictoryPortal == null) throw new InvalidOperationException("Нет входа/точек арены.");
                    return; // Portal is created only on victory. Its editable location is linked with Arena.
                }

                float returnOffset = floor == 1 ? 2.6f : floor == 2 ? 2.8f : 2.5f;
                Place(a.ReturnPortal.LastPrefab, entry, Room(0) + Vector3.back * returnOffset, Quaternion.identity, "Портал в таверну");
                int stairs = plan.RoomTypes.IndexOf(7);
                Vector3 centre = Room(stairs), extent = plan.Rooms[stairs].extents;
                var dir = floor == 1 ? Vector3.back : floor == 2 ? Vector3.forward : -plan.Exits(stairs)
                    .OrderBy(v => v.z > .5f ? 0 : v.x > .5f ? 1 : v.z < -.5f ? 2 : 3).First();
                float half = Mathf.Abs(dir.x) > .5f ? extent.x : extent.z;
                var doorway = centre - dir * (half + (floor == 3 ? FloorGenerator.Thick * .5f : 0));
                Place(a.Doors[floor - 1].LastPrefab, entry, doorway, Quaternion.LookRotation(dir), $"Дверь на −{floor + 1}");
                var landing = floor == 3 ? centre : centre + dir * (extent.z - 2.1f);
                var anchor = Group(entry, StairAnchor);
                anchor.localPosition = landing;
                var stairsAsset = AssetDatabase.LoadAssetAtPath<GameObject>(StairAsset);
                if (stairsAsset != null) MountStairs(scene, anchor, Quaternion.LookRotation(dir), floor, stairsAsset);
                Place(a.DescentPortal.LastPrefab, entry, landing + dir * 1.15f + Vector3.up * .60f, Quaternion.identity, $"Портал на −{floor + 1}");
            }
        }

        static string Inspect(Scene scene, int floor)
        {
            if (EditorBuildSettings.scenes.Any(s => s.path == ScenePath(floor)))
                throw new InvalidOperationException("Обзор не должен попадать в список игровых сцен.");
            var roots = scene.GetRootGameObjects();
            var root = roots.Single(o => o.name.StartsWith(DomainLabel, StringComparison.Ordinal));
            if (roots.Length != 2 || roots.Any(r => r.GetComponentInChildren<GameBootstrap>(true) != null))
                throw new InvalidOperationException("Обзор не должен запускать Main или содержать посторонние корни.");
            var shell = root.transform.Find(ShellsName);
            int roomCount = floor == 4 ? 1 : 8;
            int corridorCount = floor == 2 ? 8 : floor == 4 ? 0 : 7;
            var rooms = shell.Cast<Transform>().Where(t => !t.name.StartsWith("Проход", StringComparison.Ordinal)).ToArray();
            if (rooms.Length != roomCount || shell.childCount != roomCount + corridorCount)
                throw new InvalidOperationException($"Неверное число блоков −{floor}: {rooms.Length}/{shell.childCount}");
            var nodes = root.GetComponentsInChildren<Transform>(true);
            int links = nodes.Count(t => PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject));
            foreach (var n in nodes)
            {
                if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(n.gameObject) != 0)
                    throw new InvalidOperationException("Отсутствующий скрипт: " + n.name);
                if (PrefabUtility.IsAnyPrefabInstanceRoot(n.gameObject) &&
                    PrefabUtility.GetPrefabInstanceStatus(n.gameObject) != PrefabInstanceStatus.Connected)
                    throw new InvalidOperationException("Потерян источник префаба: " + n.name);
            }
            var filters = root.GetComponentsInChildren<MeshFilter>(true);
            foreach (var filter in filters)
                if (filter.sharedMesh == null || !EditorUtility.IsPersistent(filter.sharedMesh) ||
                    !PrefabUtility.IsPartOfPrefabInstance(filter))
                    throw new InvalidOperationException("Отсоединённая, не сохранённая или отсутствующая сетка: " + filter.name);
            int anchors = root.GetComponentsInChildren<MonsterSpawnPoint>(true).Length;
            int lamps = root.GetComponentsInChildren<Light>(false).Length;
            int stairs = root.GetComponentsInChildren<DungeonStairVisuals>(true).Length;
            if (stairs > 1 || floor == 4 && stairs != 0)
                throw new InvalidOperationException($"Дублирование лестниц в обзоре: −{floor}");
            if (anchors == 0 && floor < 4) throw new InvalidOperationException("Нет редактируемых точек появления: −" + floor);
            if (links == 0 || lamps == 0 || filters.Length == 0)
                throw new InvalidOperationException($"Неполный обзор: −{floor}");
            return $"F{floor} rooms={roomCount} passages={corridorCount} links={links} meshes={filters.Length} " +
                $"spawnPoints={anchors} activeLights={lamps} stairs={stairs}";
        }
    }
}
