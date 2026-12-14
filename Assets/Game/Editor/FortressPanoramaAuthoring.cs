using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Podz.EditorTools
{
    public static class FortressPanoramaAuthoring
    {
        const string Folder = "Assets/Game/Dungeon/Locations/Resources/Locations/FortressPanorama";
        const string Target = Folder + "/FortressPanorama.prefab";
        const string Geometry = Folder + "/PanoramaGeometry.asset";
        const string Appearance = Folder + "/Shafts.mat";
        const string Preview = "Assets/Game/Dungeon/Locations/Resources/Locations/FortressVaults/Vault_08x08_Room/Preview.mat";

        [MenuItem("Podz/Окружение/Крепость/Создать недостающую панораму")]
        static void BakeMenu() => BakeMissing();

        public static int BakeMissing()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Сначала выйдите из Play Mode.");
            if (File.Exists(Target))
            {
                var current = AssetDatabase.LoadAssetAtPath<GameObject>(Target);
                if (current == null || !current.TryGetComponent<FortressPanorama>(out _))
                    throw new InvalidOperationException("Существующий файл не изменён: " + Target);
                return 0;
            }
            if (File.Exists(Geometry) || File.Exists(Appearance))
                throw new IOException("Сначала проверьте ранее созданные компоненты панорамы: " + Folder);
            var scene = EditorSceneManager.NewPreviewScene();
            GameObject root = null;
            try
            {
                root = new GameObject("Панорама крепости");
                SceneManager.MoveGameObjectToScene(root, scene);
                var visual = root.AddComponent<FortressPanorama>();
                visual.GenerateSource(AssetDatabase.LoadAssetAtPath<Material>(Preview));
                var filters = root.GetComponentsInChildren<MeshFilter>(true);
                if (filters.Length == 0 || visual.Shaft == null) throw new InvalidOperationException("Нет сеток панорамы.");
                DungeonPrefabCatalogEditor.Folder(Folder);
                var rays = visual.Shaft.GetComponent<MeshRenderer>().sharedMaterial;
                AssetDatabase.CreateAsset(rays, Appearance);
                for (int i = 0; i < filters.Length; i++)
                {
                    var mesh = filters[i].sharedMesh;
                    mesh.name = $"{mesh.name} · {i:000}";
                    if (i == 0) AssetDatabase.CreateAsset(mesh, Geometry);
                    else AssetDatabase.AddObjectToAsset(mesh, Geometry);
                }
                EditorUtility.SetDirty(filters[0].sharedMesh);
                AssetDatabase.SaveAssetIfDirty(filters[0].sharedMesh);
                var saved = PrefabUtility.SaveAsPrefabAsset(root, Target, out bool ok);
                if (!ok || saved == null) throw new IOException(Target);
                SavedModelResources.Validate(saved);
                Debug.Log($"[Fortress panorama] baked {filters.Length} meshes, including the hall rays");
                return filters.Length;
            }
            finally
            {
                if (root != null)
                {
                    foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
                        if (filter.sharedMesh != null && !EditorUtility.IsPersistent(filter.sharedMesh))
                            Object.DestroyImmediate(filter.sharedMesh);
                    foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                        if (renderer.sharedMaterial != null && !EditorUtility.IsPersistent(renderer.sharedMaterial))
                            Object.DestroyImmediate(renderer.sharedMaterial);
                }
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        public static int VerifyPristine()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Target);
            if (prefab == null || !prefab.TryGetComponent<FortressPanorama>(out var source) ||
                prefab.GetComponentInChildren<Collider>(true) != null)
                throw new InvalidOperationException("Не найдена визуальная панорама без коллайдеров.");
            SavedModelResources.Validate(prefab);
            int n = source.CheckTemplate();
            Debug.Log($"[Fortress panorama] Edit Mode verified {n} spans, plus two light shafts.");
            return n;
        }
    }

    [CustomEditor(typeof(FortressPanorama))]
    public sealed class FortressPanoramaInspector : Editor
    {
        int index = 3;
        public override void OnInspectorGUI()
        {
            EditorGUILayout.HelpBox("Стороны и цитадель привязываются к границам конкретного этажа. " +
                "Лучи привязаны к центру рыцарского зала. Передвигайте модели внутри выбранной группы.", MessageType.Info);
            index = EditorGUILayout.IntSlider("Вариант", index + 1, 1, FortressPanorama.VariantCount) - 1;
            EditorGUILayout.LabelField("Полупролёт", FortressPanorama.Reach(index).ToString("0.##") + " м");
            using (new EditorGUI.DisabledScope(EditorUtility.IsPersistent(target) || Application.isPlaying))
                if (GUILayout.Button("Показать этот пролёт")) ((FortressPanorama)target).ApplyPreview(index);
        }
    }
}
