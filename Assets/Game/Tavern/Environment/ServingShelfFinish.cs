using System.Collections.Generic;
using UnityEngine;

namespace Podz
{
    // One renderer and the existing WindowShelf BoxCollider. Millimetres in the
    // section below: the front bevel stops 19 mm before the widest (290 mm) bowl.
    public sealed class ServingShelfFinish : MonoBehaviour
    {
        Mesh _oak;
        Texture2D _grain;

        internal static void Build(GameObject shelf, Kitchen kitchen)
        {
            var finish = shelf.AddComponent<ServingShelfFinish>();
            var z = new float[4];
            for (int i = 0; i < z.Length; i++)
                z[i] = -1000 * (kitchen.WindowSlot(i).z - shelf.transform.localPosition.z);

            finish._oak = new Carver().Build(z);
            finish._grain = Grain();
            shelf.GetComponent<MeshFilter>().sharedMesh = finish._oak;
            var block = new MaterialPropertyBlock();
            block.SetTexture("_BaseMap", finish._grain);
            block.SetTexture("_MainTex", finish._grain);
            block.SetColor("_BaseColor", Color.white);
            block.SetColor("_Color", Color.white);
            block.SetFloat("_Smoothness", .18f);
            block.SetFloat("_Metallic", 0f);
            shelf.GetComponent<MeshRenderer>().SetPropertyBlock(block);
        }

        void OnDestroy()
        {
            if (Application.isPlaying) { Destroy(_oak); Destroy(_grain); }
            else { DestroyImmediate(_oak); DestroyImmediate(_grain); }
        }

        // Grain runs along the shelf. The first two strips colour the burnt
        // bottoms and the sloping cut walls; the digits themselves are geometry.
        static Texture2D Grain()
        {
            const int w = 512, h = 256;
            var pixels = new Color32[w * h];
            byte Tint(float n) => (byte)Mathf.Clamp(n, 0, 255);
            for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                float x = (i + .5f) / w;
                float bend = Mathf.PerlinNoise(6 + x * 3, j * .027f) - .5f;
                float y = j + bend * 12 + 1.3f * Mathf.Sin(x * 16 + j * .04f);
                float lines = Mathf.PerlinNoise(x * 6, 20 + y * .41f) - .5f;
                float tone = 182 + 28 * bend + 32 * lines + 6 * Mathf.Sin(y * .73f);
                if (j < 16) tone = 51 + lines * 10;
                else if (j < 32) tone = 135 + 12 * lines;
                else if (j < 96)
                {
                    tone += 31;
                    if (j == 35 || j == 92) tone -= 57;
                    if (j == 36 || j == 91) tone += 23;
                }
                else
                {
                    int row = (j - 96) % 53;
                    if (row < 1 || row == 52) tone -= 57;
                    if (row == 1) tone += 20;
                    if (j >= 149 && j < 202) tone -= 12;
                }
                pixels[j * w + i] = new Color32(Tint(tone), Tint(.72f * tone - 10),
                    Tint(.42f * tone - 1), 255);
            }
            var grain = new Texture2D(w, h, TextureFormat.RGBA32, true)
            {
                name = "Serving oak", anisoLevel = 4, wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear
            };
            grain.SetPixels32(pixels);
            grain.Apply(true, true);
            return grain;
        }

        sealed class Carver
        {
            readonly List<Vector3> _vertices = new List<Vector3>();
            readonly List<Vector2> _uv = new List<Vector2>();
            readonly List<int> _indices = new List<int>();
            static readonly Vector3 Up = new Vector3(86, 82, 0).normalized;
            static readonly Vector3 In = new Vector3(Up.y, -Up.x, 0);
            static readonly float HalfFace = new Vector2(43, 41).magnitude;
            const float Depth = 3f;

            // Looking from the kitchen, local +Z is on the left. Unscale the mesh
            // rather than changing the Transform used by gameplay and raycasts.
            int Vertex(Vector3 mm, float u, float row)
            {
                _vertices.Add(new Vector3(mm.x / 500, mm.y / 100, mm.z / 1400));
                _uv.Add(new Vector2(.5f + u / 1400, row / 256));
                return _vertices.Count - 1;
            }

            int Front(Vector2 p, float depth, bool cutWall = false)
            {
                var local = new Vector3(-207, 9, -p.x) + Up * p.y + In * depth;
                float row = cutWall ? 24 : depth > 0 ? 8 : 64 + 30 * p.y / HalfFace;
                return Vertex(local, p.x, row);
            }

            void Triangle(int a, int b, int c)
            {
                if (Vector3.Cross(_vertices[b] - _vertices[a], _vertices[c] - _vertices[a]).sqrMagnitude < 1e-17f) return;
                _indices.Add(a); _indices.Add(b); _indices.Add(c);
            }

            void Quad(int a, int b, int c, int d)
            {
                Triangle(a, b, c);
                Triangle(a, c, d);
            }

            // Even-odd scan strips handle both concave outlines and the counter of 4.
            // Across each strip, edge intersections move linearly. No cap ever spans a cut.
            void Fill(Vector2[][] paths, float left, float right, float depth)
            {
                var rows = new SortedSet<float> { -HalfFace, HalfFace };
                foreach (var path in paths) foreach (var point in path) rows.Add(point.y);
                var spans = new List<Vector2>();
                float bottom = -HalfFace;
                foreach (float top in rows)
                {
                    if (top <= bottom) continue;
                    spans.Clear();
                    if (depth == 0) { spans.Add(new Vector2(left, left)); spans.Add(new Vector2(right, right)); }
                    foreach (var path in paths)
                    {
                        var a = path[path.Length - 1];
                        foreach (var b in path)
                        {
                            if (Mathf.Min(a.y, b.y) <= bottom && Mathf.Max(a.y, b.y) >= top)
                            {
                                float slope = (b.x - a.x) / (b.y - a.y);
                                spans.Add(new Vector2(a.x + (bottom - a.y) * slope, a.x + (top - a.y) * slope));
                            }
                            a = b;
                        }
                    }
                    spans.Sort((a, b) => (a.x + a.y).CompareTo(b.x + b.y));
                    for (int i = 0; i < spans.Count; i += 2)
                    {
                        var a = spans[i]; var b = spans[i + 1];
                        Quad(Front(new Vector2(a.x, bottom), depth), Front(new Vector2(a.y, top), depth),
                             Front(new Vector2(b.y, top), depth), Front(new Vector2(b.x, bottom), depth));
                    }
                    bottom = top;
                }
            }

