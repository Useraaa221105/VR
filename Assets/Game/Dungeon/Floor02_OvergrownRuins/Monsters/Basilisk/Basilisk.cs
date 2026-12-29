using UnityEngine;

namespace Podz
{
    /// <summary>Василиск (−2). Патруль → Наступает → Замах → Клевок → Клюв застрял 5 с (таймер над ним) → (2 удара по шее) Оглушён 5 с → схватить (E).</summary>
    public class Basilisk : Monster
    {
        [SerializeField] Transform _neck, _head;
        Vector3 _neckRest, _headRest;
        [SerializeField] MonsterGrabPoint _grab;
        [SerializeField] Renderer _eyes;
        float _gaze, _tailCd;
        const float ChasePace = 1.30f, ChaseTurn = 230f, AcquireRange = 10.75f;
        const float PeckPreparationPace = .88f, VrPeckMinimum = .90f, PeckHitRecovery = .85f;
        // Local pursuit only; do not alter the shared AttackGate or other species.
        Vector3 _lastSeen, _routeGoal, _lastSeenHeading, _searchGoal, _sideGoal, _failedWaypoint, _progressPosition;
        float _memoryUntil, _nextRouteAt, _gazeReadyAt, _directRetryAt, _sideUntil, _failedWaypointUntil, _progressAt, _searchStepAt;
        bool _hadSight, _searching, _progressTracking;
        int _searchIndex, _escapeAttempts;
        static readonly float[] EscapeDistances = { .75f, .50f, .30f }, StepDistances = { .85f, .55f };
        static readonly float[] EscapeAngles = { 160f, -160f, 125f, -125f, 180f, 85f, -85f, 45f, -45f }, StepAngles = { 85f, -85f, 125f, -125f, 160f, -160f };
        readonly System.Collections.Generic.List<Vector3> _route = new System.Collections.Generic.List<Vector3>(32);
        int _routeIndex;
        const float MemorySeconds = 10f, RouteCell = .65f;
        const int RouteSide = 17, RouteCenter = 8, RouteNodes = RouteSide * RouteSide;
        readonly float[] _cost = new float[RouteNodes];
        readonly float[] _routeHeuristic = new float[RouteNodes];
        readonly int[] _parent = new int[RouteNodes];
        readonly byte[] _nodeState = new byte[RouteNodes], _walkable = new byte[RouteNodes];
        static readonly RaycastHit[] RouteHits = new RaycastHit[48];
        static readonly Collider[] RouteOverlaps = new Collider[48];
        int _neckHits;
        float _stuckLeft;
        public const float StuckTime = 5f, StunTime = 5f, AfterHitMin = 3f; // пункт 12: у василиска окна по 5 с
        [SerializeField, Min(0)] float stuckTime = StuckTime;
        [SerializeField, Min(0)] float stunTime = StunTime;
        [SerializeField, Min(0)] float afterHitMinimum = AfterHitMin;
        [Header("Движение (метры в секунду)")]
        [SerializeField, Min(0f)] float patrolSpeed = .6f;
        [SerializeField, Min(0f)] float chaseSpeed = 1.3f;
        [Header("Атаки василиска")]
        [SerializeField, Min(.1f)] float peckWindup = .7f;
        [SerializeField, Range(0f, Dmg.Max)] float peckDamage = Dmg.BasiliskPeck;
        [SerializeField, Range(0f, Dmg.Max)] float tailDamage = Dmg.BasiliskTail;
        [SerializeField, Tooltip("Замена звука предупреждения перед клевком; пусто = прежний звук.")] AudioClip peckCueSound;

        public int NeckHits => _neckHits;
        Vector3 _peckPoint;
        bool _peckObstructed;
        BoxCollider _peckHead;
        static readonly RaycastHit[] PeckHits = new RaycastHit[24];
        static readonly Collider[] PeckOverlaps = new Collider[24];
        Transform _tail;
        Quaternion _tailRest;
        bool _gazeLit, _drawnGaze;
        Light3 _drawnLight;
        [SerializeField, Tooltip("Уязвимая середина шеи. Пусто в старых префабах: создаётся прежний коллайдер.")]
        BoxCollider authoredWeakNeck;
        BoxCollider _weakNeck;
        Renderer _peckCue;
        GameObject _neckCue;
        protected override bool FinishAttackWithoutSight => State == "Замах" || State == "Клевок";

        // Presentation reads the existing proxy; do not write to the hit zone or attack state here.
        internal bool TryGetTailSwing(out Quaternion swing)
        {
            swing = Quaternion.identity;
            if (_tail == null || State != "Хвост: замах") return false;
            swing = Quaternion.Inverse(_tailRest) * _tail.localRotation;
            return true;
        }

