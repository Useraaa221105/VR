using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Podz
{
    // A flush stone inset. Only the live cube's top face is cut; the threshold, the
    // original material outside the kitchen and the continuous BoxCollider stay put.
    public sealed class KitchenFloorFinish : MonoBehaviour
    {
        const float West = -4f, East = 3.9f, South = -3.2f, North = 3.2f;
        const float Border = .2f;
        const int Cell = 128, Gutter = 4, Atlas = Cell * 4;
        MeshFilter _slab;
        Mesh _original, _rim, _stones;
        Texture2D _atlas;

        public static void Build(Transform tavern, Transform architecture)
        {
            if (!tavern) return;
            var shell = architecture ? architecture : tavern;
            if (shell.Find(nameof(KitchenFloorFinish))) return;
            var floor = shell.Find("Floor");
            if (!floor || !floor.TryGetComponent<BoxCollider>(out var box) || !box.enabled ||
                !floor.TryGetComponent<MeshFilter>(out var slab) || !slab.sharedMesh) return;

            // Both TavernArchitecture and the primitive fallback use a centred unit cube.
            // Leave an unfamiliar shell intact instead of clipping a custom floor.
            var mesh = slab.sharedMesh;
            var p = floor.localPosition;
            var s = floor.localScale;
            if (!mesh.isReadable || mesh.subMeshCount != 1 || mesh.vertexCount != 24 ||
                mesh.bounds.size != Vector3.one || mesh.bounds.center != Vector3.zero ||
                floor.localRotation != Quaternion.identity || Mathf.Abs(p.y + s.y / 2) > .0001f ||
                p.x - s.x / 2 >= West || p.x + s.x / 2 <= East ||
                p.z - s.z / 2 >= South || p.z + s.z / 2 <= North) return;

            var go = new GameObject(nameof(KitchenFloorFinish));
            go.transform.SetParent(shell, false);
            var finish = go.AddComponent<KitchenFloorFinish>();
            finish._slab = slab;
            finish._original = mesh;
            finish._rim = CutTop(mesh, p, s);
            finish._stones = Pave();
            finish._atlas = StoneAtlas();
            var block = new MaterialPropertyBlock();
            block.SetTexture("_BaseMap", finish._atlas);
            block.SetFloat("_Smoothness", .14f);
            block.SetFloat("_Metallic", 0f);
            go.AddComponent<MeshFilter>().sharedMesh = finish._stones;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = GameAssets.I.lit;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.SetPropertyBlock(block);
            slab.sharedMesh = finish._rim;
        }

        // Retain the five other cube faces and fill the four strips of its original
        // top around the inset. No second layer at the same depth and no height bias.
        static Mesh CutTop(Mesh source, Vector3 p, Vector3 s)
        {
            var v = new List<Vector3>(source.vertices);
            var uv = new List<Vector2>(source.uv);
            var indices = new List<int>(source.triangles);
            for (int i = indices.Count - 3; i >= 0; i -= 3)
                if (v[indices[i]].y > 0 && v[indices[i + 1]].y > 0 && v[indices[i + 2]].y > 0)
                    indices.RemoveRange(i, 3);

            float left = (West - p.x) / s.x, right = (East - p.x) / s.x;
            float bottom = (South - p.z) / s.z, top = (North - p.z) / s.z;
            void Rim(float x0, float x1, float z0, float z1)
            {
                Quad(v, indices, x0, x1, z0, z1, .5f);
                for (int i = v.Count - 4; i < v.Count; i++)
                    uv.Add(new Vector2(v[i].x + .5f, v[i].z + .5f));
            }
            Rim(-.5f, .5f, -.5f, bottom);
            Rim(-.5f, .5f, top, .5f);
            Rim(-.5f, left, bottom, top);
            Rim(right, .5f, bottom, top);
            return FinishMesh("Kitchen slab surround", v, uv, indices);
        }

        static void Quad(List<Vector3> v, List<int> indices, float x0, float x1, float z0, float z1, float y)
        {
            int a = v.Count;
            v.Add(new Vector3(x0, y, z0)); v.Add(new Vector3(x0, y, z1));
            v.Add(new Vector3(x1, y, z1)); v.Add(new Vector3(x1, y, z0));
            indices.Add(a); indices.Add(a + 1); indices.Add(a + 2);
            indices.Add(a); indices.Add(a + 2); indices.Add(a + 3);
        }

        static Mesh FinishMesh(string label, List<Vector3> v, List<Vector2> uv, List<int> indices)
        {
            var mesh = new Mesh { name = label };
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            mesh.UploadMeshData(true);
            return mesh;
        }

        static Mesh Pave()
        {
            var vertices = new List<Vector3>(1100);
            var uv = new List<Vector2>(1100);
            var indices = new List<int>(1650);
            var seed = new System.Random(1937); // Don't perturb gameplay randomness.
            const float l = West + Border, r = East - Border, b = South + Border, t = North - Border;
            void Tile(float x0, float x1, float z0, float z1, int slot, bool turn = false)
            {
                Quad(vertices, indices, x0, x1, z0, z1, 0);
                float u = (slot % 4 * Cell + Gutter) / (float)Atlas;
                float v = (slot / 4 * Cell + Gutter) / (float)Atlas;
                const float d = (Cell - 2f * Gutter) / Atlas;
                int shift = (turn ? 1 : 0) + (seed.Next(2) * 2);
                for (int i = 0; i < 4; i++)
                {
                    int k = (i + shift) % 4;
                    uv.Add(new Vector2(k > 1 ? u + d : u, k == 1 || k == 2 ? v + d : v));
                }
            }

            // Running bond, with a darker L of heat-resistant slabs by the cauldrons
            // on the west wall and the worktop on the north wall.
            for (int row = 0; row < 15; row++)
            {
                float z0 = Mathf.Lerp(b, t, row / 15f), z1 = Mathf.Lerp(b, t, (row + 1) / 15f);
                float split = row < 4 ? l : row < 12 ? -2.55f : 1.825f;
                float start = l;
                for (int i = 0; i < 12; i++)
                {
                    float end = l + (i + (row % 2 == 0 ? 1f : .5f)) * .625f;
                    if (start < split && split < end)
                    {
                        Tile(start, split, z0, z1, seed.Next(6, 11));
                        start = split;
                    }
                    Tile(start, end, z0, z1, start < split ? seed.Next(6, 11) : seed.Next(6));
                    start = end;
                }
                if (start < r - .001f) Tile(start, r, z0, z1, seed.Next(6));
            }
            for (int i = 0; i < 15; i++)
            {
                float a = l + i * .5f, c = l + (i + 1) * .5f;
                Tile(a, c, South, b, seed.Next(11, 15));
                Tile(a, c, t, North, seed.Next(11, 15));
            }
            for (int i = 0; i < 12; i++)
            {
                float a = b + i * .5f, c = b + (i + 1) * .5f;
                Tile(West, l, a, c, seed.Next(11, 15), true);
                Tile(r, East, a, c, seed.Next(11, 15), true);
            }
            Tile(West, l, South, b, 15); Tile(West, l, t, North, 15);
            Tile(r, East, South, b, 15); Tile(r, East, t, North, 15);
            return FinishMesh("Kitchen flagstones", vertices, uv, indices);
        }

        // Six neighbouring sandstone tones, five smoke-grey work stones, four
        // terracotta trims and a diamond corner. One small mipmapped albedo atlas.
        static Texture2D StoneAtlas()
        {
            Color32[] tones = {
                new(158,140,119,255), new(149,135,118,255), new(163,146,125,255),
                new(151,132,111,255), new(156,141,125,255), new(146,130,112,255),
                new(116,108,98,255), new(125,114,101,255), new(113,104,94,255),
                new(116,109,103,255), new(122,111,99,255),
                new(139,103,76,255), new(130,96,71,255), new(142,107,81,255),
                new(133,101,78,255), new(130,96,71,255)
            };
            var pixels = new Color32[Atlas * Atlas];
            for (int slot = 0; slot < tones.Length; ++slot)
            for (int y = 0; y < Cell; ++y)
            for (int x = 0; x < Cell; ++x)
            {
                float u = (x + .5f - Gutter) / (Cell - Gutter * 2);
                float v = (y + .5f - Gutter) / (Cell - Gutter * 2);
                float a = Mathf.Abs(u - .5f), b = Mathf.Abs(v - .5f);
                int i = (slot / 4 * Cell + y) * Atlas + slot % 4 * Cell + x;
                float grain = Mathf.PerlinNoise(slot * 11 + u * 12f, v * 9f) - .5f;
                float seam = Mathf.Min((.5f - a) * 1.5f, .5f - b);
                seam = Mathf.Min(seam, .968f - a - b) + grain * .011f;
                if (seam < .011f)
                {
                    pixels[i] = new Color32(90, 76, 65, 255);
                    continue;
                }
                float cloud = Mathf.PerlinNoise(slot * 7 + u * 3f, v * 2f + grain * .3f) - .5f;
                int change = Mathf.RoundToInt(grain * 9f + cloud * 17f);
                if (seam < .026f) change += (a > b ? u : v) < .5f ? -16 : 9;
                var tone = tones[slot];
                if ((slot >= 11 && slot < 15 && b < .044f) ||
                    (slot == 15 && (Mathf.Abs(a + b - .31f) < .043f || a + b < .09f)))
                    tone = new Color32(183, 142, 85, 255);
                pixels[i] = new Color32((byte)(tone.r + change), (byte)(tone.g + change),
                    (byte)(tone.b + change), 255);
            }
            var atlas = new Texture2D(Atlas, Atlas, TextureFormat.RGBA32, true)
            {
                name = "Kitchen limestone", filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Clamp, anisoLevel = 4
            };
            atlas.SetPixels32(pixels);
            atlas.Apply(true, true);
            return atlas;
        }

        void OnDestroy()
        {
            if (_slab && _slab.sharedMesh == _rim) _slab.sharedMesh = _original;
            Release(_rim); Release(_stones); Release(_atlas);
        }

        static void Release(Object asset)
        {
            if (!asset) return;
            if (Application.isPlaying) Destroy(asset); else DestroyImmediate(asset);
        }
    }
}
