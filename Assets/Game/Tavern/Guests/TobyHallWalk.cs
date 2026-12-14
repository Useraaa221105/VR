using System.Collections.Generic;
using UnityEngine;

namespace Podz
{
    // First-floor service aisles and the short links around the tables. Edges are
    // checked against real geometry, so an obstructed link is never a shortcut.
    internal sealed class TobyHallWalk
    {
        internal const float GuestGap = .61f;
        const float Radius = .215f, Arrival = .035f;
        const int Mask = ~(1 << 2); // The same visible room geometry used by the former courier.
        static readonly Vector2[] Aisles =
        {
            new Vector2(4.65f, -.75f), new Vector2(4.65f, .65f),
            new Vector2(5.25f, -.79f), new Vector2(5.25f, 0), new Vector2(5.25f, .65f),
            new Vector2(5.25f, -2.69f), new Vector2(5.75f, -3.08f),
            new Vector2(6.36f, 0), new Vector2(7.74f, 0), new Vector2(8.44f, 0),
            new Vector2(9.05f, 0), new Vector2(10.47f, 0), new Vector2(10.42f, -2.98f),
            new Vector2(7.74f, -1.02f), new Vector2(7.74f, -2.19f), new Vector2(7.74f, -3.06f),
            new Vector2(7.74f, -4.24f), new Vector2(6.19f, -4.08f), new Vector2(9.44f, -3.12f),
            new Vector2(7.74f, 1.02f), new Vector2(7.74f, 2.25f), new Vector2(7.74f, 3.02f),
            new Vector2(6.42f, 2.56f), new Vector2(8.22f, 2.98f), new Vector2(9.84f, 2.18f),
            new Vector2(10.45f, 1.02f), new Vector2(10.45f, 2.97f), new Vector2(9.94f, 4.60f),
            new Vector2(7.05f, 4.52f), new Vector2(8.33f, 5.65f), new Vector2(9.40f, 6.35f),
            new Vector2(6.39f, 5.1f), new Vector2(6.39f, 6.35f),
        };
        static readonly float[] Bypass = { 42f, -42f, 72f, -72f, 105f, -105f };

        readonly Transform _owner;
        readonly Collider[] _overlaps = new Collider[24];
        readonly RaycastHit[] _casts = new RaycastHit[24];
        readonly List<Vector3> _route = new List<Vector3>(10);
        readonly Vector3[] _nodes = new Vector3[Aisles.Length + 2];
        readonly float[] _cost = new float[Aisles.Length + 2];
        readonly bool[] _done = new bool[Aisles.Length + 2];
        readonly int[] _cameFrom = new int[Aisles.Length + 2];

        Vector3 _goal;
        bool _hasGoal;
        int _next;
        float _retry, _blocked;

        internal TobyHallWalk(Transform owner) { _owner = owner; }

        internal void Forget()
        {
            _hasGoal = false; _route.Clear(); _next = 0; _retry = _blocked = 0;
        }

        static Vector3 Flatten(Vector3 at) { at.y = 0; return at; }
        static Vector3 Lower(Vector3 at) => at + Vector3.up * .235f;
        static Vector3 Upper(Vector3 at) => at + Vector3.up * 1.13f;

        static bool InHall(Vector3 feet)
        {
            if (feet.x < 4.36f || feet.x > 10.74f || feet.z < -5.72f || feet.z > 6.99f) return false;
            // No stair-climbing or traffic through the new counter, even if a shell variant
            // has no stair/market model imported.
            return feet.x >= 6.19f || feet.z <= 2.69f;
        }

        internal bool Standable(Vector3 feet)
            => InHall(feet) && Ground(feet) && ClearAt(feet, null);

        static bool Ground(Vector3 feet) => Physics.Raycast(feet + Vector3.up * .15f, Vector3.down,
            out var floor, .24f, Mask, QueryTriggerInteraction.Ignore) && floor.normal.y > .8f &&
            Mathf.Abs(floor.point.y - feet.y) < .055f;

