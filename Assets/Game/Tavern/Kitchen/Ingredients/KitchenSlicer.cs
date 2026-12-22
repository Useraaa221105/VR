using System.Collections.Generic;
using UnityEngine;

namespace Podz
{
    /// <summary>Plane clipping for closed convex kitchen meshes. The cut surface is always submesh 1.</summary>
    public static class KitchenSlicer
    {
        public const float MinThickness = .005f; // metres on each side of the plane
        const float MinVolume = MinThickness * MinThickness * MinThickness;
        const float WeldDistance = .000001f;

        // Mesh access and cutting both happen synchronously on Unity's main thread.
        // Reuse all working lists across strokes, including rejected grazing contacts.
        static readonly Geometry Source = new Geometry();
        static readonly Half Positive = new Half(), Negative = new Half();
        static readonly List<int> Triangles = new List<int>();
        static readonly List<float> Distances = new List<float>();
        static readonly Dictionary<ulong, int> Crossings = new Dictionary<ulong, int>();
        static readonly List<RimPoint> Rim = new List<RimPoint>();

        struct RimPoint
        {
            public Vector3 Position;
            public Vector2 UV;
            public float Angle;
        }

        sealed class RimOrder : IComparer<RimPoint>
        {
            public int Compare(RimPoint a, RimPoint b) => a.Angle.CompareTo(b.Angle);
        }
        static readonly RimOrder Order = new RimOrder();

        class Geometry
        {
            public readonly List<Vector3> Positions = new List<Vector3>();
            public readonly List<Vector3> Normals = new List<Vector3>();
            public readonly List<Vector2> UV = new List<Vector2>();
            public readonly List<Color> Colors = new List<Color>();
            public readonly List<Vector4> Tangents = new List<Vector4>();

            public void Read(Mesh mesh)
            {
                mesh.GetVertices(Positions);
                mesh.GetNormals(Normals);
                mesh.GetUVs(0, UV);
                mesh.GetColors(Colors);
                mesh.GetTangents(Tangents);
            }

            public int Interpolate(int i, int j, float t, Vector3 position)
            {
                int index = Positions.Count;
                Positions.Add(position);
                if (Normals.Count > 0) Normals.Add(Vector3.LerpUnclamped(Normals[i], Normals[j], t).normalized);
                if (UV.Count > 0) UV.Add(Vector2.LerpUnclamped(UV[i], UV[j], t));
                if (Colors.Count > 0) Colors.Add(Color.LerpUnclamped(Colors[i], Colors[j], t));
                if (Tangents.Count > 0)
                {
                    var tangent = ((Vector3)Vector4.LerpUnclamped(Tangents[i], Tangents[j], t)).normalized;
                    Tangents.Add(new Vector4(tangent.x, tangent.y, tangent.z, Tangents[i].w));
                }
                return index;
            }
        }

        sealed class Half : Geometry
        {
            readonly List<int>[] _faces = { new List<int>(), new List<int>() };
            readonly Dictionary<int, int> _remap = new Dictionary<int, int>();
            readonly int[] _polygon = new int[4];
            int _count;

            public void Reset()
            {
                Positions.Clear(); Normals.Clear(); UV.Clear(); Colors.Clear(); Tangents.Clear();
                _remap.Clear(); _faces[0].Clear(); _faces[1].Clear(); _count = 0;
            }

            public void Append(int index) => _polygon[_count++] = index;

            int Copy(int index)
            {
                if (_remap.TryGetValue(index, out int existing)) return existing;
                int next = Positions.Count;
                _remap.Add(index, next);
                Positions.Add(Source.Positions[index]);
                if (Source.Normals.Count > 0) Normals.Add(Source.Normals[index]);
                if (Source.UV.Count > 0) UV.Add(Source.UV[index]);
                if (Source.Colors.Count > 0) Colors.Add(Source.Colors[index]);
                if (Source.Tangents.Count > 0) Tangents.Add(Source.Tangents[index]);
                return next;
            }

