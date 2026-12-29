using UnityEngine;
using UnityEngine.InputSystem;

namespace Podz
{
    /// <summary>Слайм (−1). Зелёный куб 0,4 м. Покой → Преследует → Готовится → Прыжок → На лице / Падает → Оглушён 2 с.</summary>
    public class Slime : Monster
    {
        [Header("Сохранённая модель (пусто = прежняя процедурная генерация)")]
        [SerializeField] BoxCollider _savedBody;
        [SerializeField] Transform _savedVisual;
        [SerializeField] AudioSource _stunAudio;
        [SerializeField] AudioClip _stunSound;
        [Header("Движение (метры в секунду)")]
        [SerializeField, Min(0f)] float wanderSpeed = .4f;
        [SerializeField, Min(0f)] float chaseSpeed = 1.25f;
        [Header("Атака слайма")]
        [SerializeField, Min(.1f), Tooltip("Задержка перед прыжком, сек.")] float jumpWindup = 1f;
        [SerializeField, Min(.1f), Tooltip("Длительность прыжка, сек.")] float jumpDuration = .5f;
        [SerializeField, Range(0f, Dmg.Max)] float chokeDamagePerSecond = Dmg.SlimePerSec;
        [Header("Деформация модели")]
        [SerializeField, Min(.1f)] float squashResponse = 18f;

        public bool HasSavedModel => _savedBody != null && _savedVisual != null;

        // Жизненный цикл остаётся Monster.Init(kind, dungeon, room): не создаём второй спавнер.
        // Префаб в пустой сцене можно осмотреть; для AI нужны существующие игровые сервисы и Init.
        protected override bool BindSavedModel()
        {
            SlimeAudio.Preload();
            if (_savedBody == null && _savedVisual == null) return false;
            if (!HasSavedModel || !_savedBody.transform.IsChildOf(transform) || !_savedVisual.IsChildOf(transform))
                throw new System.InvalidOperationException("Slime: повреждены ссылки сохранённой модели. Проверьте prefab.");
            _col = _savedBody; _body = _savedBody.transform;
            _visualRest = _savedVisual.localScale;
            // AnimateBody owns this visual scale; leave the other animation channels live.
            if (TryGetComponent<MonsterAnim>(out var anim) && anim.Owner == this && anim.Squash == _savedVisual)
                anim.Squash = null;
            Height = _savedBody.bounds.size.y;
            Radius = .22f * Mathf.Max(_savedBody.bounds.size.x, _savedBody.bounds.size.z) / .4f;
            // PropertyBlock не сериализуется Unity. Сохранённые цвета читаем из реальных материалов
            // до сборки прежнего MonsterCache, чтобы сигналы состояния/исчезновение видели верный цвет.
            foreach (var renderer in GetComponentsInChildren<Renderer>(true))
            {
                var material = renderer.sharedMaterial;
                if (material == null) continue;
                Color color = material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") :
                    material.HasProperty("_Color") ? material.GetColor("_Color") : Color.white;
                Prim.SetColor(renderer, color);
            }
            return true;
        }

        Collider _col;
        Transform _body;
        Vector3 _from, _to, _vrJumpStop;
        bool _jumpUsesVrStop;
        float _floorY;
        Vector3 _visualRest;
        float _compression;
        int _shake;
        MonsterGrabPoint _faceGrip;
        HandController _faceHand;
        Vector3 _gripStart, _handStart;
        bool _rebasePull;
        readonly Renderer[] _faceMarkers = new Renderer[2];
        static readonly Vector3 FaceGripOffset = new Vector3(0f, -.10f, .48f);
        static readonly Vector3 FaceGripSize = new Vector3(.46f, .22f, .16f);
        static readonly Vector3 FaceBodyCenter = new Vector3(0f, -.14f, .52f);
        static readonly string[] FacePullLabels = { "Схвачен. Потяни", "Отрыв 25%", "Отрыв 50%", "Отрыв 75%" };
        static readonly System.Collections.Generic.HashSet<Slime> FaceInteractions = new();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetFaceInteractions() => FaceInteractions.Clear();
        bool _faceDropped;
        float _facePullProgress;
        int _facePullStep = -1;
        internal static string ActiveFaceHint
        {
            get
            {
                string held = null;
                foreach (var slime in FaceInteractions)
                {
                    if (slime == null || slime.Dead || !slime.IsXR || !slime.gameObject.activeInHierarchy) continue;
                    if (slime.State == "На лице") return slime._faceHand == null
                        ? "Схвати слизня свободной рукой." : "Схвачен. Удерживай хват и оттяни руку от лица.";
                    if (slime.State == "В руке") held = "Слизень оторван. Отпусти хват, чтобы уронить его.";
                }
                return held;
            }
        }
        TextMesh _faceInstruction;
        static readonly Color FaceReady = new Color(.88f, 1f, .30f);
        static readonly Color FaceHeld = new Color(.30f, 1f, .76f);
        const float SafeHeadDistance = .30f;
        internal bool IsFaceGrip(MonsterGrabPoint point) => point == _faceGrip && State == "На лице";
        const float DetachTravel = .18f;
        float _stunnedAt = -10f;
        float _nextMovementCue;
        public const float StunTime = 2f;
        public const float MinimumSpatulaSpeed = 1.5f;
        const float JumpCueAtStart = .12f, JumpCueAtPeak = .28f;
        static readonly float HorizontalBladeDot = Mathf.Cos(45f * Mathf.Deg2Rad);

