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
                    if (DistToPlayer < 1.6f && Vector3.Dot(transform.forward, ToPlayerFlat) < -.4f)
                        DamagePlayer(tailDamage, "хвост-змея");
                    SetState("Наступает");
                }
                return;
            }
            if (!stuck && !IsAttackState(State) && _tailCd <= 0 && DistToPlayer < 1.6f &&
                Vector3.Dot(transform.forward, ToPlayerFlat) < -.4f)
            {
                SetState("Хвост: замах");
                if (State == "Хвост: замах")
                {
                    SetGaze(false);
                    _gaze = 0f;
                    Hints.Show("Хвост-змея готовится — отойди в сторону", HintPri.Danger);
                    return;
                }
            }

            bool gaze = !stuck && P.Health.CanPetrify && PlayerInFront(.5f) && CanSeePlayer(10f) &&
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
                    if (CanSeePlayer(AcquireRange))
                    {
                        Face(ToPlayerFlat, dt, ChaseTurn);
                        SetState("Наступает");
                    }
                    else Wander(patrolSpeed, dt);
                    break;
                case "Наступает":
                    NoGlow();
                    Face(ToPlayerFlat, dt, ChaseTurn);
                    if (DistToPlayer > 14f) SetState("Патруль");
                    else if (DistToPlayer < 2.3f && PlayerInFront(.3f)) SetState("Замах");
                    else Move(ToPlayerFlat, chaseSpeed * ChasePace, dt);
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
                        else { SetState("Клюв застрял"); Hints.Show("Сейчас! Клюв застрял — руби по шее!", HintPri.Window); }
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

        public override HuntStep Hunt()
        {
            switch (State)
            {
                case "Клюв застрял": return HuntStep.Of(3, 4, $"Клюв застрял! Руби тесаком по шее — {Lmb} ({_neckHits}/2)", _weakNeck.transform, true);
                case "Оглушён": return HuntStep.Of(4, 4, $"Оглушён! {GrabCmd} — хватай за голову!", _head, true, true);
                case "Замах": case "Клевок": return HuntStep.Of(2, 4, IsXR ? "Клюёт! Шагни вбок!" : "Клюёт! Шагни вбок (A/D)!");
                default: return HuntStep.Of(2, 4, IsXR ? "Не смотри в глаза. Подойди, жди клевка — и шагни вбок" : "Не смотри в глаза. Подойди, жди клевка — и шагни вбок (A/D)");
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
                    Hints.Show(IsXR ? "Схвати голову свободной рукой · Grip" : "Схвати голову · E", HintPri.Window);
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
                Hints.Show("Готовится клевок — дождись движения головы и шагни вбок", HintPri.Danger);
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
