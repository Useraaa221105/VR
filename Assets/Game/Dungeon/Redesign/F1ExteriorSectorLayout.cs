using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
#if UNITY_EDITOR
using System.IO;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
#endif

namespace Podz
{
    // Visible, editable native mesh assets. The canonical object catalog remains the source.
    // No colliders or gameplay behaviours, no runtime ownership of persistent Mesh objects.
    public sealed class F1ExteriorSectorLayout : MonoBehaviour
    {
        internal const int CurrentFormat = 1;
        internal const string RootName = "F1ExteriorSectors";
        internal const string RoofName = "F1 Exterior Roof - technical cutaway group";
        internal const string LandscapeName = "F1 Exterior Terrain and kingdom";
        [SerializeField] int format;
        [SerializeField] string sourceHash;
        [SerializeField] Vector3[] skyPins;
        [SerializeField] Vector3Int[] keys;
        [SerializeField] MeshRenderer[] renderers;
        [SerializeField] int triangles;
        [SerializeField] int protectedSkipped;

        internal string SourceHash => sourceHash;
        internal Vector3[] SkyPins => skyPins;
        internal Vector3Int[] Keys => keys;
        internal MeshRenderer[] Renderers => renderers;
        internal int Triangles => triangles;
        internal int ProtectedSkipped => protectedSkipped;
        internal static int Role(Vector3Int key) => key.y / 4;
        internal static bool Roof(Vector3Int key) => (key.y & 1) == 1;
        internal static string SectorName(Vector3Int key)
        {
            int role = Role(key);
            string category = role == 1 ? "Lake" : role == 2 ? "Cascade" :
                role == 3 ? "Foam" : role == 4 ? "Bioluminescent" : "StoneOrganic";
            return $"F1 exterior sector {category} {key}";
        }

        static bool UnitTransform(Transform t) => t.localPosition == Vector3.zero &&
            t.localRotation == Quaternion.identity && t.localScale == Vector3.one;
        static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        static bool Finite(Vector3 v) => Finite(v.x) && Finite(v.y) && Finite(v.z);

