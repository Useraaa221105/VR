using System;
using UnityEngine;

namespace Podz
{
    // Procedural animation belongs to the decorative FBX only. The navigation root,
    // seat, table, order bubble and colliders never inherit a breathing or gait offset.
    internal sealed class FantasyGuestArt
    {
        const string ResourceRoot = "PodzVisitorArt/";
        const float SeatHeight = .46f;
        readonly Transform _seated, _walking;
        readonly Transform _seatTorso, _seatHead, _strum;
        readonly Transform _walkTorso, _walkHead, _armL, _armR;
        readonly Leg _left, _right;
        readonly float _hip, _halfStep, _cadence, _offset;
        float _distance, _time;

        // FBX meshes can have their own axis conversions. Put a neutral-space joint
        // at the authored origin instead of applying Unity angles directly to a mesh.
        static Transform Joint(Transform root, string name, Vector3 position, Transform piece = null)
        {
            var joint = new GameObject(name).transform;
            joint.SetParent(root, false);
            joint.localPosition = position;
            if (piece != null) piece.SetParent(joint, true);
            return joint;
        }

        static bool Part(Transform piece, string name) =>
            piece.name.Equals(name, StringComparison.OrdinalIgnoreCase);

        sealed class Leg
        {
            readonly Transform _joint;
            readonly Vector3 _rest;
            readonly float _heel, _toe;
            internal float Height => _rest.y;

            internal Leg(Transform root, MeshFilter mesh, string name, float fallbackHeight, Vector2 sole)
            {
                var p = root.InverseTransformPoint(mesh.transform.position);
                if (p.y < .2f) p.y = fallbackHeight; // Early elf exports used a common ground origin.
                _joint = Joint(root, name + "_Hip", p, mesh.transform);
                _rest = p;
                // Authored sole endpoints, not the whole boot's bounds (shaft and cuff).
                // Respect either FBX forward convention without requiring readable meshes.
                var matrix = _joint.worldToLocalMatrix * mesh.transform.localToWorldMatrix;
                bool reversed = matrix.MultiplyPoint3x4(mesh.sharedMesh.bounds.center).z < 0;
                _heel = reversed ? -sole.y : sole.x;
                _toe = reversed ? -sole.x : sole.y;
            }

            internal void Rest() => _joint.SetLocalPositionAndRotation(_rest, Quaternion.identity);

            internal void Step(float phase, float halfStep)
            {
                // The stance foot travels backward at navigation speed. The return
                // curve has matching endpoint velocities, and lifts only the free foot.
                float u = phase < .5f ? 2f * phase : 2f * phase - 1f;
                float sweep = phase < .5f ? 2f * u - 1f : 1f + u * (2f + u * (8f * u - 12f));
                float sin = Mathf.Clamp(sweep * halfStep / Height, -.45f, .45f);
                float cos = Mathf.Sqrt(1f - sin * sin);
                float lift = phase < .5f ? 0 : Mathf.Sin(u * Mathf.PI);
                var p = _rest;
                p.y = Height * cos + (sin > 0 ? _toe : _heel) * sin + .052f * lift * lift;
                _joint.SetLocalPositionAndRotation(p,
                    Quaternion.AngleAxis(Mathf.Asin(sin) * Mathf.Rad2Deg, Vector3.right));
            }
        }