            void Carve(Vector2[][] paths, float left, float right)
            {
                Fill(paths, left, right, 0);
                foreach (var contour in paths)
                {
                    int n = contour.Length;
                    var inset = new Vector2[n];
                    for (int i = 0; i < n; i++)
                    {
                        var a = (contour[i] - contour[(i + n - 1) % n]).normalized;
                        var b = (contour[(i + 1) % n] - contour[i]).normalized;
                        var normal = new Vector2(a.y + b.y, -a.x - b.x);
                        inset[i] = contour[i] + normal * (2.2f / (1 + Vector2.Dot(a, b)));
                    }
                    for (int i = 0; i < n; i++)
                    {
                        int j = (i + 1) % n;
                        Quad(Front(contour[i], 0, true), Front(contour[j], 0, true),
                             Front(inset[j], Depth, true), Front(inset[i], Depth, true));
                    }
                    inset.CopyTo(contour, 0);
                }
                Fill(paths, left, right, Depth);
            }

            public Mesh Build(float[] centres)
            {
                // Cross-section, clockwise in XY. The second edge is the continuous carved bevel.
                Vector3[] section = {
                    new Vector3(-250,-50), new Vector3(-250,-32), new Vector3(-164,50),
                    new Vector3(250,50), new Vector3(250,-50)
                };
                int End(int i, float width, int row) => Vertex(section[i] + Vector3.back * width, width, row);
                int Cap(int i, float width) => Vertex(section[i] + Vector3.back * width, section[i].x, 128 + section[i].y * .37f);
                int n = section.Length;
                for (int i = 0; i < n; i++)
                {
                    if (i == 1) continue;
                    int j = (i + 1) % n;
                    int lo = i == 2 ? 98 : 106, hi = i == 2 ? 253 : 143;
                    Quad(End(i, -700, lo), End(j, -700, hi), End(j, 700, hi), End(i, 700, lo));
                }
                for (int i = 2; i < n; i++)
                {
                    Triangle(Cap(0, -700), Cap(i, -700), Cap(i - 1, -700));
                    Triangle(Cap(0, 700), Cap(i - 1, 700), Cap(i, 700));
                }
                float start = -700;
                for (int i = 0; i < centres.Length; i++)
                {
                    float end = i == centres.Length - 1 ? 700 : (centres[i] + centres[i + 1]) / 2;
                    Carve(Digit(i, centres[i]), start, end);
                    start = end;
                }
                var mesh = new Mesh { name = "Serving shelf · carved 1 2 3 4" };
                mesh.SetVertices(_vertices); mesh.SetUVs(0, _uv); mesh.SetTriangles(_indices, 0);
                mesh.RecalculateNormals(); mesh.UploadMeshData(true);
                return mesh;
            }

            // Hand-cut serifs match the table signs. Clockwise outlines, counterclockwise hole.
            static Vector2[][] Digit(int index, float centre)
            {
                Vector2[] Path(params int[] xy)
                {
                    var path = new Vector2[xy.Length / 2];
                    for (int i = 0; i < path.Length; i++)
                        path[i] = new Vector2(centre + xy[i * 2] * .72f, xy[i * 2 + 1] * .72f);
                    return path;
                }
                switch (index)
                {
                    case 0: return new[] { Path(
                        -36,-54, -15,-49, -13,-45, -13,39, -36,32, -36,45, 0,65, 14,65, 14,-45,
                        16,-49, 36,-54, 36,-65, -36,-65) };
                    case 1: return new[] { Path(
                        -45,34, -41,47, -30,58, -13,65, 8,66, 25,62, 37,53, 43,39, 43,24,
                        39,12, 26,-5, -16,-41, 25,-41, 35,-24, 45,-24, 43,-65, -44,-65, -44,-50,
                        -5,-11, 10,9, 15,23, 15,38, 10,46, 0,50, -10,48, -19,41, -19,32,
                        -25,25, -38,25) };
                    case 2: return new[] { Path(
                        -42,42, -31,55, -15,64, 5,66, 24,62, 37,52, 42,40, 42,29, 36,17,
                        23,6, 15,3, 30,-2, 41,-13, 46,-27, 43,-42, 34,-55, 18,-64, -2,-67,
                        -19,-65, -33,-60, -43,-49, -45,-39, -40,-31, -30,-29, -22,-33, -18,-43, -11,-49,
                        0,-51, 11,-47, 17,-39, 18,-26, 15,-16, 8,-10, -4,-7, -18,-7, -18,9,
                        -2,10, 9,15, 13,22, 15,33, 10,45, 2,50, -9,50, -17,44, -20,36,
                        -26,31, -38,33) };
                    default: return new[] { Path(
                        -48,-14, 8,65, 31,65, 31,-14, 48,-14, 48,-34, 31,-34, 31,-48, 47,-54,
                        47,-65, -12,-65, -12,-54, 5,-48, 5,-34, -48,-34), Path(
                        5,-14, 5,31, -26,-14) };
                }
            }
        }
    }
}
