using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Podz
{
    internal static class ApprovedToolArtAuthor
    {
        const string Folder = "Assets/Game/Player/Tools/ApprovedToolArt/";
        static readonly string[] Names = { "T01_Spatula", "T02_Net", "T03_Cleaver", "T04_Hammer", "T05_Shield" };

        [MenuItem("Podz/Tools/Capture dungeon tool prefabs")]
        static void CaptureMenu() => Capture();

        public static string Capture()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Capture in Edit Mode only.");
            var catalog = AssetDatabase.GetDependencies("Assets/Game/Scenes/Main.unity", false)
                .Select(AssetDatabase.LoadAssetAtPath<SavedDungeonAssets>).Where(x => x != null).Single();
            string output = Path.Combine(Path.GetTempPath(), "Podz_ApprovedToolArt_Views", DateTime.Now.ToString("yyyyMMdd-HHmmssfff"));
            Directory.CreateDirectory(output);
            const int size = 768;
            for (int i = 0; i < Names.Length; i++)
            {
                var root = catalog.FindTool((ToolType)i).transform;
                var preview = new PreviewRenderUtility();
                var ghost = new GameObject("Tool art preview");
                ghost.hideFlags = HideFlags.HideAndDontSave;
                var prior = RenderTexture.active;
                try
                {
                    Bounds? aggregate = null;
                    foreach (var src in root.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        if (!src.enabled || src.forceRenderingOff || !src.gameObject.activeSelf) continue;
                        var mesh = src.GetComponent<MeshFilter>()?.sharedMesh;
                        if (mesh == null) continue;
                        var part = new GameObject(src.name);
                        part.transform.SetParent(ghost.transform, false);
                        var m = root.worldToLocalMatrix * src.localToWorldMatrix;
                        part.transform.SetLocalPositionAndRotation(m.MultiplyPoint3x4(Vector3.zero), m.rotation);
                        part.transform.localScale = m.lossyScale;
                        part.AddComponent<MeshFilter>().sharedMesh = mesh;
                        var renderer = part.AddComponent<MeshRenderer>();
                        renderer.sharedMaterials = src.sharedMaterials;
                        var properties = new MaterialPropertyBlock();
                        src.GetPropertyBlock(properties);
                        renderer.SetPropertyBlock(properties);
                        if (!aggregate.HasValue) aggregate = renderer.bounds;
                        else { var b = aggregate.Value; b.Encapsulate(renderer.bounds); aggregate = b; }
                    }
                    if (!aggregate.HasValue) throw new InvalidOperationException("No visible mesh " + Names[i]);
                    var bounds = aggregate.Value;
                    preview.AddSingleGO(ghost);
                    preview.camera.clearFlags = CameraClearFlags.SolidColor;
                    preview.camera.backgroundColor = new Color(.15f,.155f,.17f);
                    preview.camera.orthographic = true;
                    preview.camera.orthographicSize = Mathf.Max(.12f, bounds.extents.magnitude * 1.10f);
                    preview.camera.nearClipPlane = .03f;
                    preview.camera.farClipPlane = 20;
                    preview.lights[0].intensity = 1.55f;
                    preview.lights[0].transform.rotation = Quaternion.Euler(35, 40, 0);
                    preview.lights[1].intensity = 1.0f;
                    preview.lights[1].transform.rotation = Quaternion.Euler(340, 210, 0);
                    for (int j = 0; j < (i == 4 ? 3 : 2); j++)
                    {
                        Vector3 view = i == 4
                            ? (j == 0 ? new Vector3(.35f,.2f,1) : j == 1 ? new Vector3(-.72f,.24f,-1) : new Vector3(0,.1f,-1))
                            : (j == 0 ? new Vector3(.28f,1,-.28f) : new Vector3(-.28f,-1,-.28f));
                        if (i == 1) view = j == 0 ? new Vector3(.29f,1,-.28f) : new Vector3(1,.08f,-.21f);
                        if (i == 2) view = j == 0 ? new Vector3(1,.12f,-.25f) : new Vector3(-1,-.12f,-.25f);
                        var position = bounds.center + view.normalized * 3f;
                        preview.camera.transform.SetPositionAndRotation(position, Quaternion.LookRotation(bounds.center-position, i == 4 ? Vector3.up : Vector3.forward));
                        preview.BeginPreview(new Rect(0,0,size,size), GUIStyle.none);
                        preview.Render(true, false);
                        var result = preview.EndPreview();
                        var copy = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32);
                        Texture2D pixels = null;
                        try
                        {
                            Graphics.Blit(result, copy);
                            RenderTexture.active = copy;
                            pixels = new Texture2D(size,size,TextureFormat.RGB24,false);
                            pixels.ReadPixels(new Rect(0,0,size,size),0,0);
                            pixels.Apply();
                            File.WriteAllBytes(Path.Combine(output, Names[i] + "_" + (j + 1) + ".png"), pixels.EncodeToPNG());
                        }
                        finally
                        {
                            if (pixels != null) Object.DestroyImmediate(pixels);
                            RenderTexture.active = prior;
                            RenderTexture.ReleaseTemporary(copy);
                        }
                    }
                }
                finally
                {
                    RenderTexture.active = prior;
                    preview.Cleanup();
                    if (ghost != null) Object.DestroyImmediate(ghost);
                }
            }
            Debug.Log("[Approved tool art] Captured prefab views: " + output);
            return output;
        }

        [MenuItem("Podz/Tools/Apply compact tool collision")]
        static void ApplyCompactCollisionMenu() => ApplyCompactCollision();

        public static string ApplyCompactCollision()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Run the collision author in Edit Mode only.");
            var catalog = AssetDatabase.GetDependencies("Assets/Game/Scenes/Main.unity", false)
                .Select(AssetDatabase.LoadAssetAtPath<SavedDungeonAssets>).Where(x => x != null).Single();
            var types = new[] { ToolType.Spatula, ToolType.Net, ToolType.Shield };
            var tips = new[] { .28947f, .465f, .10f };
            var paths = new string[types.Length];
            for (int i = 0; i < types.Length; i++)
            {
                var tool = catalog.FindTool(types[i]);
                if (tool == null || tool.Tip == null || tool.Tip.parent != tool.transform ||
                    !tool.TryGetComponent<BoxCollider>(out _) || tool.GetComponentsInChildren<Collider>(true).Length != 1)
                    throw new InvalidOperationException("Tool anchor or collision layout changed: " + types[i]);
                var art = tool.transform.Find("ApprovedToolArt");
                var mesh = art == null ? null : art.GetComponent<MeshFilter>()?.sharedMesh;
                if (mesh == null || art.localPosition != Vector3.zero || art.localScale != Vector3.one || art.localRotation != Quaternion.identity)
                    throw new InvalidOperationException("Tool art local frame changed: " + types[i]);
                var size = mesh.bounds.size;
                if ((i == 0 && (size.z < .30f || size.z > .38f || size.x < .08f || size.x > .11f)) ||
                    (i == 1 && (size.z < .50f || size.z > .65f || size.x < .22f || size.x > .26f ||
                               mesh.bounds.max.y < .22f || mesh.bounds.max.y > .31f)) ||
                    (i == 2 && (size.x < .465f || size.x > .57f || size.y < .455f || size.y > .50f || size.z < .10f || size.z > .153f)))
                    throw new InvalidOperationException("Compact art was not imported for " + types[i] + ": " + size.ToString("F4"));
                paths[i] = AssetDatabase.GetAssetPath(tool);
                string expected = "Assets/_Project/Prefabs/Original/Tool_" + tool.Type + "/Tool_" + tool.Type + ".prefab";
                if (paths[i] != expected) throw new InvalidOperationException("Unexpected prefab destination " + paths[i]);
            }
            string backup = Path.Combine(Path.GetTempPath(), "Podz_CompactTools_Before", DateTime.Now.ToString("yyyyMMdd-HHmmssfff"));
            Directory.CreateDirectory(backup);
            for (int i = 0; i < paths.Length; i++)
                File.Copy(paths[i], Path.Combine(backup, Path.GetFileName(paths[i])), false);
            for (int i = 0; i < paths.Length; i++)
            {
                var root = PrefabUtility.LoadPrefabContents(paths[i]);
                try
                {
                    var tool = root.GetComponent<Tool>();
                    var box = root.GetComponent<BoxCollider>();
                    var art = root.transform.Find("ApprovedToolArt").GetComponent<MeshFilter>().sharedMesh.bounds;
                    tool.Tip.localPosition = new Vector3(tool.Tip.localPosition.x, tool.Tip.localPosition.y, tips[i]);
                    box.center = i == 2 ? new Vector3(0, 0, art.center.z) : art.center;
                    // The shield dish blocks; the narrow handle loops are decoration, not a blocking plane.
                    box.size = i == 2 ? new Vector3(.47f, .47f, art.size.z) : art.size;
                    EditorUtility.SetDirty(box);
                    PrefabUtility.SaveAsPrefabAsset(root, paths[i], out bool saved);
                    if (!saved) throw new InvalidOperationException("Failed saving " + paths[i]);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            return backup;
        }

        [MenuItem("Podz/Tools/Apply approved dungeon tool art")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Run the tool art author in Edit Mode only.");

            var catalog = AssetDatabase.GetDependencies("Assets/Game/Scenes/Main.unity", false)
                .Select(AssetDatabase.LoadAssetAtPath<SavedDungeonAssets>).Where(x => x != null).Single();
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) throw new InvalidOperationException("URP Lit unavailable");
            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "ApprovedTools_Albedo.png");
            string normalPath = Folder + "ApprovedTools_Normal.png";
            string metallicPath = Folder + "ApprovedTools_MetallicSmoothness.png";
            if (albedo == null || !(AssetImporter.GetAtPath(normalPath) is TextureImporter normalImporter) ||
                !(AssetImporter.GetAtPath(metallicPath) is TextureImporter metallicImporter))
                throw new InvalidOperationException("Approved tool textures missing");
            var paths = new string[Names.Length];
            var meshes = new Mesh[Names.Length];
            var angles = new Quaternion[Names.Length];
            for (int i = 0; i < Names.Length; i++)
            {
                var tool = catalog.FindTool((ToolType)i);
                if (tool == null || tool.Tip == null) throw new InvalidOperationException("Missing tool or gameplay tip " + Names[i]);
                paths[i] = AssetDatabase.GetAssetPath(tool);
                string expected = "Assets/_Project/Prefabs/Original/Tool_" + tool.Type + "/Tool_" + tool.Type + ".prefab";
                if (paths[i] != expected) throw new InvalidOperationException("Unexpected prefab destination " + paths[i]);
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + Names[i] + ".obj");
                var filter = model == null ? null : model.GetComponentsInChildren<MeshFilter>(true).Single();
                meshes[i] = filter == null ? null : filter.sharedMesh;
                if (meshes[i] == null || meshes[i].subMeshCount != 1 || meshes[i].vertexCount < 30 ||
                    meshes[i].bounds.size.sqrMagnitude < .01f || meshes[i].bounds.size.sqrMagnitude > 9f)
                    throw new InvalidOperationException("Invalid imported mesh " + Names[i]);
                var b = meshes[i].bounds;
                angles[i] = i != 4 && Mathf.Abs(b.min.z) > Mathf.Abs(b.max.z) ? Quaternion.Euler(0, 180, 0) : Quaternion.identity;
            }
            if (paths.Distinct().Count() != Names.Length) throw new InvalidOperationException("Duplicate tool prefab target");
            const string iconFolder = Folder + "Resources/ApprovedToolIcons";
            if (!AssetDatabase.IsValidFolder(Folder + "Resources")) AssetDatabase.CreateFolder(Folder.TrimEnd('/'), "Resources");
            if (!AssetDatabase.IsValidFolder(iconFolder)) AssetDatabase.CreateFolder(Folder + "Resources", "ApprovedToolIcons");
            foreach (var name in Names)
            {
                string icon = name + "_Icon.png";
                string source = Folder + icon, destination = iconFolder + "/" + icon;
                if (AssetDatabase.LoadAssetAtPath<Texture2D>(destination) != null) continue;
                if (AssetDatabase.LoadAssetAtPath<Texture2D>(source) == null)
                    throw new InvalidOperationException("Missing tool icon " + icon);
                string error = AssetDatabase.MoveAsset(source, destination);
                if (!string.IsNullOrEmpty(error)) throw new InvalidOperationException(error);
            }


            string backup = Path.Combine(Path.GetTempPath(), "Podz_ApprovedToolArt_Before", DateTime.Now.ToString("yyyyMMdd-HHmmssfff"));
            Directory.CreateDirectory(backup);
            for (int i = 0; i < paths.Length; i++)
                File.Copy(paths[i], Path.Combine(backup, Path.GetFileName(paths[i])), false);
            Debug.Log("[Approved tool art] Prefab before snapshots: " + backup);

            if (normalImporter.textureType != TextureImporterType.NormalMap)
            {
                normalImporter.textureType = TextureImporterType.NormalMap;
                normalImporter.SaveAndReimport();
            }
            if (metallicImporter.sRGBTexture)
            {
                metallicImporter.sRGBTexture = false;
                metallicImporter.SaveAndReimport();
            }
            var material = AssetDatabase.LoadAssetAtPath<Material>(Folder + "ApprovedToolAtlas.mat");
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, Folder + "ApprovedToolAtlas.mat");
            }
            material.shader = shader;
            material.SetTexture("_BaseMap", albedo);
            material.SetColor("_BaseColor", Color.white);
            material.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath));
            material.SetFloat("_BumpScale", .72f);
            material.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(metallicPath));
            material.SetFloat("_Smoothness", .83f);
            material.EnableKeyword("_NORMALMAP");
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);

            for (int i = 0; i < paths.Length; i++)
            {
                var root = PrefabUtility.LoadPrefabContents(paths[i]);
                try
                {
                    var tool = root.GetComponent<Tool>();
                    if (tool == null || tool.Type != (ToolType)i || tool.Tip == null ||
                        root.GetComponentsInChildren<Renderer>(true).Any(r => !(r is MeshRenderer)))
                        throw new InvalidOperationException("Unexpected prefab content: " + paths[i]);
                    var old = root.transform.Find("ApprovedToolArt");
                    if (old != null)
                    {
                        if (old.GetComponentsInChildren<Component>(true).Any(c => !(c is Transform || c is MeshFilter || c is MeshRenderer)))
                            throw new InvalidOperationException("Existing art contains gameplay components");
                        Object.DestroyImmediate(old.gameObject);
                    }
                    var render = new GameObject("ApprovedToolArt");
                    render.layer = root.layer;
                    render.transform.SetParent(root.transform, false);
                    render.transform.localRotation = angles[i];
                    render.AddComponent<MeshFilter>().sharedMesh = meshes[i];
                    var mr = render.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = material;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    foreach (var legacy in root.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        if (legacy == mr) continue;
                        var filter = legacy.GetComponent<MeshFilter>();
                        Object.DestroyImmediate(legacy);
                        if (filter != null) Object.DestroyImmediate(filter);
                    }
                    var so = new SerializedObject(tool);
                    var renders = so.FindProperty("_rends");
                    if (renders == null) throw new InvalidOperationException("Tool renderer binding missing");
                    renders.arraySize = 1;
                    renders.GetArrayElementAtIndex(0).objectReferenceValue = mr;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    PrefabUtility.SaveAsPrefabAsset(root, paths[i], out bool saved);
                    if (!saved) throw new InvalidOperationException("Failed saving " + paths[i]);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
        }
    }
}
