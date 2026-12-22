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
        static readonly Vector3 FaceGripOffset = new Vector3(0f, -.17f, .37f);
        static readonly Vector3 FaceGripSize = new Vector3(.36f, .14f, .10f);
        TextMesh _faceInstruction;
        static readonly Color FaceReady = new Color(.88f, 1f, .30f);
        static readonly Color FaceHeld = new Color(.30f, 1f, .76f);
        const float SafeHeadDistance = .30f;
        internal bool IsFaceGrip(MonsterGrabPoint point) => point == _faceGrip && State == "На лице";
        const float DetachTravel = .18f;
        float _stunnedAt = -10f;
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
                        SetState("В руке");
                        Hints.Show("Слайм оторван. Отпусти Grip, чтобы уронить его", HintPri.Window);
                        break;
                    }

                    DamagePlayer(chokeDamagePerSecond * dt, IsXR ? "слайм душит" : "слайм душит (E ×3 — сорвать)");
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
                    if (Mathf.Abs(p.y - _floorY) < 0.01f) { SetState("Оглушён"); Hints.Show("Слайм оглушён — бей лопаткой плашмя сверху!", HintPri.Window); }
                    break;
                }
                case "Оглушён":
                    Window();
                    WindowTimer(StunTime - StateTime, StunTime);
                    if (StateTime > StunTime) SetState("Преследует");
                    break;
            }
        }

        public int Shakes => _shake;

        public override HuntStep Hunt()
        {
            switch (State)
            {
                case "На лице": return HuntStep.Of(2, 3, IsXR ? (_faceHand == null ? "Возьми метку перед лицом свободной рукой" : "Удерживай грип и потяни руку от лица") : $"Слайм на лице! ЖМИ E 3 раза — сорви! ({_shake}/3)", null, false, true);
                case "В руке": return HuntStep.Of(2, 3, "Отпусти грип, чтобы уронить слайма", null, false, true);
                case "Оглушён": return HuntStep.Of(3, 3, $"Оглушён! Повтори удар плашмя сверху — {Lmb}!", _body, true);
                case "Готовится": case "Прыжок": case "Падает": return HuntStep.Of(2, 3, $"Сейчас прыгнет — шагни вбок или бей лопаткой ({Lmb})", _body, DistToPlayer < 2.5f);
                default: return HuntStep.Of(2, 3, $"Ударь слайма лопаткой — {Lmb} (оглушишь)", _body, DistToPlayer < 2.5f);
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
                Vector3.Distance(hand.transform.position, P.HeadPos) >= SafeHeadDistance;
            zone.SetActive(false);
        }

        void UpdateFacePose()
        {
            var cam = P.Cam.transform;
            transform.position = IsXR ? cam.TransformPoint(new Vector3(0f, -.53f, .36f)) : cam.position + cam.forward * .15f - Vector3.up * .2f;
            _faceGrip.transform.SetPositionAndRotation(cam.TransformPoint(FaceGripOffset), cam.rotation);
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
            var direction = _gripStart.normalized;
            return Mathf.Min(Vector3.Dot(HandFromHead() - _gripStart, direction),
                Vector3.Dot(TrackedHand() - _handStart, direction));
        }

        bool CanDetach(out float travel)
        {
            travel = 0f;
            if (!_faceHand.TrackingAvailable || !P.HasValidHeadPose)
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
            Hints.Show("Держи грип и оттяни руку от лица", HintPri.Danger);
        }

        public override void OnGrabRelease(MonsterGrabPoint point, HandController hand, bool pulled)
        {
            if (point != _faceGrip || hand != _faceHand) return;
            if (State == "В руке")
            {
                LogFace("slime-drop", hand);
                StartFalling(hand.transform.position - Vector3.up * .15f);
            }
            else if (State == "На лице")
            {
                LogFace("slime-release-early", hand, _rebasePull ? 0f : PullTravel());
                Hints.Show("Grip отпущен — схвати метку и потяни снова", HintPri.Danger);
            }
            _faceHand = null;
            if (_faceGrip != null && _faceGrip.gameObject.activeSelf) UpdateGripCue(false);
        }

        void UpdateGripCue(bool held)
        {
            var color = held ? FaceHeld : FaceReady;
            foreach (var marker in _faceMarkers) Prim.SetOverlayColor(marker, color);
            _faceInstruction.text = held ? "Grip · потяни" : "Grip";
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
                if (h.Edge)
                {
                    RuinFromHit(h, "wrong-edge", "Удар ребром разбрызгал желе. Бей лопаткой плашмя сверху");
                    return;
                }
                if (!h.Flat || Mathf.Abs(Vector3.Dot(h.BladeNormal.normalized, Vector3.up)) < HorizontalBladeDot)
                {
                    ReportHuntHit(h, "wrong-edge", "Держи лопатку плашмя");
                    return;
                }
                if (State == "Оглушён" && StateTime < StunTime)
                {
                    if (Time.time - _stunnedAt > .35f)
                    {
                        ReportHuntHit(h, "jelly-released", accepted: true);
                        Capture(ItemId.SlimeJelly);
                    }
                    else ReportHuntHit(h, "repeat-too-soon");
                    return;
                }
                SetState("Оглушён");
                StateTime = 0f;
                _stunnedAt = Time.time;
                ReportHuntHit(h, "slime-stunned", "Оглушён! Повтори удар плашмя сверху", true);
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
                _shake = 0;
                _nextDesktopRelease = 0f;
                _col.enabled = false;
                UpdateFacePose();
                _faceGrip.Active = IsXR;
                _faceGrip.gameObject.SetActive(IsXR);
                if (IsXR)
                {
                    UpdateGripCue(false);
                    LogFace("slime-attached");
                }
                Hints.Show(IsXR ? "Слайм на лице · Grip свободной рукой" : "Слайм на лице! Нажми E три раза", HintPri.Danger);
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
            if (to == "Оглушён" && _stunAudio != null && _stunSound != null) _stunAudio.PlayOneShot(_stunSound);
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
}