        FantasyGuestArt(Transform seated, Transform walking, float hip, Vector2 sole, int variation)
        {
            _seated = seated;
            _walking = walking;
            _offset = variation * 2.39996f;
            _cadence = 1.56f + .075f * (variation % 5);
            _seatTorso = Joint(seated, "MotionTorso", Vector3.up * SeatHeight);
            foreach (var mesh in seated.GetComponentsInChildren<MeshFilter>(true))
            {
                var part = mesh.transform;
                if (Part(part, "LowerBody") || Part(part, "LegL") || Part(part, "LegR")) continue;
                var p = _seatTorso.InverseTransformPoint(part.position);
                if (Part(part, "Head")) _seatHead = Joint(_seatTorso, "MotionHead", p, part);
                else if (Part(part, "Strum")) _strum = Joint(_seatTorso, "MotionStrum", p, part);
                else part.SetParent(_seatTorso, true);
            }

            var parts = walking.GetComponentsInChildren<MeshFilter>(true);
            foreach (var mesh in parts)
            {
                if (mesh.sharedMesh == null) continue;
                if (Part(mesh.transform, "LegL")) _left = new Leg(walking, mesh, "LegL", hip, sole);
                if (Part(mesh.transform, "LegR")) _right = new Leg(walking, mesh, "LegR", hip, sole);
            }
            _hip = _left != null && _right != null ? .5f * (_left.Height + _right.Height) : hip;
            _halfStep = .29f * _hip;
            _walkTorso = Joint(walking, "MotionTorso", Vector3.up * _hip);
            foreach (var mesh in parts)
            {
                var part = mesh.transform;
                if (Part(part, "LegL") || Part(part, "LegR") || Part(part, "LowerBody")) continue;
                var p = _walkTorso.InverseTransformPoint(part.position);
                if (Part(part, "Head")) _walkHead = Joint(_walkTorso, "MotionHead", p, part);
                else if (Part(part, "ArmL")) _armL = Joint(_walkTorso, "MotionArmL", p, part);
                else if (Part(part, "ArmR")) _armR = Joint(_walkTorso, "MotionArmR", p, part);
                else part.SetParent(_walkTorso, true);
            }
            _seated.gameObject.SetActive(false);
        }

        internal static FantasyGuestArt Attach(GuestType type, Transform parent)
        {
            string key;
            // Forward-axis distances from each hip to the heel/toe edges of the
            // neutral soles, measured on the exported walking meshes (metres).
            float hip;
            Vector2 sole;
            switch (type)
            {
                // Late-game roles keep their own orders, names and rewards; only their art is shared.
                case GuestType.King:
                case GuestType.Miner: key = "Dwarf"; hip = .723f; sole = new Vector2(-.086f, .192f); break;
                case GuestType.VIP:
                case GuestType.Elf: key = "Elf"; hip = .90f; sole = new Vector2(-.086f, .200f); break;
                case GuestType.Orc: key = "Orc"; hip = .935f; sole = new Vector2(-.091f, .209f); break;
                case GuestType.Goblin: key = "Goblin"; hip = .69f; sole = new Vector2(-.043f, .1155f); break;
                case GuestType.Witch: key = "Witch"; hip = .885f; sole = new Vector2(-.0486f, .13431f); break;
                case GuestType.Pirate: key = "Pirate"; hip = .902f; sole = new Vector2(-.063f, .159f); break;
                case GuestType.Bard: key = "Bard"; hip = .885f; sole = new Vector2(-.059f, .151f); break;
                case GuestType.Scout: key = "Scout"; hip = .88f; sole = new Vector2(-.093f, .193f); break;
                default: return null;
            }
            var seatedPrefab = Resources.Load<GameObject>(ResourceRoot + key);
            var walkPrefab = Resources.Load<GameObject>(ResourceRoot + key + "Walk");
            if (seatedPrefab == null || walkPrefab == null) return null;
            int table = parent.TryGetComponent<Guest>(out var guest) ? guest.Table : 0;
            return new FantasyGuestArt(Install(parent, seatedPrefab), Install(parent, walkPrefab),
                hip, sole, (int)type + 11 * table);
        }

        static Transform Install(Transform parent, GameObject resource)
        {
            var holder = new GameObject(resource.name + "Pose").transform;
            holder.SetParent(parent, false);
            var mesh = UnityEngine.Object.Instantiate(resource, holder, false);
            KitchenArt.PrepareModel(mesh);
            return holder;
        }

        internal static void BuildSeat(Transform parent, Vector3 at)
        {
            var chairPrefab = Resources.Load<GameObject>("PodzHallArt/HallChair");
            if (chairPrefab == null) return;
            var chair = Install(parent, chairPrefab);
            chair.name = "VisitorChair";
            chair.SetLocalPositionAndRotation(at, Quaternion.Euler(0, -90f, 0));
            // Make room for the orc's broader shoulders without increasing seat height.
            chair.localScale = new Vector3(1.22f, 1f, 1f);
            var box = chair.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0, .23f, 0);
            box.size = new Vector3(.43f, .46f, .44f);
        }

