using System.Collections.Generic;
using UnityEngine;

namespace Podz
{
    // Одна опора на предмет. Поза хранится в метрах относительно доски или чаши.
    internal struct KitchenLoad
    {
        public KitchenGrabItem Item;
        public Pose Local;
        public Vector3 Extents;
        public bool Pushed;
        Rigidbody _body;
        Vector3 _center;

        public bool Valid => Available(requirePrepared: true);

        bool Available(bool requirePrepared) => Item != null && Item.isActiveAndEnabled && !Item.IsHeld &&
            (Item is KitchenPiece p ? !p.Spent && !p.Spoiled :
             Item is Ingredient ing && !ing.Fragmented && !ing.Despawning && !ing.Spoiled && (!requirePrepared || ing.Prepared));

        public static bool TryResting(KitchenBoard board, KitchenGrabItem item, out KitchenLoad load, bool fresh = false, bool forCut = false)
        {
            load = new KitchenLoad { Item = item };
            if (!load.Available(requirePrepared: !forCut) || (item is KitchenPiece p ? p.Attached : ((Ingredient)item).Attached)) return false;
            var t = item.transform;
            if (!item.TryGetComponent<BoxCollider>(out var box) || !box.enabled) return false;
            var center = t.TransformPoint(box.center);
            if (!board.Contains(center)) return false;
            var frame = board.transform;
            var local = frame.InverseTransformPoint(center);
            var rotation = Quaternion.Inverse(frame.rotation) * t.rotation;
            // Высота нижней грани ориентированной коробки, а не мирового AABB.
            var e = Vector3.Scale(box.size * .5f, t.lossyScale);
            load._center = Vector3.Scale(box.center, t.lossyScale);
            load.Extents = ProjectedExtents(rotation, e);
            float gap = local.y - load.Extents.y - KitchenBoard.Top;

            load._body = box.attachedRigidbody;
            if (load._body == null || load._body.isKinematic) return false;
            if (!fresh && !RestingContact(gap, Vector3.Dot(load._body.linearVelocity, frame.up))) return false;
            load.Local = new Pose(local, rotation);
            return true;
        }

        // Small solver tolerance, not the work volume: a cut needs actual deck support.
        internal static bool RestingContact(float gap, float normalSpeed) =>
            Mathf.Abs(gap) <= .018f && Mathf.Abs(normalSpeed) <= .45f;

        static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        internal static Vector3 ProjectedExtents(Quaternion rotation, Vector3 e) =>
            Abs(rotation * Vector3.right) * e.x +
            Abs(rotation * Vector3.up) * e.y +
            Abs(rotation * Vector3.forward) * e.z;

        public bool Touched(Vector3 start, Vector3 direction, Vector3 extent)
        {
            var to = Local.position - start;
            if (Mathf.Abs(to.y) > Extents.y + extent.y) return false;
            float along = Vector3.Dot(to, direction);
            if (along < 0 || direction.sqrMagnitude == 0f) return false;
            var closest = to - direction * Mathf.Min(1f, along / direction.sqrMagnitude);
            return Mathf.Abs(closest.x) <= Extents.x + extent.x && Mathf.Abs(closest.z) <= Extents.z + extent.z;
        }

        void Mark(bool attached)
        {
            if (Item is KitchenPiece p) p.Attached = attached;
            else if (Item is Ingredient ing) ing.Attached = attached;
            Item.Carried(attached);
        }

        public void Attach()
        {
            Mark(true);
            _body.interpolation = RigidbodyInterpolation.None;
            _body.isKinematic = true;
        }

        public void Place(Transform frame)
        {
            var rotation = frame.rotation * Local.rotation;
            Item.transform.SetPositionAndRotation(frame.TransformPoint(Local.position) - rotation * _center, rotation);
        }

        public void Drop(Vector3 velocity, Vector3 spin)
        {
            if (Item == null) return;
            if (Item is KitchenPiece piece) piece.StopCutMotion();
            Mark(false);
            if (_body == null || Item.IsHeld) return;
            _body.position = Item.transform.position;
            _body.rotation = Item.transform.rotation;
            _body.isKinematic = false;
            _body.interpolation = RigidbodyInterpolation.Interpolate;
            _body.linearVelocity = Vector3.ClampMagnitude(velocity, 3f);
            _body.angularVelocity = spin;
            if (Item.isActiveAndEnabled) _body.WakeUp();
        }

        public static void Forget(List<KitchenLoad> loads, GrabItem item)
        {
            for (int i = loads.Count - 1; i >= 0; i--)
            {
                if (loads[i].Item != item) continue;
                loads[i].Drop(Vector3.zero, Vector3.zero);
                loads.RemoveAt(i);
                break;
            }
        }
    }
}