            public void FinishFace(int surface)
            {
                if (_count >= 3)
                {
                    var indices = _faces[surface];
                    int first = Copy(_polygon[0]), last = Copy(_polygon[1]);
                    for (int i = 2; i < _count; i++)
                    {
                        int next = Copy(_polygon[i]);
                        // A plane grazing an old cap can weld both ends of a microscopic edge.
                        if (!Positions[first].Equals(Positions[last]) && !Positions[first].Equals(Positions[next]) &&
                            !Positions[last].Equals(Positions[next]))
                        {
                            indices.Add(first); indices.Add(last); indices.Add(next);
                        }
                        last = next;
                    }
                }
                _count = 0;
            }

            public void Cap(Vector3 center, Vector3 normal, Vector3 axis, bool reverse)
            {
                int start = Positions.Count;
                // A centre fan keeps collinear boundary vertices from the triangulated exterior.
                for (int i = -1; i < Rim.Count; i++)
                {
                    Positions.Add(i < 0 ? center : Rim[i].Position);
                    if (Source.Normals.Count > 0) Normals.Add(normal);
                    if (Source.UV.Count > 0) UV.Add(i < 0 ? Vector2.one * .5f : Rim[i].UV);
                    if (Source.Colors.Count > 0) Colors.Add(Color.white);
                    if (Source.Tangents.Count > 0) Tangents.Add(new Vector4(axis.x, axis.y, axis.z, reverse ? -1 : 1));
                }
                for (int i = 0; i < Rim.Count; i++)
                {
                    int p = start + 1 + i, q = start + 1 + (i + 1) % Rim.Count;
                    _faces[1].Add(start);
                    _faces[1].Add(reverse ? q : p);
                    _faces[1].Add(reverse ? p : q);
                }
            }

            public float Volume(Vector3 origin)
            {
                double volume = 0;
                foreach (var face in _faces)
                    for (int i = 0; i < face.Count; i += 3)
                    {
                        var a = Positions[face[i]] - origin;
                        var b = Positions[face[i + 1]] - origin;
                        var c = Positions[face[i + 2]] - origin;
                        volume += Vector3.Dot(a, Vector3.Cross(b, c));
                    }
                return Mathf.Abs((float)volume) / 6f;
            }

