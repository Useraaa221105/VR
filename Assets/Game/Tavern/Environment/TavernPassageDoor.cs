using UnityEngine;

namespace Podz
{
    /// <summary>Two-way serving door. The southern hinge folds the leaf against the hall wall.</summary>
    public sealed class TavernPassageDoor : MonoBehaviour
    {
        const float Sweep = 172f, Seconds = 1.35f;
        const float Face = -.069f, Near = -.004f, Width = 1.304f;
        const float Bottom = .022f, Height = 2.378f, Depth = .092f;
        const string Model = "PodzHallArt/TavernPassageLeaf";
        static readonly Vector3 Hinge = new Vector3(4.176f, 0, -2.802f);
        static readonly Vector3 Centre = new Vector3(Face, Bottom + Height * .5f, Near + Width * .5f);
        static readonly Vector3 Size = new Vector3(Depth, Height, Width);
        Transform _leaf;
        Pressable _kitchen, _hall;
        bool _obstructed, _xr;
        internal float Open01 { get; private set; }
        internal bool WantsOpen { get; private set; }

        internal static void Build(Transform tavern)
        {
            // If the shell was not split, the old wall still covers this opening.
            if (!tavern || !tavern.Find("TavernHall") || tavern.Find(nameof(TavernPassageDoor))) return;
            var go = new GameObject(nameof(TavernPassageDoor));
            go.transform.SetParent(tavern, false);
            go.AddComponent<TavernPassageDoor>().Install();
        }

        void Install()
        {
            var leaf = new GameObject("Leaf");
            _leaf = leaf.transform;
            _leaf.SetParent(transform, false);
            _leaf.localPosition = Hinge;
            var panel = leaf.AddComponent<BoxCollider>();
            panel.center = Centre;
            panel.size = Size;
            var body = leaf.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            // DesktopInteract, direct hand touch and VrRig's XRI bridge all resolve
            // a Pressable on this same collider. The complete leaf can be pressed.
            leaf.AddComponent<Pressable>().OnPress = Toggle;
            var prefab = Resources.Load<GameObject>(Model);
            if (prefab)
            {
                var art = Instantiate(prefab, _leaf, false);
                art.transform.localPosition = new Vector3(Face, Bottom, Near);
                KitchenArt.PrepareModel(art);
            }
            else
            {
                Prim.Cube("Fallback", _leaf, Centre, Size, new Color32(130, 79, 48, 255), false);
            }
            // A fully folded door is out of sight from the kitchen. Leave a pull on
            // each side of the north jamb, clear of both the reveal and the new stone.
            _kitchen = Pull("KitchenSide", -1);
            _hall = Pull("HallSide", 1);
            Label();
        }

        Pressable Pull(string name, int side)
        {
            var mount = new GameObject(name).transform;
            mount.SetParent(transform, false);
            mount.SetLocalPositionAndRotation(new Vector3(4f + side * .12f, 1.2f, -1.266f),
                Quaternion.Euler(0, -side * 90f, 0));
            Prim.Cube("Oak", mount, Vector3.zero, new Vector3(.319f, .153f, .073f),
                new Color32(87, 48, 30, 255), false);
            Prim.Cube("Brass", mount, Vector3.back * .038f, new Vector3(.297f, .126f, .012f),
                new Color32(198, 145, 75, 255), false);
            var p = Pressable.Create("", mount, Vector3.back * .052f, new Color32(49, 72, 68, 255),
                Toggle, new Vector3(.278f, .104f, .036f), .029f);
            p.name = "Pull";
            return p;
        }

        static bool Suspended => DTime.Paused || (Fader.I != null && Fader.I.Busy) ||
            (DungeonManager.I != null && DungeonManager.I.InDungeon);

        void Label()
        {
            _xr = ControlHints.XR;
            var text = WantsOpen ? ControlHints.ForMode("Закрыть (E)", "Закрыть")
                                 : ControlHints.ForMode("Открыть (E)", "Открыть");
            _kitchen.SetLabel(text);
            _hall.SetLabel(text);
        }

        void Toggle()
        {
            if (Suspended || !isActiveAndEnabled) return;
            WantsOpen = !WantsOpen;
            _obstructed = false;
            Label();
        }

        void Update() => Step(DTime.Delta);

        internal void Step(float dt)
        {
            if (dt <= 0 || Suspended) return;
            if (_xr != ControlHints.XR) Label();
            float target = Mathf.MoveTowards(Open01, WantsOpen ? 1 : 0, dt / Seconds);
            if (target == Open01) return;

            // Subdivide slow frames as well as ordinary ones: no test skips more
            // than 1.3 degrees at peak speed, even during a hitch or debug advance.
            var rig = PlayerRig.I;
            var rotation = _leaf.localRotation;
            while (Open01 != target)
            {
                float next = Mathf.MoveTowards(Open01, target, .005f);
                var proposed = Quaternion.Euler(0, Sweep * Mathf.SmoothStep(0, 1, next), 0);
                if (rig && Blocked(rig, rotation, proposed))
                {
                    if (!_obstructed)
                        Hints.Show(WantsOpen ? "Отойди на шаг, чтобы дверь могла открыться."
                            : "Проход занят. Дверь остаётся открытой.", HintPri.Action, 1.8f);
                    _obstructed = true;
                    // A blocked close reverses, never retrying behind the player.
                    // An obstructed opening waits; pressing again can cancel it.
                    if (!WantsOpen) { WantsOpen = true; Label(); }
                    break;
                }
                _obstructed = false;
                rotation = proposed;
                Open01 = next;
            }
            _leaf.localRotation = rotation;
        }

        bool Blocked(PlayerRig rig, Quaternion before, Quaternion after)
        {
            var capsule = rig.CollisionCapsule;
            if (capsule && capsule.enabled &&
                Approaching(capsule.transform.TransformPoint(capsule.center),
                    capsule.radius + capsule.skinWidth + .023f, before, after)) return true;
            // Room-scale VR can put the headset outside the locomotion capsule.
            return rig.Cam && Approaching(rig.HeadPos, .16f, before, after);
        }

        bool Approaching(Vector3 world, float radius, Quaternion before, Quaternion after)
        {
            var local = transform.InverseTransformPoint(world) - Hinge;
            if (local.y < Bottom - radius || local.y > Bottom + Height + radius) return false;
            float next = DistanceSquared(Quaternion.Inverse(after) * local);
            // A player already up against the leaf must still be able to swing
            // it away. Only reject movement that would reduce their clearance.
            return next < radius * radius && next < DistanceSquared(Quaternion.Inverse(before) * local);
        }

        static float DistanceSquared(Vector3 p)
        {
            float dx = Mathf.Max(0, Mathf.Abs(p.x - Face) - Depth * .5f);
            float dz = Mathf.Max(0, Mathf.Abs(p.z - Centre.z) - Width * .5f);
            return dx * dx + dz * dz;
        }
    }
}
