using UnityEngine;

namespace Podz
{
    /// <summary>
    /// Мимик (−3). Притворяется сундуком: крышка «дышит» раз в 6–8 с, на нём нет пыли.
    /// Медленно постучать (&lt;0.5 м/с) → раскрыт. Открыть рукой → засада (20 урона).
    /// Три удара по крышке молотком (от 2 м/с) открывают окно для захвата и вытягивания ноги.
    /// </summary>
    public class Mimic : Monster
    {
        [SerializeField] Transform _lid, _clawL, _clawR;
        [SerializeField] Transform[] _legs;
        [SerializeField] MonsterGrabPoint _leg;
        [SerializeField] Pressable _open;
        Vector3 _lidRest, _clawLRest, _clawRRest;
        const float ClawRecovery = .18f;
        float _clawRecoveryLeft;
        float _nextBreath;
        bool _breathCuePlayed;
        int _hits, _swings;
        public int Hits => _hits;
        [SerializeField, Min(.01f)] float crackTime = 3f;
        [Header("Движение (метры в секунду)")]
        [SerializeField, Min(0f)] float chaseSpeed = 1.6f;
        [SerializeField, Min(0f)] float fleeSpeed = 2.2f;
        [SerializeField, Min(.1f), Tooltip("Сколько мимик отступает после серии ударов.")] float fleeDuration = 3f;
        [Header("Атаки мимика")]
        [SerializeField, Min(.1f)] float clawWindup = .7f;
        const float VrAmbushWindup = .80f;
        float ClawWindup => IsXR ? Mathf.Max(clawWindup, .85f) : clawWindup;
        [SerializeField, Range(0f, Dmg.Max)] float clawDamage = Dmg.MimicClaws;
        [SerializeField, Range(0f, Dmg.Max)] float ambushDamage = Dmg.MimicAmbush;
        [SerializeField, Tooltip("Необязательный звук перед взмахом клешней; пусто = прежнее поведение.")] AudioClip clawCueSound;

        const float TapMinSpeed = .15f;
        const float PullDistance = .20f;
        const float FlipSeconds = .32f;
        Vector3 _flipStart;
        Quaternion _upright;
        float CrackAge => StateTime - FlipSeconds;
        protected override bool ExtraStrikeGlow => (State == "Раскрыт" || State == "Бегство") && DistToPlayer < 2.2f;
        Vector3 _fleeDir, _attackDirection;
        MonsterGrabPoint _openGrab;
        HandController _legHand;
        Vector3 _pullStart, _pullDirection;

        bool CanPullLeg => !Dead && State == "Треснул" && CrackAge >= 0f && CrackAge < crackTime;

        protected override void OnSavedModelBound()
        {
            if (_lid == null || _clawL == null || _clawR == null || _leg == null || _open == null || _legs == null || _legs.Length != 6 || _leg.Owner != this)
                throw new System.InvalidOperationException("Мимик: потеряны ссылки сохранённой модели.");
            foreach (var leg in _legs) if (leg == null) throw new System.InvalidOperationException("Мимик: потеряна нога.");
            _lidRest = _lid.localPosition; BindInteractions();
            _nextBreath = DTime.Now + Random.Range(6f, 8f); SetState("Маскировка");
        }

        protected override void Build()
        {
            Height = 0.55f; Radius = 0.4f;
            var wood = new Color(0.45f, 0.3f, 0.16f);
            var box = Prim.Cube("Box", transform, new Vector3(0, 0.22f, 0), new Vector3(0.7f, 0.44f, 0.45f), wood);
            _lid = Prim.Cube("Lid", transform, new Vector3(0, 0.5f, 0), new Vector3(0.72f, 0.12f, 0.47f), wood * 1.1f).transform;
            _lidRest = _lid.localPosition;
            Prim.Cube("Lock", transform, new Vector3(0, 0.42f, 0.235f), new Vector3(0.08f, 0.1f, 0.02f), new Color(0.8f, 0.7f, 0.2f), false);
            HitZone.Add(box, this, Zone.Body);
            HitZone.Add(_lid.gameObject, this, Zone.Lid);
            _legs = new Transform[6];
            for (int i = 0; i < 6; i++)
            {
                var p = new Vector3(i % 2 == 0 ? -0.3f : 0.3f, -0.15f, 0.15f - (i / 2) * 0.15f);
                _legs[i] = Prim.Cube("Leg" + i, transform, p, new Vector3(0.08f, 0.3f, 0.08f), new Color(0.75f, 0.55f, 0.45f), i == 0).transform;
                _legs[i].gameObject.SetActive(false);
            }
            _leg = MonsterGrabPoint.Add(_legs[0].gameObject, this, false);
            _clawL = Prim.Cube("ClawL", transform, new Vector3(-0.25f, 0.35f, 0.3f), new Vector3(0.1f, 0.08f, 0.25f), new Color(0.85f, 0.4f, 0.35f), false).transform;
            _clawR = Prim.Cube("ClawR", transform, new Vector3(0.25f, 0.35f, 0.3f), new Vector3(0.1f, 0.08f, 0.25f), new Color(0.85f, 0.4f, 0.35f), false).transform;
            _clawL.gameObject.SetActive(false); _clawR.gameObject.SetActive(false);
            _open = Pressable.Create("Открыть", transform, new Vector3(0, 0.3f, 0.26f), wood * 0.8f, Ambush, new Vector3(0.2f, 0.08f, 0.02f), 0.03f);
            BindInteractions();
            _nextBreath = DTime.Now + Random.Range(6f, 8f);
            SetState("Маскировка");
        }

