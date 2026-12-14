using UnityEngine;

namespace Podz
{
    /// <summary>Живые доспехи (−3). Внутри моллюски — из щелей шлема блестит слизь. 3 удара молотком → на колено → сорвать шлем.</summary>
    public class LivingArmor : Monster
    {
        [SerializeField] Transform _sword;
        Vector3 _swordRest;
        [SerializeField] MonsterGrabPoint _helmet;
        int _hits;
        HandController _helmetHand;
        float _helmetGripHeight;
        float _lastHammerHit = float.NegativeInfinity;
        const float HelmetLift = .20f;
        const float SideBand = .05f;
        Collider _shield;
        Renderer _helmetCue, _swordCue;
        Pose _seatedHelmet;
        float HelmetRise => _helmetHand == null ? 0f : Mathf.Max(0, GripHeight(_helmetHand) - _helmetGripHeight);
        Vector3 _swordDirection;
        const float KneelPoseSeconds = .28f;
        Transform _leftLeg, _rightLeg;
        Pose _torsoRest, _helmetRest, _shieldRest, _leftRest, _rightRest, _kneelSwordRest;
        float KneelAge => StateTime - KneelPoseSeconds;
        protected override bool ExtraStrikeGlow => State != "Замах" && PlayerBehind;
        [SerializeField] Transform _torso, _helm;
        public int Hits => _hits;
        [Header("Движение (метры в секунду)")]
        [SerializeField, Min(0f)] float patrolSpeed = .5f;
        [SerializeField, Min(0f)] float chaseSpeed = 1f;
        [Header("Взмах мечом")]
        [SerializeField, Min(.1f)] float attackWindup = .8f;
        [SerializeField, Range(0f, Dmg.Max)] float swordDamage = Dmg.ArmorSword;
        [SerializeField, Tooltip("Замена звука предупреждения перед замахом; пусто = прежний звук.")] AudioClip swordCueSound;
        [Header("Окна охоты")]
        [SerializeField, Min(.01f)] float stuckTime = 3f;
        [SerializeField, Min(.01f)] float kneelTime = 3f;

        protected override void OnSavedModelBound()
        {
            if (_sword == null || _helmet == null || _torso == null || _helm == null || _helmet.Owner != this)
                throw new System.InvalidOperationException("Доспехи: потеряны ссылки сохранённой модели.");
            _swordRest = _sword.localPosition;
            BindHunt();
            SetState("Спит");
        }

        protected override void Build()
        {
            Height = 1.9f; Radius = 0.4f;
            BuildArmorShape(transform, true, this, out _sword, out _helmet);
            _swordRest = _sword.localPosition;
            _torso = transform.Find("Torso"); _helm = transform.Find("Helmet");
            BindHunt();
            SetState("Спит");
        }

        /// <summary>Общая геометрия для живых и ложных доспехов. Ложные — без слизи.</summary>
        public static void BuildArmorShape(Transform t, bool alive, LivingArmor owner, out Transform sword, out MonsterGrabPoint helmet)
        {
            var steel = new Color(0.5f, 0.52f, 0.55f);
            var torso = Prim.Cube("Torso", t, new Vector3(0, 0.95f, 0), new Vector3(0.6f, 1.1f, 0.4f), steel);
            var helm = Prim.Cube("Helmet", t, new Vector3(0, 1.7f, 0), new Vector3(0.34f, 0.34f, 0.34f), steel * 0.9f);
            var shield = Prim.Cube("Shield", t, new Vector3(-0.38f, 1.0f, 0.28f), new Vector3(0.08f, 0.7f, 0.5f), new Color(0.4f, 0.3f, 0.2f));
            sword = Prim.Cube("Sword", t, new Vector3(0.4f, 1.0f, 0.35f), new Vector3(0.06f, 0.06f, 0.9f), new Color(0.8f, 0.8f, 0.85f), false).transform;
            Prim.Cube("LegL", t, new Vector3(-0.15f, 0.2f, 0), new Vector3(0.18f, 0.4f, 0.2f), steel * 0.8f, false);
            Prim.Cube("LegR", t, new Vector3(0.15f, 0.2f, 0), new Vector3(0.18f, 0.4f, 0.2f), steel * 0.8f, false);
            helmet = null;
            if (alive)
            {
                var slime = Prim.Cube("SlimeGlint", t, new Vector3(0, 1.72f, 0.18f), new Vector3(0.22f, 0.05f, 0.02f), new Color(0.3f, 1f, 0.4f), false);
                Prim.SetEmission(slime.GetComponent<Renderer>(), new Color(0.3f, 1f, 0.4f) * 1.5f);
                HitZone.Add(torso, owner, Zone.Body);
                HitZone.Add(helm, owner, Zone.Head);
                HitZone.Add(shield, owner, Zone.Shield);
                helmet = MonsterGrabPoint.Add(helm, owner, false);
            }
        }