        protected override void Build()
        {
            Height = 1.8f; Radius = 0.45f;
            var body = Prim.Cube("Body", transform, new Vector3(0, 0.85f, 0), new Vector3(0.7f, 0.8f, 1.0f), new Color(0.85f, 0.62f, 0.25f));
            HitZone.Add(body, this, Zone.Body);
            Prim.Cube("LegL", transform, new Vector3(-0.2f, 0.25f, 0), new Vector3(0.1f, 0.5f, 0.1f), new Color(0.9f, 0.8f, 0.2f), false);
            Prim.Cube("LegR", transform, new Vector3(0.2f, 0.25f, 0), new Vector3(0.1f, 0.5f, 0.1f), new Color(0.9f, 0.8f, 0.2f), false);
            var neck = Prim.Cube("Neck", transform, new Vector3(0, 1.45f, 0.4f), new Vector3(0.25f, 0.5f, 0.25f), new Color(0.8f, 0.55f, 0.2f));
            HitZone.Add(neck, this, Zone.Neck);
            _neck = neck.transform; _neckRest = _neck.localPosition;
            var head = Prim.Cube("Head", transform, new Vector3(0, 1.78f, 0.55f), new Vector3(0.3f, 0.28f, 0.42f), new Color(0.9f, 0.7f, 0.3f));
            HitZone.Add(head, this, Zone.Head);
            _grab = MonsterGrabPoint.Add(head, this, false);
            _head = head.transform; _headRest = _head.localPosition;
            Prim.Cube("Comb", _head, new Vector3(0, 0.6f, 0), new Vector3(0.3f, 0.5f, 0.6f), new Color(0.9f, 0.1f, 0.1f), false);
            _eyes = Prim.Cube("Eyes", _head, new Vector3(0, 0.15f, 0.45f), new Vector3(1.1f, 0.2f, 0.2f), new Color(0.6f, 1f, 0.3f), false).GetComponent<Renderer>();
            var tail = Prim.Cube("TailSnake", transform, new Vector3(0, 0.9f, -0.9f), new Vector3(0.18f, 0.18f, 0.9f), new Color(0.2f, 0.6f, 0.25f));
            HitZone.Add(tail, this, Zone.Tail);
            BindHuntZones();
            SetState("Патруль");
        }

        protected override void OnSavedModelBound()
        {
            if (_neck == null || _head == null || _grab == null || _eyes == null ||
                !_neck.IsChildOf(transform) || !_head.IsChildOf(transform) || _grab.Owner != this)
                throw new System.InvalidOperationException("Basilisk: потеряны ссылки шеи/головы/захвата/глаз.");
            _neckRest = _neck.localPosition; _headRest = _head.localPosition;
            BindHuntZones();
            SetState("Патруль");
        }

        void BindHuntZones()
        {
            _peckHead = _head.GetComponent<BoxCollider>();
            var neckBox = _neck.GetComponent<BoxCollider>();
            // New recipe prefabs serialize the exact same shape; legacy prefabs keep the fallback.
            // Reuse a legacy named child when the previous generator already created it.
            var previous = _neck.Find("BasiliskWeakNeck");
            _weakNeck = authoredWeakNeck != null ? authoredWeakNeck : previous?.GetComponent<BoxCollider>();
            if (_weakNeck == null && previous != null)
                throw new System.InvalidOperationException("Василиск: BasiliskWeakNeck без BoxCollider.");
            if (_weakNeck == null)
            {
                var target = new GameObject("BasiliskWeakNeck");
                target.transform.SetParent(_neck, false);
                _weakNeck = target.AddComponent<BoxCollider>();
                _weakNeck.center = neckBox != null ? neckBox.center : Vector3.zero;
                _weakNeck.size = Vector3.Scale(neckBox != null ? neckBox.size : Vector3.one, new Vector3(.85f, .65f, .85f));
                _weakNeck.isTrigger = true;
                HitZone.Add(target, this, Zone.Neck);
            }
            var zone = _weakNeck.GetComponent<HitZone>();
            if (_weakNeck.transform == _neck || !_weakNeck.transform.IsChildOf(_neck) ||
                (_weakNeck.transform != previous && previous != null) ||
                !_weakNeck.isTrigger || zone == null || zone.Owner != this || zone.Zone != Zone.Neck)
                throw new System.InvalidOperationException("Василиск: отдельная уязвимая зона должна находиться под Neck и иметь свой HitZone.");
            _weakNeck.enabled = false; // Only the stuck-peck state opens it.
#if UNITY_EDITOR
            if (!Application.isPlaying) authoredWeakNeck = _weakNeck;
#endif
            _grab.GrabFilter = hand => State == "Оглушён" && StateTime < stunTime;
            _tail = transform.Find("TailSnake");
            if (_tail != null) _tailRest = _tail.localRotation;
        }

