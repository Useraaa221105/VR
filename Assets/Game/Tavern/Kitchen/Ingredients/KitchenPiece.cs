using System.Collections.Generic;
using UnityEngine;

namespace Podz
{
    // A piece owns a transient cut mesh, never an inventory slot or a recipe entry.
    public sealed class KitchenPiece : KitchenGrabItem
    {
        static readonly Stack<KitchenPiece> pool = new Stack<KitchenPiece>();
        public static readonly List<KitchenPiece> All = new List<KitchenPiece>();
        public Ingredient Source { get; private set; }
        public bool Attached { get; set; }
        public bool Spent => Source == null || Source.Portion.Finished;
        public bool Spoiled { get; private set; }
        internal int Slot { get; private set; }
        internal MeshFilter Surface { get; private set; }
        internal float Mass => Rb.mass;
        BoxCollider box;
        MeshRenderer skin;
        float floorTime;
        RimPass pass;
        Vector3 cutShift;
        float cutTurn, cutDuration, cutTime;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetPool() { pool.Clear(); All.Clear(); }

        static KitchenPiece Rent()
        {
            while (pool.Count != 0)
            {
                var item = pool.Pop();
                if (item != null) return item;
            }
            var go = new GameObject("KitchenPiece");
            go.SetActive(false);
            var p = go.AddComponent<KitchenPiece>();
            p.box = go.AddComponent<BoxCollider>();
            p.box.contactOffset = .001f;
            p.SetupPhysics(.08f);
            var model = new GameObject("Slice");
            model.transform.SetParent(go.transform, false);
            p.Surface = model.AddComponent<MeshFilter>();
            p.skin = model.AddComponent<MeshRenderer>();
            return p;
        }

        internal static KitchenPiece Spawn(Ingredient source, int slot, Mesh mesh, Material[] materials,
            Matrix4x4 model, Quaternion rotation, Quaternion boxRotation, Bounds bounds, float mass)
        {
            var p = Rent();
            p.Source = source;
            p.Slot = slot;
            p.floorTime = 0;
            p.Spoiled = p.Attached = false;
            p.pass = default;
            var center = model.MultiplyPoint3x4(boxRotation * bounds.center);
            var axes = rotation * boxRotation;
            p.transform.localScale = Vector3.one;
            p.transform.SetPositionAndRotation(center, axes);
            // The collider follows the cut. The mesh stays in the original model coordinates.
            p.Surface.transform.SetLocalPositionAndRotation(
                -bounds.center,
                Quaternion.Inverse(boxRotation));
            p.Surface.sharedMesh = mesh;
            p.skin.sharedMaterials = materials;
            p.skin.SetPropertyBlock(null);
            p.box.size = Vector3.Max(bounds.size * .965f, Vector3.one * .003f);
            p.box.enabled = true;
            p.Rb.mass = Mathf.Max(.001f, mass);
            p.Rb.interpolation = RigidbodyInterpolation.Interpolate;
            p.Rb.isKinematic = false;
            p.Rb.useGravity = true;
            p.pass.Crossed(center); // seed an unheld spawn without registering a landing
            p.Rb.position = center;
            p.Rb.rotation = axes;
            p.gameObject.SetActive(true);
            p.Rb.linearVelocity = p.Rb.angularVelocity = Vector3.zero;
            p.Rb.WakeUp();
            All.Add(p);
            KitchenBoard.RestCut(p);
            return p;
        }

        internal Vector3 Extents(Quaternion rotation) =>
            KitchenLoad.ProjectedExtents(rotation, box.size * .5f);

        // TrySplit возвращает сначала положительную, потом отрицательную половину.
        // Двигаемся вдоль доски, даже когда она в руке и лезвие наклонено.
        internal static void Separate(KitchenPiece a, KitchenPiece b, Vector3 normal, bool cleaver)
        {
            var board = Kitchen.I.Board;
            var frame = board.transform;
            var axis = frame.InverseTransformDirection(normal);
            axis.y = 0;
            if (axis.sqrMagnitude < .0001f) return;
            axis.Normalize();
            float gap = KitchenBoard.CutGap(cleaver);
            float Room(KitchenPiece part, Vector3 direction)
            {
                var p = frame.InverseTransformPoint(part.transform.position);
                var q = Quaternion.Inverse(frame.rotation) * part.transform.rotation;
                return board.CutClearance(part.Source, p, part.Extents(q), direction, gap, a, b);
            }
            var travel = KitchenBoard.CutTravel(Room(a, axis), Room(b, -axis), gap);
            a.StartCut(axis, travel.x, cleaver);
            b.StartCut(axis, -travel.y, cleaver);
        }

