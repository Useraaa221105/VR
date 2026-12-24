using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Podz
{
    internal static partial class RHEnvironment
    {
        internal sealed partial class Backdrop
        {
            // Only use a pre-batched derivative when the original saved surface is actually
            // mounted. The procedural fallback and atlas-capture workflows remain untouched.
            internal bool TryMountPreparedAtlasProps(RedesignView view)
            {
                if (_mountedSurface == null || _captureProps || _authoredProps == null ||
                    (_level != 1 && _level != 2 && _level != 4)) return false;
#if UNITY_EDITOR
                if (UnityEditor.SessionState.GetBool("Podz.SkipPreparedAtlasProps", false) ||
                    UnityEditor.SessionState.GetBool(SurfaceCaptureState, false)) return false;
#endif
                bool onlyProtected = _level == 1 && HasF1Exterior;
                var prefab = Resources.Load<GameObject>(PreparedAtlasProps.ResourcePath(_level, onlyProtected));
                if (prefab == null || !prefab.TryGetComponent<PreparedAtlasProps>(out var data) ||
                    !data.Matches(_authoredProps, _propsKey, onlyProtected)) return false;

                GameObject mounted = null;
                try
                {
                    mounted = UnityEngine.Object.Instantiate(prefab, _host, false);
                    mounted.name = "Prepared atlas props " + PreparedAtlasProps.Id(_level, onlyProtected);
                    // This is intentionally the same material/MPB decision as Flush() used by
                    // the original AppendPrefabMeshes pipeline. Texture/material colors and the
                    // alpha role, UVs, tangent and triangle winding have already been baked.
                    foreach (var r in mounted.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        if (r.sharedMaterial == data.AtlasMaterial)
                        {
                            r.sharedMaterial = _mountedSurface.Atmosphere;
                            _mountedSurface.ApplyShaderState(r);
                        }
                        r.shadowCastingMode = ShadowCastingMode.Off;
                        r.receiveShadows = false;
                    }
                    _authoredCount = data.SourceCount;
                    view.Triangles += data.Triangles;
                    // Do not append persistent Mesh Assets or materials to view.Meshes /
                    // view.OwnedMaterials: RedesignView.OnDestroy destroys those transient lists.
                    Debug.Log($"[Prepared atlas props] Floor {_level}, protected={onlyProtected}: " +
                        $"{_authoredCount} source objects, {data.Triangles} triangles.");
                    return true;
                }
                catch (Exception e)
                {
                    if (mounted != null)
                    {
                        mounted.SetActive(false);
                        UnityEngine.Object.Destroy(mounted);
                    }
                    Debug.LogWarning("[Prepared atlas props] falling back to source meshes: " + e.Message);
                    return false;
                }
            }

#if UNITY_EDITOR
            const string PreparedAssetFolder = "Assets/Game/Dungeon/Locations/Resources/" + PreparedAtlasProps.ResourceFolder;

            // Source key is the current, exact millimetre canonical key serialized by
            // AuthoredFloorProps. Refuse unknown keys rather than assume a world layout.
            static void ParsePreparedKey(AuthoredFloorProps source, int floor,
                out FloorLayout layout, out Vector3 eye, out bool pilot, out bool composition)
            {
                string[] tokens = source.LayoutKey.Split('/');
                int rooms = floor == 4 ? 1 : 8;
                int expectedLength = 2 + rooms * 6 + 3 + (floor == 2 ? 6 : floor == 1 ? 2 : 0);
                if (tokens.Length != expectedLength ||
                    !int.TryParse(tokens[0], out int revision) || revision != PropsRevision ||
                    !int.TryParse(tokens[1], out int actualFloor) || actualFloor != floor)
                    throw new InvalidOperationException("Unknown AtlasProps LayoutKey: " + source.LayoutKey);
                int p = 2;
                float Next()
                {
                    if (!int.TryParse(tokens[p++], System.Globalization.NumberStyles.Integer,
                        System.Globalization.CultureInfo.InvariantCulture, out int mm))
                        throw new InvalidOperationException("Invalid AtlasProps coordinate: " + source.LayoutKey);
                    return mm / 1000f;
                }
                Vector3 Take() => new Vector3(Next(), Next(), Next());
                layout = new FloorLayout();
                for (int i = 0; i < rooms; ++i) layout.Rooms.Add(new Bounds(Take(), Take()));
                eye = Take();
                pilot = composition = false;
                if (floor == 2)
                {
                    layout.TransitionEntrance = Take();
                    layout.TransitionForward = Take();
                }
                else if (floor == 1)
                {
                    if (!bool.TryParse(tokens[p++], out pilot) || !bool.TryParse(tokens[p++], out composition))
                        throw new InvalidOperationException("Unknown F1 AtlasProps palette key.");
                }
                if (p != tokens.Length) throw new InvalidOperationException("AtlasProps key parse incomplete.");
            }

            static void EnsurePreparedFolder(string path)
            {
                if (UnityEditor.AssetDatabase.IsValidFolder(path)) return;
                string parent = path.Substring(0, path.LastIndexOf('/'));
                string name = path.Substring(path.LastIndexOf('/') + 1);
                EnsurePreparedFolder(parent);
                if (string.IsNullOrEmpty(UnityEditor.AssetDatabase.CreateFolder(parent, name)))
                    throw new InvalidOperationException("Cannot create bake folder: " + path);
            }

            public static void BakePreparedAtlasProps()
            {
                if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)
                    throw new InvalidOperationException("Prepared AtlasProps bake requires Edit Mode.");
                foreach (int floor in new[] {1, 2, 4})
                {
                    var sourcePath = $"Assets/Game/Dungeon/Locations/Resources/Locations/AtlasProps/Floor_{floor:00}/Floor_{floor:00}.prefab";
                    var sourcePrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
                    if (sourcePrefab == null || !sourcePrefab.TryGetComponent<AuthoredFloorProps>(out var source))
                        throw new InvalidOperationException("Missing editable AtlasProps: " + sourcePath);
                    ParsePreparedKey(source, floor, out var layout, out var eye, out bool pilot, out bool composition);
                    BakePreparedBranch(source, sourcePath, floor, layout, eye, pilot, composition, false);
                    if (floor == 1)
                        BakePreparedBranch(source, sourcePath, floor, layout, eye, pilot, composition, true);
                }
                UnityEditor.AssetDatabase.SaveAssets();
            }

            static void BakePreparedBranch(AuthoredFloorProps source, string sourcePath, int floor,
                FloorLayout layout, Vector3 eye, bool pilot, bool composition, bool onlyProtected)
            {
                string id = PreparedAtlasProps.Id(floor, onlyProtected);
                string folder = PreparedAssetFolder + "/" + id;
                string prefabPath = folder + "/" + id + ".prefab";
                // Never silently overwrite an existing derived prefab: stale asset requires explicit
                // reviewed regeneration after source edits.
                if (UnityEditor.AssetDatabase.IsValidFolder(folder))
                {
                    var previous = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                    if (previous != null && previous.TryGetComponent<PreparedAtlasProps>(out var old) &&
                        old.Matches(source, source.LayoutKey, onlyProtected))
                    {
                        Debug.Log("[Prepared atlas props] already current: " + id);
                        return;
                    }
                    throw new InvalidOperationException("Prepared AtlasProps folder is stale or incomplete: " + folder);
                }

                var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
                GameObject root = null;
                try
                {
                    root = new GameObject(id);
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
                    var b = new Backdrop(root.transform, root.transform, layout, floor, eye);
                    b._referencePilot = pilot;
                    b._compositionStudy = composition;
                    b._authoredProps = source;
                    b._propsKey = b.GetPropsKey();
                    if (!b.Ready || b._propsKey != source.LayoutKey)
                        throw new InvalidOperationException("Prepared floor layout/material mismatch: " + id);

                    // Use the existing exact selection and triangle append implementation, not
                    // a new mesh combiner. The F1 protected branch invokes precisely the
                    // original Keep predicate with guide-lantern anchors and footprint checks.
                    if (onlyProtected) b.AppendF1ProtectedProps();
                    else b.AppendAuthoredProps();

                    // This bake starts with empty chunks and saves ONLY the selected AtlasProps
                    // stage. All other runtime or baked surfaces/effects stay unmodified.
                    if (b._authoredCount <= 0) throw new InvalidOperationException("No source AtlasProps: " + id);
                    int triangles = 0, renders = 0;
                    var meshList = new List<Mesh>();
                    var atlasMat = b._material;
                    bool HasData(Chunk ch)
                        => ch != null && ch.V.Count > 0 && ch.V.Count % 3 == 0 &&
                           ch.N.Count == ch.V.Count && ch.C.Count == ch.V.Count &&
                           (ch.U == null || ch.U.Count == ch.V.Count);
                    void Emit(Dictionary<Vector2Int, Chunk> cells, Material material, bool atlas)
                    {
                        if (material == null) throw new InvalidOperationException("Missing prepared material.");
                        foreach (var pair in cells)
                        {
                            var ch = pair.Value;
                            if (!HasData(ch)) throw new InvalidOperationException("Invalid prepared chunk.");
                            var label = $"Sector_{pair.Key.x}_{pair.Key.y}";
                            var sector = root.transform.Find(label);
                            if (sector == null)
                            {
                                sector = new GameObject(label).transform;
                                sector.SetParent(root.transform, false);
                            }
                            var node = new GameObject(atlas ? "Atlas" : material.name);
                            node.transform.SetParent(sector, false);
                            // Match Flush(): vertices are relative to the floor's identity origin.
                            // Sectors are hierarchy grouping only; no positional shift is introduced.
                            var mesh = b.CreateVisualMesh(ch, $"{id}_{label}_{renders:000}");
                            mesh.hideFlags = HideFlags.None;
                            meshList.Add(mesh);
                            node.AddComponent<MeshFilter>().sharedMesh = mesh;
                            var renderer = node.AddComponent<MeshRenderer>();
                            renderer.sharedMaterial = material;
                            renderer.shadowCastingMode = ShadowCastingMode.Off;
                            renderer.receiveShadows = false;
                            triangles += ch.V.Count / 3;
                            renders++;
                        }
                    }
                    Emit(b._chunks, atlasMat, true);
                    foreach (var group in b._materialChunks) Emit(group.Value, group.Key, false);
                    if (triangles == 0 || renders == 0) throw new InvalidOperationException("No prepared meshes: " + id);
                    root.AddComponent<PreparedAtlasProps>().Configure(source, onlyProtected, atlasMat,
                        b._authoredCount, triangles, renders,
                        PreparedAtlasProps.SourceFingerprint(sourcePath));
                    EnsurePreparedFolder(folder);
                    string bankPath = folder + "/Meshes.asset";
                    var bank = ScriptableObject.CreateInstance<FloorSurfaceMeshBank>();
                    UnityEditor.AssetDatabase.CreateAsset(bank, bankPath);
                    foreach (var mesh in meshList) UnityEditor.AssetDatabase.AddObjectToAsset(mesh, bankPath);
                    UnityEditor.AssetDatabase.SaveAssets();
                    var result = UnityEditor.PrefabUtility.SaveAsPrefabAsset(root, prefabPath, out bool ok);
                    if (!ok || result == null || !result.TryGetComponent<PreparedAtlasProps>(out var saved) ||
                        !saved.Matches(source, source.LayoutKey, onlyProtected))
                        throw new InvalidOperationException("Prepared prefab did not validate: " + prefabPath);
                    Debug.Log($"[Prepared atlas props bake] {id}: {b._authoredCount} editable source objects; " +
                        $"{renders} batched MeshRenderers, {triangles} triangles -> {prefabPath}");
                }
                finally
                {
                    if (root != null)
                    {
                        foreach (var f in root.GetComponentsInChildren<MeshFilter>(true))
                            if (f.sharedMesh != null && !UnityEditor.EditorUtility.IsPersistent(f.sharedMesh))
                                UnityEngine.Object.DestroyImmediate(f.sharedMesh);
                    }
                    UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
                }
            }
#endif
        }
    }
}