        protected override void Tick(float dt)
        {
            _tailCd -= dt;
            bool stuck = State == "Клюв застрял" || State == "Оглушён";

            if (State == "Хвост: замах")
            {
                Telegraph();
                if (_tail != null) _tail.localRotation = _tailRest * Quaternion.Euler(0f, Mathf.Lerp(0f, 35f, StateTime / .30f), 0f);
                if (StateTime >= .30f)
                {
                    _tailCd = 2f;
                    if (DistToPlayer < 1.6f && CanSeePlayer(10f) && PeckLaneOpen() && Vector3.Dot(transform.forward, ToPlayerFlat) < -.4f)
                        DamagePlayer(tailDamage, "хвост-змея");
                    SetState("Наступает");
                }
                return;
            }
            if (!stuck && !IsAttackState(State) && _tailCd <= 0 && DistToPlayer < 1.6f &&
                CanSeePlayer(10f) && PeckLaneOpen() && Vector3.Dot(transform.forward, ToPlayerFlat) < -.4f)
            {
                SetState("Хвост: замах");
                if (State == "Хвост: замах")
                {
                    SetGaze(false);
                    _gaze = 0f;
                    Hints.Show("Хвост готовится ударить. Отойди в сторону.", HintPri.Danger);
                    return;
                }
            }

            bool visible = CanSeePlayer(AcquireRange);
            if (visible)
            {
                // Remember observations, never use a hidden player's live position as a navigation target.
                Vector3 seen = P.Feet;
                Vector3 observedMotion = Flat(seen - _lastSeen);
                if (_hadSight && observedMotion.sqrMagnitude > .0004f && observedMotion.sqrMagnitude < 4f) _lastSeenHeading = observedMotion.normalized;
                else if (!_hadSight) _lastSeenHeading = Flat(seen - transform.position).normalized;
                _lastSeen = seen; _memoryUntil = DTime.Now + MemorySeconds;
                if (_searching) { _searching = false; ClearRoute(); }
            }
            else if (_hadSight)
            {
                _searching = true; _searchGoal = _lastSeen; _searchIndex = 0;
                _searchStepAt = DTime.Now + 2.5f;
                ClearRoute();
            }
            _hadSight = visible;
            // In melee, prioritize a telegraphed peck. The gaze is not a permanent attack lease.
            bool gaze = !stuck && State == "Наступает" && DistToPlayer >= 2.3f && DTime.Now >= _gazeReadyAt &&
                P.Health.CanPetrify && PlayerInFront(.5f) && CanSeePlayer(10f) &&
                Vector3.Dot(P.HeadForward, (_head.position - P.HeadPos).normalized) > .94f && AttackGate.Request(this);
            bool wasGazing = _gazeLit;
            SetGaze(gaze);
            if (gaze)
            {
                if (_gaze <= .8f && _gaze + dt > .8f && P.Health.HP > 0 && !Fader.I.Busy)
                    Hints.Show("Не смотри ему в глаза!", HintPri.Danger, 1.5f);
                _gaze += dt;
                if (_gaze >= 2f)
                {
                    _gaze = 0f;
                    P.Health.Apply(Status.Petrified, 3f);
                    Hints.Show("Окаменение! (3 с)", HintPri.Danger);
                    // Existing player immunity remains authoritative; release for other monsters.
                    _gazeReadyAt = DTime.Now + 3f;
                    SetGaze(false);
                    AttackGate.Release(this);
                }
            }
            else
            {
                _gaze = 0f;
                if (wasGazing && !IsAttackState(State)) AttackGate.Release(this);
            }
            switch (State)
            {
                case "Патруль":
                    NoGlow();
                    if (visible)
                    {
                        ClearRoute();
                        SetState("Наступает");
                        Pursue(_lastSeen, dt);
                    }
                    else Wander(patrolSpeed, dt);
                    break;
                case "Наступает":
                    NoGlow();
                    if ((visible ? DistToPlayer : Flat(_lastSeen - transform.position).magnitude) > 14f || (!visible && DTime.Now >= _memoryUntil))
                    {
                        ClearRoute(); SetState("Патруль"); break;
                    }
                    if (visible && DistToPlayer < 2.3f && PeckLaneOpen() && RouteClear(transform.position, P.Feet, false))
                    {
                        Face(ToPlayerFlat, dt, ChaseTurn);
                        if (PlayerInFront(.3f)) SetState("Замах");
                        if (State == "Замах") { ClearRoute(); break; }
                        // FIFO gate denied: manoeuvre locally, never stand still waiting for a token.
                        CircleWhileWaiting(dt);
                    }
                    else if (visible) Pursue(_lastSeen, dt);
                    else SearchRemembered(dt);
                    break;
                case "Замах":
                    Telegraph();
                    float windupDuration = (IsXR ? Mathf.Max(peckWindup, VrPeckMinimum) : peckWindup) * PeckPreparationPace;
                    float windup = Mathf.SmoothStep(0f, 1f, StateTime / windupDuration);
                    _neck.localPosition = _neckRest + new Vector3(0,.07f,-.10f) * windup;
                    _head.localPosition = _headRest + new Vector3(0,.16f,-.19f) * windup;
                    if (StateTime > windupDuration) SetState("Клевок");
                    break;
                case "Клевок":
                    if (!_peckObstructed)
                        _peckObstructed = !TryLowerHead(Mathf.Clamp01(StateTime / 0.15f));
                    if (StateTime > 0.15f)
                    {
                        if (!_peckObstructed && PeckLaneOpen() && Flat(P.Feet - _peckPoint).magnitude < 0.8f && CanSeePlayer(10f)) { DamagePlayer(peckDamage, "клевок василиска"); RaiseHead(); SetState("Пауза"); }
                        else { SetState("Клюв застрял"); Hints.Show("Клюв застрял! Руби по шее.", HintPri.Window); }
                    }
                    break;
                case "Клюв застрял":
                    Window();
                    _stuckLeft -= dt;
                    WindowTimer(_stuckLeft, stuckTime);
                    if (_stuckLeft <= 0) { RaiseHead(); _neckHits = 0; SetState("Наступает"); }
                    break;
                case "Пауза":
                    NoGlow();
                    if (StateTime > PeckHitRecovery) SetState("Наступает");
                    break;
                case "Оглушён":
                    Window();
                    WindowTimer(stunTime - StateTime, stunTime);
                    if (StateTime > stunTime) { RaiseHead(); _neckHits = 0; _grab.Active = false; SetState("Наступает"); }
                    break;
            }
        }

