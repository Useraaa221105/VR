using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Podz.EditorTools
{
    public static class FloorSurfaceAuthoring
    {
        const string State = "Podz.CaptureFloorSurfaces";
        public const string Folder = "Assets/Game/Dungeon/Locations/Resources/Locations/FloorSurfaces";

        [MenuItem("Podz/Окружение/Подготовить перенос рельефа и воды")]
        public static void ArmCapture() => SessionState.SetBool(State, true);

        [MenuItem("Podz/Окружение/Остановить захват поверхностей")]
        public static void DisarmCapture() => SessionState.EraseBool(State);

        [MenuItem("Podz/Окружение/Разделить сохранённые комнаты и упаковать меши")]
        static void PackMenu() => Debug.Log(PackAndSplit());

        public static string PackAndSplit()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Packing requires Edit Mode.");
            var report = new System.Text.StringBuilder();
            foreach (int level in new[] { 1, 2, 4 })
            {
                var id = $"Floor_{level:00}";
                var dir = Folder + "/" + id;
                var prefabPath = dir + "/" + id + ".prefab";
                var oldMeshes = dir + "/Meshes.asset";
                var packed = dir + "/SurfaceMeshes.asset";
                if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) == null)
                    throw new InvalidOperationException("Missing authored floor " + id);
                bool migrate = AssetDatabase.LoadMainAssetAtPath(oldMeshes) is Mesh &&
                    AssetDatabase.LoadMainAssetAtPath(packed) == null;
                if (migrate) AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<FloorSurfaceMeshBank>(), packed);
                var root = PrefabUtility.LoadPrefabContents(prefabPath);
                try
                {
                    if (migrate)
                    {
                        var map = new Dictionary<Mesh, Mesh>();
                        foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
                        {
                            var old = filter.sharedMesh;
                            if (old == null || AssetDatabase.GetAssetPath(old) != oldMeshes) continue;
                            if (!map.TryGetValue(old, out var dst))
                            {
                                dst = Object.Instantiate(old);
                                dst.name = old.name;
                                dst.hideFlags = HideFlags.None;
                                AssetDatabase.AddObjectToAsset(dst, packed);
                                map.Add(old, dst);
                            }
                            filter.sharedMesh = dst;
                        }
                        AssetDatabase.SaveAssets();
                        report.Append($"{id} packed {map.Count}; ");
                    }
                    var children = new List<Transform>();
                    for (int i = 0; i < root.transform.childCount; i++)
                    {
                        var child = root.transform.GetChild(i);
                        if (child.name.StartsWith("Room_", StringComparison.Ordinal) || child.name == "Background")
                            children.Add(child);
                    }
                    int nested = 0;
                    if (children.Count != 0) DungeonPrefabCatalogEditor.Folder(dir + "/Rooms");
                    foreach (var child in children)
                    {
                        if (PrefabUtility.IsAnyPrefabInstanceRoot(child.gameObject)) continue;
                        var path = dir + "/Rooms/" + child.name + ".prefab";
                        if (AssetDatabase.LoadMainAssetAtPath(path) != null)
                            throw new InvalidOperationException("Refusing to overwrite an existing room: " + path);
                        var result = PrefabUtility.SaveAsPrefabAsset(child.gameObject, path, out bool ok);
                        if (!ok || result == null) throw new InvalidOperationException("Failed room save: " + path);
                        var instance = (GameObject)PrefabUtility.InstantiatePrefab(result, root.scene);
                        instance.transform.SetParent(root.transform, false);
                        instance.transform.localPosition = child.localPosition;
                        instance.transform.localRotation = child.localRotation;
                        instance.transform.localScale = child.localScale;
                        instance.transform.SetSiblingIndex(child.GetSiblingIndex());
                        Object.DestroyImmediate(child.gameObject);
                        nested++;
                    }
                    PrefabUtility.SaveAsPrefabAsset(root, prefabPath, out bool saved);
                    if (!saved) throw new InvalidOperationException("Failed saving floor: " + id);
                    AssetDatabase.SaveAssets();
                    report.Append($"{nested} nested; ");
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
                if (migrate)
                {
                    var live = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                    var references = AssetDatabase.GetDependencies(prefabPath, true);
                    if (Array.IndexOf(references, oldMeshes) >= 0 || Array.IndexOf(references, packed) < 0)
                        throw new InvalidOperationException("Old meshes still referenced. Both files retained: " + id);
                    foreach (var filter in live.GetComponentsInChildren<MeshFilter>(true))
                        if (filter.sharedMesh == null) throw new InvalidOperationException("Null mesh after repack: " + filter.name);
                    var from = new System.IO.FileInfo(oldMeshes).Length;
                    var to = new System.IO.FileInfo(packed).Length;
                    if (!AssetDatabase.DeleteAsset(oldMeshes)) throw new InvalidOperationException("Cannot remove unreferenced transient mesh bank.");
                    report.Append($"{from} → {to} bytes. ");
                }
            }
            return report.ToString();
        }

        [MenuItem("Podz/Окружение/Сохранить рельеф и воду в игровой префаб")]
        static void SaveMenu() => SaveCapture();

        public static GameObject SaveCapture()
        {
            if (!Application.isPlaying || DungeonManager.I == null || !DungeonManager.I.InDungeon ||
                Fader.I.Busy || !SessionState.GetBool(State, false))
                throw new InvalidOperationException("Arm capture and wait until the isolated floor has fully loaded.");
            var level = DungeonManager.I.Level;
            var source = Array.Find(Object.FindObjectsByType<AuthoredFloorSurfaces>(FindObjectsInactive.Include),
                item => item.name == $"Floor surfaces bake source {level:00}");
            if (source == null || source.ReplacedRenderers.Length == 0)
                throw new InvalidOperationException("No complete surface capture for this layout.");
            var id = $"Floor_{level:00}";
            var dir = Folder + "/" + id;
            if (AssetDatabase.IsValidFolder(dir))
                throw new InvalidOperationException("Existing author changes will not be overwritten: " + dir);
            DungeonPrefabCatalogEditor.Folder(dir);
            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var clone = Object.Instantiate(source.gameObject);
                SceneManager.MoveGameObjectToScene(clone, preview);
                clone.name = "Authored surfaces " + id;
                var capture = clone.GetComponent<AuthoredFloorSurfaces>();
                var surfaceMaterial = new Material(capture.Atmosphere) { name = id + " Rock and water" };
                var block = new MaterialPropertyBlock();
                foreach (var r in clone.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (r.sharedMaterial != capture.Atmosphere) continue;
                    r.GetPropertyBlock(block);
                    // Prefab cloning can omit a native property block. Read it from the source.
                    if (block.isEmpty)
                        foreach (var s in source.GetComponentsInChildren<MeshRenderer>(true))
                        {
                            if (s.sharedMaterial != source.Atmosphere) continue;
                            s.GetPropertyBlock(block);
                            break;
                        }
                    break;
                }
                var shader = surfaceMaterial.shader;
                for (int i = 0; i < shader.GetPropertyCount(); i++)
                {
                    var p = shader.GetPropertyNameId(i);
                    if (block.HasTexture(p) && block.GetTexture(p) is Texture t && EditorUtility.IsPersistent(t)) surfaceMaterial.SetTexture(p, t);
                    else if (block.HasVector(p)) surfaceMaterial.SetVector(p, block.GetVector(p));
                    else if (block.HasFloat(p)) surfaceMaterial.SetFloat(p, block.GetFloat(p));
                }
                AssetDatabase.CreateAsset(surfaceMaterial, dir + "/Atmosphere.mat");
                var materialMap = new Dictionary<Material, Material> { [capture.Atmosphere] = surfaceMaterial };
                var filters = clone.GetComponentsInChildren<MeshFilter>(true);
                if (filters.Length == 0) throw new InvalidOperationException("No mesh filters were captured.");
                AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<FloorSurfaceMeshBank>(), dir + "/SurfaceMeshes.asset");
                for (int i = 0; i < filters.Length; i++)
                {
                    var f = filters[i];
                    var mesh = Object.Instantiate(f.sharedMesh);
                    mesh.name = f.name + $"_{i:000}";
                    mesh.hideFlags = HideFlags.None;
                    AssetDatabase.AddObjectToAsset(mesh, dir + "/SurfaceMeshes.asset");
                    f.sharedMesh = mesh;
                }
                foreach (var r in clone.GetComponentsInChildren<Renderer>(true))
                {
                    var materials = r.sharedMaterials;
                    for (int i = 0; i < materials.Length; i++)
                    {
                        var mat = materials[i];
                        if (mat == null) continue;
                        if (!materialMap.TryGetValue(mat, out var saved) && !EditorUtility.IsPersistent(mat))
                        {
                            saved = Object.Instantiate(mat);
                            saved.name = mat.name;
                            var path = AssetDatabase.GenerateUniqueAssetPath(dir + "/Effect.mat");
                            AssetDatabase.CreateAsset(saved, path);
                            materialMap.Add(mat, saved);
                        }
                        if (saved != null) materials[i] = saved;
                    }
                    r.sharedMaterials = materials;
                    r.SetPropertyBlock(null);
                }
                capture.Configure(capture.LayoutKey, surfaceMaterial, capture.Lanterns, capture.ReplacedRenderers);
                clone.SetActive(true);
                var prefab = PrefabUtility.SaveAsPrefabAsset(clone, dir + "/" + id + ".prefab", out bool ok);
                if (!ok || prefab == null) throw new InvalidOperationException("Could not save " + id);
                AssetDatabase.SaveAssets();
                Debug.Log($"[Surface authoring] {id}: {filters.Length} native meshes, {capture.ReplacedRenderers.Length} archived renderer paths.");
                return prefab;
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
