using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Podz.EditorTools
{
    public static class FortressRoomAuthoring
    {
        public const string Folder = "Assets/Game/Dungeon/Locations/Resources/Locations/FortressRooms";
        const string Geometry = "Assets/Game/Dungeon/Locations/FortressRoomGeometry.asset";
        // Read the very same fixed room list that Main and the overview use.
        static IEnumerable<(Vector2Int size, int type, int openings, int index)> FixedRooms()
        {
            var plan = DungeonSourcePlan.Read(3, 0, 8);
            if (plan.Rooms.Count != 8 || plan.Edges.Count != 8)
                throw new InvalidOperationException("Expected the fixed eight-room fortress plan.");
            var keys = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < plan.Rooms.Count; i++)
            {
                var r = plan.Rooms[i]; int type = plan.RoomTypes[i], openings = 0;
                foreach (var d in plan.Exits(i)) openings |= d.z > .5f ? 1 : d.x > .5f ? 2 : d.z < -.5f ? 4 : 8;
                var size = new Vector2Int(Mathf.RoundToInt(r.size.x), Mathf.RoundToInt(r.size.z));
                if (openings == 0 || !keys.Add(FortressRoomVisual.Id(size.x, size.y, type)))
                    throw new InvalidOperationException("Invalid or duplicate fixed fortress room key: " + i);
                yield return (size, type, openings, i);
            }
        }

        [MenuItem("Podz/Окружение/Крепость/Создать недостающие комнаты")]
        static void BakeMenu() => BakeMissing();

        // Share exactly identical native meshes, never the transforms or the material
        // assignments. The geometry library has no Resources key of its own.
        static string Signature(Mesh mesh)
        {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            writer.Write(mesh.vertexCount);
            foreach (var v in mesh.vertices) { writer.Write(v.x); writer.Write(v.y); writer.Write(v.z); }
            foreach (var n in mesh.normals) { writer.Write(n.x); writer.Write(n.y); writer.Write(n.z); }
            foreach (var c in mesh.colors) { writer.Write(c.r); writer.Write(c.g); writer.Write(c.b); writer.Write(c.a); }
            foreach (int i in mesh.triangles) writer.Write(i);
            writer.Flush();
            stream.Position = 0;
            using var hash = SHA256.Create();
            return Convert.ToBase64String(hash.ComputeHash(stream));
        }

        static string PathFor(string name) => Folder + "/" + name + "/" + name + ".prefab";

        public static int BakeMissing()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Сначала выйдите из Play Mode.");
            DungeonPrefabCatalogEditor.Folder(Folder);
            var library = new Dictionary<string,Mesh>();
            if (File.Exists(Geometry))
            {
                foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(Geometry))
                    if (asset is Mesh mesh) library[Signature(mesh)] = mesh;
                if (library.Count == 0) throw new InvalidOperationException("Неизвестный файл: " + Geometry);
            }
            int count = 0, reused = 0;
            foreach (var room in FixedRooms())
                {
                    var size = room.size; int type = room.type;
                    string key = FortressRoomVisual.Id(size.x, size.y, type);
                    string target = PathFor(key);
                    if (File.Exists(target))
                    {
                        var old = AssetDatabase.LoadAssetAtPath<GameObject>(target);
                        if (old == null || !old.TryGetComponent<FortressRoomVisual>(out var saved) || saved.Key != key)
                            throw new InvalidOperationException("Существующий префаб не изменён: " + target);
                        continue;
                    }
                    string vaultName = $"Vault_{size.x:00}x{size.y:00}_{(type == 3 ? "Hall" : "Room")}";
                    var vault = AssetDatabase.LoadAssetAtPath<GameObject>(
                        $"Assets/Game/Dungeon/Locations/Resources/Locations/FortressVaults/{vaultName}/{vaultName}.prefab");
                    if (vault == null || !vault.TryGetComponent<AuthoredFloorProps>(out var shell))
                        throw new InvalidOperationException("Нет ранее сохранённого свода: " + vaultName);
                    var scene = EditorSceneManager.NewPreviewScene();
                    GameObject source = null;
                    try
                    {
                        source = new GameObject(key + " · " + RoomTypes.Names[3][type]);
                        SceneManager.MoveGameObjectToScene(source, scene);
                        var module = source.AddComponent<FortressRoomVisual>();
                        module.GenerateSource(size.x, size.y, type, shell.PreviewMaterial);
                        module.ApplyPreview(room.openings, room.index);
                        foreach (var mf in source.GetComponentsInChildren<MeshFilter>(true))
                        {
                            var mesh = mf.sharedMesh;
                            string signature = Signature(mesh);
                            if (library.TryGetValue(signature, out var prior))
                            {
                                mf.sharedMesh = prior;
                                Object.DestroyImmediate(mesh);
                                reused++;
                                continue;
                            }
                            mesh.name = $"{mf.name} · {library.Count:0000}";
                            if (library.Count == 0) AssetDatabase.CreateAsset(mesh, Geometry);
                            else AssetDatabase.AddObjectToAsset(mesh, Geometry);
                            library.Add(signature, mesh);
                        }
                        // Retain the live link to the six separately editable vault variants.
                        if (PrefabUtility.InstantiatePrefab(vault, source.transform) == null)
                            throw new InvalidOperationException("Не удалось добавить модуль свода: " + vaultName);
                        var main = AssetDatabase.LoadMainAssetAtPath(Geometry);
                        if (main == null) throw new IOException(Geometry);
                        EditorUtility.SetDirty(main);
                        AssetDatabase.SaveAssetIfDirty(main);
                        DungeonPrefabCatalogEditor.Folder(Folder + "/" + key);
                        var result = PrefabUtility.SaveAsPrefabAsset(source, target, out bool ok);
                        if (!ok || result == null) throw new IOException(target);
                        SavedModelResources.Validate(result);
                        count++;
                    }
                    finally
                    {
                        if (source != null)
                            foreach (var mf in source.GetComponentsInChildren<MeshFilter>(true))
                                if (mf.sharedMesh != null && !EditorUtility.IsPersistent(mf.sharedMesh))
                                    Object.DestroyImmediate(mf.sharedMesh);
                        EditorSceneManager.ClosePreviewScene(scene);
                    }
                }
            FortressPanoramaAuthoring.BakeMissing();
            Debug.Log($"[Fortress authoring] created={count}; shared library={library.Count}; reused={reused}.");
            return count;
        }

        [MenuItem("Podz/Окружение/Крепость/Сверить исходную геометрию всех вариантов")]
        static void CheckMenu() => VerifyPristine();

        public static int VerifyPristine()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Проверка проводится без Play Mode.");
            int states = 0;
            foreach (var room in FixedRooms())
                {
                    var size = room.size; int type = room.type;
                    var id = FortressRoomVisual.Id(size.x, size.y, type);
                    var template = AssetDatabase.LoadAssetAtPath<GameObject>(PathFor(id));
                    if (template == null || !template.TryGetComponent<FortressRoomVisual>(out var visual) ||
                        visual.Key != id || template.GetComponentInChildren<Collider>(true) != null)
                        throw new InvalidOperationException(id + ": неверный префаб или лишняя коллизия.");
                    SavedModelResources.Validate(template);
                    states += FortressRoomVisual.CheckFixedTemplate(visual, size.x, size.y, type, room.openings, room.index);
                }
            FortressPanoramaAuthoring.VerifyPristine();
            if (states != 8) throw new InvalidOperationException("Expected exactly eight occupied room/mask/index combinations.");
            Debug.Log($"[Fortress authoring] Edit Mode: {states}/8 fixed room/mask/index combinations matched the original triangle counts.");
            return states;
        }
    }

    [CustomEditor(typeof(FortressRoomVisual))]
    public sealed class FortressRoomInspector : Editor
    {
        int mask = 4, slot;
        static readonly string[] Walls = { "Север", "Восток", "Юг", "Запад" };
        public override void OnInspectorGUI()
        {
            var visual = (FortressRoomVisual)target;
            EditorGUILayout.LabelField("Комната крепости", visual.Key);
            EditorGUILayout.HelpBox("В игре проходы выбирает схема этажа. Здесь можно показать любой вариант. " +
                "Откройте префаб и меняйте дочерние модели, а не корневые контейнеры вариантов. " +
                "Коллайдеры находятся на отдельном игровом блоке.", MessageType.Info);
            mask = EditorGUILayout.MaskField("Проходы", mask, Walls) & 15;
            slot = EditorGUILayout.IntSlider("Основание", slot, 0, 2);
            using (new EditorGUI.DisabledScope(EditorUtility.IsPersistent(visual) || Application.isPlaying || mask == 0))
                if (GUILayout.Button("Показать выбранный вариант"))
                    visual.ApplyPreview(mask, slot * 3);
        }
    }
}