        void BindInteractions()
        {
            _clawLRest = _clawL.localPosition;
            _clawRRest = _clawR.localPosition;
            _open.OnPress = Ambush;
            _leg.GrabFilter = hand => hand != null && (!IsXR || hand.Held == null) && CanPullLeg;
            if (!Application.isPlaying) return;
            _openGrab = MonsterGrabPoint.Add(_open.gameObject, this);
            _openGrab.GrabFilter = hand => hand != null && hand.Held == null && State == "Маскировка";
        }

        void Reveal(bool stand)
        {
            if (_open != null)
            {
                _openGrab?.ForceDrop();
                _openGrab = null;
                var buttonCollider = _open.GetComponent<Collider>();
                MonsterCache.Forget(buttonCollider);
                if (buttonCollider != null) buttonCollider.enabled = false;
                _open.SetInteractable(false);
                Destroy(_open.gameObject);
                _open = null;
            }
            foreach (var l in _legs) l.gameObject.SetActive(true);
            _clawL.gameObject.SetActive(true); _clawR.gameObject.SetActive(true);
            transform.position = new Vector3(transform.position.x, Room.min.y + 0.3f, transform.position.z);
            _lid.localPosition = _lidRest + new Vector3(0, 0.12f, -0.05f);
            if (stand) SetState("Раскрыт");
        }

        void Ambush()
        {
            if (State != "Маскировка") return;
            Reveal(false);
            if (IsXR)
            {
                // Use the ordinary attack state so the same lease covers the visible tell.
                SetState("Готовится");
                if (State != "Готовится") SetState("Раскрыт");
                return;
            }
            DamagePlayer(ambushDamage, "засада мимика");
            Hints.Show("Это мимик! На сундуке не было пыли…", HintPri.Danger);
            SetState("Раскрыт");
        }

        protected override bool Disguised => State == "Маскировка";

        // Offsets animate only the claw meshes, relative to their authored rest poses.
        void PoseClaws(float lift, float strike)
        {
            var delta = new Vector3(.05f * strike, .25f * lift - .05f * strike, -.1f * lift + .15f * strike);
            _clawL.localPosition = _clawLRest + delta;
            delta.x = -delta.x;
            _clawR.localPosition = _clawRRest + delta;
        }

