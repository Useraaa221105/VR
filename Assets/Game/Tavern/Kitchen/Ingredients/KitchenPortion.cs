using System.Collections.Generic;
using UnityEngine;

namespace Podz
{
    // Lives on the original Ingredient until its last remaining physical part is cleared.
    public sealed class KitchenPortion
    {
        static readonly List<Vector3> vertices = new List<Vector3>(512);
        static readonly Unity.Profiling.ProfilerMarker cutMarker = new Unity.Profiling.ProfilerMarker("Kitchen.Split");
        readonly Ingredient owner;
        readonly Material[] materials;
        readonly KitchenPiece[] parts = new KitchenPiece[PortionLedger.Limit];
        public readonly PortionLedger Ledger = new PortionLedger();
        public bool Finished { get; private set; }
        float cleanup;
        public Vector3 Target
        {
            get
            {
                for (int i = 0; i < Ledger.Total; i++)
                    if (parts[i] != null && !parts[i].Spoiled) return parts[i].transform.position;
                return owner.transform.position;
            }
        }

        KitchenPortion(Ingredient source, MeshFilter surface)
        {
            owner = source;
            materials = new[] { surface.GetComponent<Renderer>().sharedMaterial, TavernFoodArt.CutMaterial(source.Id) };
        }

        static bool Eligible(Collider target, HitInfo hit, bool feedback, out Ingredient food, out KitchenPiece piece)
        {
            food = null;
            piece = null;
            if (target == null || !Ingredient.VrKitchen || DTime.Paused) return false;
            piece = target.GetComponentInParent<KitchenPiece>();
            if (piece != null && (piece.IsHeld || piece.Spent || piece.Spoiled)) return false;
            food = piece != null ? piece.Source : target.GetComponentInParent<Ingredient>();
            if (food == null || food.Despawning || food.Spoiled || food.IsHeld || (piece == null && food.Fragmented))
                return false;
            var board = Kitchen.I.Board;
            if (board == null || !board.SupportsCut(piece != null ? (KitchenGrabItem)piece : food)) return false;
            var info = Items.Get(food.Id);
            if (info.Prep == PrepKind.Hammer)
            {
                return !food.Prepared && hit.Type == ToolType.Hammer && hit.Down && hit.Speed >= 1.5f;
            }
            bool cleaver = info.Prep == PrepKind.Cleaver;
            if (!cleaver && info.Prep != PrepKind.Knife && info.Prep != PrepKind.WashThenKnife) return false;
            if (hit.Type != (cleaver ? ToolType.Cleaver : ToolType.Knife))
            {
                if (feedback) Hints.Show(info.PrepText, HintPri.Action);
                return false;
            }
            if (cleaver && (!hit.Down || hit.Speed < 1.5f))
            {
                if (feedback) Hints.Show("Руби тесаком сверху вниз с замахом", HintPri.Action);
                return false;
            }
            if (food.Id == ItemId.MushroomLegs && !food.Cleaned)
            {
                if (feedback) Hints.Show("Сначала проведи ножом плашмя по ножкам гриба", HintPri.Action);
                return false;
            }
            if (info.Prep == PrepKind.WashThenKnife && !food.Washed)
            {
                if (feedback) Hints.Show("Сначала промой корень под струёй воды", HintPri.Action);
                return false;
            }

            int slot = piece != null ? piece.Slot : 0;
            if (food.Fragmented && !food.Portion.Ledger.CanSplit(slot)) return false;
            var surface = piece != null ? piece.Surface : food.CutSurface;
            return surface != null && surface.sharedMesh != null;
        }

        internal static bool CanHit(Collider target, HitInfo hit) => Eligible(target, hit, false, out _, out _);

        internal static void ExplainMiss(Collider target, HitInfo hit) => Eligible(target, hit, true, out _, out _);

        public static bool TryHit(Collider target, HitInfo hit, Plane worldPlane)
        {
            if (!Eligible(target, hit, true, out var food, out var piece)) return false;
            if (hit.Type == ToolType.Hammer)
            {
                food.RegisterVrHit(hit);
                return true;
            }
            int slot = piece != null ? piece.Slot : 0;
            var surface = piece != null ? piece.Surface : food.CutSurface;
            var t = surface.transform;
            Vector3 normal = t.InverseTransformDirection(worldPlane.normal).normalized;
            var plane = new Plane(normal, t.InverseTransformPoint(-worldPlane.distance * worldPlane.normal));
            using var sample = cutMarker.Auto();
            if (!KitchenSlicer.TrySplit(surface.sharedMesh, plane, out var a, out var b, Vector3.one, out float ratio)) return false;

            var matrix = t.localToWorldMatrix;
            var rotation = t.rotation;
            var up = t.InverseTransformDirection(Vector3.up);
            Vector3 tangent = Vector3.Cross(normal, up);
            if (tangent.sqrMagnitude < .001f)
                tangent = Vector3.Cross(normal, Mathf.Abs(normal.x) < .8f ? Vector3.right : Vector3.forward);
            var axes = Quaternion.LookRotation(tangent, Vector3.Cross(tangent, normal));
            var boundsA = Measure(a, axes);
            var boundsB = Measure(b, axes);
            float mass = piece != null ? piece.Mass : food.GetComponent<Rigidbody>().mass;
            if (!food.Fragmented) food.BeginPortion(new KitchenPortion(food, surface));
            var portion = food.Portion;
            int next = portion.Ledger.Split(slot);
            if (piece != null) piece.Recycle();
            portion.parts[slot] = KitchenPiece.Spawn(food, slot, a, portion.materials, matrix, rotation, axes, boundsA, mass * ratio);
            portion.parts[next] = KitchenPiece.Spawn(food, next, b, portion.materials, matrix, rotation, axes, boundsB, mass * (1f - ratio));
            KitchenPiece.Separate(portion.parts[slot], portion.parts[next], worldPlane.normal, hit.Type == ToolType.Cleaver);
            food.RegisterVrHit(hit);
            return true;
        }