        protected override void Build()
        {
            Height = 0.4f; Radius = 0.22f;
            var b = Prim.Cube("Body", transform, new Vector3(0, 0.2f, 0), new Vector3(0.4f, 0.4f, 0.4f), new Color(0.3f, 0.9f, 0.35f));
            _col = b.GetComponent<Collider>(); _body = b.transform;
            HitZone.Add(b, this, Zone.Body);
            Prim.Cube("Core", transform, new Vector3(0, 0.2f, 0.12f), Vector3.one * 0.12f, new Color(0.1f, 0.45f, 0.15f), false);
        }

        protected override void Tick(float dt)
        {
            var beforeMove = transform.position;
            AnimateBody(dt);
            switch (State)
            {
                case "Покой":
                    NoGlow();
                    Wander(wanderSpeed, dt);
                    if (CanSeePlayer(6f)) SetState("Преследует");
                    break;
                case "Преследует":
                    NoGlow();
                    Face(ToPlayerFlat, dt);
                    if (DistToPlayer > 9f) SetState("Покой");
                    else if (DistToPlayer < 2.2f) SetState("Готовится");
                    else Move(ToPlayerFlat, chaseSpeed, dt);
                    break;
                case "Готовится":
                    Telegraph();
                    if (StateTime > jumpWindup)
                    {
                        _from = transform.position; _floorY = _from.y;
                        _jumpUsesVrStop = IsXR;
                        if (_jumpUsesVrStop)
                        {
                            // Keep the locked face target for dodging, but stop the body outside the headset.
                            var toward = Flat(_to - _from);
                            const float clearance = .75f;
                            _vrJumpStop = _from + Vector3.up * (_to.y - _from.y);
                            if (toward.sqrMagnitude > clearance * clearance)
                                _vrJumpStop += toward - toward.normalized * clearance;
                        }
                        SetState("Прыжок");
                    }
                    break;
                case "Прыжок":
                {
                    NoGlow();
                    float t = Mathf.Clamp01(StateTime / jumpDuration);
                    if (IsXR != _jumpUsesVrStop)
                    {
                        _from = transform.position;
                        SetState("Падает");
                        break;
                    }
                    var p = Vector3.Lerp(_from, _jumpUsesVrStop ? _vrJumpStop : _to, t);
                    p.y += Mathf.Sin(t * Mathf.PI) * 0.5f;
                    if ((Dungeon != null && Dungeon.BlocksPortalStep(Kind, transform.position, p)) ||
                        Rays.Blocked(transform.position, p, transform))
                    {
                        _from = transform.position;
                        SetState("Падает");
                        break;
                    }
                    transform.position = p;
                    if (t >= 1f)
                    {
                        var face = P.HeadPos - Vector3.up * .2f;
                        bool faceReachable = !IsXR ||
                            (!Rays.Blocked(transform.position, face, transform) &&
                             !Rays.Blocked(transform.position, CoverAwarePlayerTarget(), transform));
                        if ((face - _to).magnitude < .6f && faceReachable) SetState("На лице");
                        else { _from = transform.position; SetState("Падает"); }
                    }
                    break;
                }
                case "На лице":
                {
                    UpdateFacePose();
                    if (IsXR && _faceHand != null && CanDetach(out float travel))
                    {
                        LogFace("slime-detach", _faceHand, travel);
                        // Exact held pose at the state boundary; avoid a one-frame teleport.
                        transform.position = _faceHand.transform.position - Vector3.up * .15f;
                        InteractionFeedback.Emit(transform.position, _faceHand, true);
                        SetState("В руке");
                        Hints.Show("Слизень оторван. Отпусти хват.", HintPri.Danger);
                        break;
                    }

                    DamagePlayer(chokeDamagePerSecond * dt, IsXR ? "слайм душит" : "слайм душит (нажми E трижды)");
                    if (Dead || State != "На лице") return;

                    if (!IsXR)
                    {
                        if (DIn.Down(Key.E)) _shake++;
                        if ((_shake >= 3 || StateTime > 6f) && StateTime >= _nextDesktopRelease)
                        {
                            if (TryDesktopRelease(out var airborne, out var floor))
                            {
                                StartFalling(airborne);
                                _floorY = floor;
                            }
                            else
                            {
                                _nextDesktopRelease = StateTime + .20f;
                                Hints.Show("Отойди от стены, чтобы сбросить слайма", HintPri.Danger);
                            }
                        }
                    }
                    break;
                }
                case "В руке":
                    if (_faceHand == null) StartFalling(transform.position);
                    else transform.position = _faceHand.transform.position - Vector3.up * .15f;
                    break;
                case "Падает":
                {
                    var p = transform.position;
                    p.y = Mathf.MoveTowards(p.y, _floorY, 4f * dt);
                    transform.position = p;
                    if (Mathf.Abs(p.y - _floorY) < 0.01f)
                    {
                        SetState("Оглушён");
                        Hints.Show("Слайм оглушён! Разрежь лопаткой ребром сверху.", _faceDropped ? HintPri.Danger : HintPri.Window);
                        _faceDropped = false;
                    }
                    break;
                }
                case "Оглушён":
                    Window();
                    WindowTimer(StunTime - StateTime, StunTime);
                    if (StateTime > StunTime) SetState("Преследует");
                    break;
            }
            // Audio is tied to actual horizontal motion, not every frame or an animation loop.
            if ((State == "Покой" || State == "Преследует") &&
                Time.unscaledTime >= _nextMovementCue &&
                Flat(transform.position - beforeMove).sqrMagnitude > .0000005f)
            {
                _nextMovementCue = Time.unscaledTime + .78f + (Id % 4) * .11f;
                SlimeAudio.Play(SlimeAudio.Cue.Move, Center);
            }
        }

