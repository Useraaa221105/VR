using System;
using UnityEngine;

namespace Podz
{
    // Derived runtime-only visual asset. The editable source prefab remains authoritative.
    public sealed class PreparedAtlasProps : MonoBehaviour
    {
        public const int BakeRevision = 1;
        public const string ResourceFolder = "Locations/PreparedAtlasProps";
        [SerializeField] int revision;
        [SerializeField] AuthoredFloorProps source;
        [SerializeField] string layoutKey;
        [SerializeField] bool protectedExterior;
        [SerializeField] Material atlasMaterial;
        [SerializeField] int triangleCount, sourceCount, rendererCount;
        [SerializeField] string sourceDependencyHash;

        internal AuthoredFloorProps Source => source;
        internal string SourceDependencyHash => sourceDependencyHash;
        internal int SourceCount => sourceCount;
        internal int Triangles => triangleCount;
        internal Material AtlasMaterial => atlasMaterial;
        public static string Id(int floor, bool onlyProtected)
            => $"Floor_{floor:00}_{(onlyProtected ? "Protected" : "Full")}";
        public static string ResourcePath(int floor, bool onlyProtected)
            => ResourceFolder + "/" + Id(floor, onlyProtected) + "/" + Id(floor, onlyProtected);

        internal bool Matches(AuthoredFloorProps expected, string key, bool onlyProtected)
        {
            if (revision != BakeRevision || source == null || source != expected ||
                source.LayoutKey != key || layoutKey != key || protectedExterior != onlyProtected ||
                atlasMaterial == null || sourceCount <= 0 || triangleCount <= 0 || rendererCount <= 0 ||
                transform.localPosition != Vector3.zero || transform.localRotation != Quaternion.identity ||
                transform.localScale != Vector3.one || !gameObject.activeSelf) return false;
#if UNITY_EDITOR
            // Editing the original source never silently renders the stale derivative in the Editor.
            try
            {
                var sourcePath = UnityEditor.AssetDatabase.GetAssetPath(source.gameObject);
                if (string.IsNullOrEmpty(sourcePath) ||
                    SourceFingerprint(sourcePath) != sourceDependencyHash)
                    return false;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Prepared atlas props] source validation failed: " + e.Message);
                return false;
            }
#endif
            var filters = GetComponentsInChildren<MeshFilter>(true);
            if (filters.Length != rendererCount ||
                GetComponentsInChildren<MeshRenderer>(true).Length != rendererCount ||
                GetComponentsInChildren<Collider>(true).Length != 0 ||
                GetComponentsInChildren<Behaviour>(true).Length != 1)
                return false;
            long triangles = 0;
            foreach (var filter in filters)
            {
                var mesh = filter.sharedMesh;
                if (mesh == null || mesh.subMeshCount != 1 || mesh.GetTopology(0) != MeshTopology.Triangles ||
                    !filter.TryGetComponent<MeshRenderer>(out var renderer) || renderer.sharedMaterial == null ||
                    renderer.sharedMaterials.Length != 1 || !renderer.enabled) return false;
                for (var t = filter.transform; t != transform; t = t.parent)
                    if (t == null || !t.gameObject.activeSelf) return false;
                triangles += (long)mesh.GetIndexCount(0) / 3;
            }
            return triangles == triangleCount;
        }

#if UNITY_EDITOR
        // Stable raw-file digest (rather than Unity's platform-dependent imported
        // dependency hash). This checks original editable geometry, source render
        // state, all project dependencies and the responsible append algorithm.
        // Shipping players never read or hash source project files.
        internal static string SourceFingerprint(string sourcePath)
        {
            var paths = new System.Collections.Generic.SortedSet<string>(StringComparer.Ordinal);
            foreach (string path in UnityEditor.AssetDatabase.GetDependencies(sourcePath, true))
                if (path.StartsWith("Assets/", StringComparison.Ordinal)) paths.Add(path);
            paths.Add(sourcePath);
            foreach (string file in new[] { "RHEnvironment.cs", "RHEnvironment.AuthoredProps.cs",
                "RHEnvironment.F1ExteriorIntegration.cs", "RHEnvironment.PreparedAtlasProps.cs",
                "PreparedAtlasProps.cs", "PreparedMeshExactStorage.cs" })
                paths.Add("Assets/Game/Dungeon/Redesign/" + file);
            using var buffer = new System.IO.MemoryStream();
            using var writer = new System.IO.BinaryWriter(buffer);
            using var sha = System.Security.Cryptography.SHA256.Create();
            void Add(string path)
            {
                if (!System.IO.File.Exists(path)) throw new InvalidOperationException("Missing prepared source: " + path);
                writer.Write(path);
                using var stream = System.IO.File.OpenRead(path);
                writer.Write(sha.ComputeHash(stream));
            }
            foreach (string path in paths)
            {
                Add(path);
                if (System.IO.File.Exists(path + ".meta")) Add(path + ".meta");
            }
            writer.Flush();
            buffer.Position = 0;
            return Convert.ToBase64String(sha.ComputeHash(buffer));
        }
        internal void Configure(AuthoredFloorProps input, bool onlyProtected, Material material,
            int inCount, int triangles, int renders, string dependencyHash)
        {
            source = input;
            revision = BakeRevision;
            layoutKey = input.LayoutKey;
            protectedExterior = onlyProtected;
            atlasMaterial = material;
            sourceCount = inCount;
            triangleCount = triangles;
            rendererCount = renders;
            sourceDependencyHash = dependencyHash;
        }

        // Migration-only metadata check; unlike Matches, source fingerprint may be stale
        // because the editor baker was intentionally changed. Full independently regenerated
        // mesh records/hierarchy/materials must be checked by the caller before refreshing it.
        internal bool SameMetadataForExactMigration(PreparedAtlasProps rebuilt)
        {
            return rebuilt != null && revision == BakeRevision && rebuilt.revision == revision &&
                source == rebuilt.source && source != null && layoutKey == rebuilt.layoutKey &&
                protectedExterior == rebuilt.protectedExterior && atlasMaterial == rebuilt.atlasMaterial &&
                sourceCount == rebuilt.sourceCount && triangleCount == rebuilt.triangleCount &&
                rendererCount == rebuilt.rendererCount && !string.IsNullOrEmpty(sourceDependencyHash) &&
                !string.IsNullOrEmpty(rebuilt.sourceDependencyHash);
        }

        internal void RefreshVerifiedFingerprint(string expectedOld, string verifiedNew)
        {
            if (sourceDependencyHash != expectedOld || string.IsNullOrEmpty(verifiedNew))
                throw new InvalidOperationException("Prepared atlas migration fingerprint changed unexpectedly.");
            sourceDependencyHash = verifiedNew;
        }

        [UnityEditor.MenuItem("Podz/Environment/Compact prepared fixed-floor atlas meshes exactly")]
        public static void CompactExistingAll() => RHEnvironment.Backdrop.CompactExistingPreparedAtlasStorage();


        [UnityEditor.MenuItem("Podz/Environment/Bake prepared fixed-floor atlas props")]
        public static void BakeAll() => RHEnvironment.Backdrop.BakePreparedAtlasProps();
#endif
    }
}