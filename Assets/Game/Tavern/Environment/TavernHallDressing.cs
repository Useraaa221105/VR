using UnityEngine;

namespace Podz
{
    // Layout coordinates are in the tavern's local space. No changes to guests or traversal code.
    internal static class TavernHallDressing
    {
        internal static void Build(Transform tavern)
        {
            var hall = new GameObject("HallDressing").transform;
            hall.SetParent(tavern, false);

            var hearth = Prop(hall, "HallHearth", 7.55f, 0, -6.10f, 0);
            Solid(hearth, new Vector3(0, .5f, 0), new Vector3(2.1f, 1f, .49f));
            if (hearth != null)
                Prim.PointLight(hearth, new Vector3(0, .52f, .37f), new Color(1f, .55f, .23f), 4.8f, 1.65f);
            Prop(hall, "HallHide", 7.48f, .014f, -4.65f, 12);
            Bench(hall, 5.12f, 0, -5.02f, 90);
            Bench(hall, 10.44f, 0, -4.74f, -90);
            SideTable(hall, 9.68f, 0, -4.74f, 0);
            Prop(hall, "HallTankard", 9.59f, .806f, -4.8f, 20);
            Prop(hall, "HallCandle", 9.77f, .806f, -4.66f, 0, .9f);

            // Chairs are on the non-guest side of the tables or staggered away from walking lines.
            Chair(hall, 6.30f, 0, -2.43f, 0);
            Chair(hall, 6.30f, 0, .77f, 0);
            Chair(hall, 9f, 0, 2.44f, 180);
            Prop(hall, "HallTankard", 6.02f, .796f, -1.84f, 75);
            Prop(hall, "HallTankard", 8.79f, .796f, 1.88f, -18);

            Torch(hall, 5.75f, 1.20f, -6.25f, 0, true);
            Torch(hall, 9.35f, 1.20f, -6.25f, 0, false);
            Torch(hall, 10.81f, 1.66f, 3.65f, -90, true);
            Torch(hall, 7.0f, 1.55f, 9.45f, 180, true);
            Crest(hall, new Vector3(11f, 0, 5.97f), -90, .8f);

            // The upstairs landing and the east connecting aisle remain unobstructed.
            Bench(hall, 5.30f, 3, -5.74f, 0);
            SideTable(hall, 5.30f, 3, -4.97f, 90);
            Prop(hall, "HallCandle", 5.35f, 3.806f, -4.91f, 0, .85f);
            Bench(hall, 7.14f, 3, 4.93f, 0);
            Chair(hall, 10.25f, 3, 8.99f, -145);
            Prop(hall, "HallHide", 7.42f, 3.014f, 6.13f, -17, .82f);
            Crest(hall, new Vector3(7.55f, 3f, -6.4f), 0, 1f);
            Torch(hall, 5.94f, 4.04f, -6.25f, 0, true);
            Torch(hall, 9.65f, 4.04f, -6.25f, 0, false);
            Torch(hall, 8.10f, 4.04f, 9.44f, 180, true);
        }

        static void Crest(Transform parent, Vector3 wallAtFloor, float yaw, float scale)
        {
            // HallCrest has a bottom-centre pivot. Anchor the sight line rather than the bottom
            // edge, and seat the back of the relief 5 mm inside the finished wall.
            const float eyeHeight = 1.43f, halfHeight = .531f, halfDepth = .0835f;
            var inward = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            var pivot = wallAtFloor + Vector3.up * (eyeHeight - halfHeight * scale)
                + inward * (halfDepth * scale - .005f);
            var mount = Prop(parent, "HallCrest", pivot.x, pivot.y, pivot.z, yaw, scale);
            if (mount == null) return;

            // A walnut cleat bridges the recess behind the shield. Its ends and diamond
            // fasteners remain visible in profile; the entire mounting is non-colliding.
            Prim.Cube("CrestCleat", mount, new Vector3(0, .544f, -.0665f),
                new Vector3(.88f, .116f, .041f), new Color32(98, 57, 36, 255), false);
            for (int side = -1; side <= 1; side += 2)
            {
                var stud = Prim.Cube("CrestStud", mount, new Vector3(side * .398f, .544f, -.039f),
                    new Vector3(.024f, .024f, .020f), new Color32(201, 153, 80, 255), false);
                stud.transform.localRotation = Quaternion.Euler(0, 0, 45);
            }
        }

        static void Chair(Transform parent, float x, float y, float z, float yaw)
            => Solid(Prop(parent, "HallChair", x, y, z, yaw),
                new Vector3(0, .3f, 0), new Vector3(.42f, .6f, .45f));

        static void Bench(Transform parent, float x, float y, float z, float yaw)
            => Solid(Prop(parent, "HallBench", x, y, z, yaw),
                new Vector3(0, .24f, 0), new Vector3(1.35f, .48f, .34f));

        static void SideTable(Transform parent, float x, float y, float z, float yaw)
        {
            var table = Prop(parent, "ServeTable", x, y, z, yaw, 1f, "PodzKitchenArt/");
            Solid(table, new Vector3(0, .39f, 0), new Vector3(.46f, .78f, .46f));
        }

        static void Torch(Transform parent, float x, float y, float z, float yaw, bool lightsRoom)
        {
            var holder = Prop(parent, "HallTorch", x, y, z, yaw);
            if (holder != null && lightsRoom)
                Prim.PointLight(holder, new Vector3(0, .57f, .28f), new Color(1f, .58f, .30f), 3.35f, .72f);
        }

        static Transform Prop(Transform parent, string name, float x, float y, float z, float yaw, float scale = 1f, string resourceRoot = "PodzHallArt/")
        {
            var asset = Resources.Load<GameObject>(resourceRoot + name);
            if (asset == null) return null;
            var prop = new GameObject(name).transform;
            prop.SetParent(parent, false);
            prop.SetLocalPositionAndRotation(new Vector3(x, y, z), Quaternion.Euler(0, yaw, 0));
            prop.localScale = Vector3.one * scale;
            KitchenArt.PrepareModel(Object.Instantiate(asset, prop, false));
            return prop;
        }

        static void Solid(Transform prop, Vector3 center, Vector3 size)
        {
            if (prop == null) return;
            var collider = prop.gameObject.AddComponent<BoxCollider>();
            collider.center = center;
            collider.size = size;
        }
    }
}