        protected override void Tick(float dt)
        {
            if (_clawRecoveryLeft > 0f)
            {
                _clawRecoveryLeft = Mathf.Max(0f, _clawRecoveryLeft - dt);
                PoseClaws(0f, Mathf.SmoothStep(0f, 1f, _clawRecoveryLeft / ClawRecovery));
            }
            switch (State)
            {
                case "Маскировка":
                    NoGlow();
                    // «дыхание» крышки — единственная подсказка
                    if (DTime.Now > _nextBreath) _nextBreath = DTime.Now + Random.Range(6f, 8f);
                    float k = Mathf.Clamp01(1f - Mathf.Abs(DTime.Now - _nextBreath + 0.4f) / 0.4f);
                    if (k <= 0f) _breathCuePlayed = false;
                    else if (!_breathCuePlayed)
                    {
                        _breathCuePlayed = true;
                        MonsterSpatialCue.Play(Kind, MonsterSpatialCue.Event.Breath, Center);
                    }
                    _lid.localPosition = _lidRest + Vector3.up * 0.03f * k;
                    break;
                case "Раскрыт":
                    NoGlow();
                    Face(ToPlayerFlat, dt, 200f);
                    if (DistToPlayer > 6f) { SetState("Бегство"); _fleeDir = -ToPlayerFlat; break; }
                    if (DistToPlayer < 1.2f && StateTime > 0.8f && PlayerInFront(0.3f)) SetState("Замах");
                    else if (DistToPlayer >= 1.2f) Move(ToPlayerFlat, chaseSpeed, dt);
                    break;
                case "Готовится":
                    Telegraph();
                    PoseClaws(Mathf.SmoothStep(0f, 1f, StateTime / VrAmbushWindup), 0f);
                    if (StateTime >= VrAmbushWindup)
                    {
                        PoseClaws(0f, 1f);
                        _clawRecoveryLeft = ClawRecovery;
                        if (DistToPlayer < 1.4f) DamagePlayer(ambushDamage, "засада мимика");
                        if (P.Health.IsDead || Dead || State != "Готовится") break;
                        SetState("Раскрыт");
                    }
                    break;
                case "Замах":
                    Telegraph();
                    // Rise through the warning, hold the silhouette briefly, then commit to the locked direction.
                    PoseClaws(Mathf.SmoothStep(0f, 1f, StateTime / Mathf.Max(.001f, ClawWindup * .82f)), 0f);
                    if (StateTime > ClawWindup)
                    {
                        PoseClaws(0f, 1f);
                        _clawRecoveryLeft = ClawRecovery;
                        if (DistToPlayer < 1.4f && Vector3.Dot(_attackDirection, ToPlayerFlat) > 0.3f) DamagePlayer(clawDamage, "клешни мимика");
                        _swings++;
                        SetState(_swings % 3 == 0 ? "Бегство" : "Раскрыт");
                        if (State == "Бегство") _fleeDir = -ToPlayerFlat;
                    }
                    break;
                case "Бегство":
                    NoGlow();
                    Face(_fleeDir, dt, 300f);
                    if (!Move(_fleeDir, fleeSpeed, dt)) _fleeDir = Quaternion.Euler(0, Random.Range(90f, 270f), 0) * _fleeDir;
                    if (StateTime > fleeDuration) SetState("Раскрыт");
                    break;
                case "Треснул":
                    Window();
                    if (StateTime <= FlipSeconds || !_leg.Active)
                    {
                        float t = Mathf.SmoothStep(0f, 1f, StateTime / FlipSeconds);
                        var pos = _flipStart;
                        pos.y += .44f * t + .15f * Mathf.Sin(t * Mathf.PI);
                        transform.SetPositionAndRotation(pos, _upright * Quaternion.Euler(0f, 0f, 180f * t));
                        if (CrackAge >= 0f)
                        {
                            Physics.SyncTransforms();
                            _leg.Active = true;
                        }
                    }
                    WindowTimer(crackTime - Mathf.Max(0f, CrackAge), crackTime);
                    if (CanPullLeg && _leg.Held && _legHand != null &&
                        Vector3.Dot(P.transform.InverseTransformPoint(_legHand.transform.position) - _pullStart, _pullDirection) >= PullDistance)
                    { Capture(ItemId.MimicMeat); return; }
                    if (CrackAge >= crackTime)
                    {
                        SetState("Раскрыт");
                        Hints.Show("Мимик опомнился — снова 3 удара", HintPri.Error);
                    }
                    break;
            }
        }

        public override HuntStep Hunt()
        {
            switch (State)
            {
                case "Маскировка": return default; // сундук не выдаём: мимика надо распознать самому (нет пыли, «дышит»)
                case "Треснул":
                    if (!CanPullLeg) return HuntStep.Of(3, 3, "Мимик переворачивается");
                    return HuntStep.Of(3, 3, IsXR ? "Схвати открытую ногу и вытяни её к себе" : "Наведи прицел на ногу и нажми E", _legs[0], true, true);
                case "Замах": return HuntStep.Of(2, 3, $"Клешни! Шаг назад ({_hits}/3)");
                default: return HuntStep.Of(2, 3, $"Бей молотком по крышке {Lmb} — 3 раза ({_hits}/3)", _lid, DistToPlayer < 2.2f);
            }
        }