        bool Ignore(Collider c, Collider seat)
        {
            if (c == null || c == seat || c.transform.IsChildOf(_owner)) return true;
            var player = PlayerRig.I;
            if (player != null && c.transform.IsChildOf(player.transform)) return true;
            // Ignore movable bowls/items so they never become permanent obstacles on the map.
            // The guest and player exclusion zones are tested independently as live positions.
            return c.GetComponentInParent<GrabItem>() != null || c.GetComponentInParent<Guest>() != null;
        }

        bool ClearAt(Vector3 feet, Collider seat)
        {
            if (!InHall(feet) || HitsTable(feet, feet)) return false;
            int n = Physics.OverlapCapsuleNonAlloc(Lower(feet), Upper(feet), Radius, _overlaps, Mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; ++i) if (!Ignore(_overlaps[i], seat)) return false;
            return true;
        }

        bool GeometryClear(Vector3 from, Vector3 to, Collider seat = null)
        {
            if (!ClearAt(to, seat) || HitsTable(from, to)) return false;
            if (Kitchen.I != null && !MissesPerson(from, to, Kitchen.I.GuestDoor, GuestGap)) return false;
            Vector3 d = to - from;
            float distance = d.magnitude;
            if (distance <= .001f) return true;
            // Keep out of the stair base even when an oblique edge bypasses the convex endpoint checks.
            if (InsideRect(from, to, 4.36f, 6.19f, 2.69f, 6.99f)) return false;
            int n = Physics.CapsuleCastNonAlloc(Lower(from), Upper(from), Radius, d / distance,
                _casts, distance, Mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; ++i) if (!Ignore(_casts[i].collider, seat)) return false;
            return true;
        }

        static bool HitsTable(Vector3 from, Vector3 to)
        {
            // The tabletop FBXs intentionally have no player colliders. Give Toby
            // their real metre-wide footprint plus his radius, without changing the room.
            if (Kitchen.I == null) return false;
            const float pad = .5f + Radius;
            foreach (var table in Kitchen.I.Tables)
            {
                if (table == null) continue;
                var p = table.position;
                if (InsideRect(from, to, p.x - pad, p.x + pad, p.z - pad, p.z + pad)) return true;
            }
            return false;
        }

        static bool InsideRect(Vector3 a, Vector3 b, float xmin, float xmax, float zmin, float zmax)
        {
            float start = 0, finish = 1;
            return Slab(a.x, b.x - a.x, xmin, xmax, ref start, ref finish) &&
                   Slab(a.z, b.z - a.z, zmin, zmax, ref start, ref finish);
        }

        static bool Slab(float start, float delta, float lower, float upper, ref float lo, ref float hi)
        {
            if (Mathf.Abs(delta) < .00001f) return start >= lower && start <= upper;
            float a = (lower - start) / delta, b = (upper - start) / delta;
            lo = Mathf.Max(lo, Mathf.Min(a, b));
            hi = Mathf.Min(hi, Mathf.Max(a, b));
            return lo <= hi;
        }

        static bool MissesPerson(Vector3 from, Vector3 to, Vector3 person, float radius)
        {
            if (Mathf.Abs(person.y - from.y) > .65f) return true;
            var d = Flatten(to - from);
            var rel = Flatten(person - from);
            float sq = d.sqrMagnitude;
            if (sq < .000001f) return rel.sqrMagnitude >= radius * radius;
            // If someone has just stepped too close, allow moving away immediately.
            if (rel.sqrMagnitude < radius * radius && Vector3.Dot(rel, d) <= 0) return true;
            float along = Mathf.Clamp01(Vector3.Dot(rel, d) / sq);
            return (d * along - rel).sqrMagnitude >= radius * radius;
        }

        internal static bool ActorsClear(Vector3 from, Vector3 to)
        {
            var player = PlayerRig.I;
            if (player != null && !MissesPerson(from, to, player.Feet, .48f)) return false;
            if (GuestManager.I != null)
                foreach (var g in GuestManager.I.Guests)
                    if (g != null && !MissesPerson(from, to, g.transform.position, GuestGap)) return false;
            return true;
        }

