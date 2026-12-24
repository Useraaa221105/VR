using System;
using UnityEngine;

namespace Podz
{
    // One persistent, local visual mesh for a stock fortress passage. This
    // marker has no Update, collision, gameplay or navigation behaviour.
    public sealed class PreparedFortressPassage : MonoBehaviour
    {
        public const int Revision = 2;
        public const int ExpectedTriangles = 176; // 12*4*2 crown + 2*5*4*2 jamb: wrapped stock has no direct Floor, so no bed.
        public const string ResourceFolder = "Locations/PreparedFortressPassages";
        [SerializeField] int revision, decimeters, triangles, vertices;
        [SerializeField] float passageLength;
        [SerializeField] Vector3 floorScale, floorPosition, meshBoundsCenter, meshBoundsSize;
        [SerializeField] Quaternion floorRotation;
        [SerializeField] string sourceFingerprint, meshFingerprint;

        internal int Triangles => triangles;
        internal string SourceFingerprintValue => sourceFingerprint;
        internal string MeshFingerprintValue => meshFingerprint;
        internal static readonly int[] StockKeys = { 14, 24, 34, 39, 54 };
        internal static bool IsStock(int key) => Array.IndexOf(StockKeys, key) >= 0;
        internal static string Id(int key) => $"Passage_{key}dm";
        public static string ResourcePath(int key) => ResourceFolder + "/" + Id(key) + "/" + Id(key);
        internal static string SourcePath(int key)
            => $"Assets/_Project/Prefabs/Original/FortressPassage_{key}dm/FortressPassage_{key}dm.prefab";

        // The canonical source is a wrapper whose only child is the authored
        // Corridor_00_01. The legacy caller searches Floor on the WRAPPER and
        // receives null, so half==0 and emits the arc only. Do not change that.
        internal static bool TryGetWrappedFloor(FortressGeometryBlock block, out Transform floor)
        {
            floor = null;
            if (block == null || block.RoomSize != Vector2.zero ||
                block.transform.childCount != 1 || block.transform.Find("Floor") != null) return false;
            var wrapper = block.transform.GetChild(0);
            if (wrapper.name != "Corridor_00_01" || !wrapper.gameObject.activeSelf ||
                wrapper.localPosition != Vector3.zero || wrapper.localRotation != Quaternion.identity ||
                wrapper.localScale != Vector3.one) return false;
            floor = wrapper.Find("Floor");
            return floor != null && floor.parent == wrapper && floor.gameObject.activeSelf;
        }
        internal bool Matches(FortressGeometryBlock block, Transform floor, int key, Material material)
        {
            if (revision != Revision || key != decimeters || !IsStock(key) ||
                block == null || floor == null || !TryGetWrappedFloor(block,out var nestedFloor) || nestedFloor != floor ||
                block.PassageLength != passageLength || Mathf.RoundToInt(passageLength * 10f) != key ||
                // Exact stored floor input; no nearest-length guessing or scaling.
                floor.localScale.z != floorScale.z ||
                floor.localScale.x != floorScale.x || floor.localScale.y != floorScale.y ||
                floor.localPosition != floorPosition || floor.localRotation != floorRotation ||
                triangles != ExpectedTriangles || vertices != ExpectedTriangles * 3 ||
                string.IsNullOrEmpty(sourceFingerprint) || string.IsNullOrEmpty(meshFingerprint) ||
                material == null || transform.childCount != 0 || !gameObject.activeSelf ||
                transform.localPosition != Vector3.zero || transform.localRotation != Quaternion.identity ||
                transform.localScale != Vector3.one ||
                GetComponentsInChildren<Collider>(true).Length != 0 ||
                GetComponentsInChildren<Behaviour>(true).Length != 1 ||
                !TryGetComponent<MeshFilter>(out var filter) ||
                !TryGetComponent<MeshRenderer>(out var renderer) ||
                renderer.sharedMaterial != material || renderer.sharedMaterials.Length != 1 || !renderer.enabled)
                return false;
            var mesh = filter.sharedMesh;
            return mesh != null && mesh.subMeshCount == 1 && mesh.GetTopology(0) == MeshTopology.Triangles &&
                mesh.vertexCount == vertices && mesh.GetIndexCount(0) == (uint)(triangles * 3) &&
                mesh.bounds.center == meshBoundsCenter && mesh.bounds.size == meshBoundsSize;
        }

#if UNITY_EDITOR
        internal void Configure(FortressGeometryBlock source, Transform floor, int key,
            Mesh mesh, string sourceHash, string meshHash)
        {
            revision = Revision;
            decimeters = key;
            passageLength = source.PassageLength;
            floorScale = floor.localScale;
            floorPosition = floor.localPosition;
            floorRotation = floor.localRotation;
            vertices = mesh.vertexCount;
            triangles = (int)mesh.GetIndexCount(0) / 3;
            meshBoundsCenter = mesh.bounds.center;
            meshBoundsSize = mesh.bounds.size;
            sourceFingerprint = sourceHash;
            meshFingerprint = meshHash;
        }

