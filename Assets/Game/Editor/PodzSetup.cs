using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Podz.EditorTools
{
    /// <summary>Меню Podz → «1. Создать сцену и ассеты»: материалы, Resources/PodzGameAssets, сцена Main с GameBootstrap, Build Settings.</summary>
    public static class PodzSetup
    {
        const string Root = "Assets/Game";
        const string ResourcesPath = "Assets/PodzGame/Resources";
        const string ScenePath = Root + "/Scenes/Main.unity";

        [MenuItem("Podz/1. Создать сцену и ассеты")]
        public static void Setup()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            // An existing Main is an authored scene, not a generated starter file.
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null || File.Exists(ScenePath))
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
                {
                    Debug.LogError("[Podz] Main существует на диске, но Unity не импортировала сцену. Файл оставлен без изменений.");
                    return;
                }
                EnableMainInBuildSettings();
                if (SceneManager.GetActiveScene().path != ScenePath)
                    EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                Debug.Log("[Podz] Открыта существующая Main; сцена, её ссылки и ассеты не перезаписаны.");
                return;
            }

            Directory.CreateDirectory(ResourcesPath);
            Directory.CreateDirectory(Root + "/Shared/Materials");
            Directory.CreateDirectory(Root + "/Scenes");
            AssetDatabase.Refresh();
            PodzXRSetup.Setup();

            var lit = CreateMaterial(Root + "/Shared/Materials/PodzLit.mat", "Universal Render Pipeline/Lit", "Standard", true);
            var overlay = CreateMaterial(Root + "/Shared/Materials/PodzOverlay.mat", "Sprites/Default", "Unlit/Transparent", false);

            var assetPath = ResourcesPath + "/PodzGameAssets.asset";
            var ga = AssetDatabase.LoadAssetAtPath<GameAssets>(assetPath);
            if (ga == null)
            {
                ga = ScriptableObject.CreateInstance<GameAssets>();
                AssetDatabase.CreateAsset(ga, assetPath);
            }
            ga.lit = lit;
            ga.overlay = overlay;
            EditorUtility.SetDirty(ga);
            AssetDatabase.SaveAssets();

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("GameBootstrap").AddComponent<GameBootstrap>();
            EditorSceneManager.SaveScene(scene, ScenePath);

            EnableMainInBuildSettings();

            Debug.Log("[Podz] Готово: сцена " + ScenePath + " создана и добавлена в Build Settings. Нажмите Play.");
            if (!Application.isBatchMode) EditorUtility.DisplayDialog("Подземелье вкусностей", "Сцена и ассеты созданы.\nОткройте Assets/Game/Scenes/Main.unity и нажмите Play.\nB — бестиарий, I — рюкзак, F2 — настройки подсказок подземелья.", "OK");
        }

        static void EnableMainInBuildSettings()
        {
            var scenes = EditorBuildSettings.scenes;
            if (scenes.Length > 0 && scenes[0].path == ScenePath && scenes[0].enabled) return;
            var updated = new System.Collections.Generic.List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(ScenePath, true) };
            foreach (var scene in scenes) if (scene.path != ScenePath) updated.Add(scene);
            EditorBuildSettings.scenes = updated.ToArray();
        }

        static Material CreateMaterial(string path, string shader, string fallback, bool emission)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var sh = Shader.Find(shader) ?? Shader.Find(fallback);
            if (m == null)
            {
                m = new Material(sh);
                AssetDatabase.CreateAsset(m, path);
            }
            else m.shader = sh;
            if (emission)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", Color.black);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.2f);
            }
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