        internal bool Validate(Material landscape, Material fungi, out string reason)
        {
            reason = "metadata";
            if (format != CurrentFormat || string.IsNullOrEmpty(sourceHash) ||
                skyPins == null || skyPins.Length != 3 || Array.Exists(skyPins, v => !Finite(v)) ||
                keys == null || renderers == null || keys.Length != renderers.Length || keys.Length < 10 ||
                triangles < 1000 || protectedSkipped < 0 || landscape == null || fungi == null) return false;
            reason = "root/group hierarchy";
            if (name != RootName || !UnitTransform(transform) || !gameObject.activeSelf ||
                transform.childCount != 2 || GetComponentsInChildren<Collider>(true).Length != 0 ||
                GetComponentsInChildren<Rigidbody>(true).Length != 0 ||
                GetComponentsInChildren<MonoBehaviour>(true).Length != 1 ||
                GetComponentsInChildren<MeshFilter>(true).Length != keys.Length ||
                GetComponentsInChildren<MeshRenderer>(true).Length != keys.Length) return false;
            var roof = transform.Find(RoofName);
            var ground = transform.Find(LandscapeName);
            if (roof == null || ground == null || !UnitTransform(roof) || !UnitTransform(ground) ||
                !roof.gameObject.activeSelf || !ground.gameObject.activeSelf ||
                roof.childCount + ground.childCount != keys.Length) return false;
            var uniqueKeys = new HashSet<Vector3Int>();
            var uniqueRenderers = new HashSet<MeshRenderer>();
            long total = 0;
            for (int i = 0; i < keys.Length; i++)
            {
                var key = keys[i];
                var r = renderers[i];
                reason = "sector " + key;
                if (key.y < 0 || key.y > 19 || !uniqueKeys.Add(key) || r == null ||
                    !uniqueRenderers.Add(r) || !r.enabled || !r.gameObject.activeSelf ||
                    r.name != SectorName(key) || !UnitTransform(r.transform) ||
                    r.transform.parent != (Roof(key) ? roof : ground) || r.transform.childCount != 0 ||
                    r.shadowCastingMode != ShadowCastingMode.Off || r.receiveShadows ||
                    r.lightProbeUsage != LightProbeUsage.Off || r.reflectionProbeUsage != ReflectionProbeUsage.Off ||
                    r.sharedMaterials.Length != 1 || r.sharedMaterial != (Role(key) == 4 ? fungi : landscape) ||
                    !r.TryGetComponent<MeshFilter>(out var filter)) return false;
                var mesh = filter.sharedMesh;
                if (mesh == null || mesh.name != r.name || mesh.vertexCount == 0 ||
                    mesh.subMeshCount != 1 || mesh.GetTopology(0) != MeshTopology.Triangles ||
                    !mesh.HasVertexAttribute(VertexAttribute.Position) ||
                    !mesh.HasVertexAttribute(VertexAttribute.Normal) ||
                    !mesh.HasVertexAttribute(VertexAttribute.Color) ||
                    mesh.GetVertexAttributeDimension(VertexAttribute.Color) != 4 ||
                    mesh.GetVertexAttributeFormat(VertexAttribute.Color) != VertexAttributeFormat.Float32 ||
                    !Finite(mesh.bounds.center) || !Finite(mesh.bounds.extents)) return false;
                uint indices = mesh.GetIndexCount(0);
                if (indices == 0 || indices % 3 != 0) return false;
                total += indices / 3;
            }
            reason = "triangle count";
            if (total != triangles) return false;
            reason = null;
            return true;
        }

#if UNITY_EDITOR
        internal void Configure(string hash, Vector3[] sky, Vector3Int[] sectorKeys,
            MeshRenderer[] sectorRenderers, int total, int rejected)
        {
            format = CurrentFormat; sourceHash = hash; skyPins = (Vector3[])sky.Clone();
            keys = sectorKeys; renderers = sectorRenderers; triangles = total; protectedSkipped = rejected;
        }
#endif
    }

    internal sealed partial class F1ExteriorWorld
    {
        const string SectorResource = "DungeonRedesign/F1ExteriorKit/BakedSectors/F1ExteriorSectors";
        const string LandscapeResource = "DungeonRedesign/F1ExteriorKit/F1Landscape";
        const string FungiResource = "DungeonRedesign/F1ExteriorKit/F1Bioluminescent";
        int _bakedSectorCount;