        public override void OnHit(HitInfo h, Zone zone)
        {
            if (Dead) return;
            if (State == "Маскировка")
            {
                if (h.Speed < TapMinSpeed)
                {
                    var hint = h.Type == ToolType.Hammer && zone == Zone.Lid && h.Speed > .05f
                        ? "Чуть сильнее постучи молотком по крышке" : null;
                    ReportHuntHit(h, "too-slow", hint);
                    return;
                }
                Vector3 direction = transform.InverseTransformDirection(h.Dir);
                // Крышку простукивают сверху или спереди. Боковое скольжение не является тычком.
                bool inward = Mathf.Max(-direction.y, -direction.z) > Mathf.Max(Mathf.Abs(direction.x), Mathf.Max(direction.y, direction.z));
                if (h.Type == ToolType.Hammer && zone == Zone.Lid && inward && h.Speed < .5f)
                {
                    Reveal(true);
                    ReportHuntHit(h, "mimic-revealed", "Звонко! Это мимик!", true);
                }
                else if (h.Type == ToolType.Hammer && zone == Zone.Lid)
                    ReportHuntHit(h, "incorrect-tap", "Слегка постучи молотком по крышке");
                else ReportHuntHit(h, "incorrect-tap", h.Type == ToolType.Hammer
                    ? "Постучи по крышке, не по корпусу сундука" : null);
                return;
            }
            if (State == "Треснул") { ReportHuntHit(h, "grab-window", "Хватай открытую ногу"); return; }
            if (h.Type == ToolType.Hammer)
            {
                if (h.Speed < 2f) { ReportHuntHit(h, "too-slow", "Размахнись сильнее"); return; }
                if (zone != Zone.Lid) { ReportHuntHit(h, "wrong-zone", "Бей по крышке"); return; }
                _hits++;
                ReportHuntHit(h, "mimic-hit", $"Раковина трещит {_hits}/3", true);
                if (_hits >= 3)
                {
                    SetState("Треснул");
                    Tint(0.6f);
                    Hints.Show("Мимик потерял равновесие", HintPri.Window);
                }
            }
            else if (h.Type == ToolType.Cleaver && h.Speed >= 1.5f) RuinFromHit(h, "wrong-tool", "Мясо испорчено. Панцирь мимика бьют молотком");
            else if (h.IsHuntingTool && h.Speed >= 1f) ReportHuntHit(h, "wrong-tool", "Раковину берёт только молоток");
        }

        protected override void OnStateChanged(string from, string to)
        {
            if ((from == "Замах" || from == "Готовится") && _clawRecoveryLeft <= 0f) PoseClaws(0f, 0f);
            if (to == "Готовится")
            {
                _clawRecoveryLeft = 0f;
                PoseClaws(0f, 0f);
            }
            if (to == "Треснул")
            {
                _flipStart = transform.position;
                _upright = transform.rotation;
                _leg.Active = false;
            }
            if (from == "Треснул")
            {
                transform.SetPositionAndRotation(_flipStart, _upright);
                _leg.ForceDrop();
                _leg.Active = false;
                _legHand = null;
                _hits = 0;
                Tint(1f);
            }
            if (to == "Замах")
            {
                _clawRecoveryLeft = 0f;
                PoseClaws(0f, 0f);
                _attackDirection = transform.forward;
                if (!TryPlayPrefabCue(clawCueSound, Center, .55f))
                    MonsterSpatialCue.Play(Kind, MonsterSpatialCue.Event.Warning, Center);
                Hints.Show("Мимик поднял клешни — шагни вбок или назад", HintPri.Danger);
            }
        }

        protected override void CancelAttack()
        {
            if (Disguised) { AttackGate.Release(this); return; }
            base.CancelAttack();
        }

        public override void OnGrab(MonsterGrabPoint p, HandController hand)
        {
            if (p == _openGrab && hand != null && ReferenceEquals(hand.Held, p)) { Ambush(); return; }
            if (p != _leg || hand == null || !ReferenceEquals(hand.Held, p) || !CanPullLeg) return;
            if (!IsXR) { Capture(ItemId.MimicMeat); return; }
            _legHand = hand;
            _pullStart = P.transform.InverseTransformPoint(hand.transform.position);
            // Тянем от корпуса в сторону доступной ноги. Координаты рига исключают рывок стиком.
            var outward = Flat(_leg.transform.position - Center);
            _pullDirection = P.transform.InverseTransformDirection(outward.normalized);
            Hints.Show("Держи грип и вытяни ногу от корпуса", HintPri.Window);
        }

        public override void OnGrabRelease(MonsterGrabPoint p, HandController hand, bool pulled)
        {
            if (p != _leg || hand != _legHand) return;
            _legHand = null;
            if (CanPullLeg) Hints.Show("Нога ещё на месте — схвати и вытяни её", HintPri.Action);
        }

        protected override void OnCleanup()
        {
            _openGrab?.ForceDrop(); _leg?.ForceDrop(); _legHand = null;
            _open = null; _leg = null; _legs = null; _lid = null; _clawL = null; _clawR = null;
        }
    }

    /// <summary>Настоящий сундук: пыльный, внутри монеты. Не монстр.</summary>

}
