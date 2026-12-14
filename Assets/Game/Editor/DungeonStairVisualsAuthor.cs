using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Podz.EditorTools
{
    internal static class DungeonStairVisualsAuthor
    {
        const string Folder = "Assets/Game/Dungeon/Locations/Resources/Locations/StairVisuals";
        internal const string AssetPath = Folder + "/StairVisuals.prefab";
        static readonly string[] Styles = { "Верхние пещеры", "Заросшие руины", "Крепость" };

        [MenuItem("Podz/Подземелье/Сохранить визуалы лестниц")]
        static void BakeMenu() => Bake();

        public static string Bake()
        {
            RequireEditMode();
            if (AssetDatabase.LoadMainAssetAtPath(AssetPath) != null) return AssetPath;
            if (File.Exists(AssetPath) || (Directory.Exists(Folder) && Directory.EnumerateFiles(Folder).Any()))
                throw new IOException("Папка лестниц уже содержит ресурсы; существующие файлы не перезаписаны.");
            DungeonPrefabCatalogEditor.Folder(Folder);
            var preview = EditorSceneManager.NewPreviewScene();
            GameObject parent = null;
            try
            {
                parent = new GameObject("StairVisuals");
                SceneManager.MoveGameObjectToScene(parent, preview);
                var variants = new Transform[3];
                for (int i = 0; i < 3; ++i)
                {
                    var source = variants[i] = Baseline(parent.transform, i + 1);
                    source.localPosition = Vector3.right * ((i - 1) * 4.5f); // separation only for Prefab Mode
                }
                parent.AddComponent<DungeonStairVisuals>().SetStyles(variants[0], variants[1], variants[2]);
                SavedModelResources.SaveMeshes(parent, Folder);
                SavedModelResources.SaveMaterials(parent, Folder, null);
                var result = PrefabUtility.SaveAsPrefabAsset(parent, AssetPath, out bool ok);
                if (!ok || result == null) throw new IOException("Unity не сохранила префаб лестниц.");
                SavedModelResources.Validate(result);
                VerifyPristine();
                return AssetPath;
            }
            finally
            {
                if (parent != null) Object.DestroyImmediate(parent);
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        static void RequireEditMode()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Сохранять ресурс можно только вне Play Mode.");
        }

        static Transform Baseline(Transform parent, int floor)
        {
            var part = new GameObject(Styles[floor - 1]).transform;
            part.SetParent(parent, false);
            DungeonStairVisuals.BuildBaseline(part, floor, false);
            if (floor == 3) DungeonArchitecture.SurfaceAll(part, 3);
            return part;
        }

        static void Equal(bool condition, string field)
        {
            if (!condition) throw new InvalidOperationException("Внешний вид лестницы не совпал: " + field);
        }

        static Color Effective(MeshRenderer r, MaterialPropertyBlock block, string property)
        {
            block.Clear();
            r.GetPropertyBlock(block);
            return block.HasColor(property) ? block.GetColor(property) : r.sharedMaterial.GetColor(property);
        }

        // Verify unchanged defaults against the exact same renderer recipe used by the fallback.
        // Do not run this comparison on purposefully restyled authoring assets.
        public static int VerifyPristine()
        {
            RequireEditMode();
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(AssetPath);
            var styles = source != null ? source.GetComponent<DungeonStairVisuals>() : null;
            Equal(styles != null, "корневая привязка");
            var preview = EditorSceneManager.NewPreviewScene();
            GameObject parent = null;
            try
            {
                parent = new GameObject("StairBaseline");
                SceneManager.MoveGameObjectToScene(parent, preview);
                int matched = 0;
                var block = new MaterialPropertyBlock();
                for (int floor = 1; floor <= 3; ++floor)
                {
                    var baseline = Baseline(parent.transform, floor);
                    var authored = styles.ForFloor(floor);
                    Equal(authored != null && authored.GetComponentsInChildren<Collider>(true).Length == 0 && authored.childCount == 4, "физика отделена от визуала");
                    for (int i = 0; i <= 3; ++i)
                    {
                        DungeonStairVisuals.Part(floor, i, out var part, out var center, out var size);
                        var saved = authored.Find(part);
                        var original = baseline.Find(part);
                        Equal(saved != null && saved.localPosition == center && saved.localScale == size && saved.localRotation == Quaternion.identity, part + " Transform");
                        var a = original.GetComponent<MeshFilter>().sharedMesh;
                        var b = saved.GetComponent<MeshFilter>().sharedMesh;
                        Equal(a.vertices.SequenceEqual(b.vertices) && a.normals.SequenceEqual(b.normals) &&
                              a.tangents.SequenceEqual(b.tangents) && a.uv.SequenceEqual(b.uv) &&
                              a.triangles.SequenceEqual(b.triangles), part + " геометрия/UV");
                        var r = original.GetComponent<MeshRenderer>();
                        var s = saved.GetComponent<MeshRenderer>();
                        Equal(r.enabled == s.enabled && r.shadowCastingMode == s.shadowCastingMode && r.receiveShadows == s.receiveShadows, part + " рендер");
                        Equal(r.sharedMaterial.shader == s.sharedMaterial.shader, part + " шейдер");
                        foreach (var key in new[] {"_BaseColor", "_EmissionColor"})
                            if (r.sharedMaterial.HasProperty(key))
                                Equal(((Vector4)Effective(r, block, key) - (Vector4)Effective(s, block, key)).sqrMagnitude < .000001f, part + " " + key);
                        if (r.sharedMaterial.HasProperty("_BaseMap"))
                        {
                            var x = r.sharedMaterial.GetTexture("_BaseMap");
                            var y = s.sharedMaterial.GetTexture("_BaseMap");
                            Equal(x == y || (x is Texture2D u && y is Texture2D v && u.width == v.width && u.height == v.height &&
                                u.isReadable && v.isReadable && u.GetRawTextureData().SequenceEqual(v.GetRawTextureData())),
                                part + " текстура");
                        }
                        matched++;
                    }
                }
                Debug.Log($"[Stair authoring] defaults checked: {matched} same meshes/materials; no authored collider.");
                return matched;
            }
            finally
            {
                if (parent != null)
                {
                    foreach (var owner in parent.GetComponentsInChildren<ArchitectureMeshOwner>(true))
                    {
                        if (owner.Mesh != null && !EditorUtility.IsPersistent(owner.Mesh)) Object.DestroyImmediate(owner.Mesh);
                    }
                    Object.DestroyImmediate(parent);
                }
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }
    }
}