        void ClearRoute()
        {
            _route.Clear(); _routeIndex = 0; _nextRouteAt = 0f;
            _sideUntil = 0f; _progressTracking = false;
        }

        void SearchRemembered(float dt)
        {
            if (!_searching)
            {
                _searching = true; _searchIndex = 0; _searchGoal = _lastSeen;
                _searchStepAt = DTime.Now + 2.5f;
            }
            if (Flat(_searchGoal - transform.position).sqrMagnitude < .55f * .55f || DTime.Now >= _searchStepAt)
            {
                // A finite sweep around the last observation: inferred travel direction and
                // both adjacent quadrants. No live target coordinates used while hidden.
                Vector3 heading = _lastSeenHeading.sqrMagnitude > .01f ? _lastSeenHeading : Flat(_lastSeen - transform.position).normalized;
                if (heading.sqrMagnitude < .01f) heading = transform.forward;
                float sign = Id % 2 == 0 ? 1f : -1f;
                for (int attempts = 0; attempts < 6; attempts++)
                {
                    int slot = _searchIndex++ % 6;
                    float angle = slot == 0 ? 0f : slot == 1 ? 65f * sign : slot == 2 ? -65f * sign : slot == 3 ? 120f * sign : slot == 4 ? -120f * sign : 180f;
                    Vector3 candidate = _lastSeen + Quaternion.AngleAxis(angle, Vector3.up) * heading * (slot >= 3 ? 2.75f : 1.8f);
                    candidate.y = transform.position.y;
                    if (!RouteNodeClear(candidate)) continue;
                    _searchGoal = candidate; break;
                }
                _searchStepAt = DTime.Now + 2.2f;
                ClearRoute();
            }
            Pursue(_searchGoal, dt);
        }

        // Same spatial authority as Monster.Move (no teleporting, no transforms written here).
        // Probe a conservative swept body against masonry and optional neighbours; Move still
        // checks patient/player bodies, portal approaches and collisions for each actual step.
        bool RouteClear(Vector3 from, Vector3 to, bool neighbours = true)
        {
            Vector3 delta = Flat(to - from);
            float dist = delta.magnitude;
            if (dist < .001f) return true;
            if (Dungeon != null && Dungeon.BlocksPortalStep(Kind, from, to)) return false;
            var world = Dungeon != null ? Dungeon.WorldRoot : null;
            float radius = Mathf.Max(.28f, Radius * .9f);
            if (world != null)
            {
                // Match the broad lower footprint of Monster.Move, with a separate
                // narrower torso-center clearance check. A full-radius vertical capsule
                // can incorrectly seal a low arch or reject every departure from a pocket.
                // The authoritative per-frame Move still checks the real low sphere and
                // other ground bodies; no new collider, teleport or transform edit.
                if (!SweepRouteSphere(world, from + Vector3.up * (radius + .05f), delta, radius)) return false;
                if (!SweepRouteSphere(world, from + Vector3.up * Mathf.Max(radius + .1f, Height * .57f), delta, radius * .55f)) return false;
            }
            if (neighbours)
            {
                // Use ground-body geometry, not the temporary trigger state of waiting monsters.
                foreach (var other in MonsterRegistry.Alive)
                {
                    if (other == null || other == this) continue;
                    Vector3 step = delta;
                    if (other.LimitBodyStep(from, Radius, Height, ref step, true)) return false;
                }
            }
            return true;
        }

        bool RouteSolid(Collider collider, Transform world)
        {
            // Include solid interactive props as well as masonry because Move checks both.
            if (collider == null || collider.isTrigger || !collider.transform.IsChildOf(world) || collider.transform.IsChildOf(transform)) return false;
            return !MonsterCache.TryGetMonster(collider, out _) && collider.GetComponentInParent<Monster>() == null;
        }

