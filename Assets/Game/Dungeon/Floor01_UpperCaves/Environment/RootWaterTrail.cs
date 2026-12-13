using UnityEngine;

namespace Podz
{
    // One diegetic clue on the existing optional route to the Root Labyrinth well.
    // Pure decor: no collision, light sources, Update, input, reward or profile state.
    internal static class RootWaterTrail
    {
        internal const string RootName = "UpperCaveWaterTrail";
        const string ForkName = "ForkCarving";
        const string GroveName = "GroveCarving";
        static readonly Color Slate = new Color(.105f, .14f, .125f);
        static readonly Color SlateEdge = new Color(.19f, .22f, .19f);
        static readonly Color Etch = new Color(.46f, .75f, .66f);
        static readonly Color Patina = new Color(.16f, .34f, .28f);

        readonly struct Anchor
        {
            public readonly Vector3 Centre, Forward;
            public readonly float Handedness;
            public Anchor(Vector3 centre, Vector3 forward, float handedness)
            {
                Centre = centre;
                Forward = forward;
                Handedness = handedness;
            }
        }

        internal static void Install(Transform floor, FloorLayout layout)
        {
            if (!Application.isPlaying || floor == null || layout == null || layout.Rooms.Count != 8
                || floor.Find(RootName) != null) return;

            // Both anchors must match the loaded cave walls. A changed floor fails open:
            // never leave a clue pointing into a wall, and never reserve a gameplay position.
            if (!TryAnchor(floor, layout, 1, 2, 1.63f, .94f, .26f, out var fork) ||
                !TryAnchor(floor, layout, 2, 3, 1.28f, .42f, .24f, out var grove)) return;

            var trail = new GameObject(RootName).transform;
            trail.SetParent(floor, false);
            var first = Mount(trail, fork, ForkName, .94f, .26f);
            var second = Mount(trail, grove, GroveName, .42f, .24f);

            var inscription = Prim.Text(first, new Vector3(.105f, .003f, -.044f),
                "За грибами\nесть вода", .075f, new Color(.80f, .86f, .73f));
            inscription.gameObject.name = "Inscription";
            WaterMark(first, -.258f, .049f);
            WaterMark(second, -.075f * grove.Handedness, .054f);
            Chevron(first, -.385f * fork.Handedness, -.058f, fork.Handedness, .77f);
            Chevron(second, .115f * grove.Handedness, -.025f, grove.Handedness, 1f);
        }

        static bool TryAnchor(Transform floor, FloorLayout layout, int room, int next,
            float height, float width, float plaqueHeight, out Anchor anchor)
        {
            anchor = default;
            var bounds = layout.Rooms[room];
            var centre = new Vector3(bounds.center.x, layout.Origin.y, bounds.center.z);
            var direction = Vector3.ProjectOnPlane(layout.Rooms[next].center - centre, Vector3.up).normalized;
            if (direction.sqrMagnitude < .99f) return false;
            var across = Vector3.Cross(Vector3.up, direction);
            float reach = (Mathf.Abs(direction.x) > .5f ? bounds.extents.x : bounds.extents.z) + 1f;
            MeshCollider wall = null;
            foreach (Transform child in floor)
            {
                if ((child.position - centre).sqrMagnitude > .0001f) continue;
                wall = child.Find("OrganicRockWalls")?.GetComponent<MeshCollider>();
                if (wall != null && wall.enabled) break;
            }
            if (wall == null || !wall.enabled) return false;
            var start = centre + Vector3.up * height;
            // Do not assume a stored Port metadata entry means the current wall has an opening.
            if (wall.Raycast(new Ray(start, direction), out _, reach)) return false;

            foreach (float offset in new[] { 2.21f, -2.21f, 2.57f, -2.57f })
            {
                var sample = start + across * offset;
                float near = float.PositiveInfinity, far = 0f;
                bool Hit(Vector3 rayOrigin)
                {
                    if (!wall.Raycast(new Ray(rayOrigin, direction), out var hit, reach)
                        || Mathf.Abs(Vector3.Dot(hit.normal, direction)) < .60f) return false;
                    near = Mathf.Min(near, hit.distance);
                    far = Mathf.Max(far, hit.distance);
                    return true;
                }
                var x = across * (width * .53f);
                var y = Vector3.up * (plaqueHeight * .56f);
                if (!Hit(sample) || !Hit(sample + x + y) || !Hit(sample + x - y)
                    || !Hit(sample - x + y) || !Hit(sample - x - y) || far - near > .29f) continue;
                anchor = new Anchor(sample + direction * (near - .045f), direction, -Mathf.Sign(offset));
                return true;
            }
            return false;
        }

        static Transform Mount(Transform trail, Anchor anchor, string name, float width, float height)
        {
            var mount = new GameObject(name).transform;
            mount.SetParent(trail, false);
            mount.SetPositionAndRotation(anchor.Centre, Quaternion.LookRotation(anchor.Forward, Vector3.up));
            Prim.Cube("ShaleEdge", mount, Vector3.zero, new Vector3(width, height, .072f), SlateEdge, false);
            Prim.Cube("DarkShale", mount, new Vector3(0, 0, -.025f),
                new Vector3(width - .038f, height - .042f, .029f), Slate, false);
            return mount;
        }

        static void Line(Transform mount, string name, Vector2 a, Vector2 b, float thickness, bool bright)
        {
            var d = b - a;
            var p = (a + b) * .5f;
            var groove = Prim.Cube(name, mount, new Vector3(p.x, p.y, -.045f),
                new Vector3(d.magnitude + thickness, thickness, .011f), bright ? Etch : Patina, false);
            groove.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            if (bright) Prim.SetEmission(groove.GetComponent<Renderer>(), Etch * .58f);
        }

        static void WaterMark(Transform mount, float x, float y)
        {
            const float dx = .049f, dy = .042f, width = .013f;
            var top = new Vector2(x, y + dy);
            var right = new Vector2(x + dx, y - .017f);
            var left = new Vector2(x - dx, y - .017f);
            var baseTip = new Vector2(x, y - dy);
            Line(mount, "Droplet", top, right, width, true);
            Line(mount, "Droplet", right, baseTip, width, true);
            Line(mount, "Droplet", baseTip, left, width, true);
            Line(mount, "Droplet", left, top, width, true);
            Line(mount, "Waterline", new Vector2(x - dx, y - dy - .031f),
                new Vector2(x + dx, y - dy - .031f), .009f, false);
        }

        static void Chevron(Transform mount, float x, float y, float side, float scale)
        {
            var point = new Vector2(x + .032f * side * scale, y);
            var start = x - .021f * side * scale;
            Line(mount, "Direction", new Vector2(start, y + .030f * scale), point, .012f, true);
            Line(mount, "Direction", point, new Vector2(start, y - .030f * scale), .012f, true);
        }
    }
}