        void StartCut(Vector3 axis, float distance, bool cleaver)
        {
            cutTime = 0;
            cutDuration = distance == 0 ? 0 : KitchenBoard.CutDuration(cleaver);
            cutShift = axis * distance;
            // Поворот не должен закрыть срез или занять запас у соседнего продукта.
            float arc = Mathf.Min(.0025f, Mathf.Abs(distance) * .24f);
            float angle = Mathf.Rad2Deg * arc / (box.size.magnitude * .5f);
            cutTurn = Mathf.Sign(distance) * Mathf.Min(KitchenBoard.CutAngle(cleaver), angle);
        }

        internal void StopCutMotion() => cutDuration = 0;

        // Сдвигаем само тело, без отрыва меша от зоны захвата. Приращение
        // сохраняет опору при переходе с обычной физики на поднятую доску.
        internal bool AdvanceCut(float dt, ref Pose local)
        {
            if (cutDuration <= 0 || dt <= 0) return false;
            float before = 1 - cutTime;
            cutTime = Mathf.Min(1, cutTime + dt / cutDuration);
            float after = 1 - cutTime;
            float step = before * before - after * after;
            local.position += cutShift * step;
            local.rotation = Quaternion.AngleAxis(cutTurn * step, Vector3.up) * local.rotation;
            if (cutTime >= 1) StopCutMotion();
            return true;
        }

        public override bool CanGrab(HandController hand) => !Spent && base.CanGrab(hand);

        public override void Grab(HandController hand)
        {
            StopCutMotion();
            base.Grab(hand);
            pass.TrackCarried(transform.position);
        }

        void FixedUpdate()
        {
            if (Spent || DTime.Paused) return;
            if (Attached || IsHeld) { pass.TrackCarried(transform.position); return; }
            if (cutDuration > 0)
            {
                var board = Ingredient.VrKitchen ? Kitchen.I.Board : null;
                if (!board || !board.Contains(Rb.position)) StopCutMotion();
                else
                {
                    var frame = board.transform;
                    var local = new Pose(frame.InverseTransformPoint(Rb.position), Quaternion.Inverse(frame.rotation) * Rb.rotation);
                    AdvanceCut(DTime.Delta, ref local);
                    Rb.position = frame.TransformPoint(local.position);
                    Rb.rotation = frame.rotation * local.rotation;
                }
            }
            if (Rb.IsSleeping()) return;
            var pot = pass.Crossed(Rb.position);
            if (pot != null) pot.OnPiece(this);
        }

        void Update()
        {
            if (Spent || IsHeld || Attached || DTime.Delta <= 0f) return;
            var k = Kitchen.I;
            if (k == null) return;
            var pos = transform.position;
            if (pos.y < -2 || (pos.y < .5f && !k.InKitchen(pos) && !k.InWindow(pos)))
            {
                PlaceAt(k.transform.TransformPoint(new Vector3(-.6f, .1f, 1.9f)));
                pass = default;
            }
            if (Spoiled) return;
            floorTime = pos.y < k.FloorY + .3f && k.InKitchen(pos) ? floorTime + DTime.Delta : 0;
            if (floorTime < .15f) return;
            Spoiled = true;
            Ingredient.DropCount++;
            Prim.SetColor(skin, new Color(.27f,.18f,.13f));
            Hints.Show("Кусочек упал на пол. Его можно выбросить в урну.", HintPri.Error);
            Source.Portion.Discard(this, false);
        }

        internal void Fade(float scale)
        {
            if (IsHeld) Holder.ForceRelease();
            if (Attached) KitchenBoard.Forget(this);
            if (box.enabled)
            {
                box.enabled = false;
                Rb.isKinematic = true;
            }
            transform.localScale = Vector3.one * Mathf.Max(.001f, scale);
        }

        internal void Recycle()
        {
            if (Source == null && !gameObject.activeSelf) return;
            StopCutMotion();
            if (IsHeld) Holder.ForceRelease();
            KitchenBoard.Forget(this);
            All.Remove(this);
            Source = null;
            Attached = false;
            if (Surface.sharedMesh != null) Destroy(Surface.sharedMesh);
            Surface.sharedMesh = null;
            skin.sharedMaterials = System.Array.Empty<Material>();
            gameObject.SetActive(false);
            if (pool.Count < 64) pool.Push(this);
            else Destroy(gameObject);
        }

        void OnDestroy()
        {
            All.Remove(this);
            if (Surface != null && Surface.sharedMesh != null) Destroy(Surface.sharedMesh);
        }
    }
}