        // Same exact weld and index order previously used by Commit(). Used by both
        // the editor bake and the existing runtime fallback: positions, normals and
        // float RGBA remain bit-identical, no face removal or normal recalculation.
        static Mesh MakeSectorMesh(Vector3Int key, Sector s)
        {
            var mesh = new Mesh { name = F1ExteriorSectorLayout.SectorName(key) };
            var v = new List<Vector3>(s.V.Count);
            var normals = new List<Vector3>(s.V.Count);
            var colors = new List<Color>(s.V.Count);
            var unique = new Dictionary<(Vector3, Vector3, Color), int>();
            var t = new int[s.V.Count];
            for (int i = 0; i < t.Length; i++)
            {
                var k = (s.V[i], s.N[i], s.C[i]);
                if (!unique.TryGetValue(k, out int n))
                { n = v.Count; unique.Add(k, n); v.Add(k.Item1); normals.Add(k.Item2); colors.Add(k.Item3); }
                t[i] = n;
            }
            if (v.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(v); mesh.SetNormals(normals); mesh.SetColors(colors);
            mesh.SetTriangles(t, 0, true); mesh.RecalculateBounds();
            return mesh;
        }

        Material CreateSectorFungiMaterial()
        {
            var template = Resources.Load<Material>(FungiResource);
            var material = template != null ? new Material(template) : new Material(_material);
            material.name = "F1 exterior - bioluminescent mushrooms";
            material.SetVector("_WorldCenter", _material.GetVector("_WorldCenter"));
            foreach (var name in new[] { "_SkyA", "_SkyB", "_SkyC" })
                material.SetVector(name, _material.GetVector(name));
            material.SetFloat("_LightingStage", _material.GetFloat("_LightingStage"));
            return material;
        }

        // A/B control leaves the original implementation available even with the
        // new assets present. Noncanonical, missing or malformed catalogs fall back.
        bool TryMountBakedSectors()
        {
            if (!MatchesCanonical() ||
                Array.IndexOf(Environment.GetCommandLineArgs(), "-podz-f1-unbaked") >= 0) return false;
#if UNITY_EDITOR
            if (SessionState.GetBool("Podz.SkipBakedF1Sectors", false)) return false;
#endif
            GameObject roof = null, landscape = null;
            Material fungiMaterial = null;
            try
            {
                var prefab = Resources.Load<GameObject>(SectorResource);
                if (prefab == null) return false;
                var landscapeMaterial = Resources.Load<Material>(LandscapeResource);
                var fungiTemplate = Resources.Load<Material>(FungiResource);
                if (!prefab.TryGetComponent<F1ExteriorSectorLayout>(out var layout)) return false;
                if (!layout.Validate(landscapeMaterial, fungiTemplate, out string reason))
                {
                    Debug.LogWarning("[F1 baked sectors] Invalid catalog; retaining original runtime path: " + reason);
                    return false;
                }
#if UNITY_EDITOR
                if (layout.SourceHash != EditorSourceHash())
                {
                    Debug.LogWarning("[F1 baked sectors] Editable source changed; regenerate/verify sectors. Using original path.");
                    return false;
                }
#endif
                GeoSkylightPins = (Vector3[])layout.SkyPins.Clone();
                BindSky();
                var roles = new Dictionary<string, int>();
                for (int i = 0; i < layout.Keys.Length; i++)
                    roles.Add(layout.Renderers[i].name, F1ExteriorSectorLayout.Role(layout.Keys[i]));

                // Clone the two groups directly. The gameplay hierarchy remains exactly
                // Root/Roof or Root/Terrain/Sector; the metadata prefab root is not spawned.
                roof = Object.Instantiate(prefab.transform.Find(F1ExteriorSectorLayout.RoofName).gameObject, _root, false);
                roof.name = F1ExteriorSectorLayout.RoofName;
                landscape = Object.Instantiate(prefab.transform.Find(F1ExteriorSectorLayout.LandscapeName).gameObject, _root, false);
                landscape.name = F1ExteriorSectorLayout.LandscapeName;
                int mounted = 0;
                foreach (var group in new[] { roof, landscape })
                    foreach (var renderer in group.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        int role = roles[renderer.name];
                        if (role == 4 && fungiMaterial == null) fungiMaterial = CreateSectorFungiMaterial();
                        renderer.sharedMaterial = role == 4 ? fungiMaterial : _material;
                        mounted++;
                    }
                if (mounted != layout.Keys.Length) throw new InvalidOperationException("sector mount count mismatch");

                // In a player, the persistent meshes are render-only. Release the
                // temporary CPU-readable data as the original runtime Commit did.
                // Keep Editor assets readable for authoring, exact verification and QA.
                if (!Application.isEditor)
                    foreach (var group in new[] { roof, landscape })
                        foreach (var filter in group.GetComponentsInChildren<MeshFilter>(true))
                            if (filter.sharedMesh.isReadable) filter.sharedMesh.UploadMeshData(true);

                if (fungiMaterial != null) _view.OwnedMaterials.Add(fungiMaterial);
                // Persistent meshes are intentionally absent from _view.Meshes, which
                // destroys only meshes constructed during the current level visit.
                _view.Triangles += layout.Triangles;
                _triangles = layout.Triangles;
                _protectedSkipped = layout.ProtectedSkipped;
                _bakedSectorCount = mounted;
                Debug.Log($"[F1 baked sectors] mounted {mounted} persistent meshes; {_triangles} tris; no runtime source catalog reconstruction.");
                return true;
            }
            catch (Exception ex)
            {
                if (roof != null) { roof.SetActive(false); Object.Destroy(roof); }
                if (landscape != null) { landscape.SetActive(false); Object.Destroy(landscape); }
                if (fungiMaterial != null) Object.Destroy(fungiMaterial);
                Debug.LogWarning("[F1 baked sectors] Mount failed; retaining original runtime path. " + ex);
                return false;
            }
        }

#if UNITY_EDITOR
        const string SectorFolder = BakeFolder + "/BakedSectors";
        const string SectorPrefabPath = SectorFolder + "/F1ExteriorSectors.prefab";

        const string SectorMeshBankPath = SectorFolder + "/SectorMeshes.asset";
        static Hash128 _lastImportedSourceHash;
        static string _lastPortableSourceHash;
        static string EditorSourceHash()
        {
            const string sourcePath = BakeFolder + "/F1ExteriorLayout.prefab";
            // The imported dependency hash can vary by build target. Use it only as a
            // cheap invalidation key for a stable hash of the actual geometry-source files.
            var imported = AssetDatabase.GetAssetDependencyHash(sourcePath);
            if (_lastPortableSourceHash != null && imported.Equals(_lastImportedSourceHash))
                return _lastPortableSourceHash;
            var dependencies = AssetDatabase.GetDependencies(sourcePath, true);
            Array.Sort(dependencies, StringComparer.Ordinal);
            using var stream = new MemoryStream();
            using var sha = SHA256.Create();
            int count = 0;
            using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, true))
            {
                foreach (var path in dependencies)
                {
                    bool sourceGeometry = path == sourcePath ||
                        (path.StartsWith(BakeFolder + "/Models/", StringComparison.Ordinal) && path.EndsWith(".prefab", StringComparison.Ordinal)) ||
                        (path.StartsWith(BakeFolder + "/Meshes/", StringComparison.Ordinal) && path.EndsWith(".asset", StringComparison.Ordinal));
                    if (!sourceGeometry) continue;
                    writer.Write(path);
                    using (var file = File.OpenRead(path)) writer.Write(sha.ComputeHash(file));
                    using (var meta = File.OpenRead(path + ".meta")) writer.Write(sha.ComputeHash(meta));
                    count++;
                }
            }
            if (count < 10) throw new InvalidOperationException("Incomplete editable geometry dependency list.");
            stream.Position = 0;
            _lastPortableSourceHash = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
            _lastImportedSourceHash = imported;
            return _lastPortableSourceHash;
        }