        public int Shakes => _shake;

        public override HuntStep Hunt()
        {
            switch (State)
            {
                case "На лице": return HuntStep.Of(2, 3, IsXR ? (_faceHand == null ? "Возьми метку перед лицом свободной рукой" : "Удерживай кнопку хвата и потяни руку от лица") : $"Слайм на лице! Нажми E трижды, чтобы сорвать! ({_shake}/3)", null, false, true);
                case "В руке": return HuntStep.Of(2, 3, "Отпусти грип, чтобы уронить слайма", null, false, true);
                case "Оглушён": return HuntStep.Of(3, 3, $"Оглушён! Разрежь ребром сверху. {(IsXR ? "поверни кисть" : "ПКМ")}!", _body, true);
                case "Готовится": return HuntStep.Of(2, 3, $"Сейчас прыгнет. Шагни вбок или бей лопаткой ({Lmb})", _body, DistToPlayer < 2.5f);
                case "Прыжок": case "Падает": return HuntStep.Of(2, 3, "Шагни вбок. Дождись, пока слизень окажется на полу.", null, false, true);
                default: return HuntStep.Of(2, 3, $"Оглуши слайма лопаткой ({Lmb})", _body, DistToPlayer < 2.5f);
            }
        }

        void BuildFaceGrip()
        {
            var zone = new GameObject("FaceGrip");
            zone.transform.SetParent(transform, false);
            var box = zone.AddComponent<BoxCollider>();
            box.size = FaceGripSize;
            box.isTrigger = true;
            for (int i = 0; i < _faceMarkers.Length; i++)
            {
                float side = i == 0 ? -.12f : .12f;
                var marker = Prim.Shape(PrimitiveType.Sphere, "GripMarker", zone.transform, new Vector3(side, 0, 0),
                    Vector3.one * .035f, FaceReady, false);
                _faceMarkers[i] = Prim.Hud(marker.GetComponent<Renderer>());
            }
            _faceInstruction = Prim.Text(zone.transform, Vector3.up * .055f, "", .023f, Color.white);
            _faceInstruction.GetComponent<Renderer>().sharedMaterial = Prim.HudTextMaterial;
            _faceGrip = MonsterGrabPoint.Add(zone, this, false);
            _faceGrip.GrabFilter = hand => IsXR && State == "На лице" && hand != null && hand.Held == null &&
                hand.CurrentTrackingAvailable && P.HasValidHeadPose && XRIn.HeadPose(out _, out _) &&
                Vector3.Distance(hand.transform.position, P.HeadPos) >= SafeHeadDistance;
            zone.SetActive(false);
        }