            public Mesh Build()
            {
                var mesh = new Mesh { name = "Kitchen slice" };
                mesh.SetVertices(Positions);
                if (Normals.Count > 0) mesh.SetNormals(Normals);
                if (UV.Count > 0) mesh.SetUVs(0, UV);
                if (Colors.Count > 0) mesh.SetColors(Colors);
                if (Tangents.Count > 0) mesh.SetTangents(Tangents);
                mesh.subMeshCount = 2;
                mesh.SetTriangles(_faces[0], 0, false);
                mesh.SetTriangles(_faces[1], 1, false);
                if (Normals.Count == 0) mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        // Weld positions across split UV/normal seams only. Each side retains its original attributes.
        static Vector3 Boundary(Vector3 point, float toleranceSq)
        {
            for (int i = 0; i < Rim.Count; i++)
                if ((Rim[i].Position - point).sqrMagnitude <= toleranceSq) return Rim[i].Position;
            Rim.Add(new RimPoint { Position = point });
            return point;
        }

        static void ClipEdge(int i, int j, float toleranceSq)
        {
            float p = Distances[i], q = Distances[j];
            if (p >= 0) Positive.Append(i);
            if (p <= 0) Negative.Append(i);
            if (p * q >= 0) return;
            // Always interpolate from positive to negative, even across independently indexed seams.
            if (p < 0) { (i, j) = (j, i); (p, q) = (q, p); }
            ulong key = ((ulong)i << 32) | (uint)j;
            if (!Crossings.TryGetValue(key, out int mid))
            {
                float t = p / (p - q);
                var position = Vector3.LerpUnclamped(Source.Positions[i], Source.Positions[j], t);
                mid = Source.Interpolate(i, j, t, Boundary(position, toleranceSq));
                Crossings.Add(key, mid);
            }
            Positive.Append(mid); Negative.Append(mid);
        }

        /// <summary>Reject a neighbouring piece if only its box touches the blade. Source units are metres.</summary>
        public static bool SpansPlane(Mesh source, Plane localPlane)
        {
            if (source == null || !source.isReadable) return false;
            source.GetVertices(Source.Positions);
            bool high = false, low = false;
            foreach (var vertex in Source.Positions)
            {
                float d = localPlane.GetDistanceToPoint(vertex);
                high |= d >= MinThickness - WeldDistance;
                low |= d <= -MinThickness + WeldDistance;
                if (high && low) return true;
            }
            return false;
        }

        /// <summary>Returns the positive and negative halves in the source coordinate frame. Assumes metres.</summary>
        public static bool TrySplit(Mesh source, Plane localPlane, out Mesh a, out Mesh b) =>
            TrySplit(source, localPlane, out a, out b, Vector3.one);

        /// <summary>Pass the mesh transform's lossyScale for models whose local units differ from metres.</summary>
        public static bool TrySplit(Mesh source, Plane localPlane, out Mesh a, out Mesh b, Vector3 worldScale) =>
            TrySplit(source, localPlane, out a, out b, worldScale, out _);

        internal static bool TrySplit(Mesh source, Plane localPlane, out Mesh a, out Mesh b, Vector3 worldScale, out float fraction)
        {
            fraction = 0;
            a = b = null;
            if (source == null || !source.isReadable || source.vertexCount < 4 || source.subMeshCount < 1 ||
                source.subMeshCount > 2 || localPlane.normal.sqrMagnitude < .999f) return false;
            float volumeScale = Mathf.Abs(worldScale.x * worldScale.y * worldScale.z);
            if (volumeScale <= 0f) return false;
            var n = localPlane.normal;
            float localPerMetre = new Vector3(n.x / worldScale.x, n.y / worldScale.y, n.z / worldScale.z).magnitude;
            float epsilon = WeldDistance * localPerMetre;
            float toleranceSq = epsilon * epsilon;
            Source.Read(source);
            Rim.Clear(); Distances.Clear(); Crossings.Clear();
            Positive.Reset(); Negative.Reset();
            float high = 0f, low = 0f;
            for (int i = 0; i < Source.Positions.Count; i++)
            {
                var position = Source.Positions[i];
                float d = localPlane.GetDistanceToPoint(position);
                if (Mathf.Abs(d) <= epsilon)
                {
                    Source.Positions[i] = Boundary(position - n * d, toleranceSq);
                    d = 0f;
                }
                high = Mathf.Max(high, d);
                low = Mathf.Min(low, d);
                Distances.Add(d);
            }
            if (Mathf.Min(high, -low) + epsilon < MinThickness * localPerMetre) return false;
            for (int s = 0; s < source.subMeshCount; s++)
            {
                if (source.GetTopology(s) != MeshTopology.Triangles) return false;
                source.GetTriangles(Triangles, s);
                for (int i = 0; i < Triangles.Count; i += 3)
                {
                    int x = Triangles[i], y = Triangles[i + 1], z = Triangles[i + 2];
                    ClipEdge(x, y, toleranceSq);
                    ClipEdge(y, z, toleranceSq);
                    ClipEdge(z, x, toleranceSq);
                    Positive.FinishFace(s); Negative.FinishFace(s);
                }
            }
            if (Rim.Count < 3) return false;
            Vector3 center = Vector3.zero;
            foreach (var point in Rim) center += point.Position;
            center /= Rim.Count;
            var u = Vector3.Cross(Mathf.Abs(n.y) < .9f ? Vector3.up : Vector3.right, n).normalized;
            var v = Vector3.Cross(n, u);
            float uvScale = .5f / Mathf.Max(epsilon, source.bounds.extents.magnitude);
            for (int i = 0; i < Rim.Count; i++)
            {
                var p = Rim[i];
                Vector3 d = p.Position - center;
                var coords = new Vector2(Vector3.Dot(u, d), Vector3.Dot(v, d));
                p.UV = Vector2.one * .5f + coords * uvScale;
                p.Angle = Mathf.Atan2(coords.y, coords.x);
                Rim[i] = p;
            }
            Rim.Sort(Order);
            Positive.Cap(center, -n, u, true);
            Negative.Cap(center, n, u, false);
            float positive = Positive.Volume(center) * volumeScale;
            float negative = Negative.Volume(center) * volumeScale;
            if (positive < MinVolume || negative < MinVolume) return false;
            fraction = positive / (positive + negative);
            a = Positive.Build();
            b = Negative.Build();
            return true;
        }
    }
}