        void BindHunt()
        {
            foreach (var zone in GetComponentsInChildren<HitZone>(true))
            {
                if (zone.Zone != Zone.Shield) continue;
                _shield = zone.GetComponent<Collider>();
                break;
            }
            _leftLeg = transform.Find("LegL");
            _rightLeg = transform.Find("LegR");
            _torsoRest = Rest(_torso);
            _helmetRest = Rest(_helm);
            _shieldRest = Rest(_shield != null ? _shield.transform : null);
            _kneelSwordRest = Rest(_sword);
            _leftRest = Rest(_leftLeg);
            _rightRest = Rest(_rightLeg);
            _helmet.GrabFilter = hand => hand != null && (!IsXR || hand.Held == null) && CanRemoveHelmet;
        }

        static Pose Rest(Transform joint) => joint == null ? Pose.identity : new Pose(joint.localPosition, joint.localRotation);
        static void PosePart(Transform joint, Pose rest, Vector3 shift, Vector3 angles, float amount)
        {
            if (joint == null) return;
            joint.SetLocalPositionAndRotation(rest.position + shift * amount,
                rest.rotation * Quaternion.Euler(angles * amount));
        }

        void Kneel(float progress)
        {
            float t = Mathf.SmoothStep(0, 1, progress);
            PosePart(_torso, _torsoRest, new Vector3(0,-.32f,.10f), new Vector3(18,0,-8), t);
            PosePart(_helm, _helmetRest, new Vector3(0,-.36f,.22f), new Vector3(20,0,-7), t);
            PosePart(_leftLeg, _leftRest, new Vector3(0,-.08f,-.21f), new Vector3(-68,0,0), t);
            PosePart(_rightLeg, _rightRest, new Vector3(0,0,.23f), new Vector3(24,0,0), t);
            PosePart(_shield != null ? _shield.transform : null, _shieldRest, new Vector3(-.09f,-.39f,.06f), new Vector3(0,14,20), t);
            PosePart(_sword, _kneelSwordRest, new Vector3(.06f,-.50f,.10f), new Vector3(65,0,-8), t);
        }

        bool CanRemoveHelmet => !Dead && State == "На колене" && KneelAge >= 0f && KneelAge < kneelTime;
        float GripHeight(HandController hand) => P.transform.InverseTransformPoint(hand.transform.position).y;
        void ShowHelmetCue(bool held)
        {
            var color = held ? new Color(.26f, 1f, .74f) : new Color(1f, .82f, .20f);
            if (_helmetCue == null)
                _helmetCue = Prim.Sphere("HelmetGripCue", transform, Vector3.zero, Vector3.one * .08f, color).GetComponent<Renderer>();
            _helmetCue.transform.position = _helm.position + Vector3.up * .22f;
            Prim.SetColor(_helmetCue, color, color);
            _helmetCue.enabled = true;
        }

        void ShowRemovedHelmet()
        {
            var visual = new GameObject("RemovedHelmet");
            visual.transform.SetParent(Dungeon != null ? Dungeon.WorldRoot : null, false);
            visual.transform.SetPositionAndRotation(_helm.position, _helm.rotation);
            foreach (var source in _helm.GetComponentsInChildren<MeshRenderer>())
            {
                var filter = source.GetComponent<MeshFilter>();
                if (!source.enabled || source == _helmetCue || filter == null || filter.sharedMesh == null) continue;
                var part = new GameObject(source.name);
                part.transform.SetParent(visual.transform, false);
                part.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
                part.transform.localScale = source.transform.lossyScale;
                part.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                part.AddComponent<MeshRenderer>().sharedMaterials = source.sharedMaterials;
            }
            Destroy(visual, .48f);
        }

        bool ShieldBlocks(HitInfo hit)
        {
            var holder = hit.Tool != null ? hit.Tool.Holder : null;
            if (holder == null || _shield == null) return false;
            var path = hit.Point - holder.transform.position;
            return path.sqrMagnitude > .0001f &&
                _shield.Raycast(new Ray(holder.transform.position, path.normalized), out _, path.magnitude);
        }