        bool SweepRouteSphere(Transform world, Vector3 start, Vector3 delta, float radius)
        {
            float length = delta.magnitude;
            if (length < .001f) return true;
            Vector3 direction = delta / length;
            int n = Physics.SphereCastNonAlloc(start, radius, direction, RouteHits, length, ~0, QueryTriggerInteraction.Ignore);
            if (n == RouteHits.Length) return false;
            for (int i = 0; i < n; i++)
            {
                var hit = RouteHits[i];
                if (!RouteSolid(hit.collider, world)) continue;
                if (hit.distance <= .001f)
                {
                    // A touching sphere may report a zero-distance hit for an exit.
                    // Escape only when center is not inside the obstacle, movement is
                    // genuinely outward and the destination strictly improves clearance.
                    // Tangential/into-wall or through-wall approaches remain blocked.
                    Vector3 away = start - hit.collider.ClosestPoint(start);
                    float startDistance = away.magnitude;
                    if (startDistance > .001f && Vector3.Dot(direction, away / startDistance) > .05f &&
                        Vector3.Distance(start + delta, hit.collider.ClosestPoint(start + delta)) > startDistance + .01f) continue;
                }
                return false;
            }
            return true;
        }

        bool NodeSphereClear(Transform world, Vector3 center, float radius)
        {
            int n = Physics.OverlapSphereNonAlloc(center, radius, RouteOverlaps, ~0, QueryTriggerInteraction.Ignore);
            if (n == RouteOverlaps.Length) return false;
            for (int i = 0; i < n; ++i)
                if (RouteSolid(RouteOverlaps[i], world)) return false;
            return true;
        }

        bool RouteNodeClear(Vector3 point)
        {
            var world = Dungeon != null ? Dungeon.WorldRoot : null;
            if (world != null)
            {
                float radius = Mathf.Max(.28f, Radius * .9f);
                if (!NodeSphereClear(world, point + Vector3.up * (radius + .05f), radius)) return false;
                if (!NodeSphereClear(world, point + Vector3.up * Mathf.Max(radius + .1f, Height * .57f), radius * .55f)) return false;
                // Reject unsupported points (ravine, outside the playable floor).
                int ground = Physics.RaycastNonAlloc(point + Vector3.up * .32f, Vector3.down, RouteHits, .65f, ~0, QueryTriggerInteraction.Ignore);
                bool supported = false;
                for (int i = 0; i < ground; ++i)
                    if (RouteHits[i].normal.y >= .65f && FloorOneReach.SolidWorld(RouteHits[i].collider, world, transform)) { supported = true; break; }
                if (!supported) return false;
            }
            foreach (var other in MonsterRegistry.Alive)
                if (other != null && other != this && other.OverlapsGroundBody(point, Radius, Height)) return false;
            // The final physical Move guard still protects an unseen player, but the
            // route planner itself only considers observed player position.
            if (_hadSight && Flat(_lastSeen - point).magnitude < Mathf.Max(.8f, Radius + .35f)) return false;
            return true;
        }

        // Bounded local A*, lazily test walkability. Retain the best reachable frontier
        // if the remembered position is outside this local search or behind a long wall.
        void BuildRoute(Vector3 target)
        {
            _route.Clear(); _routeIndex = 0; _routeGoal = target;
            _nextRouteAt = DTime.Now + .65f + (Id % 5) * .045f;
            Vector3 origin = transform.position;
            Vector3 Point(int i) => origin + new Vector3((i % RouteSide - RouteCenter) * RouteCell, 0f, (i / RouteSide - RouteCenter) * RouteCell);
            // Lazily cache the same distance once for every visited node, preserving A* tie order.
            float H(int i) { float value=_routeHeuristic[i]; if(float.IsNaN(value)) _routeHeuristic[i]=value=Flat(target - Point(i)).magnitude; return value; }
            int start = RouteCenter * RouteSide + RouteCenter, best = start;
            for (int i = 0; i < RouteNodes; ++i) { _cost[i] = float.PositiveInfinity; _routeHeuristic[i]=float.NaN; _parent[i] = -1; _nodeState[i] = 0; _walkable[i] = 0; }
            _cost[start] = 0; _nodeState[start] = 1; _walkable[start] = 1;
            // Unlike strict greedy progress, retain a reachable lateral frontier even
            // when detouring increases distance to the remembered observation.
            float bestH = float.PositiveInfinity;
            for (int expanded = 0; expanded < 180; ++expanded)
            {
                int current = -1; float score = float.PositiveInfinity;
                for (int i = 0; i < RouteNodes; ++i)
                {
                    if (_nodeState[i] != 1) continue;
                    float f = _cost[i] + H(i);
                    if (f < score) { score = f; current = i; }
                }
                if (current < 0) break;
                _nodeState[current] = 2;
                float h = H(current);
                float frontierScore = h + .10f * _cost[current];
                if (current != start && frontierScore < bestH) { best = current; bestH = frontierScore; }
                float goalRadius = _hadSight ? 1.9f : .45f;
                if (current != start && h < goalRadius && RouteClear(Point(current), target)) { best = current; break; }
                for (int k = 0; k < 4; ++k)
                {
                    // Stable opposite side preference for adjacent monsters.
                    int d = (k + Id) % 4, x = current % RouteSide + (d == 0 ? 1 : d == 1 ? -1 : 0),
                        z = current / RouteSide + (d == 2 ? 1 : d == 3 ? -1 : 0);
                    if (x < 0 || z < 0 || x >= RouteSide || z >= RouteSide) continue;
                    int next = z * RouteSide + x;
                    if (_nodeState[next] == 2 || _cost[current] + RouteCell >= _cost[next]) continue;
                    if (_walkable[next] == 0)
                    {
                        bool recentlyFailed = DTime.Now < _failedWaypointUntil && Flat(Point(next) - _failedWaypoint).sqrMagnitude < .40f * .40f;
                        _walkable[next] = (byte)(!recentlyFailed && RouteNodeClear(Point(next)) ? 1 : 2);
                    }
                    if (_walkable[next] == 2 || !RouteClear(Point(current), Point(next))) continue;
                    _cost[next] = _cost[current] + RouteCell; _parent[next] = current; _nodeState[next] = 1;
                }
            }
            for (int i = best; i != start && i >= 0; i = _parent[i]) _route.Add(Point(i));
            _route.Reverse();
        }