        void UpdateFacePose()
        {
            var cam = P.Cam.transform;
            if (!IsXR)
            {
                transform.position = cam.position + cam.forward * .15f - Vector3.up * .2f;
                _faceGrip.transform.SetPositionAndRotation(cam.TransformPoint(FaceGripOffset), cam.rotation);
                return;
            }
            // Body center and grip are both visible with a level head; the nearest side
            // of the jelly remains outside the headset. No extra physics or mesh copies.
            Vector3 root = cam.TransformPoint(FaceBodyCenter) - Vector3.up * (Height * .5f);
            Vector3 grip = cam.TransformPoint(FaceGripOffset);
            _facePullProgress = 0f;
            if (_faceHand != null && !_rebasePull && _faceHand.CurrentTrackingAvailable && P.HasValidHeadPose && XRIn.HeadPose(out _, out _))
            {
                _facePullProgress = Mathf.Clamp01(PullTravel() / DetachTravel);
                root = Vector3.Lerp(root, _faceHand.transform.position - Vector3.up * .15f, _facePullProgress);
                grip = Vector3.Lerp(grip, _faceHand.transform.position, _facePullProgress);
                int step = Mathf.Clamp(Mathf.FloorToInt(_facePullProgress * 4f), 0, FacePullLabels.Length - 1);
                if (step != _facePullStep) { _facePullStep = step; _faceInstruction.text = FacePullLabels[step]; }
            }
            transform.position = root;
            _faceGrip.transform.SetPositionAndRotation(grip, cam.rotation);
        }

        Vector3 HandFromHead() =>
            P.transform.InverseTransformVector(_faceHand.transform.position - P.HeadPos);

        Vector3 TrackedHand() => P.transform.InverseTransformPoint(_faceHand.transform.position);

        void BeginPull()
        {
            _gripStart = HandFromHead();
            _handStart = TrackedHand();
            _rebasePull = false;
        }

        float PullTravel()
        {
            var current = HandFromHead();
            // Increase real separation from the head, not just initial-axis projection.
            // Actual tracked controller movement is still required: head movement alone cannot peel it.
            return Mathf.Min(current.magnitude - _gripStart.magnitude,
                Vector3.Dot(TrackedHand() - _handStart, current.normalized));
        }

        bool CanDetach(out float travel)
        {
            travel = 0f;
            if (!_faceHand.CurrentTrackingAvailable || !P.HasValidHeadPose || !XRIn.HeadPose(out _, out _))
            {
                if (!_rebasePull) LogFace("slime-pull-paused", _faceHand);
                _rebasePull = true;
                return false;
            }
            if (_rebasePull)
            {
                BeginPull();
                LogFace("slime-pull-resumed", _faceHand);
                return false;
            }
            travel = PullTravel();
            return travel >= DetachTravel;
        }

        void LogFace(string action, HandController hand = null, float travel = 0f)
        {
            string side = hand == null ? "-" : hand.IsLeft ? "L" : "R";
            VrMotionDiagnostics.Record(P, action, $"hand={side} travel={travel:F3}m");
        }

        public override void OnGrab(MonsterGrabPoint point, HandController hand)
        {
            if (point != _faceGrip || State != "На лице" || !ReferenceEquals(hand.Held, point)) return;
            _faceHand = hand;
            BeginPull();
            LogFace("slime-grab", hand);
            UpdateGripCue(true);
            InteractionFeedback.Emit(point.transform.position, hand, true);
            Hints.Show("Слизень схвачен. Удерживай хват и потяни руку от лица.", HintPri.Danger);
        }

        public override void OnGrabRelease(MonsterGrabPoint point, HandController hand, bool pulled)
        {
            if (point != _faceGrip || hand != _faceHand) return;
            if (State == "В руке")
            {
                LogFace("slime-drop", hand);
                _faceDropped = true;
                StartFalling(hand.transform.position - Vector3.up * .15f);
                Hints.Show("Слизень сброшен. Дождись падения.", HintPri.Danger);
            }
            else if (State == "На лице")
            {
                LogFace("slime-release-early", hand, _rebasePull ? 0f : PullTravel());
                Hints.Show("Хват отпущен. Схвати метку и потяни снова.", HintPri.Danger);
            }
            _faceHand = null;
            if (_faceGrip != null && _faceGrip.gameObject.activeSelf) UpdateGripCue(false);
        }

        void UpdateGripCue(bool held)
        {
            var color = held ? FaceHeld : FaceReady;
            foreach (var marker in _faceMarkers) Prim.SetOverlayColor(marker, color);
            _facePullStep = -1;
            _facePullProgress = 0f;
            _faceInstruction.text = held ? FacePullLabels[0] : "Схвати";
        }