        static F1ExteriorWorld CollectCanonicalSectors(Material material)
        {
            var rooms = CanonicalRooms();
            var art = new F1ExteriorWorld(null, Centre(rooms), rooms, null, material);
            // Read the CURRENT editable source catalog, rather than regenerating from
            // obsolete procedural primitives or capturing a moving gameplay scene.
            if (!art.TryUseCatalog()) throw new InvalidOperationException("Cannot read canonical F1 exterior catalog.");
            if (art.GeoSkylightPins == null || art.GeoSkylightPins.Length != 3 ||
                art._triangles < 1000 || art._sectors.Count < 10)
                throw new InvalidOperationException("Incomplete source sector geometry.");
            return art;
        }

        static void ConfigurePreviewRenderer(MeshRenderer r, Material mat)
        {
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        // Refuse to overwrite. A successful current bake stays editable and reproducible;
        // deliberate future rebakes should use a new output/version or explicitly remove
        // only this generated folder under Git. Existing hand-authored resources survive.
        internal static string BakePersistentSectors()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Requires Edit Mode.");
            if (AssetDatabase.IsValidFolder(SectorFolder) || Directory.Exists(SectorFolder))
                throw new InvalidOperationException("Refusing to overwrite existing sector bake: " + SectorFolder);
            var landscape = AssetDatabase.LoadAssetAtPath<Material>(BakeFolder + "/F1Landscape.mat");
            var fungi = AssetDatabase.LoadAssetAtPath<Material>(BakeFolder + "/F1Bioluminescent.mat");
            if (landscape == null || fungi == null || landscape.shader == null || !landscape.shader.isSupported)
                throw new InvalidOperationException("Missing F1 material templates.");
            var hash = EditorSourceHash();
            var art = CollectCanonicalSectors(landscape);
            var scene = EditorSceneManager.NewPreviewScene();
            GameObject root = null;
            bool created = false;
            try
            {
                EnsureFolder(SectorFolder); created = true;
                AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<FloorSurfaceMeshBank>(), SectorMeshBankPath);
                root = new GameObject(F1ExteriorSectorLayout.RootName);
                SceneManager.MoveGameObjectToScene(root, scene);
                var roof = new GameObject(F1ExteriorSectorLayout.RoofName);
                SceneManager.MoveGameObjectToScene(roof, scene); roof.transform.SetParent(root.transform, false);
                var ground = new GameObject(F1ExteriorSectorLayout.LandscapeName);
                SceneManager.MoveGameObjectToScene(ground, scene); ground.transform.SetParent(root.transform, false);
                var keys = new List<Vector3Int>();
                var renderers = new List<MeshRenderer>();
                int total = 0;
                foreach (var pair in art._sectors)
                {
                    if (pair.Value.V.Count == 0) continue;
                    var key = pair.Key;
                    var mesh = MakeSectorMesh(key, pair.Value);
                    // Each sector owns its native Mesh subasset, stored in one binary bank
                    // using the project's existing PreferBinarySerialization marker.
                    AssetDatabase.AddObjectToAsset(mesh, SectorMeshBankPath);
                    var go = new GameObject(mesh.name);
                    SceneManager.MoveGameObjectToScene(go, scene);
                    go.transform.SetParent(F1ExteriorSectorLayout.Roof(key) ? roof.transform : ground.transform, false);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var renderer = go.AddComponent<MeshRenderer>();
                    ConfigurePreviewRenderer(renderer, F1ExteriorSectorLayout.Role(key) == 4 ? fungi : landscape);
                    keys.Add(key); renderers.Add(renderer);
                    total += pair.Value.V.Count / 3;
                }
                if (total != art._triangles) throw new InvalidOperationException("Baked triangle count mismatch.");
                root.AddComponent<F1ExteriorSectorLayout>().Configure(hash, art.GeoSkylightPins,
                    keys.ToArray(), renderers.ToArray(), total, art._protectedSkipped);
                AssetDatabase.SaveAssets();
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, SectorPrefabPath, out bool saved);
                if (!saved || prefab == null) throw new InvalidOperationException("Sector prefab save failed.");
                AssetDatabase.SaveAssets();
                var report = VerifyPersistentSectors();
                Debug.Log("[F1 baked sectors] " + report);
                return report;
            }
            catch
            {
                if (root != null) { Object.DestroyImmediate(root); root = null; }
                // This folder did not exist on entry and contains only generated candidates.
                if (created) AssetDatabase.DeleteAsset(SectorFolder);
                throw;
            }
            finally
            {
                if (root != null) Object.DestroyImmediate(root);
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        // Full exact verification after save and before every release. The source is
        // reconstructed separately and compared against each persistent mesh's actual
        // position, normal, float RGBA and triangle arrays, not a file-level hash.
        static string MeshDigest(Mesh mesh)
        {
            var v = mesh.vertices; var n = mesh.normals; var color = mesh.colors;
            var idx = mesh.GetTriangles(0);
            using var stream = new MemoryStream();
            using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, true))
            {
                writer.Write(mesh.vertexCount); writer.Write(v.Length); writer.Write(n.Length);
                writer.Write(color.Length); writer.Write(idx.Length);
                foreach (var a in v) { writer.Write(a.x); writer.Write(a.y); writer.Write(a.z); }
                foreach (var a in n) { writer.Write(a.x); writer.Write(a.y); writer.Write(a.z); }
                foreach (var a in color) { writer.Write(a.r); writer.Write(a.g); writer.Write(a.b); writer.Write(a.a); }
                foreach (int i in idx) writer.Write(i);
            }
            stream.Position = 0;
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
        }

        internal static string VerifyPersistentSectors()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Requires Edit Mode.");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SectorPrefabPath);
            if (prefab == null || !prefab.TryGetComponent<F1ExteriorSectorLayout>(out var layout))
                throw new InvalidOperationException("Missing sector prefab.");
            var landscape = AssetDatabase.LoadAssetAtPath<Material>(BakeFolder + "/F1Landscape.mat");
            var fungi = AssetDatabase.LoadAssetAtPath<Material>(BakeFolder + "/F1Bioluminescent.mat");
            if (!layout.Validate(landscape, fungi, out string reason))
                throw new InvalidOperationException("Invalid sector prefab: " + reason);
            if (layout.SourceHash != EditorSourceHash()) throw new InvalidOperationException("Sector source hash changed.");
            var expected = CollectCanonicalSectors(landscape);
            if (expected._triangles != layout.Triangles || expected._protectedSkipped != layout.ProtectedSkipped ||
                expected._sectors.Count != layout.Keys.Length) throw new InvalidOperationException("Sector summary changed.");
            for (int i = 0; i < 3; i++)
                if (!expected.GeoSkylightPins[i].Equals(layout.SkyPins[i]))
                    throw new InvalidOperationException("Skylight anchor changed: " + i);
            int vertices = 0;
            var allBankMeshes = new HashSet<Mesh>();
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(SectorMeshBankPath))
                if (asset is Mesh m) allBankMeshes.Add(m);
            if (allBankMeshes.Count != layout.Keys.Length) throw new InvalidOperationException("Unexpected sector mesh bank count.");
            for (int i = 0; i < layout.Keys.Length; i++)
            {
                var key = layout.Keys[i];
                if (!expected._sectors.TryGetValue(key, out var cell)) throw new InvalidOperationException("Unexpected sector " + key);
                var mesh = layout.Renderers[i].GetComponent<MeshFilter>().sharedMesh;
                if (!EditorUtility.IsPersistent(mesh) ||
                    AssetDatabase.GetAssetPath(mesh) != SectorMeshBankPath || !allBankMeshes.Remove(mesh))
                    throw new InvalidOperationException("Nonpersistent or unexpected mesh " + key);
                var fresh = MakeSectorMesh(key, cell);
                try
                {
                    if (mesh.indexFormat != fresh.indexFormat ||
                        !mesh.bounds.center.Equals(fresh.bounds.center) || !mesh.bounds.extents.Equals(fresh.bounds.extents) ||
                        MeshDigest(mesh) != MeshDigest(fresh)) throw new InvalidOperationException("Geometry differs: " + key);
                    vertices += mesh.vertexCount;
                }
                finally { Object.DestroyImmediate(fresh); }
            }
            if (allBankMeshes.Count != 0) throw new InvalidOperationException("Unreferenced sector mesh subassets.");
            return $"PASS exact sectors={layout.Keys.Length}, vertices={vertices}, triangles={layout.Triangles}, protected rejected={layout.ProtectedSkipped}, prefab={SectorPrefabPath}, sourceHash={layout.SourceHash}";
        }
#endif
    }

#if UNITY_EDITOR
    public static class F1ExteriorSectorAuthoring
    {
        [MenuItem("Podz/Environment/Bake F1 persistent exterior sectors")]
        public static void Bake() => Debug.Log(F1ExteriorWorld.BakePersistentSectors());

        [MenuItem("Podz/Environment/Verify F1 persistent exterior sectors")]
        public static void Verify() => Debug.Log(F1ExteriorWorld.VerifyPersistentSectors());
    }
#endif
}