        bool ProgressStalled()
        {
            if (!_progressTracking)
            {
                _progressTracking = true; _progressPosition = transform.position; _progressAt = DTime.Now + .65f;
                return false;
            }
            if (DTime.Now < _progressAt) return false;
            bool stalled = Flat(transform.position - _progressPosition).sqrMagnitude < .12f * .12f;
            _progressPosition = transform.position; _progressAt = DTime.Now + .65f;
            return stalled;
        }

        void FailedMovement(Vector3 waypoint)
        {
            // Monster.Move resets acceleration when blocked. Never make a second
            // attempted movement in the same frame and never retry the failed direct
            // corridor each frame while inching sideways at startup speed.
            _directRetryAt = DTime.Now + 1.0f;
            _failedWaypoint = waypoint; _failedWaypointUntil = DTime.Now + 1.5f;
            _route.Clear(); _routeIndex = 0; _sideUntil = 0f; _nextRouteAt = 0f;
        }

        void Pursue(Vector3 target, float dt)
        {
            Vector3 direct = Flat(target - transform.position);
            if (direct.sqrMagnitude < .09f) { ClearRoute(); return; }
            float speed = chaseSpeed * ChasePace;
            if (ProgressStalled())
            {
                FailedMovement(transform.position + direct.normalized * .65f);
                // A failed pursuit is not solved by repeatedly picking a nearly identical
                // goal ahead. Back out once, on alternating sides, to recover clearance.
                // Escape target depends on the local obstacle and remembered direction only.
                if (ChooseSidestep(direct, true)) return;
            }

            // A committed sidestep or planned route takes priority over an intermittent
            // line-of-sight change. Otherwise repeated failed direct steps reset velocity.
            if (_sideUntil > DTime.Now && Flat(_sideGoal - transform.position).sqrMagnitude > .14f * .14f)
            {
                Vector3 d = Flat(_sideGoal - transform.position);
                Face(d, dt, ChaseTurn);
                if (!Move(d, speed * .8f, dt)) FailedMovement(_sideGoal);
                return;
            }
            _sideUntil = 0f;
            while (_routeIndex < _route.Count && Flat(_route[_routeIndex] - transform.position).sqrMagnitude < .18f * .18f) _routeIndex++;
            if (_routeIndex < _route.Count && DTime.Now >= _nextRouteAt && Flat(target - _routeGoal).sqrMagnitude > 1.8f * 1.8f)
            {
                _route.Clear(); _routeIndex = 0;
            }
            if (_routeIndex < _route.Count)
            {
                Vector3 waypoint = _route[_routeIndex];
                // Smoothing is conservative and does not abandon the detour on each tick.
                for (int i = _routeIndex + 1; i < _route.Count; ++i)
                {
                    if (!RouteClear(transform.position, _route[i])) break;
                    if (DTime.Now < _failedWaypointUntil && Flat(_route[i] - _failedWaypoint).sqrMagnitude < .40f * .40f) break;
                    waypoint = _route[i]; _routeIndex = i;
                }
                var d = Flat(waypoint - transform.position); Face(d, dt, ChaseTurn);
                if (!Move(d, speed, dt)) FailedMovement(waypoint);
                return;
            }
            if (DTime.Now >= _directRetryAt && RouteClear(transform.position, target))
            {
                Face(direct, dt, ChaseTurn);
                if (!Move(direct, speed, dt)) FailedMovement(transform.position + direct.normalized * .65f);
                return;
            }
            if (DTime.Now >= _nextRouteAt)
            {
                BuildRoute(target);
                if (_route.Count > 0) return; // follow on next tick, never call Move twice
            }
            if (ChooseSidestep(direct)) return;
        }

