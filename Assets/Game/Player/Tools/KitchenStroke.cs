using UnityEngine;

namespace Podz
{
    /// <summary>Tracks the edge of one held kitchen tool, separately from hunting hit zones.</summary>
    internal sealed class KitchenStroke
    {
        // Local profiles follow ArtSource/Kitchen/Utensils/build_utensils.py, in metres.
        static readonly Vector3[] Knife =
        {
            new Vector3(0, -.032f, .110f), new Vector3(0, -.032f, .198f),
            new Vector3(0, -.024f, .235f), new Vector3(0, -.005f, .265f)
        };
        static readonly Vector3[] Cleaver =
        {
            new Vector3(0, -.105f, .156f), new Vector3(0, -.111f, .279f),
            new Vector3(0, -.106f, .365f)
        };
        static readonly Vector3 HammerFace = new Vector3(.088f, 0, .320f);
        static readonly Vector3 HammerExtents = new Vector3(.002f, .039f, .039f);
        static readonly RaycastHit[] Hits = new RaycastHit[64];
        static readonly Collider[] Contacts = new Collider[64];

        internal static Vector3 Center(ToolType type) => type == ToolType.Hammer ? HammerFace :
            type == ToolType.Cleaver ? new Vector3(0, -.110f, .260f) : new Vector3(0, -.032f, .184f);

        Pose _last;
        bool _tracking, _locked;
        Vector3 _contactPosition, _contactDirection, _contactCenter;
        float _bestTime;
        HitInfo _best, _rejected;
        Plane _bestPlane;

        internal void Reset() => _tracking = _locked = false;

        static KitchenGrabItem Food(Collider target)
        {
            if (target == null) return null;
            var food = target.GetComponentInParent<KitchenGrabItem>();
            return (food is Ingredient || food is KitchenPiece) && !food.IsHeld ? food : null;
        }

        // Store poses in rig space so a snap turn / locomotion never generates a stroke.
        internal void Sample(Tool tool, Transform frame)
        {
            var t = tool.transform;
            var pose = new Pose(t.position, t.rotation);
            var local = frame == null ? pose : new Pose(frame.InverseTransformPoint(pose.position),
                Quaternion.Inverse(frame.rotation) * pose.rotation);
            var previous = _last;
            _last = local;
            if (!_tracking) { _tracking = true; return; }
            var type = tool.Type;
            if (_locked)
            {
                // Lock the tool, not a particular collider. A split replaces both collider identities.
                var lifted = local.position + local.rotation * _contactCenter - _contactPosition;
                if (Vector3.Dot(lifted, _contactDirection) < -.012f && ClearOfFood(type, pose))
                    _locked = false;
                return;
            }

            if (frame != null) previous = previous.GetTransformedBy(frame);
            float dt = Time.deltaTime;
            if (dt <= 0 || (previous.position - pose.position).sqrMagnitude > .25f) return;
            _bestTime = float.PositiveInfinity;
            _best = _rejected = default;
            int steps = Mathf.Clamp(Mathf.CeilToInt(Quaternion.Angle(previous.rotation, pose.rotation) / 4f), 1, 8);
            var start = previous;
            for (int i = 1; i <= steps; i++)
            {
                float fraction = (float)i / steps;
                var end = new Pose(Vector3.Lerp(previous.position, pose.position, fraction),
                    Quaternion.Slerp(previous.rotation, pose.rotation, fraction));
                if (type == ToolType.Hammer)
                {
                    Sweep(tool, start, end, HammerFace, Vector3.zero, dt / steps, 1);
                    Sweep(tool, start, end, new Vector3(-HammerFace.x, 0, HammerFace.z), Vector3.zero, dt / steps, -1);
                }
                else
                {
                    var edge = type == ToolType.Knife ? Knife : Cleaver;
                    for (int j = 1; j < edge.Length; j++)
                        Sweep(tool, start, end, (edge[j] + edge[j - 1]) * .5f, (edge[j] - edge[j - 1]) * .5f, dt / steps, 0);
                }
                if (_best.Collider != null) break;
                start = end;
            }
            if (_best.Collider == null)
            {
                if (_rejected.Collider != null) KitchenPortion.ExplainMiss(_rejected.Collider, _rejected);
                return;
            }
            if (!KitchenPortion.TryHit(_best.Collider, _best, _bestPlane)) return;
            _locked = true;
            _contactCenter = Center(type);
            if (type == ToolType.Hammer && Vector3.Dot(_best.BladeNormal, t.right) < 0)
                _contactCenter.x = -_contactCenter.x;
            _contactPosition = local.position + local.rotation * _contactCenter;
            _contactDirection = local.rotation * (type == ToolType.Hammer
                ? Vector3.right * Mathf.Sign(_contactCenter.x) : Vector3.down);
            Tool.LastHit = _best;
            Tool.LastHitTime = Time.time;
        }

