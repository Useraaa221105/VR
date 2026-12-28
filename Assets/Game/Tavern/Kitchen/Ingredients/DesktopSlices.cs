using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Podz
{
    // Desktop keeps the ingredient's single collider, rigidbody and inventory identity.
    // Only the visible halves change. All owned meshes come from KitchenSlicer.
    internal sealed class DesktopSlices
    {
        sealed class Part
        {
            public Mesh Mesh;
            public Transform View;
            public Vector3 Start, End;
            public Quaternion From, To;

            public void Move(float t)
            {
                View.SetLocalPositionAndRotation(Vector3.Lerp(Start, End, t), Quaternion.Slerp(From, To, t));
            }

            public void Dispose()
            {
                if (View)
                {
                    View.gameObject.SetActive(false);
                    Object.Destroy(View.gameObject);
                }
                Object.Destroy(Mesh);
            }
        }

        readonly Ingredient owner;
        readonly MeshFilter surface;
        readonly List<Part> parts = new List<Part>(4);
        readonly Material[] materials;
        readonly bool cleaver;
        float elapsed;
        Part positive, negative;
        public int Count => Mathf.Max(1, parts.Count);

        public DesktopSlices(Ingredient owner, MeshFilter surface)
        {
            this.owner = owner;
            this.surface = surface;
            cleaver = Items.Get(owner.Id).Prep == PrepKind.Cleaver;
            materials = new[] { surface.GetComponent<Renderer>().sharedMaterial, TavernFoodArt.CutMaterial(owner.Id) };
        }

        public void Show(bool show)
        {
            foreach (var p in parts)
                if (p.View.gameObject.activeSelf != show) p.View.gameObject.SetActive(show);
        }

        public bool Split(Vector3 hit, Vector3 blade)
        {
            // The desktop swing hits a single pickup proxy. Select the nearest
            // visible piece; a repeated swing into the gap must still reach food.
            if (positive != null) Step(KitchenBoard.CutDuration(cleaver));
            Part prior = null;
            float near = float.PositiveInfinity, width = 0;
            foreach (var p in parts)
            {
                var bounds = p.Mesh.bounds;
                float d = bounds.SqrDistance(p.View.InverseTransformPoint(hit));
                float span = Mathf.Max(bounds.size.x, bounds.size.z);
                if (d < near - .000016f || (d <= near + .000016f && span > width))
                { near = d; width = span; prior = p; }
            }
            var mesh = prior != null ? prior.Mesh : surface.sharedMesh;
            var source = prior != null ? prior.View : surface.transform;
            var box = mesh.bounds;
            var board = Kitchen.I?.Board;
            var up = board ? board.transform.up : Vector3.up;
            var normalWorld = Vector3.ProjectOnPlane(blade, up);
            var fallback = box.size.x >= box.size.z ? Vector3.right : Vector3.forward;
            var axis = normalWorld.sqrMagnitude > .01f ?
                source.InverseTransformDirection(normalWorld.normalized) : fallback;
            // The desktop proxy extends beyond the food. Keep a grazing hit
            // readable instead of producing a paper-thin sliver or missing.
            float radius = Vector3.Dot(box.extents, Abs(axis));
            float offset = Vector3.Dot(source.InverseTransformPoint(hit) - box.center, axis);
            var plane = new Plane(axis, box.center + axis * Mathf.Clamp(offset, -radius * .5f, radius * .5f));
            if (!KitchenSlicer.TrySplit(mesh, plane, out var a, out var b))
            {
                axis = fallback;
                plane = new Plane(axis, box.center);
                if (!KitchenSlicer.TrySplit(mesh, plane, out a, out b)) return false;
            }

            float gap = KitchenBoard.CutGap(cleaver);
            Vector3 normal = source.localRotation * axis;
            if (prior != null) parts.Remove(prior);
            float Room(Mesh half, Vector3 dir)
            {
                var frame = board ? board.transform : owner.transform;
                var rotation = Quaternion.Inverse(frame.rotation) * source.rotation;
                var heading = Quaternion.Inverse(frame.rotation) * (owner.transform.rotation * dir);
                var bounds = half.bounds;
                var center = frame.InverseTransformPoint(source.TransformPoint(bounds.center));
                var e = bounds.extents;
                var extents = Abs(rotation * Vector3.right) * e.x + Abs(rotation * Vector3.up) * e.y
                            + Abs(rotation * Vector3.forward) * e.z;
                float room = board ? board.CutClearance(owner, center, extents, heading, gap) : gap;
                // A grouped desktop portion has no per-slice colliders. Include
                // visible halves extending beyond their pickup boxes, including
                // this portion's earlier cuts, without pushing any rigidbody.
                var worldCenter = source.TransformPoint(bounds.center);
                var worldDir = owner.transform.TransformDirection(dir);
                var side = Vector3.Cross(up, worldDir).normalized;
                var height = Vector3.Cross(worldDir, side).normalized;
                foreach (var ingredient in Ingredient.All)
                {
                    var group = ingredient != null ? ingredient.DesktopCutParts : null;
                    if (group == null) continue;
                    foreach (var sibling in group.parts)
                    {
                        if (!sibling.View.gameObject.activeInHierarchy) continue;
                        var other = sibling.Mesh.bounds;
                        var t = sibling.View;
                        var delta = t.TransformPoint(other.center) - worldCenter;
                        float along = Vector3.Dot(delta, worldDir);
                        if (along <= 0 || Mathf.Abs(Vector3.Dot(delta, side)) >=
                            Radius(source, e, side) + Radius(t, other.extents, side) ||
                            Mathf.Abs(Vector3.Dot(delta, height)) >=
                            Radius(source, e, height) + Radius(t, other.extents, height)) continue;
                        float free = along - Radius(source, e, worldDir) - Radius(t, other.extents, worldDir);
                        room = Mathf.Min(room, Mathf.Max(0, free - .003f));
                    }
                }
                return room;
            }

            var travel = KitchenBoard.CutTravel(Room(a, normal), Room(b, -normal), gap);
            // When both sides are fully hemmed in, leave a narrow kerf
            // inside the original outline instead of shoving another product.
            float kerf = Mathf.Max(0f, .002f - travel.x - travel.y) * .5f;
            if (kerf > .00001f) { RelieveCap(a, plane, kerf); RelieveCap(b, plane.flipped, kerf); }
            positive = Make(a, travel.x);
            negative = Make(b, -travel.y);
            prior?.Dispose();
            elapsed = 0;
            return true;

            Part Make(Mesh half, float distance)
            {
                var obj = new GameObject("Slice");
                obj.transform.SetParent(owner.transform, false);
                obj.AddComponent<MeshFilter>().sharedMesh = half;
                var renderer = obj.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = materials;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                // Rotate around the half's own centre, not the original mesh pivot.
                var from = source.localRotation;
                var angle = KitchenBoard.CutAngle(cleaver) * Mathf.Clamp(distance / (.5f * gap), -1f, 1f);
                var to = Quaternion.AngleAxis(angle, owner.transform.InverseTransformDirection(up)) * from;
                var pivot = half.bounds.center;
                var start = source.localPosition;
                var part = new Part
                {
                    View = obj.transform, Mesh = half, Start = start, From = from, To = to,
                    End = start + normal * distance + (from * pivot - to * pivot)
                };
                part.Move(0);
                parts.Add(part);
                return part;
            }
        }

        static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        static float Radius(Transform t, Vector3 e, Vector3 worldAxis) =>
            Vector3.Dot(e, Abs(t.InverseTransformDirection(worldAxis)));

        static readonly List<Vector3> kerfVertices = new List<Vector3>(256);

        static void RelieveCap(Mesh mesh, Plane plane, float depth)
        {
            mesh.GetVertices(kerfVertices);
            float width = 0f;
            foreach (var v in kerfVertices) width = Mathf.Max(width, plane.GetDistanceToPoint(v));
            if (width < KitchenSlicer.MinThickness) return;
            for (int i = 0; i < kerfVertices.Count; i++)
            {
                var v = kerfVertices[i];
                kerfVertices[i] = v + plane.normal * (depth * Mathf.Clamp01(1f - plane.GetDistanceToPoint(v) / width));
            }
            mesh.SetVertices(kerfVertices);
            mesh.RecalculateBounds();
        }

        public void Step(float dt)
        {
            if (positive == null || dt <= 0) return;
            elapsed += dt;
            float t = Mathf.SmoothStep(0, 1, elapsed / KitchenBoard.CutDuration(cleaver));
            positive.Move(t);
            negative.Move(t);
            if (t >= 1) positive = negative = null;
        }

        public void Dispose()
        {
            foreach (var part in parts) part.Dispose();
            parts.Clear();
            positive = negative = null;
        }
    }
}