        bool ChooseSidestep(Vector3 toward, bool escape = false)
        {
            if (toward.sqrMagnitude < .001f) return false;
            float sign = (Id + (escape ? _escapeAttempts++ : 0)) % 2 == 0 ? 1f : -1f;
            // A stalled body may need a small backwards departure first; afterwards the
            // next route search can choose the previously unavailable side of the pillar.
            float[] distances = escape ? EscapeDistances : StepDistances;
            float[] angles = escape ? EscapeAngles : StepAngles;
            foreach (float distance in distances)
            foreach (float angle in angles)
            {
                Vector3 d = Quaternion.AngleAxis(angle * sign, Vector3.up) * toward.normalized;
                Vector3 goal = transform.position + d * distance;
                if (DTime.Now < _failedWaypointUntil && Flat(goal - _failedWaypoint).sqrMagnitude < .22f * .22f) continue;
                if (!RouteNodeClear(goal) || !RouteClear(transform.position, goal)) continue;
                _sideGoal = goal; _sideUntil = DTime.Now + (escape ? 1.4f : 1.1f); _directRetryAt = Mathf.Max(_directRetryAt, _sideUntil);
                // Let the recovery finish before treating its short startup as another stall.
                if (escape) { _progressPosition = transform.position; _progressAt = _sideUntil; }
                return true;
            }
            return false;
        }

        void CircleWhileWaiting(float dt)
        {
            // Stay facing the player (parallel stepping), don't offer a false tail swing.
            if (_sideUntil > DTime.Now && Flat(_sideGoal - transform.position).sqrMagnitude > .14f * .14f)
            {
                if (!Move(Flat(_sideGoal - transform.position), patrolSpeed, dt)) FailedMovement(_sideGoal);
            }
            else { _sideUntil = 0f; ChooseSidestep(ToPlayerFlat); }
        }

        public override HuntStep Hunt()
        {
            switch (State)
            {
                case "Клюв застрял": return HuntStep.Of(3, 4, $"Клюв застрял! Руби тесаком по шее ({Lmb}) ({_neckHits}/2)", _weakNeck.transform, true);
                case "Оглушён": return HuntStep.Of(4, 4, $"Оглушён! Схвати голову ({GrabCmd})!", _head, true, true);
                case "Замах": case "Клевок": return HuntStep.Of(2, 4, IsXR ? "Клюёт! Шагни вбок!" : "Клюёт! Шагни вбок (A/D)!");
                default: return HuntStep.Of(2, 4, IsXR ? "Не смотри в глаза. Подойди, жди клевка и шагни вбок" : "Не смотри в глаза. Подойди, жди клевка и шагни вбок (A/D)");
            }
        }

        void SetGaze(bool lit) => _gazeLit = lit;

        void LateUpdate()
        {
            bool lit = _gazeLit && !Asleep;
            if (_drawnGaze == lit && _drawnLight == LightNow) return;
            bool wasLit = _drawnGaze;
            _drawnGaze = lit;
            _drawnLight = LightNow;
            if (lit || wasLit) Prim.SetEmission(_eyes, lit ? new Color(.6f,1f,.3f) * 2f : Color.black);
        }