        protected override void Tick(float dt)
        {
            switch (State)
            {
                case "Спит":
                    NoGlow();
                    if (PlayerInFront(0.7071f) && CanSeePlayer(6f)) SetState("Наступает");
                    break;
                case "Патруль":
                    NoGlow();
                    Wander(patrolSpeed, dt);
                    if (PlayerInFront(0.7071f) && CanSeePlayer(8f)) SetState("Наступает");
                    break;
                case "Наступает":
                    NoGlow();
                    Face(ToPlayerFlat, dt, 120f);
                    if (DistToPlayer > 12f) SetState("Патруль");
                    else if (DistToPlayer < 1.9f && PlayerInFront(0.3f)) SetState("Замах");
                    else Move(ToPlayerFlat, chaseSpeed, dt);
                    break;
                case "Замах":
                    Telegraph();
                    float windup = Mathf.SmoothStep(0f, 1f, StateTime / attackWindup);
                    _sword.localPosition = _swordRest + new Vector3(0, .6f, -.2f) * windup;
                    if (StateTime > attackWindup)
                    {
                        _sword.localPosition = _swordRest + new Vector3(0, -0.55f, 0.3f);
                        if (DistToPlayer < 2.0f && Vector3.Dot(_swordDirection, ToPlayerFlat) > 0.3f) { DamagePlayer(swordDamage, "меч доспеха"); SetState("Пауза"); }
                        else { SetState("Меч застрял"); Hints.Show("Меч застрял — бей молотком по броне, минуя щит!", HintPri.Window); }
                    }
                    break;
                case "Меч застрял":
                    Window();
                    WindowTimer(stuckTime - StateTime, stuckTime);
                    if (StateTime > stuckTime) { _sword.localPosition = _swordRest; SetState("Наступает"); }
                    break;
                case "Пауза":
                    NoGlow();
                    _sword.localPosition = _swordRest;
                    if (StateTime > 1f) SetState("Наступает");
                    break;
                case "На колене":
                    Window();
                    if (StateTime <= KneelPoseSeconds || !_helmet.Active)
                    {
                        Kneel(Mathf.Clamp01(StateTime / KneelPoseSeconds));
                        if (KneelAge >= 0f)
                        {
                            Physics.SyncTransforms();
                            _helmet.Active = true;
                            _seatedHelmet = Rest(_helm);
                            ShowHelmetCue(false);
                            Hints.Show(IsXR ? "Схвати шлем · Grip, затем подними руку" : "Сними шлем · E", HintPri.Window);
                        }
                    }
                    WindowTimer(kneelTime - Mathf.Max(0f, KneelAge), kneelTime);
                    if (CanRemoveHelmet && _helmet.Held && _helmetHand != null)
                    {
                        float rise = Mathf.Min(HelmetLift, HelmetRise);
                        _helm.localPosition = _seatedHelmet.position + transform.InverseTransformVector(P.transform.up * rise);
                        ShowHelmetCue(true);
                        if (rise >= HelmetLift)
                        {
                            ShowRemovedHelmet();
                            Capture(ItemId.ShellfishMeat);
                            return;
                        }
                    }
                    if (KneelAge >= kneelTime)
                    {
                        SetState("Наступает");
                    }
                    break;
            }
        }

        bool PlayerBehind => P != null && DistToPlayer < 2.6f && transform.InverseTransformPoint(P.Feet).z < -0.15f;

        public override HuntStep Hunt()
        {
            switch (State)
            {
                case "На колене":
                    if (!CanRemoveHelmet) return HuntStep.Of(4, 4, "Доспех опускается на колено");
                    return HuntStep.Of(4, 4, IsXR ? "Схвати шлем свободной рукой и подними на 20 см" : "На колене! Нажми E на шлеме", _helm, true, true);
                case "Меч застрял": return HuntStep.Of(3, 4, $"Меч застрял! Бей по открытой броне, минуя щит — {Lmb} ({_hits}/3)", _torso, true);
                case "Замах": return HuntStep.Of(2, 4, "Замах мечом! Шаг назад или вбок — меч застрянет в полу");
            }
            if (PlayerBehind) return HuntStep.Of(3, 4, $"Ты за спиной — бей молотком {Lmb} ({_hits}/3)", _torso, true);
            return HuntStep.Of(2, 4, $"Зайди со спины — или дождись удара мечом и увернись ({_hits}/3)");
        }

