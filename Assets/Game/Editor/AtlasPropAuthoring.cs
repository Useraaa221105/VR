using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Podz.EditorTools
{
    public static class AtlasPropAuthoring
    {
        const string Folder = "Assets/Game/Dungeon/Locations/Resources/Locations/AtlasProps";
        const string State = "Podz.CaptureAtlasProps";

        [MenuItem("Podz/Окружение/Подготовить перенос декора следующего этажа")]
        static void ArmMenu() => ArmCapture();

        public static void ArmCapture() => SessionState.SetBool(State, true);

        [MenuItem("Podz/Окружение/Сохранить декор как игровые объекты")]
        static void SaveMenu() => SaveCapture();

        public static GameObject SaveCapture()
        {
            var dungeon = DungeonManager.I;
            if (!Application.isPlaying || dungeon == null || !dungeon.InDungeon || Fader.I.Busy)
                throw new InvalidOperationException("Войди на нужный этаж в Play Mode и дождись загрузки.");
            var floor = dungeon.Level;
            var stage = Object.FindObjectsByType<AuthoredFloorProps>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var source = Array.Find(stage, p => p.gameObject.name == $"Atlas props authoring capture {floor:00}");
            if (source == null) throw new InvalidOperationException("Подготовь перенос в меню, затем войди на этаж заново. Локации переменной крепости пока не поддерживаются.");
            if (source.GetComponentsInChildren<MeshFilter>(true).Length == 0)
                throw new InvalidOperationException("На этом этаже нет моделей для переноса.");
            var name = $"Floor_{floor:00}";
            var dir = Folder + "/" + name;
            if (AssetDatabase.IsValidFolder(dir)) throw new InvalidOperationException("Этаж уже перенесён. Изменяй его сохранённый префаб, чтобы не затереть ручные правки.");
            DungeonPrefabCatalogEditor.Folder(dir);
            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var clone = Object.Instantiate(source.gameObject);
                SceneManager.MoveGameObjectToScene(clone, preview);
                clone.name = name + " - editable scenery";
                clone.SetActive(true);
                var filters = clone.GetComponentsInChildren<MeshFilter>(true);
                var baseMaterial = source.PreviewMaterial;
                var previewMaterial = new Material(baseMaterial) { name = $"Atlas Preview Floor {floor}" };
                var block = new MaterialPropertyBlock();
                source.GetComponentInChildren<MeshRenderer>(true).GetPropertyBlock(block);
                var shader = baseMaterial.shader;
                for (int i = 0; i < shader.GetPropertyCount(); i++)
                {
                    var id = shader.GetPropertyNameId(i);
                    if (block.HasTexture(id) && block.GetTexture(id) is Texture tex && EditorUtility.IsPersistent(tex))
                        previewMaterial.SetTexture(id, tex);
                    else if (block.HasVector(id)) previewMaterial.SetVector(id, block.GetVector(id));
                    else if (block.HasFloat(id)) previewMaterial.SetFloat(id, block.GetFloat(id));
                }
                AssetDatabase.CreateAsset(previewMaterial, dir + "/Preview.mat");
                clone.GetComponent<AuthoredFloorProps>().Configure(source.LayoutKey, previewMaterial);
                // Reuse one native file for mesh subassets; objects stay individually editable.
                var meshPath = dir + "/Meshes.asset";
                for (int i = 0; i < filters.Length; i++)
                {
                    var mesh = Object.Instantiate(filters[i].sharedMesh);
                    mesh.name = filters[i].name + $" ({i:000})";
                    mesh.hideFlags = HideFlags.None;
                    if (i == 0) AssetDatabase.CreateAsset(mesh, meshPath);
                    else AssetDatabase.AddObjectToAsset(mesh, meshPath);
                    filters[i].sharedMesh = mesh;
                    filters[i].GetComponent<MeshRenderer>().sharedMaterial = previewMaterial;
                }
                AssetDatabase.SaveAssets();
                // Resources path includes a folder; the filename doubles as the stable resolved asset name.
                var result = PrefabUtility.SaveAsPrefabAsset(clone, dir + "/" + name + ".prefab", out bool done);
                if (!done || result == null) throw new InvalidOperationException("Unity не сохранила префаб " + name);
                SavedModelResources.Validate(result);
                Debug.Log($"[Atlas authored props] {name}: {filters.Length} objects saved at {dir}");
                EditorGUIUtility.PingObject(result);
                return result;
            }
            catch
            {
                AssetDatabase.DeleteAsset(dir);
                throw;
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }
    }
}
