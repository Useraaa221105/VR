using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Podz.EditorTools
{
    // A visual snapshot only. Never copies colliders, scripts, saves or live gameplay objects.
    public static class DungeonVisualExport
    {
        const string Output = "Assets/Game/Dungeon/AuthoringSnapshots";
        const string Menu = "Podz/Окружение/Сохранить визуал текущего этажа";
        const string SelectionMenu = "Podz/Окружение/Сохранить выбранную часть декора";

        [MenuItem(Menu, true)]
        static bool CanExportFloor() => FindFloorArt() != null;

        [MenuItem(Menu)]
        static void ExportFloorMenu() => ExportFloor();

        public static GameObject ExportFloor() => Export(FindFloorArt());

        [MenuItem(SelectionMenu, true)]
        static bool CanExportSelection()
        {
            var art = FindFloorArt();
            var picked = Selection.activeTransform;
            return art != null && picked != null && (picked == art || picked.IsChildOf(art));
        }

        [MenuItem(SelectionMenu)]
        static void ExportSelection()
        {
            if (CanExportSelection()) Export(Selection.activeTransform);
        }

        static Transform FindFloorArt()
        {
            var dungeon = DungeonManager.I;
            if (!Application.isPlaying || dungeon == null || !dungeon.InDungeon || Fader.I == null || Fader.I.Busy)
                return null;
            var visualType = typeof(DungeonManager).Assembly.GetType("Podz.RedesignView");
            if (visualType == null) return null;
            var view = Object.FindFirstObjectByType(visualType, FindObjectsInactive.Include) as Component;
            return view != null ? view.transform : null;
        }

        static GameObject Export(Transform source)
        {
            if (source == null) throw new InvalidOperationException("Открой этаж в Play Mode и дождись загрузки.");
            var floorName = $"Floor_{DungeonManager.I.Level:00}";
            var whole = source == FindFloorArt();
            var baseName = whole ? floorName : floorName + "_Selection";
            DungeonPrefabCatalogEditor.Folder(Output);
            var label = baseName;
            for (int i = 2; AssetDatabase.IsValidFolder(Output + "/" + label); i++)
                label = baseName + "_" + i;
            string dir = Output + "/" + label;
            DungeonPrefabCatalogEditor.Folder(dir);
            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = new GameObject(label);
                SceneManager.MoveGameObjectToScene(root, preview);

                var meshes = new Dictionary<Mesh, Mesh>();
                var materials = new Dictionary<(Material, MaterialPropertyBlock), Material>();
                var textures = new Dictionary<Texture, Texture>();
                MaterialPropertyBlock chunkBlock = null;
                var copied = new Dictionary<Transform, Transform>();
                int meshCount = 0, materialCount = 0, textureCount = 0;
                foreach (var renderer in source.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (!renderer.enabled || !VisibleUnder(renderer.transform, source)
                        || !renderer.TryGetComponent<MeshFilter>(out var filter) || filter.sharedMesh == null)
                        continue;
                    var target = Node(renderer.transform);
                    var mesh = filter.sharedMesh;
                    if (!EditorUtility.IsPersistent(mesh) && !meshes.TryGetValue(mesh, out _))
                    {
                        var saved = Object.Instantiate(mesh);
                        saved.name = mesh.name;
                        saved.hideFlags = HideFlags.None;
                        AssetDatabase.CreateAsset(saved, dir + $"/Mesh_{meshCount++:000}.asset");
                        meshes.Add(mesh, saved);
                    }
                    target.gameObject.AddComponent<MeshFilter>().sharedMesh = meshes.TryGetValue(mesh, out var existing) ? existing : mesh;
                    var view = target.gameObject.AddComponent<MeshRenderer>();
                    view.shadowCastingMode = renderer.shadowCastingMode;
                    view.receiveShadows = renderer.receiveShadows;
                    view.sortingLayerID = renderer.sortingLayerID;
                    view.sortingOrder = renderer.sortingOrder;
                    var shared = renderer.sharedMaterials;
                    var materialBlock = new MaterialPropertyBlock();
                    renderer.GetPropertyBlock(materialBlock);
                    if (!materialBlock.isEmpty)
                    {
                        // Geometry chunks use identical global overrides per floor, so share one
                        // saved variant for that known batch; other renderers keep their own.
                        if (renderer.name.StartsWith("Cavern cell ", StringComparison.Ordinal))
                        {
                            if (chunkBlock == null) chunkBlock = materialBlock;
                            else materialBlock = chunkBlock;
                        }
                    }
                    else materialBlock = null;
                    for (int i = 0; i < shared.Length; i++)
                    {
                        var slot = new MaterialPropertyBlock();
                        renderer.GetPropertyBlock(slot, i);
                        shared[i] = SaveMaterial(shared[i], slot.isEmpty ? materialBlock : slot);
                    }
                    view.sharedMaterials = shared;
                }
                foreach (var light in source.GetComponentsInChildren<Light>(true))
                {
                    if (!light.enabled || !VisibleUnder(light.transform, source)) continue;
                    EditorUtility.CopySerialized(light, Node(light.transform).gameObject.AddComponent<Light>());
                }
                if (root.GetComponentsInChildren<MeshRenderer>().Length == 0)
                    throw new InvalidOperationException("В выбранной части нет видимых статических мешей.");
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, dir + "/" + label + ".prefab", out var ok);
                if (!ok || prefab == null) throw new InvalidOperationException("Не удалось сохранить префаб: " + dir);
                SavedModelResources.Validate(prefab);
                AssetDatabase.SaveAssets();
                EditorGUIUtility.PingObject(prefab);
                Debug.Log($"[DungeonVisualExport] {dir}, {meshCount} mesh assets, {materialCount} materials.");
                return prefab;

                Transform Node(Transform item)
                {
                    if (item == source) return root.transform;
                    if (copied.TryGetValue(item, out var old)) return old;
                    var parent = Node(item.parent);
                    var node = new GameObject(item.name).transform;
                    node.SetParent(parent, false);
                    node.localPosition = item.localPosition;
                    node.localRotation = item.localRotation;
                    node.localScale = item.localScale;
                    copied.Add(item, node);
                    return node;
                }

                Material SaveMaterial(Material material, MaterialPropertyBlock block)
                {
                    if (material == null) throw new InvalidOperationException("У видимого меша нет материала.");
                    var key = (material, block);
                    if (materials.TryGetValue(key, out var ready)) return ready;
                    if (block == null && EditorUtility.IsPersistent(material)) return material;
                    var asset = new Material(material) { name = material.name, hideFlags = HideFlags.None };
                    var shader = material.shader;
                    for (int i = 0; i < shader.GetPropertyCount(); i++)
                    {
                        var id = shader.GetPropertyNameId(i);
                        switch (shader.GetPropertyType(i))
                        {
                            case ShaderPropertyType.Texture:
                                var texture = block != null && block.HasTexture(id) ? block.GetTexture(id) : asset.GetTexture(id);
                                if (texture != null && !EditorUtility.IsPersistent(texture))
                                {
                                    if (!textures.TryGetValue(texture, out var saved))
                                    {
                                        saved = Object.Instantiate(texture);
                                        saved.hideFlags = HideFlags.None;
                                        AssetDatabase.CreateAsset(saved, dir + $"/Texture_{textureCount++:000}.asset");
                                        textures.Add(texture, saved);
                                    }
                                    texture = saved;
                                }
                                if (texture != null) asset.SetTexture(id, texture);
                                break;
                            case ShaderPropertyType.Color:
                                if (block != null && block.HasColor(id)) asset.SetColor(id, block.GetColor(id));
                                break;
                            case ShaderPropertyType.Vector:
                                if (block != null && block.HasVector(id)) asset.SetVector(id, block.GetVector(id));
                                break;
                            case ShaderPropertyType.Float:
                            case ShaderPropertyType.Range:
                                if (block != null && block.HasFloat(id)) asset.SetFloat(id, block.GetFloat(id));
                                break;
                        }
                    }
                    AssetDatabase.CreateAsset(asset, dir + $"/Material_{materialCount++:000}.mat");
                    materials.Add(key, asset);
                    return asset;
                }
            }
            catch
            {
                AssetDatabase.DeleteAsset(dir);
                throw;
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }

        static bool VisibleUnder(Transform obj, Transform root)
        {
            for (; obj != null; obj = obj.parent)
            {
                if (!obj.gameObject.activeSelf) return false;
                if (obj == root) return true;
            }
            return false;
        }
    }
}