        static bool ClearOfFood(ToolType type, Pose pose)
        {
            var center = Center(type);
            var extent = new Vector3(.007f, .008f, type == ToolType.Cleaver ? .111f : .085f);
            if (type == ToolType.Hammer)
            {
                center.x = 0;
                extent = new Vector3(.094f, .054f, .054f);
            }
            int count = Physics.OverlapBoxNonAlloc(pose.position + pose.rotation * center, extent, Contacts,
                pose.rotation, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++) if (Food(Contacts[i]) != null) return false;
            return true;
        }

        void Sweep(Tool tool, Pose start, Pose end, Vector3 localCenter, Vector3 halfSpan, float dt, int hammerSide)
        {
            var from = start.position + start.rotation * localCenter;
            var to = end.position + end.rotation * localCenter;
            var motion = to - from;
            float distance = motion.magnitude;
            if (distance < .00005f) return;
            var direction = motion / distance;
            var rotation = Quaternion.Slerp(start.rotation, end.rotation, .5f);
            var normal = rotation * Vector3.right;
            int count;
            if (hammerSide != 0)
            {
                normal *= hammerSide;
                if (Vector3.Dot(normal, direction) < .55f) return;
                count = Physics.BoxCastNonAlloc(from, HammerExtents, direction, Hits, rotation, distance,
                    ~0, QueryTriggerInteraction.Collide);
            }
            else
            {
                // Passing a knife flat over mushroom stems is handled by Ingredient.CleanMushroom.
                if (Mathf.Abs(normal.y) > .65f || Mathf.Abs(Vector3.Dot(normal, direction)) >= .5f ||
                    Vector3.Dot(rotation * Vector3.down, direction) <= .05f) return;
                var extent = rotation * halfSpan;
                count = Physics.CapsuleCastNonAlloc(from - extent, from + extent, .0015f, direction, Hits,
                    distance, ~0, QueryTriggerInteraction.Collide);
            }
            for (int i = 0; i < count; i++)
            {
                var hit = Hits[i];
                float time = hit.distance / distance;
                if (time >= _bestTime) continue;
                var food = Food(hit.collider);
                if (food == null) continue;
                Vector3 point = from + direction * hit.distance;
                var candidate = new HitInfo
                {
                    Tool = tool, Type = tool.Type, Collider = hit.collider,
                    Point = hit.point == Vector3.zero ? from : hit.point, BladeNormal = normal,
                    Velocity = motion / dt, Speed = distance / dt
                };
                if (!KitchenPortion.CanHit(hit.collider, candidate))
                {
                    if (_rejected.Collider == null) _rejected = candidate;
                    continue;
                }
                if (hammerSide == 0)
                {
                    // A broad collider contact is not necessarily a cut through the actual food.
                    var surface = food is KitchenPiece piece ? piece.Surface : ((Ingredient)food).CutSurface;
                    var axes = surface.transform;
                    var plane = new Plane(axes.InverseTransformDirection(normal), axes.InverseTransformPoint(point));
                    if (!KitchenSlicer.SpansPlane(surface.sharedMesh, plane)) continue;
                }
                _bestTime = time;
                _bestPlane = new Plane(normal, point);
                _best = candidate;
            }
        }
    }
}