        internal void SetSitting(bool sitting)
        {
            _seated.gameObject.SetActive(sitting);
            _walking.gameObject.SetActive(!sitting);
            _distance = _time = 0;
            _left?.Rest();
            _right?.Rest();
            _walkTorso.SetLocalPositionAndRotation(Vector3.up * _hip, Quaternion.identity);
            _seatTorso.localScale = Vector3.one;
            _seatTorso.localRotation = Quaternion.identity;
            if (_seatHead != null) _seatHead.localRotation = Quaternion.identity;
            if (_strum != null) _strum.localRotation = Quaternion.identity;
            if (_walkHead != null) _walkHead.localRotation = Quaternion.identity;
            if (_armL != null) _armL.localRotation = Quaternion.identity;
            if (_armR != null) _armR.localRotation = Quaternion.identity;
        }

        // Guest.Update supplies gameplay time after the pause and location checks.
        internal void Tick(float dt)
        {
            if (dt <= 0 || !_seated.gameObject.activeSelf) return;
            _time += dt;
            float blend = Mathf.SmoothStep(0f, 1f, _time * 2f);
            float breath = Mathf.Sin(_cadence * _time + _offset) * blend;
            float look = Mathf.Sin(.91f * _time + _offset) * Mathf.Sin(.38f * _time + .45f) * blend;
            float tilt = Mathf.Sin(.63f * _time + .4f * _offset) * blend;
            // Only the upper group breathes. Yaw and vertical expansion around the
            // chair's contact plane keep all feet and seat-contact heights fixed.
            _seatTorso.localScale = new Vector3(1f, 1f + .0065f * breath, 1f);
            _seatTorso.localRotation = Quaternion.Euler(0, 1.4f * tilt, 0);
            if (_seatHead != null)
            {
                float nod = Mathf.Max(0f, Mathf.Sin(1.04f * _time + _offset));
                nod *= nod;
                _seatHead.localRotation = Quaternion.Euler(
                    .9f * breath + 2.6f * nod * nod * blend, 6f * look, 1.25f * tilt);
            }
            if (_strum != null)
                _strum.localRotation = Quaternion.Euler(2.6f * Mathf.Sin(9f * _time) * blend, 0, 0);
        }

        internal void Move(float distance)
        {
            if (distance <= 0 || _seated.gameObject.activeSelf) return;
            float cycle = 4f * _halfStep;
            _distance = Mathf.Repeat(_distance + distance, cycle);
            float phase = _distance / cycle;
            _left?.Step(Mathf.Repeat(phase + .25f, 1f), _halfStep);
            _right?.Step(Mathf.Repeat(phase + .75f, 1f), _halfStep);
            float a = phase * 2f * Mathf.PI;
            float swing = Mathf.Sin(a);
            float shift = Mathf.Cos(a);
            float bounce = .0065f * Mathf.Cos(2f * a);
            _walkTorso.SetLocalPositionAndRotation(new Vector3(.007f * shift, _hip + bounce, 0),
                Quaternion.Euler(1.25f, 2.35f * swing, .82f * shift));
            if (_walkHead != null)
                _walkHead.localRotation = Quaternion.Euler(-.75f - .48f * Mathf.Cos(2f * a),
                    -1.4f * swing, -.5f * shift);
            if (_armL != null) _armL.localRotation = Quaternion.Euler(-8f * swing, 0, 0);
            if (_armR != null) _armR.localRotation = Quaternion.Euler(8f * swing, 0, 0);
        }

        internal float LabelHeight
        {
            get
            {
                var pose = _seated.gameObject.activeSelf ? _seated : _walking;
                float y = .85f;
                foreach (var r in pose.GetComponentsInChildren<Renderer>())
                    y = Mathf.Max(y, r.bounds.max.y - pose.parent.position.y);
                return y + .17f;
            }
        }

        internal static Vector3[] Route(Vector3 door, Vector3 seat)
        {
            // West tables use the central aisle via the south cross-aisle. East tables
            // use the outside aisle. Approach the chair from the side, not through its back.
            bool west = seat.x < 8f;
            float aisle = west ? 7.74f : 10.49f;
            float stagingZ = seat.z - .56f;
            if (west)
                return new[] { new Vector3(door.x, seat.y, -3.08f),
                    new Vector3(aisle, seat.y, -3.08f), new Vector3(aisle, seat.y, stagingZ),
                    new Vector3(seat.x, seat.y, stagingZ), seat };
            return new[] { new Vector3(aisle, seat.y, door.z),
                new Vector3(aisle, seat.y, stagingZ), new Vector3(seat.x, seat.y, stagingZ), seat };
        }
    }
}