        // Desktop throws the slime off the face, but the old fixed 0.9 m offset
        // could put a kinematic monster through a nearby wall. Resolve only the
        // release site; keep the E count, timeout, fall rate and stun window.
        static readonly float[] DesktopReleaseYaw = { 0f, -45f, 45f, -90f, 90f, -135f, 135f, 180f };
        static readonly RaycastHit[] ReleaseGroundHits = new RaycastHit[16];
        float _nextDesktopRelease;

        bool TryDesktopRelease(out Vector3 airborne, out float floor)
        {
            airborne = default;
            floor = 0f;
            var world = Dungeon != null ? Dungeon.WorldRoot : null;
            if (world == null || P == null) return false;
            var feet = P.Feet;
            var forward = Flat(P.HeadForward).normalized;
            if (forward.sqrMagnitude < .01f) forward = Flat(P.transform.forward).normalized;
            var half = new Vector3(Radius + .015f, Mathf.Max(.05f, Height * .5f - .025f), Radius + .015f);
            var anchor = feet + Vector3.up * Mathf.Max(.08f, Height * .5f);
            var launchHeight = P.HeadPos.y;
            foreach (var yaw in DesktopReleaseYaw)
            {
                var direction = Quaternion.Euler(0f, yaw, 0f) * forward;
                var point = feet + direction * .9f;
                int count = Physics.RaycastNonAlloc(point + Vector3.up * .32f, Vector3.down,
                    ReleaseGroundHits, .64f, ~0, QueryTriggerInteraction.Ignore);
                if (count == ReleaseGroundHits.Length) continue;
                float highest = float.NegativeInfinity;
                for (int i = 0; i < count; ++i)
                {
                    var hit = ReleaseGroundHits[i];
                    if (hit.normal.y >= .7f && FloorOneReach.SolidWorld(hit.collider, world, transform))
                        highest = Mathf.Max(highest, hit.point.y);
                }
                if (float.IsNegativeInfinity(highest) || launchHeight < highest) continue;
                var landing = new Vector3(point.x, highest, point.z);
                var center = landing + Vector3.up * (Height * .5f + .012f);
                var dropCenter = new Vector3(center.x, launchHeight + Height * .5f, center.z);
                var eyeLevel = new Vector3(feet.x, dropCenter.y, feet.z);
                if (!FloorOneReach.SegmentClear(world, anchor, center, transform) ||
                    !FloorOneReach.SegmentClear(world, eyeLevel, dropCenter, transform) ||
                    !FloorOneReach.SegmentClear(world, center, dropCenter, transform) ||
                    !RuinsHandPresentation.BoxClear(world, center, half, transform.rotation) ||
                    !RuinsHandPresentation.BoxClear(world, dropCenter, half, transform.rotation))
                    continue;
                airborne = new Vector3(point.x, launchHeight, point.z);
                floor = highest;
                return true;
            }
            return false;
        }

        void StartFalling(Vector3 from)
        {
            _floorY = P.transform.position.y;
            transform.position = from;
            SetState("Падает");
        }

        void ClearFaceGrip()
        {
            FaceInteractions.Remove(this);
            _facePullProgress = 0f;
            _facePullStep = -1;
            if (_faceGrip != null)
            {
                _faceGrip.ForceDrop();
                _faceGrip.Active = false;
                _faceGrip.gameObject.SetActive(false);
            }
            _faceHand = null;
            _rebasePull = false;
        }