        internal bool SitStep(Vector3 goal, float metres, Collider seat)
        {
            var from = _owner.position;
            goal.y = from.y;
            var next = Vector3.MoveTowards(from, goal, metres);
            if (GeometryClear(from, next, seat) && ActorsClear(from, next)) _owner.position = next;
            return (_owner.position - goal).sqrMagnitude <= .003f * .003f;
        }

        internal bool Walk(Vector3 target, float speed, float dt)
        {
            target.y = _owner.position.y;
            if ((_owner.position - target).sqrMagnitude <= Arrival * Arrival) return true;
            if (!_hasGoal || (_goal - target).sqrMagnitude > .003f)
            {
                Forget(); _hasGoal = true; _goal = target;
            }
            _retry -= dt;
            if ((_route.Count == 0 || _blocked >= .42f) && _retry <= 0)
            {
                Plan(target, _blocked >= .42f);
                _retry = .43f;
                _blocked = 0;
            }
            if (_route.Count == 0) return false;

            var from = _owner.position;
            while (_next < _route.Count - 1 && (_route[_next] - from).sqrMagnitude < .06f * .06f) _next++;
            var d = _route[_next] - from;
            float distance = d.magnitude;
            if (distance <= .0001f) return (_owner.position - target).sqrMagnitude <= Arrival * Arrival;
            var dir = d / distance;
            float step = Mathf.Min(Mathf.Min(speed * dt, distance), .21f);
            var directly = from + dir * step;
            if (GeometryClear(from, directly) && ActorsClear(from, directly))
            {
                Move(directly, dir, dt);
                _blocked = 0;
                return false;
            }

            _blocked += dt;
            // A short sidestep around a moving person is less disruptive than replanning
            // every frame. It is still swept, cannot cut a corner, and keeps the same floor.
            foreach (float angle in Bypass)
            {
                var side = Quaternion.Euler(0, angle, 0) * dir;
                var next = from + side * step * .77f;
                if (!GeometryClear(from, next) || !ActorsClear(from, next)) continue;
                Move(next, side, dt);
                return false;
            }
            return false;
        }

        void Move(Vector3 to, Vector3 forward, float dt)
        {
            _owner.position = to;
            _owner.rotation = Quaternion.RotateTowards(_owner.rotation, Quaternion.LookRotation(forward), 525f * dt);
        }

        void Plan(Vector3 goal, bool avoidPeople)
        {
            _route.Clear(); _next = 0;
            var at = _owner.position;
            if (!Standable(goal)) return;
            if (GeometryClear(at, goal) && (!avoidPeople || ActorsClear(at, goal)))
            { _route.Add(goal); return; }

            int size = 2;
            _nodes[0] = at; _nodes[1] = goal;
            foreach (var p in Aisles)
            {
                var node = new Vector3(p.x, at.y, p.y);
                if (!Standable(node)) continue;
                _nodes[size++] = node;
            }
            for (int i = 0; i < size; ++i)
            {
                _cost[i] = float.PositiveInfinity; _done[i] = false; _cameFrom[i] = -1;
            }
            _cost[0] = 0;
            for (int pass = 0; pass < size; ++pass)
            {
                int from = -1;
                float best = float.PositiveInfinity;
                for (int i = 0; i < size; ++i)
                {
                    if (_done[i] || _cost[i] >= best) continue;
                    from = i; best = _cost[i];
                }
                if (from < 0 || from == 1) break;
                _done[from] = true;
                for (int to = 1; to < size; ++to)
                {
                    if (_done[to]) continue;
                    float cost = best + Vector3.Distance(_nodes[from], _nodes[to]) + .045f;
                    if (cost >= _cost[to] || !GeometryClear(_nodes[from], _nodes[to]) ||
                        (avoidPeople && !ActorsClear(_nodes[from], _nodes[to]))) continue;
                    _cost[to] = cost; _cameFrom[to] = from;
                }
            }
            if (_cameFrom[1] >= 0)
            {
                for (int i = 1; i > 0; i = _cameFrom[i]) _route.Add(_nodes[i]);
                _route.Reverse();
            }
        }
    }
}