        public override void OnHit(HitInfo h, Zone zone)
        {
            if (h.Type == ToolType.Hammer)
            {
                if (Dead) return;
                if (State == "На колене") { ReportHuntHit(h, "grab-window", "Хватай шлем, пока доспех на колене"); return; }
                if (h.Speed < 2f) { ReportHuntHit(h, "too-slow", "Размахнись сильнее"); return; }
                if (zone == Zone.Shield || ShieldBlocks(h))
                { ReportHuntHit(h, "shield-blocked", "Щит отбил удар — бей по броне"); return; }
                float z = transform.InverseTransformPoint(h.Point).z;
                bool exposed = State == "Меч застрял" && StateTime < stuckTime;
                if (z >= -SideBand && !exposed)
                {
                    ReportHuntHit(h, "front-protected", z > SideBand ? "Спереди доспех закрыт — зайди за спину" :
                        "Дождись промаха меча или зайди за спину");
                    return;
                }
                // One swing can meet both the helmet and the torso; count it once.
                if (Time.time - _lastHammerHit < .25f) return;
                _lastHammerHit = Time.time;
                _hits++;
                ReportHuntHit(h, "armor-hit", $"Удар молотком {_hits}/3", true);
                if (State == "Спит" || State == "Патруль") SetState("Наступает");
                if (_hits >= 3)
                {
                    SetState("На колене");
                    Hints.Show("Доспех потерял равновесие", HintPri.Window);
                }
            }
            else if (h.IsHuntingTool && h.Speed >= 1f)
            {
                if (h.Tool != null) h.Tool.Break(10f);
                ReportHuntHit(h, "wrong-tool", "Броню пробивает только молоток");
            }
        }

        protected override void OnStateChanged(string from, string to)
        {
            if (from == "Меч застрял" || (from == "Замах" && to != "Меч застрял" && to != "Пауза"))
                _sword.localPosition = _swordRest;
            if (from == "На колене")
            {
                _helmet.ForceDrop();
                _helmet.Active = false;
                if (_helmetCue != null) _helmetCue.enabled = false;
                _helmetHand = null;
                _hits = 0;
                Kneel(0f);
            }
            if (to == "На колене")
            {
                Kneel(0f);
                _helmet.Active = false;
            }
            if (to == "Замах")
            {
                _swordDirection = transform.forward;
                var color = new Color(1f, .37f, .14f);
                if (_swordCue == null)
                {
                    _swordCue = Prim.Sphere("SwordWindupCue", _sword, Vector3.zero, Vector3.one, color).GetComponent<Renderer>();
                    var local = _sword.lossyScale;
                    _swordCue.transform.localScale = new Vector3(.13f / local.x, .13f / local.y, .13f / local.z);
                    Prim.SetEmission(_swordCue, color * .8f);
                }
                _swordCue.enabled = true;
                if (!TryPlayPrefabCue(swordCueSound, _sword.position, .35f))
                    Sfx.Play(SfxId.Warn, _sword.position, .35f);
                Hints.Show("Замах мечом — шагни вбок или назад", HintPri.Danger);
            }
            else if (_swordCue != null) _swordCue.enabled = false;
        }

        public override void OnGrab(MonsterGrabPoint p, HandController hand)
        {
            if (p != _helmet || hand == null || !ReferenceEquals(hand.Held, p) || !CanRemoveHelmet) return;
            if (!IsXR) { Capture(ItemId.ShellfishMeat); return; }
            _helmetHand = hand;
            _helmetGripHeight = GripHeight(hand);
            ShowHelmetCue(true);
            Hints.Show("Держи грип и подними руку на 20 см", HintPri.Window);
        }

        public override void OnGrabRelease(MonsterGrabPoint p, HandController hand, bool pulled)
        {
            if (p != _helmet || hand != _helmetHand) return;
            _helmetHand = null;
            if (CanRemoveHelmet)
            {
                _helm.SetLocalPositionAndRotation(_seatedHelmet.position, _seatedHelmet.rotation);
                ShowHelmetCue(false);
                Hints.Show("Шлем ещё на месте — схвати и подними его", HintPri.Action);
            }
        }

        protected override void OnCleanup()
        {
            _helmet?.ForceDrop();
            _helmetHand = null;
        }
    }
}
