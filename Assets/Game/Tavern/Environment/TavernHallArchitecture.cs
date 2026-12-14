using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Podz
{
    /// <summary>
    /// Runtime extension of the tavern shell, in kitchen-local metres. Works with both the
    /// Main scene's architecture prefab and Kitchen's primitive fallback. No world-state changes.
    /// </summary>
    public sealed class TavernHallArchitecture : MonoBehaviour
    {
        const float West = 4.1f, East = 11f, South = -6.4f, North = 9.6f;
        const float Upper = 3f, Eaves = 6.4f, Slab = .2f;
        const float DoorS = -2.82f, DoorN = -1.48f, DoorHeight = 2.42f;
        const float StairX = 5.1f, StairWidth = 1.7f, Foot = 2.95f, Landing = 7.75f;
        const float SouthEdge = -3.65f, NorthEdge = 4.25f, EastEdge = 8.45f, StairEdge = 6f;
        const float MidX = (West + East) / 2, MidZ = (South + North) / 2;
        const float Span = East - West, Length = North - South;

        internal static readonly Color Plaster = new Color32(190, 151, 113, 255);
        static readonly Color Timber = new Color32(98, 57, 36, 255);
        static readonly Color Handsawn = new Color32(130, 78, 47, 255);
        static readonly Color Oak = new Color32(159, 101, 61, 255);
        static readonly Color Honey = new Color32(183, 123, 73, 255);
        static readonly Color Shadow = new Color32(58, 37, 30, 255);
        static readonly Color Iron = new Color32(53, 52, 48, 255);
        static readonly Color Brass = new Color32(201, 153, 80, 255);
        static readonly Color Glass = new Color32(91, 149, 165, 255);
        static readonly Color Warm = new Color32(255, 181, 110, 255);

        readonly Dictionary<Color, Batch> _batches = new Dictionary<Color, Batch>();
        readonly List<Mesh> _meshes = new List<Mesh>();

        public static bool Build(Transform tavern, Transform architecture)
        {
            if (!tavern) return false;
            if (tavern.Find("TavernHall")) return true;
            var shell = architecture ? architecture : tavern;
            foreach (var part in new[] { "Floor", "Ceiling", "WallN", "WallS", "WallE", "PartA", "PartB" })
            {
                var box = shell.Find(part);
                if (box && box.TryGetComponent<BoxCollider>(out var collider) && collider.enabled) continue;
                Debug.LogWarning($"[Tavern] Unrecognised shell: missing box {part}. Keeping original layout.", shell);
                return false;
            }
            var root = new GameObject("TavernHall");
            root.transform.SetParent(tavern, false);
            var hall = root.AddComponent<TavernHallArchitecture>();
            hall.OpenHall(shell);
            hall.Shell();
            hall.Gallery();
            hall.Staircase();
            hall.Framing();
            hall.Finish(hall.transform);
            return true;
        }

        // Resize the live boxes, not just their renderers. A disabled renderer alone would
        // leave the old wall and ceiling blocking both the doorway and the upper floor.
        void OpenHall(Transform shell)
        {
            void Resize(string part, Vector3 center, Vector3 size)
            {
                var t = shell.Find(part);
                if (!t) return;
                t.localPosition = center;
                t.localScale = size;
            }

            // Retain the kitchen's existing west edge (-4.2), wall finish, window and equipment.
            Resize("Floor", new Vector3(-.05f, -.1f, 0), new Vector3(8.3f, .2f, 6.8f));
            // WestUpper already fills x=3.9..4.1 above y=3.2. Extending the ceiling through
            // that wall gave both meshes the same visible east face above the opening.
            Resize("Ceiling", new Vector3(-.15f, 3.3f, 0), new Vector3(8.1f, .2f, 6.8f));
            foreach (int side in new[] { -1, 1 })
                Resize(side < 0 ? "WallS" : "WallN", new Vector3(-.15f, 1.6f, side * 3.3f),
                    new Vector3(8.1f, 3.2f, .2f));

            // Keep the east wall at x=11 and the existing guest door exactly where they were.
            Resize("WallE", new Vector3(11.1f, Eaves / 2, MidZ), new Vector3(.2f, Eaves, Length + .4f));
            Resize("PartA", new Vector3(4f, 1.6f, (DoorN - .7f) / 2),
                new Vector3(.2f, 3.2f, -.7f - DoorN));
            // The original collider and the two new boxes define the exact 1.34 x 2.42 m
            // opening. Recess the *visual* wall cores under the casing on all three edges.
            // This leaves the timber as the only surface visible when looking along the wall.
            ColliderBox("SouthJamb", new Vector3(4, 1.6f, (DoorS - 3.4f) / 2),
                new Vector3(.2f, 3.2f, DoorS + 3.4f));
            ColliderBox("Lintel", new Vector3(4, (3.2f + DoorHeight) / 2, (DoorS + DoorN) / 2),
                new Vector3(.2f, 3.2f - DoorHeight, DoorN - DoorS));
            if (shell.Find("PartA").TryGetComponent<Renderer>(out var original)) original.enabled = false;
            const float recess = .012f;
            void Core(float z0, float z1, float bottom)
                => Box(Plaster, 4, (bottom + 3.2f) / 2, (z0 + z1) / 2, .2f, 3.2f - bottom, z1 - z0);
            Core(-3.4f, DoorS - recess, 0);
            Core(DoorN + recess, -.70f, 0);
            Core(DoorS - recess, DoorN + recess, DoorHeight + recess);

            // One original hall light otherwise ends up inside the new gallery slab.
            foreach (Transform child in shell)
                if (child.localPosition.x > EastEdge && child.TryGetComponent<Light>(out _))
                    child.localPosition = new Vector3(child.localPosition.x, 2.44f, child.localPosition.z);
        }

        void Shell()
        {
            Deck("HallFloor", West, East, South, North, 0);
            Solid("SouthWall", West, East, 0, Eaves, South - .2f, South, Plaster);
            Solid("NorthWall", West, East, 0, Eaves, North, North + .2f, Plaster);
            Solid("WestSouth", 3.9f, West, 0, 3.2f, South - .2f, -3.4f, Plaster);
            Solid("WestNorth", 3.9f, West, 0, 3.2f, 3.3f, North + .2f, Plaster);
            Solid("WestUpper", 3.9f, West, 3.2f, Eaves, South - .2f, North + .2f, Plaster);
            Solid("HallCeiling", West, East, Eaves, Eaves + .2f, South, North, Timber);

            // Open passage to the south of the ticket board. Trim stays OUTSIDE its clear width.
            foreach (int side in new[] { -1, 1 })
            {
                // The ticket board reaches z = -1.435: the north jamb has a narrower reveal.
                float width = side < 0 ? .11f : .036f;
                float z = (side < 0 ? DoorS : DoorN) + side * width / 2;
                Box(Timber, 4, DoorHeight / 2, z, .29f, DoorHeight, width);
                // Inset both edges of the bands; the old full-width bands also duplicated
                // the jamb's two Z faces, even when the underlying plaster was invisible.
                Box(Iron, 4, .16f, z, .30f, .10f, width - .008f);
                Box(Brass, 4, 2.30f, z, .30f, .035f, width - .008f);
            }
            Box(Handsawn, 4, DoorHeight + .095f, (DoorS + DoorN) / 2 - .04f, .32f, .19f, DoorN - DoorS + .155f);
            Box(Brass, 4, DoorHeight + .10f, (DoorS + DoorN) / 2, .325f, .05f, .16f);
        }

        void Deck(string name, float left, float right, float back, float front, float y)
        {
            // Continuous walkable slab, separate boards on top. No physics seams between planks.
            float width = right - left, depth = front - back, mid = (left + right) / 2;
            ColliderBox(name, new Vector3(mid, y - Slab / 2, (back + front) / 2),
                new Vector3(width, Slab, depth));
            Box(Shadow, mid, y - Slab / 2 - .025f, (back + front) / 2, width, Slab - .05f, depth);
            int n = Mathf.CeilToInt(depth / .265f);
            float step = depth / n;
            for (int i = 0; i < n; i++)
            {
                float z = back + (i + .5f) * step;
                float cut = width > 4 ? left + width * (.31f + .12f * (i % 4)) : right;
                var tone = i % 3 == 0 ? Handsawn : Oak;
                // At ground level the kitchen's original floor rim ends exactly at West.
                // Meet it at y=0 instead of leaving a recessed 2 mm groove at the threshold.
                float start = y == 0 ? left : left + .002f;
                float end = cut - .002f;
                Box(tone, (start + end) / 2, y - .028f, z, end - start, .056f, step - .004f);
                if (cut < right)
                    Box(i % 3 == 1 ? Handsawn : Oak, (right + cut) / 2, y - .028f, z,
                        right - cut - .004f, .056f, step - .004f);
            }
        }

        void Gallery()
        {
            // A U-shaped balcony with an open central nave and a return landing behind the stairs.
            Deck("SouthLoft", West, East, South, SouthEdge, Upper);
            Deck("EastGallery", EastEdge, East, SouthEdge, NorthEdge, Upper);
            Deck("NorthLoft", StairEdge, East, NorthEdge, North, Upper);
            Deck("Landing", West, StairEdge, Landing, North, Upper);
            Guard(West, SouthEdge - .06f, EastEdge + .06f, SouthEdge - .06f);
            Guard(EastEdge + .06f, SouthEdge - .06f, EastEdge + .06f, NorthEdge + .06f);
            Guard(EastEdge + .06f, NorthEdge + .06f, StairEdge + .06f, NorthEdge + .06f);
            Guard(StairEdge + .06f, NorthEdge + .06f, StairEdge + .06f, Landing);

            // Support posts outside guest routes and outside the doorway. No column at the stairs.
            foreach (float z in new[] { SouthEdge - .09f, NorthEdge + .09f })
            {
                float x = EastEdge + .09f;
                Solid("GalleryPost", x - .095f, x + .095f, 0, Upper - Slab, z - .095f, z + .095f, Timber);
                Box(Iron, x, .16f, z, .207f, .12f, .207f);
                Box(Brass, x, 2.48f, z, .208f, .042f, .208f);
                Beam(Handsawn, new Vector3(x, 2.19f, z), new Vector3(x + .62f, 2.79f, z), .13f);
                Beam(Handsawn, new Vector3(x, 2.19f, z), new Vector3(x - .62f, 2.79f, z), .13f);
            }
        }

        void Guard(float x0, float z0, float x1, float z1)
        {
            var a = new Vector3(x0, Upper, z0);
            var b = new Vector3(x1, Upper, z1);
            var up = Vector3.up;
            float length = Vector3.Distance(a, b);
            ColliderBox("Balustrade", (a + b) * .5f + up * .54f,
                new Vector3(Mathf.Abs(x1 - x0) + .1f, 1.08f, Mathf.Abs(z1 - z0) + .1f));
            Beam(Timber, a - up * .135f, b - up * .135f, .15f);
            Beam(Handsawn, a + up * .16f, b + up * .16f, .072f);
            Beam(Honey, a + up * 1.03f, b + up * 1.03f, .105f);
            int bays = Mathf.CeilToInt(length / 1.38f);
            for (int i = 0; i <= bays; i++)
            {
                var p = Vector3.Lerp(a, b, i / (float)bays);
                if (i > 0 || x0 == West) Post(p, 1.10f); // Reuse corner posts between spans.
                if (i == bays) continue;
                var q = Vector3.Lerp(a, b, (i + 1f) / bays);
                // Paired diagonal braces give the loft a distinct crossed-timber silhouette.
                Beam(Oak, p + up * .18f, q + up * .98f, .059f);
                Beam(Oak, p + up * .98f, q + up * .18f, .059f);
                var joint = (p + q) / 2 + up * .58f;
                Box(Brass, joint.x, joint.y, joint.z, .095f, .095f, .095f);
            }
        }

        void Post(Vector3 p, float height)
        {
            Box(Timber, p.x, p.y + height / 2, p.z, .109f, height, .109f);
            Box(Iron, p.x, p.y + height - .147f, p.z, .118f, .064f, .118f);
            Box(Brass, p.x, p.y + height, p.z, .120f, .035f, .120f);
        }

        void Staircase()
        {
            const int steps = 18;
            const float run = Landing - Foot;
            const float rise = Upper / steps, tread = run / steps;
            var start = new Vector3(StairX, 0, Foot);
            var end = new Vector3(StairX, Upper, Landing);
            var slope = Quaternion.LookRotation(end - start, Vector3.up);
            float length = Vector3.Distance(start, end);
            var mid = (start + end) / 2;
            // Top of the *single* 32° collider passes exactly through both floor planes.
            // Separate step colliders or overlapping vertical lips would snag CharacterController.
            ColliderBox("StairRamp", mid - slope * Vector3.up * .08f,
                new Vector3(StairWidth, .16f, length), slope);

            // Clad the under-stair void. Block only the sides and back, not the walked surface.
            Solid("StairBack", West, StairEdge, 0, Upper - Slab, Landing - .12f, Landing, Timber);
            ColliderBox("StairSkirt", new Vector3(5.91f, .47f, (Foot + NorthEdge) / 2),
                new Vector3(.09f, .94f, NorthEdge - Foot));
            ColliderBox("StairSide", new Vector3(5.91f, Upper / 2, (NorthEdge + Landing) / 2),
                new Vector3(.09f, Upper, Landing - NorthEdge));
            for (int i = 0; i < steps; i++)
            {
                // Centre each tread on the slope; visible foot offset never exceeds half a rise.
                float z = Foot + (i + .5f) * tread;
                float y = (i + .5f) * rise;
                Box(i % 2 == 0 ? Timber : Handsawn, StairX, (y - .04f) / 2, z,
                    StairWidth - .03f, y - .04f, tread);
                Box(Oak, StairX, y - .025f, z, StairWidth, .05f, tread + .014f);
                Box(Honey, StairX, y - .019f, z - tread / 2 - .008f,
                    StairWidth + .004f, .038f, .030f);
            }
            foreach (int side in new[] { -1, 1 })
            {
                var offset = Vector3.right * (side * .79f);
                var a = start + offset; var b = end + offset;
                // A continuous rail prevents slipping sideways between the posts in room-scale VR.
                ColliderBox("StairRail", mid + offset + Vector3.up * .505f,
                    new Vector3(.11f, 1.05f * run / length, length + .12f), slope);
                Beam(Timber, a + Vector3.up * .09f, b + Vector3.up * .09f, .105f);
                Beam(Honey, a + Vector3.up * .99f, b + Vector3.up * .99f, .103f);
                for (int i = 0; i <= steps; i++)
                {
                    var p = Vector3.Lerp(a, b, i / (float)steps);
                    if (i % 6 == 0) Post(p, 1.08f);
                    else Box(Handsawn, p.x, p.y + .54f, p.z, .046f, .90f, .046f);
                }
            }
        }

        void Framing()
        {
            // Leave the hearth bay and the guest door clear. Sills and glass stay within
            // twelve centimetres of the perimeter walls, never in a walkable aisle.
            foreach (var z in new[] { South + .1f, -3.57f, -.18f, 4.34f, 7.68f, North - .1f })
            {
                Box(Timber, East - .052f, Eaves / 2, z, .104f, Eaves, .18f);
                Box(Timber, West + .052f, 4.75f, z, .104f, 3.3f, .18f);
                // Both cheek faces of each tie end at the posts, not inside them.
                Box(Handsawn, MidX, 5.83f, z, Span - 2 * .104f, .18f, .18f);
                Box(Timber, MidX, 6.32f, z, Span, .16f, .22f);
                for (int d = -1; d <= 1; d += 2)
                {
                    float edge = MidX + d * Span / 2;
                    Beam(Handsawn, new Vector3(edge, 5.32f, z),
                        new Vector3(edge - d * .76f, 5.84f, z), .125f);
                    Beam(Oak, new Vector3(edge - d * .85f, 5.88f, z),
                        new Vector3(MidX, 6.32f, z), .098f);
                    Box(Iron, edge - d * .375f, 5.83f, z, .12f, .19f, .19f);
                }
            }
            foreach (float x in new[] { West + 1.08f, MidX, East - 1.08f })
                Box(Timber, x, 6.25f, MidZ, .15f, .22f, Length);
            foreach (float y in new[] { 1.48f, 4.42f })
            {
                foreach (float z in new[] { -4.89f, 1.88f, 5.97f, 8.65f })
                {
                    // Lower bays for the crest and the long counter; upper windows stay.
                    if (y < Upper && (Mathf.Abs(z - 5.97f) < .01f || Mathf.Abs(z - 8.65f) < .01f)) continue;
                    Window(new Vector3(East, y, z), Vector3.forward, Vector3.left);
                }
                // The full-width display owns this wall downstairs; keep the gallery windows.
                if (y >= Upper)
                    foreach (float x in new[] { 5.74f, 9.36f })
                        Window(new Vector3(x, y, North), Vector3.right, Vector3.back);
            }
            // Frame the existing door rather than moving the guest spawn or placing a new wall.
            foreach (float z in new[] { -3.22f, -1.98f })
                Box(Shadow, 10.92f, 1.125f, z, .16f, 2.25f, .135f);
            Box(Timber, 10.92f, 2.28f, -2.6f, .16f, .16f, 1.52f);
            foreach (float y in new[] { .25f, 1.96f })
                Box(Iron, 10.83f, y, -2.6f, .045f, .088f, 1.19f);
            Box(Brass, 10.80f, 1.05f, -2.26f, .09f, .12f, .12f);

            // Warm, short-range fills for the new ends; the two original central lights remain.
            Prim.PointLight(transform, new Vector3(7.25f, 2.28f, 6.38f), Warm, 5.6f, 1.45f);
            Prim.PointLight(transform, new Vector3(7.55f, 2.16f, -4.52f), Warm, 5f, 1.20f);
            Prim.PointLight(transform, new Vector3(7.30f, 5.16f, 6.18f), Warm, 6.5f, 1.7f);
            Prim.PointLight(transform, new Vector3(7.70f, 5.11f, -2.9f), Warm, 6.5f, 1.7f);
        }

        // Finishes follow solid wall runs, not the rectangular bounds of the building. In
        // particular there is no floating stone course across the open stairwell or central nave.
        internal void DressWalls(TavernWallFinish finish)
        {
            var south = finish.At(South, Vector3.forward);
            var east = finish.At(East, Vector3.left);
            var north = finish.At(North, Vector3.back);
            var west = finish.At(West, Vector3.right);

            // Carry the dado behind movable furnishings, including the hearth. Ends of
            // each doorway run sit inside its casing, never on the visible reveal plane.
            const float southStop = DoorS - .02f, northStop = DoorN + .02f;
            const float guestS = -3.22f, guestN = -1.98f;
            south.Stone(West, East);
            north.Stone(West, East);
            east.Stone(South, guestS, 0, .026f);
            east.Stone(guestN, North, 0, 0, .026f);
            west.Stone(South, southStop, 0, .026f);
            west.Stone(northStop, North, 0, 0, .026f);

            south.Wood(West, East, .75f, Upper);
            north.Wood(West, East, .75f, Upper);
            east.Wood(South, guestS, .75f, Upper);
            east.Wood(guestN, North, .75f, Upper);
            east.Wood(guestS, guestN, 2.28f, Upper);
            west.Wood(South, southStop, .75f, Upper);
            west.Wood(southStop, northStop, DoorHeight + .02f, Upper);
            west.Wood(northStop, -.70f, .75f, Upper);
            west.Wood(-.70f, .70f, .75f, .80f);
            west.Wood(-.70f, .70f, 2f, Upper);
            west.Wood(.70f, North, .75f, Upper);

            // On the west side the upper floor touches the wall only at the south wing
            // and landing. Over the open nave continue the wood instead of floating stone.
            south.Stone(West, East, Upper);
            east.Stone(South, North, Upper, .026f, .026f);
            north.Stone(West, East, Upper);
            west.Stone(South, SouthEdge, Upper, .026f);
            west.Stone(Landing, North, Upper, 0, .026f);
            west.Wood(SouthEdge, Landing, Upper, Upper + .70f);
            south.Wood(West, East, Upper + .70f, Eaves);
            east.Wood(South, North, Upper + .70f, Eaves);
            north.Wood(West, East, Upper + .70f, Eaves);
            west.Wood(South, North, Upper + .70f, Eaves);

            // Sparse end-wall framing leaves the two crest bays and the lancets uncluttered.
            foreach (float x in new[] { 4.29f, 6.18f, 8.92f, 10.81f })
            {
                south.Stud(x, .75f, Upper - Slab);
                south.Stud(x, Upper + .7f, 5.77f);
            }
            foreach (float x in new[] { 6.68f, 8.42f })
            {
                north.Stud(x, .75f, Upper - Slab);
                north.Stud(x, Upper + .7f, 5.77f);
            }
            south.Rail(6.12f, 8.98f, 5.51f);
            south.Rail(West + .12f, 6.21f, 2.55f);
            south.Rail(8.89f, East - .12f, 2.55f);
            west.Crown(SouthEdge, Landing, 3.11f, 3.2f);
            west.Stud(-.79f, .75f, 2.10f);
            west.Stud(.79f, .75f, 2.10f);
            west.Rail(-.96f, .96f, 2.065f);
        }

        void Window(Vector3 center, Vector3 across, Vector3 inward)
        {
            // Single pointed pane under the sloped frame. No transparent shader needed in VR.
            void Bar(Color color, float x, float y, float width, float height, float depth)
            {
                var p = center + across * x + Vector3.up * y + inward * (depth * .5f);
                var size = across * width + Vector3.up * height - inward * depth;
                Box(color, p.x, p.y, p.z, size.x, size.y, size.z);
            }
            Bar(Glass, 0, -.03f, 1.12f, 1.15f, .024f);
            var sill = center + inward * .024f + Vector3.up * .545f;
            var half = Vector3.Cross(Vector3.up, inward) * .56f;
            BatchFor(Glass).Triangle(sill - half, sill + half, sill + Vector3.up * .43f);
            Bar(Timber, 0, -.66f, 1.48f, .115f, .12f);
            Bar(Handsawn, 0, .002f, 1.22f, .064f, .067f);
            Bar(Handsawn, 0, .16f, .057f, 1.61f, .069f);
            foreach (int s in new[] { -1, 1 })
            {
                Bar(Timber, s * .585f, -.035f, .10f, 1.26f, .095f);
                var p = center + inward * .066f;
                Beam(Timber, p + across * (s * .589f) + Vector3.up * .544f,
                    p + Vector3.up * .99f, .092f);
                Bar(Brass, s * .58f, 0, .108f, .115f, .107f);
            }
        }

        void Solid(string label, float x0, float x1, float y0, float y1, float z0, float z1, Color color)
        {
            var a = new Vector3(x0, y0, z0);
            var b = new Vector3(x1, y1, z1);
            ColliderBox(label, (a + b) / 2, b - a);
            BatchFor(color).Add((a + b) / 2, b - a, Quaternion.identity);
        }

        void ColliderBox(string label, Vector3 center, Vector3 size, Quaternion? rotation = null)
        {
            var t = new GameObject(label).transform;
            t.SetParent(transform, false);
            t.SetLocalPositionAndRotation(center, rotation ?? Quaternion.identity);
            t.gameObject.AddComponent<BoxCollider>().size = size;
        }

        void Box(Color color, float x, float y, float z, float w, float h, float d)
            => BatchFor(color).Add(new Vector3(x, y, z), new Vector3(w, h, d), Quaternion.identity);

        void Beam(Color color, Vector3 a, Vector3 b, float thickness)
            => BatchFor(color).Add((a + b) / 2, new Vector3(thickness, thickness, Vector3.Distance(a,b)),
                Quaternion.LookRotation(b - a, Vector3.up));

        // One runtime mesh per finish rather than hundreds of primitive objects, materials and
        // colliders. Flat face normals keep the timber edges legible even without dynamic shadows.
        internal Batch BatchFor(Color color)
        {
            if (!_batches.TryGetValue(color, out var batch)) _batches.Add(color, batch = new Batch());
            return batch;
        }

        internal void Finish(Transform parent)
        {
            foreach (var entry in _batches)
            {
                var mesh = entry.Value.ToMesh();
                _meshes.Add(mesh);
                var go = new GameObject(parent.name + "_" + ColorUtility.ToHtmlStringRGB(entry.Key));
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = GameAssets.I.lit;
                r.shadowCastingMode = ShadowCastingMode.Off;
                Prim.SetColor(r, entry.Key, entry.Key == Glass ? Glass * .58f : Color.black);
            }
            _batches.Clear();
        }

        void OnDestroy()
        {
            foreach (var m in _meshes)
            {
                if (Application.isPlaying) Destroy(m);
                else DestroyImmediate(m);
            }
        }

        internal sealed class Batch
        {
            readonly List<Vector3> _vertices = new List<Vector3>();
            readonly List<int> _triangles = new List<int>();

            public void Add(Vector3 p, Vector3 size, Quaternion rot)
            {
                var x = rot * Vector3.right * (size.x / 2);
                var y = rot * Vector3.up * (size.y / 2);
                var z = rot * Vector3.forward * (size.z / 2);
                Face(p + x, y, z); Face(p - x, z, y);
                Face(p + y, z, x); Face(p - y, x, z);
                Face(p + z, x, y); Face(p - z, y, x);
            }

            void Face(Vector3 p, Vector3 a, Vector3 b)
            {
                int i = _vertices.Count;
                _vertices.Add(p - a - b); _vertices.Add(p + a - b);
                _vertices.Add(p + a + b); _vertices.Add(p - a + b);
                _triangles.Add(i); _triangles.Add(i + 1); _triangles.Add(i + 2);
                _triangles.Add(i); _triangles.Add(i + 2); _triangles.Add(i + 3);
            }

            internal void Triangle(Vector3 a, Vector3 b, Vector3 c)
            {
                int i = _vertices.Count;
                _vertices.Add(a); _vertices.Add(b); _vertices.Add(c);
                _triangles.Add(i); _triangles.Add(i + 1); _triangles.Add(i + 2);
            }

            internal void Stone(Vector3[] outer, Vector3[] face)
            {
                int start = _vertices.Count;
                _vertices.AddRange(face);
                for (int j = 1; j + 1 < face.Length; j++)
                {
                    _triangles.Add(start); _triangles.Add(start + j); _triangles.Add(start + j + 1);
                }
                for (int j = 0; j < face.Length; j++)
                {
                    int k = (j + 1) % face.Length;
                    int i = _vertices.Count;
                    _vertices.Add(outer[j]); _vertices.Add(outer[k]);
                    _vertices.Add(face[k]); _vertices.Add(face[j]);
                    _triangles.Add(i); _triangles.Add(i + 1); _triangles.Add(i + 2);
                    _triangles.Add(i); _triangles.Add(i + 2); _triangles.Add(i + 3);
                }
            }

            public Mesh ToMesh()
            {
                var mesh = new Mesh { name = "TavernHallBatch" };
                mesh.SetVertices(_vertices);
                mesh.SetTriangles(_triangles, 0);
                mesh.RecalculateNormals();
                mesh.UploadMeshData(true);
                return mesh;
            }
        }
    }
}
