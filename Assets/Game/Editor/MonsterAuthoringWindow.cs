using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Podz.EditorTools
{
    /// <summary>Edits the actual prefabs referenced by Main, not copies from the recipe workflow.</summary>
    public sealed class MonsterAuthoringWindow : EditorWindow
    {
        const string MainPath = "Assets/Game/Scenes/Main.unity";
        static readonly string[] Slots = { "slime", "mushroom", "mandrake", "basilisk", "armor", "mimic", "dragon" };
        static readonly string[] Names = { "Слайм", "Ходячий гриб", "Мандрагора", "Василиск", "Живые доспехи", "Мимик", "Красный дракон" };
        Monster[] prefabs;
        string error;
        Vector2 scroll;

        [MenuItem("Podz/Редактирование/Рабочие префабы монстров")]
        public static void Open()
        {
            var window = GetWindow<MonsterAuthoringWindow>("Монстры");
            window.minSize = new Vector2(440f, 360f);
            window.Reload();
        }

        void OnEnable() => Reload();

        void Reload()
        {
            try { prefabs = ReadMainLinks(); error = null; }
            catch (Exception e) { prefabs = null; error = e.Message; }
        }

        void OnGUI()
        {
            EditorGUILayout.HelpBox("Это ссылки реального спавнера Main. Открой префаб, выбери нужный дочерний объект и сохрани правки в Prefab Mode. Тестовый стенд и рецепты не меняют эти ссылки.", MessageType.Info);
            if (error != null) EditorGUILayout.HelpBox(error, MessageType.Error);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (GUILayout.Button("Обновить ссылки из Main")) Reload();
                if (prefabs == null) return;
                scroll = EditorGUILayout.BeginScrollView(scroll);
                for (int i = 0; i < prefabs.Length; i++)
                {
                    int slot = i;
                    using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                    {
                        EditorGUILayout.LabelField(Names[slot], EditorStyles.boldLabel);
                        var m = prefabs[slot];
                        using (new EditorGUI.DisabledScope(true))
                            EditorGUILayout.ObjectField(m == null ? null : m.gameObject, typeof(GameObject), false);
                        if (m == null)
                        {
                            EditorGUILayout.HelpBox("Ссылка отсутствует в Main.", MessageType.Error);
                            continue;
                        }
                        EditorGUILayout.LabelField(Describe(m), EditorStyles.wordWrappedMiniLabel);
                        using (new EditorGUILayout.HorizontalScope())
                        {
                            if (GUILayout.Button("Показать в Project"))
                            {
                                Selection.activeObject = m.gameObject;
                                EditorGUIUtility.PingObject(m.gameObject);
                            }
                            if (GUILayout.Button("Открыть для правок")) AssetDatabase.OpenAsset(m.gameObject);
                        }
                    }
                }
                EditorGUILayout.EndScrollView();
            }
        }

        static Monster[] ReadMainLinks()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Открой список вне Play Mode.");
            var scene = SceneManager.GetSceneByPath(MainPath);
            bool preview = !scene.isLoaded;
            if (preview) scene = EditorSceneManager.OpenPreviewScene(MainPath);
            try
            {
                var bootstrap = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<GameBootstrap>(true)).SingleOrDefault();
                if (bootstrap == null) throw new InvalidOperationException("В Main не найден GameBootstrap.");
                var data = new SerializedObject(bootstrap).FindProperty("savedMonsters");
                if (data == null) throw new InvalidOperationException("В Main нет ссылок savedMonsters.");
                return Slots.Select(slot => data.FindPropertyRelative(slot)?.objectReferenceValue as Monster).ToArray();
            }
            finally
            {
                if (preview && scene.IsValid()) EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        static string Describe(Monster prefab)
        {
            int meshes = prefab.GetComponentsInChildren<MeshFilter>(true).Length;
            int skins = prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length;
            int colliders = prefab.GetComponentsInChildren<Collider>(true).Length;
            bool nativeAnimator = prefab.GetComponentInChildren<Animator>(true) != null;
            string motion = nativeAnimator ? "Animator" : prefab is Slime ? "деформация слайма" : "Transform-риг";
            return $"Мешей: {meshes} · скин: {skins} · коллайдеров: {colliders} · движение: {motion}";
        }

        /// <summary>Read-only check callable from the Editor. Returns only after all Main links resolve.</summary>
        public static string AuditActivePrefabs()
        {
            var lines = new StringBuilder();
            var prefabs = ReadMainLinks();
            var unique = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < prefabs.Length; i++)
            {
                var prefab = prefabs[i];
                string path = prefab == null ? "" : AssetDatabase.GetAssetPath(prefab);
                if (prefab == null || !path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase) || !unique.Add(path) ||
                    !(prefab is Slime slime ? slime.HasSavedModel : prefab.HasSavedGeometry))
                    throw new InvalidOperationException("Нет рабочего префаба: " + Names[i]);
                var body = prefab.GetComponent<Rigidbody>();
                if (body == null || !body.isKinematic || prefab.GetComponentsInChildren<Collider>(true).Length == 0)
                    throw new InvalidOperationException("Нет сохранённого Rigidbody/коллайдеров: " + Names[i]);
                if (prefab.GetComponentsInChildren<HitZone>(true).Any(zone => zone.Owner != prefab || zone.GetComponent<Collider>() == null))
                    throw new InvalidOperationException("У игровой зоны потерян владелец или коллайдер: " + Names[i]);
                if (!(prefab is Slime) && prefab.GetComponent<MonsterAnim>()?.Owner != prefab)
                    throw new InvalidOperationException("У Transform-рига потерян владелец: " + Names[i]);
                lines.Append(Names[i]).Append(" · ").Append(Describe(prefab)).Append(" · ").AppendLine(path);
            }
            return "WORKING_MONSTER_PREFABS=7\n" + lines;
        }

        /// <summary>One-time migration of the existing Main-linked Mandrake prefab, or no-op if already baked.</summary>
        public static string BakeMandrakeCutZone()
        {
            var prefab = ReadMainLinks()[2] as Mandrake;
            if (prefab == null || !prefab.HasSavedGeometry) throw new InvalidOperationException("Нет рабочей мандрагоры в Main.");
            string path = AssetDatabase.GetAssetPath(prefab);
            if (!path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Нужен сохранённый префаб.");
            if (new SerializedObject(prefab).FindProperty("authoredCutZone").objectReferenceValue != null) return "already baked: " + path;
            if (UnityEditor.SceneManagement.PrefabStageUtility.GetCurrentPrefabStage()?.assetPath == path)
                throw new InvalidOperationException("Сначала сохрани и закрой Prefab Mode для мандрагоры.");
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var monster = root.GetComponent<Mandrake>();
                if (monster == null || root.transform.Find("MandrakeCutZone") != null)
                    throw new InvalidOperationException("Неверная или частично изменённая структура мандрагоры. Префаб не перезаписан.");
                monster.BakeCutZoneForEditor();
                var collider = new SerializedObject(monster).FindProperty("authoredCutZone").objectReferenceValue as BoxCollider;
                if (collider == null || collider.GetComponent<HitZone>()?.Owner != monster)
                    throw new InvalidOperationException("Коллайдер не был сохранён. Префаб не перезаписан.");
                if (PrefabUtility.SaveAsPrefabAsset(root, path) == null)
                    throw new InvalidOperationException("Unity не сохранила префаб.");
                AssetDatabase.SaveAssets();
                return "baked mandrake cut collider: " + path;
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