        public override void OnHit(HitInfo h, Zone zone)
        {
            if (State == "Прыжок" || State == "На лице" || State == "В руке" || State == "Падает")
            {
                ReportHuntHit(h, "window-closed", "Дождись, когда слайм окажется на полу");
                return;
            }
            if (h.Type == ToolType.Spatula)
            {
                if (h.Speed < MinimumSpatulaSpeed)
                {
                    ReportHuntHit(h, "too-slow", "Размахнись сильнее");
                    return;
                }
                if (!h.Down)
                {
                    ReportHuntHit(h, "wrong-direction", "Бей лопаткой сверху вниз");
                    return;
                }
                // First strike stuns the intact jelly. The second must actually cut it.
                if (State == "Оглушён" && StateTime < StunTime)
                {
                    if (Time.time - _stunnedAt <= .35f) { ReportHuntHit(h, "repeat-too-soon"); return; }
                    if (!h.Edge || Mathf.Abs(Vector3.Dot(h.BladeNormal.normalized, Vector3.up)) > .45f)
                    {
                        ReportHuntHit(h, "wrong-edge", IsXR ? "Поверни лопатку ребром и разрежь слизь сверху" : "Оглушён. ПКМ: разрез ребром сверху");
                        return;
                    }
                    ReportHuntHit(h, "jelly-released", accepted: true);
                    var outer = _savedVisual != null ? _savedVisual.Find("TranslucentGroundedSlime") : null;
                    Capture(ItemId.SlimeJelly, presentation: loot => SlimeSplitVisual.Show(outer, h.BladeNormal, loot));
                    return;
                }
                if (h.Edge)
                {
                    RuinFromHit(h, "wrong-edge", "Сначала оглуши целого слизня плоской лопаткой сверху");
                    return;
                }
                if (!h.Flat || Mathf.Abs(Vector3.Dot(h.BladeNormal.normalized, Vector3.up)) < HorizontalBladeDot)
                {
                    ReportHuntHit(h, "wrong-edge", "Сначала оглуши целого слизня плоской лопаткой сверху");
                    return;
                }
                SetState("Оглушён");
                StateTime = 0f;
                _stunnedAt = Time.time;
                ReportHuntHit(h, "slime-stunned", "Оглушён! Разрежь ребром сверху", true);
                return;
            }
            else if (h.IsHuntingTool && h.Speed >= 1f)
            {
                Hints.Show($"Для слайма нужна лопатка (левое бедро, ПК: {Tools.Key(ToolType.Spatula)})", HintPri.Error);
                RuinFromHit(h, "wrong-tool", "От слайма ничего не осталось. Его бьют только лопаткой");
            }
        }

        // как бы слайм ни покинул лицо (сорван, упал, оглушён) — его коллайдер снова включается, иначе по нему не попасть
        void AnimateBody(float dt)
        {
            if (_savedVisual == null) return;
            float shape = State switch
            {
                // Readable compression from the start; the jump timing and peak pose stay the same.
                "Готовится" => Mathf.Lerp(JumpCueAtStart, JumpCueAtPeak, StateTime / jumpWindup),
                "Прыжок" => -.22f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(StateTime / jumpDuration)),
                "Падает" => -.10f,
                "На лице" when IsXR && _faceHand != null => Mathf.Lerp(.12f, -.16f, _facePullProgress),
                "В руке" when IsXR => -.08f,
                "Оглушён" => .26f,
                "Преследует" => Mathf.Sin(DTime.Now * 13f) * .13f,
                _ => Mathf.Sin(DTime.Now * 4f) * .05f
            };
            _compression = Mathf.Lerp(_compression, shape, 1f - Mathf.Exp(-squashResponse * dt));
            _savedVisual.localScale = Vector3.Scale(_visualRest,
                new Vector3(1f + _compression * .55f, 1f - _compression, 1f + _compression * .55f));
        }

        protected override void OnStateChanged(string from, string to)
        {
            if (to == "Готовится" && P != null) _to = P.HeadPos - Vector3.up * .2f;
            if (to == "На лице")
            {
                if (_faceGrip == null) BuildFaceGrip();
                _faceDropped = false;
                _shake = 0;
                _nextDesktopRelease = 0f;
                _col.enabled = false;
                UpdateFacePose();
                _faceGrip.Active = IsXR;
                _faceGrip.gameObject.SetActive(IsXR);
                if (IsXR)
                {
                    FaceInteractions.Add(this);
                    UpdateGripCue(false);
                    LogFace("slime-attached");
                }
                Hints.Show(IsXR ? "Слайм на лице! Схвати метку свободной рукой." : "Слайм на лице! Нажми E три раза", HintPri.Danger);
            }
            else if (to == "В руке")
            {
                _faceGrip.Active = false;
                _faceGrip.gameObject.SetActive(false);
            }
            else if (from == "На лице" || from == "В руке")
            {
                ClearFaceGrip();
                if (_col != null) _col.enabled = true;
            }
            // Необязательный назначенный звук только нового префаба; старый путь/баланс не меняется.
            if (to == "Оглушён" && _stunAudio != null && _stunSound != null) _stunAudio.PlayOneShot(_stunSound, .75f);
        }

        protected override void CancelAttack()
        {
            if(_col != null)_col.enabled=true;
            if(State=="На лице" || State=="Прыжок")transform.position=new Vector3(transform.position.x,_floorY,transform.position.z);
            base.CancelAttack();
        }
        protected override void OnPlayerDied()
        {
            if (State == "На лице" || State == "В руке" || State == "Прыжок")
            {
                LogFace("slime-death-cleanup", _faceHand);
                transform.position = new Vector3(transform.position.x, _floorY, transform.position.z);
            }
            SetState("Покой");
        }