        bool TryLowerHead(float t)
        {
            var next = Vector3.Lerp(_headRest + new Vector3(0,.16f,-.19f), new Vector3(0, 0.25f, 1.45f), t);
            var world = Dungeon != null ? Dungeon.WorldRoot : null;
            if (world != null && _peckHead != null)
            {
                var tr = _peckHead.transform;
                var start = tr.TransformPoint(_peckHead.center);
                var translation = _head.parent.TransformVector(next - _head.localPosition);
                var scale = tr.lossyScale;
                var half = Vector3.Scale(_peckHead.size * .5f,
                    new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
                var rotation = tr.rotation;
                float length = translation.magnitude;
                if (length > .0001f)
                {
                    int n = Physics.BoxCastNonAlloc(start, half, translation / length, PeckHits, rotation,
                        length, ~0, QueryTriggerInteraction.Ignore);
                    if (n == PeckHits.Length) return false;
                    for (int i = 0; i < n; ++i)
                        if (FloorOneReach.SolidWorld(PeckHits[i].collider, world, transform)) return false;
                }
                int overlaps = Physics.OverlapBoxNonAlloc(start + translation, half, PeckOverlaps, rotation,
                    ~0, QueryTriggerInteraction.Ignore);
                if (overlaps == PeckOverlaps.Length) return false;
                for (int i = 0; i < overlaps; ++i)
                    if (FloorOneReach.SolidWorld(PeckOverlaps[i], world, transform)) return false;
            }
            _neck.localPosition = Vector3.Lerp(_neckRest + new Vector3(0,.07f,-.10f), new Vector3(0, 0.7f, 1.0f), t);
            _head.localPosition = next;
            return true;
        }

        bool PeckLaneOpen()
        {
            // The generic eye-level LOS cannot see masonry below the attack's actual reach.
            // Test the impact lane as well, without changing reach, damage or any timer.
            const float impactHeight = .27f;
            var world = Dungeon != null ? Dungeon.WorldRoot : null;
            return world == null || FloorOneReach.SegmentClear(world,
                transform.position + Vector3.up * impactHeight, P.Feet + Vector3.up * impactHeight, transform);
        }

        internal bool IsWeakNeck(Collider col) => col != null && col == _weakNeck;

        internal bool TryAimAtWeakNeck(Vector3 origin, Vector3 direction, Transform ignore, out Vector3 point)
        {
            point = default;
            if (_weakNeck == null || !_weakNeck.enabled ||
                !_weakNeck.Raycast(new Ray(origin, direction), out var hit, 2.4f) ||
                Rays.Blocked(origin, hit.point, ignore)) return false;
            point = _weakNeck.bounds.center;
            return true;
        }

        void RaiseHead()
        {
            _neck.localPosition = _neckRest;
            _head.localPosition = _headRest;
        }

        public override void OnHit(HitInfo h, Zone zone)
        {
            if (h.Type == ToolType.Cleaver)
            {
                if (Dead) return;
                if (State == "Оглушён") { ReportHuntHit(h, "grab-window", "Схвати голову свободной рукой"); return; }
                if (State != "Клюв застрял" || _stuckLeft <= 0f)
                { ReportHuntHit(h, "window-closed", "Вымани клевок и шагни вбок"); return; }
                if (zone != Zone.Neck || h.Collider != _weakNeck)
                { ReportHuntHit(h, "wrong-zone", "Целься в подсвеченную середину шеи"); return; }
                if (h.Speed < 2f) { ReportHuntHit(h, "too-slow", "Размахнись сильнее"); return; }
                if (!h.Edge) { ReportHuntHit(h, "wrong-edge", "Руби лезвием, не плашмя"); return; }
                _neckHits++;
                _stuckLeft = Mathf.Max(_stuckLeft, afterHitMinimum); // окно НЕ сбрасывается: на 2-й удар всегда есть ≥3 с
                ReportHuntHit(h, "neck-hit", $"Удар по шее {_neckHits}/2", true);
                if (_neckHits >= 2)
                {
                    SetState("Оглушён");
                    Hints.Show(IsXR ? "Схвати голову свободной рукой." : "Схвати голову (E)", HintPri.Window);
                }
            }
            else if (h.IsHuntingTool && h.Speed >= 1f) RuinFromHit(h, "wrong-tool", "Мясо окаменело. Василиска рубят тесаком по шее");
        }

        protected override void OnStateChanged(string from, string to)
        {
            if (to == "Замах")
            {
                _peckObstructed = false;
                _peckPoint = transform.position + transform.forward * 1.6f;
                var amber = new Color(1f, .55f, .14f);
                if (_peckCue == null)
                {
                    _peckCue = Prim.Shape(PrimitiveType.Cylinder, "PeckTarget", transform, Vector3.zero,
                        new Vector3(.46f, .012f, .46f), amber, false).GetComponent<Renderer>();
                    Prim.SetEmission(_peckCue, amber * .55f);
                }
                _peckCue.transform.position = new Vector3(_peckPoint.x, transform.position.y + .025f, _peckPoint.z);
                _peckCue.enabled = true;
                if (!TryPlayPrefabCue(peckCueSound, _head.position, .35f))
                    MonsterSpatialCue.Play(Kind, MonsterSpatialCue.Event.Warning, _head.position);
            }
            else if (_peckCue != null) _peckCue.enabled = to == "Клевок";
            if (from == "Хвост: замах" && _tail != null) _tail.localRotation = _tailRest;
            if ((from == "Замах" || from == "Клевок") && to != "Клевок" && to != "Клюв застрял") RaiseHead();
            if (_weakNeck != null) _weakNeck.enabled = to == "Клюв застрял";
            if (_grab != null) _grab.Active = to == "Оглушён";
            if (to == "Замах")
                Hints.Show("Жди клевка. Когда двинет головой, шагни вбок.", HintPri.Danger);
            if (to == "Клюв застрял")
            {
                _stuckLeft = stuckTime; _neckHits = 0;
                if (_neckCue == null)
                {
                    var color = new Color(1f, .82f, .20f);
                    _neckCue = new GameObject("OpenNeck");
                    _neckCue.transform.SetParent(_neck, false);
                    var box = _neck.GetComponent<BoxCollider>();
                    var size = box != null ? box.size : Vector3.one;
                    foreach (float x in new[] { -.54f, .54f })
                    foreach (float z in new[] { -.54f, .54f })
                    {
                        var mark = Prim.Shape(PrimitiveType.Sphere, "Цель", _neckCue.transform,
                            _weakNeck.center + Vector3.Scale(size, new Vector3(x, 0, z)), size * .20f, color, false);
                        Prim.SetEmission(mark.GetComponent<Renderer>(), color * 1.15f);
                    }
                }
                _neckCue.SetActive(true);
            }
            else if (_neckCue != null) _neckCue.SetActive(false);
        }

        public override void OnGrab(MonsterGrabPoint p, HandController hand)
        {
            if (p == _grab && hand != null && ReferenceEquals(hand.Held, p) && State == "Оглушён" && StateTime < stunTime)
                Capture(ItemId.BasiliskMeat);
        }
    }
}
