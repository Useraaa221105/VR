using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Podz.EditorLab
{
    /// <summary>Deterministic edit mode checks against the same Blender export loaded by TavernFoodArt.</summary>
    public static class KitchenSlicerChecks
    {
        [Serializable] sealed class Export { public Shape[] shapes; }
        [Serializable] sealed class Shape { public string name; public float[] xyzuv; public int[] indices; }

        const string Menu = "Podz/VR Testing Lab/Test Kitchen Geometry";
        [MenuItem(Menu, true)]
        static bool Available() => !EditorApplication.isPlayingOrWillChangePlaymode;

        [MenuItem(Menu)]
        public static void Run()
        {
            var meshes = new List<Mesh>();
            try
            {
                var file = Resources.Load<TextAsset>("TavernFood/Shapes");
                Require(file != null, "Missing TavernFood/Shapes");
                var shapes = JsonUtility.FromJson<Export>(file.text).shapes;
                bool foundCarrot = false;
                foreach (var shape in shapes)
                {
                    var mesh = Model(shape, false, meshes);
                    var angle = new Vector3(1, .4f, .65f).normalized;
                    var first = Cut(mesh, new Plane(angle, mesh.bounds.center), meshes, out _);
                    Cut(first, new Plane(Vector3.forward, first.bounds.center), meshes, out _);
                    if (shape.name != "Carrot") continue;
                    foundCarrot = true;
                    CheckCarrot(mesh, meshes);
                    CheckCarrot(Model(shape, true, meshes), meshes);
                }
                Require(foundCarrot, "Missing carrot in Blender export");
                Debug.Log($"[Kitchen] Geometry passed for {shapes.Length} models, including 15 carrot slices with and without seams.");
            }
            finally
            {
                foreach (var mesh in meshes) UnityEngine.Object.DestroyImmediate(mesh);
            }
        }

        static Mesh Model(Shape shape, bool seams, List<Mesh> meshes)
        {
            var mesh = new Mesh { name = shape.name };
            meshes.Add(mesh);
            var xyzuv = shape.xyzuv;
            int count = seams ? shape.indices.Length : xyzuv.Length / 5;
            var vertices = new Vector3[count];
            var uv = new Vector2[count];
            var colors = new Color[count];
            var triangles = (int[])shape.indices.Clone();
            for (int i = 0; i < count; i++)
            {
                int j = (seams ? triangles[i] : i) * 5;
                vertices[i] = new Vector3(xyzuv[j], xyzuv[j + 1], xyzuv[j + 2]);
                uv[i] = new Vector2(xyzuv[j + 3], xyzuv[j + 4]);
                colors[i] = new Color(uv[i].x, uv[i].y, 0);
                if (seams) triangles[i] = i;
            }
            mesh.vertices = vertices;
            mesh.colors = colors;
            mesh.uv = uv;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static void CheckCarrot(Mesh mesh, List<Mesh> meshes)
        {
            var bounds = mesh.bounds;
            var sliver = new Plane(Vector3.right, bounds.max - Vector3.right * .003f);
            bool accepted = KitchenSlicer.TrySplit(mesh, sliver, out var a, out var b);
            if (a != null) meshes.Add(a);
            if (b != null) meshes.Add(b);
            Require(!accepted && a == null && b == null, "Accepted a 3 mm sliver");
            Cut(mesh, new Plane(Vector3.forward, Vector3.zero), meshes, out _);

            var remaining = mesh;
            Mesh previous = null;
            double total = 0;
            for (int i = 1; i < 15; i++)
            {
                float x = bounds.min.x + bounds.size.x * i / 15f;
                var plane = new Plane(Vector3.right, Vector3.right * x);
                Require(KitchenSlicer.SpansPlane(remaining, plane), $"Missed slice {i}");
                Require(previous == null || !KitchenSlicer.SpansPlane(previous, plane), $"A neighbour blocked slice {i}");
                remaining = Cut(remaining, plane, meshes, out previous);
                total += Volume(previous);
            }
            total += Volume(remaining);
            double original = Volume(mesh);
            Require(Math.Abs(original - total) < original * .0002, "Carrot volume changed");
        }

        static Mesh Cut(Mesh source, Plane plane, List<Mesh> meshes, out Mesh negative)
        {
            Require(KitchenSlicer.TrySplit(source, plane, out var positive, out negative), $"Cut rejected on {source.name}");
            meshes.Add(positive);
            meshes.Add(negative);
            Require(positive.subMeshCount == 2 && negative.subMeshCount == 2, "Missing cut material slot");
            foreach (var p in positive.vertices) Require(plane.GetDistanceToPoint(p) >= -.000002f, "Positive half crossed plane");
            foreach (var p in negative.vertices) Require(plane.GetDistanceToPoint(p) <= .000002f, "Negative half crossed plane");
            double original = Volume(source);
            Require(Math.Abs(Volume(positive) + Volume(negative) - original) < original * .0002, "Cut changed volume");
            return positive;
        }

        static double Volume(Mesh mesh)
        {
            var edges = new HashSet<(Vector3, Vector3)>();
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            var colors = mesh.colors;
            var uv = mesh.uv;
            double result = 0;
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var indices = mesh.GetTriangles(s);
                Require(indices.Length > 0, "Empty surface");
                for (int i = 0; i < indices.Length; i += 3)
                {
                    int index = indices[i];
                    var a = vertices[index];
                    var b = vertices[indices[i + 1]];
                    var c = vertices[indices[i + 2]];
                    var area = Vector3.Cross(b - a, c - a);
                    if (s == 1) Require(Vector3.Dot(normals[index], area) > 0, "Incorrect cap winding");
                    else Require(Mathf.Abs(uv[index].x - colors[index].r) < .00001f &&
                                 Mathf.Abs(uv[index].y - colors[index].g) < .00001f, "Lost colour or UV");
                    Require(edges.Add((a, b)) && edges.Add((b, c)) && edges.Add((c, a)), "Duplicate edge");
                    result += Vector3.Dot(a - mesh.bounds.center, area) / 6d;
                }
            }
            foreach (var (a, b) in edges) Require(edges.Contains((b, a)), "Open seam");
            Require(result > 0, "Non-positive volume");
            return result;
        }

        static void Require(bool result, string reason)
        {
            if (!result) throw new InvalidOperationException("[Kitchen geometry] " + reason);
        }
    }
}