        protected override void OnCleanup() => ClearFaceGrip();
    }

    // Presentation only. Capture still creates exactly ONE real DungeonLoot.
    // Slice the existing jelly mesh along a vertical plane; no duplicate collider,
    // AI or loot. Defer grab for the short animation, then restore original state.
    internal sealed class SlimeSplitVisual : MonoBehaviour
    {
        readonly Mesh[] meshes = new Mesh[2];
        readonly Transform[] halves = new Transform[2];
        DungeonLoot loot;
        Renderer[] lootRenderers;
        Collider[] lootColliders;
        bool[] rendererStates, colliderStates;
        Rigidbody body;
        bool wasKinematic, hidden;
        float started;
        Vector3 axis;
        readonly float[] separation = new float[2];
        readonly float[] turn = new float[2];
        const float Duration = .92f;

        internal static bool Show(Transform outer, Vector3 normal, DungeonLoot reward)
        {
            if (outer == null || reward == null || !outer.TryGetComponent<MeshFilter>(out var filter) ||
                !outer.TryGetComponent<MeshRenderer>(out var source) || filter.sharedMesh == null || !filter.sharedMesh.isReadable)
                return false;
            var mesh = filter.sharedMesh;
            normal.y = 0;
            if (normal.sqrMagnitude < .01f) normal = outer.right;
            normal.y = 0;
            normal.Normalize();
            Vector3 center = outer.TransformPoint(mesh.bounds.center);
            var go = new GameObject("Slime cut presentation");
            go.transform.SetParent(reward.transform.parent, true);
            go.transform.position = center;
            var effect = go.AddComponent<SlimeSplitVisual>();
            effect.axis = normal; effect.loot = reward; effect.started = Time.time;
            try
            {
                var vertices = mesh.vertices;
                var tex = mesh.uv;
                var triangles = mesh.GetTriangles(0);
                for (int j = 0; j < vertices.Length; j++) vertices[j] = outer.TransformPoint(vertices[j]) - center;
                for (int side = 0; side < 2; side++)
                {
                    int sign = side == 0 ? -1 : 1;
                    var verts = new System.Collections.Generic.List<Vector3>();
                    var uv = new System.Collections.Generic.List<Vector2>();
                    var ids = new System.Collections.Generic.List<int>();
                    var cut = new System.Collections.Generic.List<Vector3>();
                    for (int ti = 0; ti + 2 < triangles.Length; ti += 3)
                    {
                        var poly = new System.Collections.Generic.List<(Vector3 p, Vector2 uv)>(4);
                        for (int k = 0; k < 3; k++)
                        {
                            int ia = triangles[ti+k], ib = triangles[ti+(k+1)%3];
                            var a = vertices[ia]; var b = vertices[ib];
                            var au = tex.Length == vertices.Length ? tex[ia] : Vector2.zero;
                            var bu = tex.Length == vertices.Length ? tex[ib] : Vector2.zero;
                            float da = sign * Vector3.Dot(a, normal), db = sign * Vector3.Dot(b, normal);
                            bool ina = da >= 0f, inb = db >= 0f;
                            if (ina) poly.Add((a,au));
                            if (ina != inb)
                            {
                                float t = da/(da-db); Vector3 q=Vector3.Lerp(a,b,t);
                                poly.Add((q,Vector2.Lerp(au,bu,t))); cut.Add(q);
                            }
                        }
                        for (int k = 1; k+1 < poly.Count; k++)
                            foreach(var x in new[]{poly[0],poly[k],poly[k+1]}) { ids.Add(verts.Count); verts.Add(x.p); uv.Add(x.uv); }
                    }
                    if (cut.Count >= 3)
                    {
                        Vector3 ca=Vector3.zero; foreach (var q in cut) ca+=q; ca/=cut.Count;
                        Vector3 tan=Vector3.Cross(normal,Vector3.up).normalized;
                        // Convex grounded jelly: close the cut surface, orient the face toward the gap.
                        cut.Sort((a,b)=>Mathf.Atan2(Vector3.Dot(a-ca,Vector3.up),Vector3.Dot(a-ca,tan)).CompareTo(
                            Mathf.Atan2(Vector3.Dot(b-ca,Vector3.up),Vector3.Dot(b-ca,tan))));
                        for(int k=0;k<cut.Count;k++)
                        {
                            Vector3 qa=cut[k],qb=cut[(k+1)%cut.Count];
                            if(Vector3.Dot(Vector3.Cross(qa-ca,qb-ca),-normal*sign)<0f) (qa,qb)=(qb,qa);
                            foreach(var q in new[]{ca,qa,qb}) { ids.Add(verts.Count);verts.Add(q);uv.Add(new Vector2(.5f+Vector3.Dot(q-ca,tan),.5f+q.y-ca.y)); }
                        }
                    }
                    if (verts.Count < 3) throw new System.InvalidOperationException("Empty jelly half");
                    var half = new GameObject(side == 0 ? "Jelly left half" : "Jelly right half");
                    half.transform.SetParent(go.transform, false);
                    var sliced = new Mesh { name = "Runtime jelly half", indexFormat=UnityEngine.Rendering.IndexFormat.UInt32 };
                    sliced.SetVertices(verts); sliced.SetUVs(0,uv); sliced.SetTriangles(ids,0); sliced.RecalculateNormals(); sliced.RecalculateBounds();
                    half.AddComponent<MeshFilter>().sharedMesh=sliced;
                    var renderer=half.AddComponent<MeshRenderer>();renderer.sharedMaterial=source.sharedMaterial;
                    var properties=new MaterialPropertyBlock();source.GetPropertyBlock(properties);renderer.SetPropertyBlock(properties);
                    effect.meshes[side]=sliced;effect.halves[side]=half.transform;
                }
                effect.HideReward();
                for(int side=0;side<2;side++) effect.SelectClearance(side,vertices);
                return true;
            }
            catch { go.SetActive(false); Destroy(go); return false; }
        }
        void SelectClearance(int side, Vector3[] source)
        {
            // Rays.Blocked ignores player/monster colliders; reward is hidden before this check.
            // Test actual outward-facing source vertices rather than only the origin of the mesh.
            float sign=side==0?-1f:1f;
            foreach(float distance in new[]{.12f,.09f,.055f,.025f})
            {
                float yaw=distance>=.09f?sign*7f:0f;
                Quaternion rotation=Quaternion.AngleAxis(yaw,Vector3.up);
                Vector3 shift=axis*(sign*distance);
                bool clear=true;
                foreach(var v in source)
                {
                    if(Vector3.Dot(v,axis)*sign<-.012f)continue;
                    Vector3 a=transform.position+v;
                    Vector3 b=transform.position+rotation*v+shift;
                    if(Rays.Blocked(a,b,transform)){clear=false;break;}
                }
                if(clear){separation[side]=distance;turn[side]=yaw;return;}
            }
        }
        void HideReward()
        {
            lootRenderers=loot.GetComponentsInChildren<Renderer>(true);
            lootColliders=loot.GetComponentsInChildren<Collider>(true);
            rendererStates=new bool[lootRenderers.Length];colliderStates=new bool[lootColliders.Length];
            for(int i=0;i<lootRenderers.Length;i++) {rendererStates[i]=lootRenderers[i].enabled;lootRenderers[i].enabled=false;}
            for(int i=0;i<lootColliders.Length;i++) {colliderStates[i]=lootColliders[i].enabled;lootColliders[i].enabled=false;}
            body=loot.GetComponent<Rigidbody>(); if(body!=null){wasKinematic=body.isKinematic;body.isKinematic=true;}
            loot.DeferredCapturePresentation=true;hidden=true;
        }
        void Update()
        {
            if (loot == null) { Destroy(gameObject); return; }
            float t=Mathf.Clamp01((Time.time-started)/Duration);
            // Expand the freshly cut gap, settle and contract toward the single harvest drop.
            float open=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(0f,.26f,t)) * (1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.68f,1f,t)));
            for(int i=0;i<halves.Length;i++) if(halves[i]!=null)
            {
                float sign=i==0?-1f:1f;
                Vector3 move=axis*(sign*separation[i]*open);
                if(Rays.Blocked(transform.position,transform.position+move,transform))move=Vector3.zero;
                halves[i].position=transform.position+move;
                halves[i].rotation=Quaternion.AngleAxis(turn[i]*open,Vector3.up);
                float shrink=Mathf.Lerp(1f,.12f,Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.68f,1f,t)));
                halves[i].localScale=new Vector3(shrink,shrink*(1f-.08f*open),shrink);
            }
            if(t>=1f){RestoreReward();Destroy(gameObject);}
        }
        void RestoreReward()
        {
            if(!hidden||loot==null)return;hidden=false;
            for(int i=0;i<lootRenderers.Length;i++)if(lootRenderers[i]!=null)lootRenderers[i].enabled=rendererStates[i];
            for(int i=0;i<lootColliders.Length;i++)if(lootColliders[i]!=null)lootColliders[i].enabled=colliderStates[i];
            if(body!=null)body.isKinematic=wasKinematic;
            loot.DeferredCapturePresentation=false;
        }
        void OnDestroy(){RestoreReward();foreach(var m in meshes)if(m!=null)Destroy(m);}
    }

}