        // Raw stable dependency digest, not Unity's platform-specific importer hash.
        // These are the exact original source prefabs and geometry-building code.
        internal static string ComputeSourceFingerprint(int key)
        {
            string sourcePath = SourcePath(key);
            var paths = new System.Collections.Generic.SortedSet<string>(StringComparer.Ordinal);
            foreach (var p in UnityEditor.AssetDatabase.GetDependencies(sourcePath, true))
                if (p.StartsWith("Assets/", StringComparison.Ordinal)) paths.Add(p);
            paths.Add(sourcePath);
            foreach (var file in new[] { "RHEnvironment.cs", "RHEnvironment.AuthoredProps.cs",
                "RHEnvironment.FortressConnectivity.cs", "RHEnvironment.DungeonAtlas.cs",
                "PreparedFortressPassage.cs", "RHEnvironment.PreparedFortressPassage.cs" })
                paths.Add("Assets/Game/Dungeon/Redesign/" + file);
            using var buffer = new System.IO.MemoryStream();
            using var writer = new System.IO.BinaryWriter(buffer);
            using var sha = System.Security.Cryptography.SHA256.Create();
            void Add(string path)
            {
                if (!System.IO.File.Exists(path))
                    throw new InvalidOperationException("Missing prepared passage source: " + path);
                writer.Write(path);
                using var stream = System.IO.File.OpenRead(path);
                writer.Write(sha.ComputeHash(stream));
            }
            foreach (var path in paths)
            {
                Add(path);
                if (System.IO.File.Exists(path + ".meta")) Add(path + ".meta");
            }
            writer.Flush();
            buffer.Position = 0;
            return Convert.ToBase64String(sha.ComputeHash(buffer));
        }

        // Exact ordered native vertex/index payload after generation. Do not call
        // in the player; editor/bake verification catches stale or modified assets.
        internal static string ComputeMeshFingerprint(Mesh mesh)
        {
            if (mesh == null || !mesh.isReadable || mesh.subMeshCount != 1 ||
                mesh.GetTopology(0) != MeshTopology.Triangles)
                throw new InvalidOperationException("Prepared passage mesh is not readable triangles.");
            using var buffer = new System.IO.MemoryStream();
            using var writer = new System.IO.BinaryWriter(buffer);
            void V2(Vector2 v) { writer.Write(v.x); writer.Write(v.y); }
            void V3(Vector3 v) { writer.Write(v.x); writer.Write(v.y); writer.Write(v.z); }
            void V4(Vector4 v) { writer.Write(v.x); writer.Write(v.y); writer.Write(v.z); writer.Write(v.w); }
            void Pigment(Color c) { writer.Write(c.r); writer.Write(c.g); writer.Write(c.b); writer.Write(c.a); }
            writer.Write(mesh.vertexCount);
            writer.Write((int)mesh.indexFormat);
            V3(mesh.bounds.center); V3(mesh.bounds.size);
            var positions = mesh.vertices; writer.Write(positions.Length);
            foreach (var v in positions) V3(v);
            var normals = mesh.normals; writer.Write(normals.Length);
            foreach (var v in normals) V3(v);
            var colors = mesh.colors; writer.Write(colors.Length);
            foreach (var c in colors) Pigment(c);
            var uv = mesh.uv; writer.Write(uv.Length);
            foreach (var v in uv) V2(v);
            var tangents = mesh.tangents; writer.Write(tangents.Length);
            foreach (var v in tangents) V4(v);
            var indices = mesh.GetTriangles(0); writer.Write(indices.Length);
            foreach (var i in indices) writer.Write(i);
            writer.Flush();
            buffer.Position = 0;
            using var sha = System.Security.Cryptography.SHA256.Create();
            return Convert.ToBase64String(sha.ComputeHash(buffer));
        }

        [UnityEditor.MenuItem("Podz/Environment/Bake prepared fortress passages")]
        public static void BakeAll() => RHEnvironment.Backdrop.BakePreparedFortressPassages();

        [UnityEditor.MenuItem("Podz/Environment/Validate prepared fortress passages")]
        public static void ValidateAll() => RHEnvironment.Backdrop.ValidatePreparedFortressPassages(true);
#endif
    }
}