        static Bounds Measure(Mesh mesh, Quaternion axes)
        {
            mesh.GetVertices(vertices);
            var inverse = Quaternion.Inverse(axes);
            var bounds = new Bounds(inverse * vertices[0], Vector3.zero);
            foreach (var point in vertices) bounds.Encapsulate(inverse * point);
            return bounds;
        }

        internal bool Receive(KitchenPiece piece, Cauldron pot)
        {
            if (Finished || parts[piece.Slot] != piece || !Ledger.Accept(piece.Slot, pot.PotId)) return false;
            parts[piece.Slot] = null;
            piece.Recycle();
            if (!owner.Prepared || Ledger.Complete) { Close(false); return true; }
            if (Ledger.Lost) Close(true);
            else Hints.Show(Progress(pot), HintPri.Action, 1.3f);
            return false;
        }

        public string Progress(Cauldron pot) =>
            $"{Items.Name(owner.Id)} · в котле {Ledger.Count(pot.PotId)} из {Ledger.Required} нужных кусочков";

        internal void Discard(KitchenPiece piece, bool remove)
        {
            if (Finished || parts[piece.Slot] != piece) return;
            Ledger.Discard(piece.Slot);
            if (remove) { parts[piece.Slot] = null; piece.Recycle(); }
            if (Ledger.Lost) Close(true);
        }

        // Day/profile boundaries discard only transient cut portions, never intact stock.
        // Reverse because Despawn removes the source immediately from Ingredient.All.
        internal static void ClearFragments()
        {
            for (int i = Ingredient.All.Count - 1; i >= 0; --i)
            {
                var food = Ingredient.All[i];
                if (food != null && food.Fragmented) food.Despawn(false);
            }
        }

        internal static void Drain(Cauldron pot)
        {
            foreach (var source in Ingredient.All)
            {
                var portion = source != null ? source.Portion : null;
                if (portion == null || portion.Finished) continue;
                portion.Ledger.Drain(pot.PotId);
                if (portion.Ledger.Lost) portion.Close(true);
            }
        }

        void Close(bool lost)
        {
            Finished = true;
            cleanup = 3f;
            if (lost) Hints.Show($"Недостаточно кусочков. Возьми новый продукт — {Items.Name(owner.Id)}", HintPri.Error, 3f);
        }

        internal void Tick()
        {
            if (!Finished) return;
            cleanup -= DTime.Delta;
            if (cleanup <= 0) { owner.Despawn(false); return; }
            if (cleanup > .55f) return;
            foreach (var p in parts)
                if (p != null) p.Fade(Mathf.SmoothStep(0, 1, cleanup / .55f));
        }

        internal void Dispose()
        {
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i] != null) parts[i].Recycle();
                parts[i] = null;
            }
        }
    }

    // Sweep across the actual circular rim. Entering the old wide trigger is not a landing.
    internal struct RimPass
    {
        Vector3 previous;
        bool initialized, carried;

        // Held parts never land; retain their position so a fast release cannot
        // tunnel below the mouth before its first free FixedUpdate.
        public void TrackCarried(Vector3 point)
        {
            previous = point;
            initialized = carried = true;
        }

        internal static bool TryRimPoint(Vector3 start, Vector3 point, float height, bool released, out Vector3 crossed)
        {
            bool downward = start.y >= height && point.y <= height && point.y < start.y;
            // Dropping from an already inserted hand is different from lifting a free piece into the pot.
            bool insideRelease = released && start.y <= height && start.y >= height - .11f && point.y <= start.y;
            if (!downward && !insideRelease) { crossed = default; return false; }
            crossed = downward ? Vector3.Lerp(start, point, (start.y - height) / (start.y - point.y)) : start;
            return true;
        }

        public Cauldron Crossed(Vector3 point)
        {
            var start = initialized ? previous : point;
            bool released = carried;
            carried = false;
            if (!initialized) { previous = point; initialized = true; return null; }
            previous = point;
            foreach (var pot in Cauldron.All)
            {
                if (pot == null || !pot.isActiveAndEnabled) continue;
                float height = pot.WorldRimY;
                if (!TryRimPoint(start, point, height, released, out var crossed)) continue;
                var local = pot.transform.InverseTransformPoint(crossed);
                float z = local.z - .05f;
                if (local.x * local.x + z * z <= .325f * .325f)
                {
                    initialized = false;
                    return pot;
                }
            }
            return null;
        }
    }
}
