using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Podz
{
    // The shell owns every collider. Timber, stiles and rails share one timber atlas.
    public sealed class TavernWallFinish : MonoBehaviour
    {
        static readonly Color Mortar = new Color32(92, 76, 64, 255);
        static readonly Color[] Limestone =
        {
            new Color32(143, 126, 107, 255), new Color32(154, 136, 115, 255),
            new Color32(134, 117, 103, 255), new Color32(164, 144, 122, 255)
        };
        static readonly Color Oak = new Color32(135, 83, 51, 255);
        static readonly Color Walnut = new Color32(94, 57, 38, 255);
        TavernHallArchitecture _hall;
        PlankBatch _timber;
        Texture2D _atlas;
        Mesh _grain;
        readonly System.Random _random = new System.Random(3571);
        readonly Vector3[] _outer = new Vector3[8], _face = new Vector3[8];

        internal static void Build(Transform tavern, Transform architecture)
        {
            if (!tavern || tavern.Find("WallFinish")) return;
            var site = tavern.Find("TavernHall");
            if (!site || !site.TryGetComponent<TavernHallArchitecture>(out var hall)) return;
            var shell = architecture ? architecture : tavern;
            foreach (var name in new[] { "WallN", "WallW", "WallS", "WallE", "PartA", "PartB", "PartLow", "PartTop" })
            {
                var wall = shell.Find(name);
                if (wall && wall.TryGetComponent<Renderer>(out var r))
                    Prim.SetColor(r, TavernHallArchitecture.Plaster);
            }
            var root = new GameObject("WallFinish").transform;
            root.SetParent(tavern, false);
            var finish = root.gameObject.AddComponent<TavernWallFinish>();
            finish._hall = hall;
            finish._timber = new PlankBatch();
            finish.Kitchen();
            hall.DressWalls(finish);
            hall.Finish(root);
            finish.BindGrain();
        }

        void Kitchen()
        {
            const float westX = -4f, eastX = 3.9f, southZ = -3.2f, northZ = 3.2f;
            const float sill = .75f, ceiling = 3.2f, crownBottom = 3.11f;
            const float postS = -2.84f, postN = -1.46f;
            // Carry the courses behind the fixtures. Only real openings interrupt the cladding.
            var south = At(southZ, Vector3.forward);
            south.Stone(westX, 2.5f);
            south.Stone(3.5f, eastX);
            south.Wood(westX, 2.5f, sill, ceiling);
            south.Wood(3.5f, eastX, sill, ceiling);
            south.Wood(2.5f, 3.5f, 2.10f, ceiling);
            south.Stud(-3.77f, sill, crownBottom);
            south.Stud(-1.04f, sill, crownBottom);
            south.Stud(2.04f, sill, crownBottom);

            var north = At(northZ, Vector3.back);
            north.Stone(westX, eastX);
            north.Wood(westX, eastX, sill, ceiling);
            north.Stud(-3.25f, sill, crownBottom);
            north.Stud(1.95f, sill, crownBottom);

            // North and south cap rails own the last 26 mm at the inside corners.
            var west = At(westX, Vector3.right);
            west.Stone(southZ, northZ, 0, .026f, .026f);
            west.Wood(southZ, northZ, sill, ceiling);
            west.Stud(-1.74f, sill, crownBottom);
            west.Stud(2.12f, sill, crownBottom);

            var east = At(eastX, Vector3.left);
            east.Stone(southZ, postS, 0, .026f);
            east.Stone(postN, northZ, 0, 0, .026f);
            east.Wood(southZ, postS, sill, ceiling);
            east.Wood(postS, postN, 2.44f, ceiling); // ends concealed by the doorframe
            east.Wood(postN, -.7f, sill, ceiling);
            east.Wood(-.7f, .7f, sill, .8f);         // below the serving hatch
            east.Wood(-.7f, .7f, 2f, ceiling);        // above the serving hatch
            east.Wood(.7f, northZ, sill, ceiling);
            east.Stud(1.71f, sill, crownBottom);

            // One elevation and section around all four walls. The ticket board ends at 3.10.
            const float crownDepth = .046f;
            south.Crown(westX, eastX, crownBottom, ceiling);
            north.Crown(westX, eastX, crownBottom, ceiling);
            west.Crown(southZ + crownDepth, northZ - crownDepth, crownBottom, ceiling);
            east.Crown(southZ + crownDepth, northZ - crownDepth, crownBottom, ceiling);
        }

        internal Wall At(float position, Vector3 inward) => new Wall(this, position, inward);

        // On a north/south wall the horizontal coordinate is X; on an east/west wall it is Z.
        // The basis for front faces is signed so that all bevels point into the room.
        internal readonly struct Wall
        {
            readonly TavernWallFinish _owner;
            readonly Vector3 _origin, _axis, _normal;
            readonly Quaternion _rotation;

            internal Wall(TavernWallFinish owner, float position, Vector3 normal)
            {
                _owner = owner;
                _normal = normal;
                _rotation = Quaternion.LookRotation(normal);
                _origin = position * (normal.x == 0 ? Vector3.forward : Vector3.right);
                _axis = normal.x == 0 ? Vector3.right : Vector3.forward;
            }

            Vector3 Point(float u, float y) => _origin + _axis * u + Vector3.up * y;

            void Strip(Color color, float a, float b, float lo, float hi, float thickness)
            {
                var p = Point((a + b) / 2, (lo + hi) / 2) + _normal * (thickness / 2);
                _owner._hall.BatchFor(color).Add(p, new Vector3(b - a, hi - lo, thickness), _rotation);
            }

            // World-aligned rows continue across lintels and along the sides of openings.
            internal void Wood(float a, float b, float yMin, float yMax)
            {
                const float h = .245f, length = 2.63f, origin = .75f;
                int salt = Mathf.RoundToInt(Vector3.Dot(_origin, _normal) * 31f);
                for (int row = Mathf.FloorToInt((yMin - origin) / h); ; row++)
                {
                    float y = origin + h * row;
                    if (y >= yMax - .0001f) break;
                    float lo = Mathf.Max(y, yMin), hi = Mathf.Min(y + h, yMax);
                    float phase = length * Mathf.Repeat(row * .381966f + salt * .113f, 1f);
                    for (int j = Mathf.FloorToInt((a - phase) / length); ; j++)
                    {
                        float x = phase + j * length;
                        if (x >= b - .0001f) break;
                        float l = Mathf.Max(a, x), r = Mathf.Min(b, x + length);
                        int key = (salt + 37 * row + j * 13) & 255;
                        _owner._timber.Patch(Point(l, lo) + _normal * .007f,
                            _axis * (r - l), Vector3.up * (hi - lo), _normal, key % 6,
                            (l - x) / length, (r - x) / length, (lo - y) / h, (hi - y) / h,
                            (key & 8) != 0);
                    }
                }
            }

            internal void Stud(float u, float lo, float hi)
            {
                Strip(Walnut, u - .062f, u + .062f, lo, hi, .036f);
                Strip(Oak, u - .044f, u + .044f, lo + .08f, hi - .07f, .041f);
                _owner._timber.Patch(Point(u - .044f, lo + .08f) + _normal * .043f,
                    Vector3.up * (hi - lo - .15f), _axis * .088f, _normal, 6,
                    .02f, .98f, .18f, .81f, u < 0);
            }

            internal void Rail(float a, float b, float y) => Crown(a, b, y - .055f, y + .055f);

            internal void Crown(float a, float b, float bottom, float top)
            {
                Strip(Walnut, a, b, bottom, top, .046f);
                int count = Mathf.Max(1, Mathf.CeilToInt((b - a) / 3.1f));
                float length = (b - a) / count;
                for (int i = 0; i < count; i++)
                    _owner._timber.Patch(Point(a + i * length, bottom) + _normal * .048f,
                        _axis * length, Vector3.up * (top - bottom), _normal, 7,
                        0, 1, .28f, .87f, (i & 1) == 0);
            }

            internal void Panels(float a, float b, float floor) => Stone(a, b, floor);

            internal void Stone(float a, float b, float floor = 0, float leftReturn = 0, float rightReturn = 0)
            {
                // Sill bottoms are at 0.7625 and 3.7025. The band never intersects the window frame.
                float height = floor > 0 ? .70f : .75f;
                float top = floor + height;
                Strip(Mortar, a, b, floor, top - .042f, .008f);
                float course = (height - .053f) / 3;
                for (int row = 0; row < 3; row++)
                {
                    float y = floor + .004f + (row + .5f) * course;
                    float at = a;
                    while (at < b)
                    {
                        float width = _owner.Range(.43f, .78f);
                        if (row == 1 && at == a) width *= .56f;
                        float end = b - at < width + .235f ? b : at + width;
                        _owner.Block(Point((at + end) * .5f, y), _normal, end - at - .006f, course - .006f);
                        at = end;
                    }
                }
                Strip(Walnut, a + leftReturn, b - rightReturn, top - .053f, top, .026f);
            }
        }

        float Range(float min, float max) => Mathf.Lerp(min, max, (float)_random.NextDouble());

        void Block(Vector3 p, Vector3 normal, float width, float height)
        {
            // A broken arris, not a grid of identical cubes. Faces are inset by 6 mm;
            // the rear and side faces hidden by mortar are intentionally omitted.
            var right = Vector3.Cross(Vector3.up, normal);
            float x = width * .5f, y = height * .5f;
            float depth = Range(.018f, .023f);
            for (int i = 0; i < 8; i++)
            {
                float dx = (i == 0 || i >= 5) ? -1 : 1;
                float dy = (i <= 2 || i == 7) ? -1 : 1;
                bool onHorizontal = i == 0 || i == 1 || i == 4 || i == 5;
                float cut = Range(.010f, .031f);
                var corner = right * (dx * (x - (onHorizontal ? cut : 0))) +
                    Vector3.up * (dy * (y - (onHorizontal ? 0 : cut)));
                _outer[i] = p + corner + normal * .005f;
                _face[i] = p + corner + normal * depth - (right * dx + Vector3.up * dy) * .006f;
            }
            _hall.BatchFor(Limestone[_random.Next(Limestone.Length)]).Stone(_outer, _face);
        }

        // One 512x512 sRGB map: six oak boards and two dark trim strips. Guard texels
        // protect the bevel and the board edges during bilinear filtering and mipmapping.
        const int Width = 512, Height = 64, Gutter = 3;
        sealed class PlankBatch
        {
            readonly List<Vector3> _points = new List<Vector3>(2048);
            readonly List<Vector2> _uv = new List<Vector2>(2048);
            readonly List<int> _index = new List<int>(3072);

            static Vector2 Texel(int slot, float u, float v)
                => new Vector2((Gutter + u * (Width - Gutter * 2)) / Width,
                    (slot * Height + Gutter + v * (Height - Gutter * 2)) / (Height * 8));

            public void Patch(Vector3 p, Vector3 a, Vector3 b, Vector3 normal, int slot,
                float left, float right, float bottom, float top, bool reverse)
            {
                if (a.sqrMagnitude < 1e-8f || b.sqrMagnitude < 1e-8f) return;
                if (reverse) { left = 1f - left; right = 1f - right; }
                int start = _points.Count;
                _points.Add(p); _points.Add(p + a); _points.Add(p + a + b); _points.Add(p + b);
                _uv.Add(Texel(slot, left, bottom)); _uv.Add(Texel(slot, right, bottom));
                _uv.Add(Texel(slot, right, top)); _uv.Add(Texel(slot, left, top));
                bool front = Vector3.Dot(Vector3.Cross(a, b), normal) > 0;
                int next = start + (front ? 1 : 3), last = start + (front ? 3 : 1);
                _index.Add(start); _index.Add(next); _index.Add(start + 2);
                _index.Add(start); _index.Add(start + 2); _index.Add(last);
            }

            public Mesh Bake()
            {
                var mesh = new Mesh { name = "Tavern oak boards" };
                mesh.SetVertices(_points); mesh.SetUVs(0, _uv); mesh.SetTriangles(_index, 0);
                mesh.RecalculateNormals();
                mesh.UploadMeshData(true);
                return mesh;
            }
        }

        static Texture2D OakAtlas()
        {
            var tones = new Color32[]
            {
                new Color32(179,127,84,255), new Color32(166,112,73,255),
                new Color32(185,134,90,255), new Color32(171,121,80,255),
                new Color32(162,111,74,255), new Color32(176,122,80,255),
                new Color32(128,78,48,255), new Color32(102,62,40,255)
            };
            var pixels = new Color32[Width * Height * tones.Length];
            for (int slot = 0; slot < tones.Length; ++slot)
            {
                float seed = slot * 13.7f + .23f;
                float knotU = .17f + Mathf.Repeat(slot * .432f, .65f);
                float knotV = .25f + Mathf.Repeat(slot * .285f, .52f);
                for (int y = 0; y < Height; ++y)
                for (int x = 0; x < Width; ++x)
                {
                    float u = (x + .5f - Gutter) / (Width - 2 * Gutter);
                    float v = (y + .5f - Gutter) / (Height - 2 * Gutter);
                    float figure = Mathf.PerlinNoise(seed + u * 3f, slot + v * 1.4f) - .5f;
                    float warp = v + .22f * figure + .020f * Mathf.Sin(u * 13f + seed);
                    float knot = 0;
                    if ((slot & 1) == 1)
                    {
                        // The fibres bow around a dark eye rather than running straight through it.
                        float dx = (u - knotU) * 11f, dy = (v - knotV) * 4.2f;
                        float radius = dx * dx + dy * dy;
                        float influence = Mathf.Clamp01(1f - radius);
                        warp -= .23f * dy * influence * influence;
                        knot = -38f * Mathf.Clamp01(1f - radius * 9f)
                            + 14f * influence * Mathf.Sin(radius * 27f);
                    }
                    float fibre = Mathf.PerlinNoise(seed + u * 7, warp * 38 + seed) - .5f;
                    float bands = Mathf.PerlinNoise(seed + u * 4, warp * 7 + seed) - .5f;
                    float latewood = Mathf.PerlinNoise(u * 12 + seed, warp * 19 + seed);
                    float tint = figure * 21 + bands * 31 + fibre * 25 + knot
                        - Mathf.Max(0f, latewood - .62f) * 69;
                    // Narrow shadowed seam and one sunlit arris; timber stays flush behind fixtures.
                    if (v < .015f || v > .985f || u < .0019f || u > .9981f)
                        tint -= 52f;
                    else if (v < .037f || u < .006f) tint += 15f;
                    else if (v > .963f || u > .994f) tint -= 17f;
                    int i = (slot * Height + y) * Width + x;
                    var tone = tones[slot];
                    pixels[i] = new Color32(Channel(tone.r + tint), Channel(tone.g + tint * .82f),
                        Channel(tone.b + tint * .59f), 255);
                }
            }
            var texture = new Texture2D(Width, Height * tones.Length, TextureFormat.RGBA32, true)
            {
                name = "Tavern oak grain", anisoLevel = 4, wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear
            };
            texture.SetPixels32(pixels); texture.Apply(true, true);
            return texture;
        }

        static byte Channel(float value) => (byte)Mathf.Clamp(Mathf.RoundToInt(value), 0, 255);

        void BindGrain()
        {
            _atlas = OakAtlas();
            _grain = _timber.Bake();
            _timber = null;
            var oak = new GameObject("Timber");
            oak.transform.SetParent(transform, false);
            oak.AddComponent<MeshFilter>().sharedMesh = _grain;
            var renderer = oak.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = GameAssets.I.lit;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            var block = new MaterialPropertyBlock();
            block.SetTexture("_BaseMap", _atlas);
            block.SetTexture("_MainTex", _atlas);
            block.SetColor("_BaseColor", Color.white);
            block.SetColor("_Color", Color.white);
            block.SetFloat("_Smoothness", .18f);
            block.SetFloat("_Metallic", 0);
            renderer.SetPropertyBlock(block);
        }

        void OnDestroy()
        {
            if (Application.isPlaying) { Destroy(_grain); Destroy(_atlas); }
            else { DestroyImmediate(_grain); DestroyImmediate(_atlas); }
        }
    }
}
