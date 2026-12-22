using UnityEngine;

namespace Podz
{
    /// <summary>Живые доспехи (−3). Внутри моллюски — из щелей шлема блестит слизь. 3 удара молотком → на колено → сорвать шлем.</summary>
    public class LivingArmor : Monster
    {
        [SerializeField] Transform _sword;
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
        enum SwordAttack { Overhead, Sweep }
        SwordAttack _attack, _nextAttack;
        Vector3 _swordDirection;
        float _swordSide = 1f, _previousSweepYaw;
        bool _swordHit, _playedSwing;
        bool _bladePoseValid;
        BladePose _previousBlade;
        CharacterController _swordTargetBody;
        static readonly Collider[] SwordWorldOverlaps = new Collider[24];
        static readonly float[] SwordClearanceYaw = { -12f,12f,-24f,24f,-36f,36f,-52f,52f,-72f,72f,-95f,95f };
        static readonly float[] HiltRetraction = { .08f, .16f, .25f, .34f };

        struct BladePose
        {
            public Vector3 Edge, Tip, Bottom, Top;
            public float Radius;
        }

        static float SegmentDistanceSquared(Vector3 first, Vector3 last, Vector3 bottom, Vector3 top)
        {
            var a=last-first; var b=top-bottom; var offset=first-bottom;
            float aa=Vector3.Dot(a,a), bb=Vector3.Dot(b,b), ab=Vector3.Dot(a,b);
            float ar=Vector3.Dot(a,offset), br=Vector3.Dot(b,offset);
            const float epsilon=.000001f;
            float u,v;
            if(aa<=epsilon && bb<=epsilon)return offset.sqrMagnitude;
            if(aa<=epsilon){u=0f;v=Mathf.Clamp01(br/bb);}
            else if(bb<=epsilon){u=Mathf.Clamp01(-ar/aa);v=0f;}
            else
            {
                float determinant=aa*bb-ab*ab;
                u=determinant>epsilon?Mathf.Clamp01((ab*br-ar*bb)/determinant):0f;
                v=(ab*u+br)/bb;
                if(v<0f){v=0f;u=Mathf.Clamp01(-ar/aa);}
                else if(v>1f){v=1f;u=Mathf.Clamp01((ab-ar)/aa);}
            }
            return (first+a*u-bottom-b*v).sqrMagnitude;
        }

        bool SampleBlade(bool testContact)
        {
            if(_swordTargetBody==null || !_swordTargetBody.enabled){_bladePoseValid=false;return false;}
            var c=_swordTargetBody;
            float h=Mathf.Max(0f,c.height*.5f-c.radius);
            var axis=transform.TransformVector(transform.InverseTransformDirection(_sword.forward));
            // The approved mesh is attached by ModelPlaytestLink.AlignSword to this wrist axis.
            // These are the rendered edge endpoints, not the hilt or the old broad AI sector.
            var wrist=_sword.position-axis*.42f;
            var scale=c.transform.lossyScale;
            var sample=new BladePose{
                Edge=wrist+axis*(.133f*.91f), Tip=wrist+axis*(1.043f*.91f),
                Bottom=c.transform.TransformPoint(c.center-Vector3.up*h), Top=c.transform.TransformPoint(c.center+Vector3.up*h),
                Radius=c.radius*Mathf.Max(Mathf.Abs(scale.x),Mathf.Abs(scale.z))+.045f
            };
            bool hit=false;
            if(testContact)
            {
                var old=_bladePoseValid?_previousBlade:sample;
                float r=Mathf.Max(old.Radius,sample.Radius);
                for(int i=0;i<=8;i++)
                {
                    float t=i/8f;
                    var edge=Vector3.Lerp(old.Edge,sample.Edge,t);
                    var tip=edge+Vector3.Slerp(old.Tip-old.Edge,sample.Tip-sample.Edge,t);
                    if(SegmentDistanceSquared(edge,tip,Vector3.Lerp(old.Bottom,sample.Bottom,t),
                        Vector3.Lerp(old.Top,sample.Top,t))<=r*r && SwordSegmentClear(edge,tip,.045f)){hit=true;break;}
                }
            }
            _bladePoseValid=true;_previousBlade=sample;
            return hit;
        }
        const float SwingSeconds = .28f;
        const float SweepAngle = 67f;
        const float SweepReach = 1.75f;
        public const float SweepRecovery = 1.10f;
        public const float DefaultOverheadRecovery = 2.55f;
        const float HitRecovery = .72f;
        const float ChasePace = 1.45f;
        const float ChaseTurnSpeed = 190f;
        const float NoticeCone = .5735764f; // cos(55°), with the usual line-of-sight check
        const float WakeRange = 7f;
        const float PatrolNoticeRange = 9f;
        const float StrikeStartRange = 1.68f;
        public const float DefaultKneelTime = 3f;
        const float OverheadAngle = 24f;
        float WindupSeconds => ((IsXR ? Mathf.Max(attackWindup, .90f) : attackWindup) +
            (_attack == SwordAttack.Sweep ? .15f : 0f)) * .79f;
        bool HasFrontOpening => (State == "Меч застрял" && StateTime < stuckTime) ||
            (State == "Открыт после взмаха" && StateTime < SweepRecovery);
        const float KneelPoseSeconds = .28f;
        Transform _leftLeg, _rightLeg, _torsoVisual;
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
        [SerializeField, Min(.01f)] float stuckTime = DefaultOverheadRecovery;
        [SerializeField, Min(.01f)] float kneelTime = DefaultKneelTime;
        public float OverheadOpeningSeconds => stuckTime;
        public float HelmetWindowSeconds => kneelTime;

        protected override void OnSavedModelBound()
        {
            if (_sword == null || _helmet == null || _torso == null || _helm == null || _helmet.Owner != this)
                throw new System.InvalidOperationException("Доспехи: потеряны ссылки сохранённой модели.");
            BindHunt();
            SetState("Спит");
        }

        protected override void Build()
        {
            Height = 1.9f; Radius = 0.4f;
            BuildArmorShape(transform, true, this, out _sword, out _helmet);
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
            _torsoVisual = _torso != null ? _torso.Find("TorsoReferenceVisual") : null;
            _helmetRest = Rest(_helm);
            _shieldRest = Rest(_shield != null ? _shield.transform : null);
            _kneelSwordRest = Rest(_sword);
            // Signed relative to the armour itself (positive = its right hand).
            _swordSide = transform.InverseTransformPoint(_sword.position).x < 0f ? -1f : 1f;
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
                    if (NoticePlayer(WakeRange)) AdvanceOnPlayer(dt);
                    break;
                case "Патруль":
                    NoGlow();
                    if (NoticePlayer(PatrolNoticeRange)) AdvanceOnPlayer(dt);
                    else Wander(patrolSpeed, dt);
                    break;
                case "Наступает":
                    NoGlow();
                    if (DistToPlayer > 12f) SetState("Патруль");
                    else AdvanceOnPlayer(dt);
                    break;
                case "Замах":
                    TickSwordAttack();
                    break;
                case "Меч застрял":
                    Window();
                    WindowTimer(stuckTime - StateTime, stuckTime);
                    if (StateTime >= stuckTime) SetState("Наступает");
                    break;
                case "Открыт после взмаха":
                    Window();
                    WindowTimer(SweepRecovery - StateTime, SweepRecovery);
                    PoseSwordStrike(1f, 1f - Mathf.SmoothStep(0f, 1f, StateTime / SweepRecovery));
                    if (StateTime >= SweepRecovery) SetState("Наступает");
                    break;
                case "Пауза":
                    NoGlow();
                    PoseSwordStrike(1f, 1f - Mathf.SmoothStep(0f, 1f, StateTime / .45f));
                    if (StateTime >= HitRecovery) SetState("Наступает");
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
            if (State == "Спит" || State == "Патруль" || State == "Наступает")
                SetSafeSwordPose(_kneelSwordRest.position, _kneelSwordRest.rotation);
            else if (State == "На колене")
                SetSafeSwordPose(_sword.localPosition, _sword.localRotation);
        }

        bool NoticePlayer(float distance)
        {
            if (!PlayerInFront(NoticeCone) || !CanSeePlayer(distance)) return false;
            SetState("Наступает");
            return true;
        }

        void AdvanceOnPlayer(float dt)
        {
            Vector3 direction = ToPlayerFlat;
            Face(direction, dt, ChaseTurnSpeed);
            float facing = Vector3.Dot(transform.forward, direction);
            if (DistToPlayer < StrikeStartRange && facing > .3f)
            {
                if (CanSeePlayer(StrikeStartRange)) SetState("Замах");
                return;
            }

            // Rotate the shield into the approach, not a full-speed sideways slide.
            // Retain the normal collision-aware Move, with no lunge inside sword distance.
            if (DistToPlayer < StrikeStartRange || facing <= .3f) return;
            float approach = Mathf.Lerp(.65f, 1f, Mathf.InverseLerp(.3f, .8f, facing));
            Move(direction, chaseSpeed * ChasePace * approach, dt);
        }

        void SetSafeSwordPose(Vector3 position, Quaternion rotation)
        {
            ResolveSwordAgainstArchitecture(ref position, ref rotation, new Vector3(0f, 0f, -.42f));
            _sword.SetLocalPositionAndRotation(position, rotation);
        }

        void PoseSwordWindup(float t) => PoseSwordStrike(0f, t);

        void PoseSwordStrike(float t, float weight)
        {
            if (_attack == SwordAttack.Overhead)
            {
                PoseAttackJoint(_torso, _torsoRest, Vector3.zero, new Vector3(Mathf.Lerp(-17f, 16f, t), 0f, 0f), weight);
                PoseAttackJoint(_helm, _helmetRest, Vector3.zero, new Vector3(Mathf.Lerp(-7f, 12f, t), 0f, 0f), weight);
                PoseSwordJoint(Vector3.Lerp(new Vector3(0f, .43f, -.01f), new Vector3(0f, .12f, .07f), t),
                    new Vector3(Mathf.Lerp(-84f, 65f, t), 0f, 0f), weight);
            }
            else
            {
                float yaw = Mathf.Lerp(SweepAngle, -SweepAngle, t) * _swordSide;
                PoseAttackJoint(_torso, _torsoRest, Vector3.zero,
                    new Vector3(0f, Mathf.Lerp(31f, -39f, t) * _swordSide, 0f), weight);
                PoseAttackJoint(_helm, _helmetRest, Vector3.zero,
                    new Vector3(0f, Mathf.Lerp(13f, -11f, t) * _swordSide, 0f), weight);
                PoseSwordJoint(Vector3.Lerp(new Vector3(_swordSide * .02f, .12f, -.02f),
                    new Vector3(-_swordSide * .06f, .15f, .03f), t), new Vector3(0f, yaw, 0f), weight);
            }
        }

        void PoseSwordJoint(Vector3 offset, Vector3 euler, float t)
        {
            var grip = new Vector3(0f, 0f, -.42f);
            var gripRest = _kneelSwordRest.position + _kneelSwordRest.rotation * grip;
            // Wrist at the end of the authored ArticulatedArm. Follow the torso twist instead of
            // lifting the entire hilt away from the hand. The procedural fallback uses its rest grip.
            var wrist = _torsoVisual != null
                ? transform.InverseTransformPoint(_torsoVisual.TransformPoint(new Vector3(_swordSide * .40f, -.16f, .30f)))
                : gripRest;
            var rot = Quaternion.Euler(euler * t) * _kneelSwordRest.rotation;
            var center = Vector3.Lerp(gripRest, wrist + offset, t) - rot * grip;
            // The authored pose still drives the real blade and the model. Reorient only when a
            // solid obstacle prevents that pose; no shortening, damage or timing adjustment.
            ResolveSwordAgainstArchitecture(ref center, ref rot, grip);
            _sword.SetLocalPositionAndRotation(center, rot);
        }

        bool SwordSegmentClear(Vector3 from, Vector3 to, float padding)
        {
            var world = Dungeon != null ? Dungeon.WorldRoot : null;
            if (world == null) return true;
            // The swept rays used during the first trial can miss a pose already overlapping
            // the wall. Test the entire world-space blade volume, not just its advance ray.
            int n = Physics.OverlapCapsuleNonAlloc(from, to, padding, SwordWorldOverlaps,
                ~0, QueryTriggerInteraction.Ignore);
            if (n == SwordWorldOverlaps.Length) return false;
            for (int i = 0; i < n; ++i)
            {
                var collider = SwordWorldOverlaps[i];
                if (!FloorOneReach.SolidWorld(collider, world, transform)) continue;
                // The authored overhead recovery intentionally plants its point in the floor.
                if (collider.bounds.max.y < transform.position.y + .11f) continue;
                return false;
            }
            return true;
        }

        void ResolveSwordAgainstArchitecture(ref Vector3 center, ref Quaternion rotation, Vector3 grip)
        {
            if (Dungeon == null || Dungeon.WorldRoot == null) return;
            var pivot = center + rotation * grip;
            bool Clear(Quaternion q)
            {
                var dir = q * Vector3.forward;
                var from = transform.TransformPoint(pivot - dir * .09f);
                var to = transform.TransformPoint(pivot + dir * (1.043f * .91f));
                var hilt = transform.TransformPoint(pivot + dir * .10f);
                return SwordSegmentClear(from, to, .092f) && SwordSegmentClear(from, hilt, .17f);
            }
            if (Clear(rotation)) return;
            foreach (var yaw in SwordClearanceYaw)
            {
                var candidate = Quaternion.AngleAxis(yaw, Vector3.up) * rotation;
                if (!Clear(candidate)) continue;
                rotation = candidate;
                center = pivot - rotation * grip;
                return;
            }
            // The hand can itself be too close to a wall; rotating a wide hilt about
            // that locked pivot cannot clear it. Bring the held sword and wrist inward
            // together. The model's arm solver follows this same gameplay anchor.
            var raised = Quaternion.LookRotation(Vector3.up, Vector3.forward);
            var unblockedPivot = pivot;
            var inward = new Vector3(-pivot.x, 0, -pivot.z).normalized;
            foreach (var shift in HiltRetraction)
            {
                pivot = unblockedPivot + inward * shift;
                if (Clear(rotation))
                {
                    center = pivot - rotation * grip;
                    return;
                }
                foreach (var yaw in SwordClearanceYaw)
                {
                    var candidate = Quaternion.AngleAxis(yaw, Vector3.up) * rotation;
                    if (!Clear(candidate)) continue;
                    rotation = candidate;
                    center = pivot - rotation * grip;
                    return;
                }
                if (!Clear(raised)) continue;
                rotation = raised;
                center = pivot - rotation * grip;
                return;
            }
        }

        // These offsets are in the armour root's axes, not the imported mesh's axes.
        static void PoseAttackJoint(Transform joint, Pose rest, Vector3 offset, Vector3 euler, float t)
        {
            if (joint == null) return;
            joint.SetLocalPositionAndRotation(rest.position + offset * t, Quaternion.Euler(euler * t) * rest.rotation);
        }

        void ResetSwordPose()
        {
            SetSafeSwordPose(_kneelSwordRest.position, _kneelSwordRest.rotation);
            PosePart(_torso, _torsoRest, Vector3.zero, Vector3.zero, 0f);
            PosePart(_helm, _helmetRest, Vector3.zero, Vector3.zero, 0f);
        }

        string SwordTell => _attack == SwordAttack.Overhead
            ? "Меч над шлемом — удар сверху! Шагни вбок."
            : "Меч у бедра — боковой взмах! Отойди назад.";

        void TickSwordAttack()
        {
            if (StateTime < WindupSeconds)
            {
                Telegraph();
                PoseSwordWindup(Mathf.SmoothStep(0f, 1f, StateTime / (WindupSeconds * .72f)));
                if(_swordTargetBody==null && P!=null && GetComponent<global::ModelPlaytestLink>()!=null)
                    _swordTargetBody=P.GetComponentInChildren<CharacterController>();
                SampleBlade(false);
                return;
            }
            if (!_playedSwing)
            {
                _playedSwing = true;
                if (_swordCue != null) _swordCue.enabled = false;
                Sfx.Play(SfxId.Whoosh, _sword.position, .34f);
            }
            float t = Mathf.Clamp01((StateTime - WindupSeconds) / SwingSeconds);
            PoseSwordStrike(t, 1f);
            float yaw = Mathf.Lerp(SweepAngle, -SweepAngle, t) * _swordSide;
            bool bladeContact=SampleBlade(true);
            if (!_swordHit)
            {
                float playerYaw = Vector3.SignedAngle(_swordDirection, ToPlayerFlat, Vector3.up);
                float lo = Mathf.Min(_previousSweepYaw, yaw) - 13f;
                float hi = Mathf.Max(_previousSweepYaw, yaw) + 13f;
                // A vertical blow threatens a narrow lane; the horizontal hit follows the moving blade.
                bool aligned = _attack == SwordAttack.Overhead
                    ? t >= .48f && Mathf.Abs(playerYaw) <= OverheadAngle
                    : playerYaw >= -SweepAngle && playerYaw <= SweepAngle && playerYaw >= lo && playerYaw <= hi;
                if ((_swordTargetBody!=null?bladeContact:aligned) && CanSeePlayer(_attack == SwordAttack.Overhead ? 2f : SweepReach))
                {
                    _swordHit = true;
                    DamagePlayer(swordDamage, "меч доспеха");
                }
            }
            _previousSweepYaw = yaw;
            if (t < 1f) return;
            if (_swordHit) SetState("Пауза");
            else if (_attack == SwordAttack.Overhead)
            {
                SetState("Меч застрял");
                Hints.Show($"Удар сверху мимо — бей по броне {stuckTime:0.##} с, минуя щит!", HintPri.Window);
            }
            else
            {
                SetState("Открыт после взмаха");
                Hints.Show($"Боковой взмах мимо — бей по открытой броне {SweepRecovery:0.##} с!", HintPri.Window);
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
                case "Меч застрял": return HuntStep.Of(3, 4, $"Удар сверху мимо — окно {stuckTime:0.##} с. Бей по броне — {Lmb} ({_hits}/3)", _torso, true);
                case "Открыт после взмаха": return HuntStep.Of(3, 4, $"Боковой взмах мимо — окно {SweepRecovery:0.##} с. Бей по броне — {Lmb} ({_hits}/3)", _torso, true);
                case "Замах": return HuntStep.Of(2, 4, SwordTell);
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
                bool exposed = HasFrontOpening;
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
            if (from == "Меч застрял" || from == "Открыт после взмаха" || from == "Пауза" ||
                (from == "Замах" && to != "Меч застрял" && to != "Открыт после взмаха" && to != "Пауза"))
                ResetSwordPose();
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
                _attack = _nextAttack;
                _nextAttack = _attack == SwordAttack.Overhead ? SwordAttack.Sweep : SwordAttack.Overhead;
                _swordDirection = transform.forward;
                _previousSweepYaw = SweepAngle * _swordSide;
                _swordHit = _playedSwing = false;
                // The first telegraph frame is rendered before TickSwordAttack.
                PoseSwordWindup(0f);
                var color = _attack == SwordAttack.Overhead ? new Color(1f, .45f, .14f) : new Color(.26f, .8f, 1f);
                if (_swordCue == null)
                {
                    _swordCue = Prim.Sphere("SwordWindupCue", _sword, Vector3.zero, Vector3.one, color).GetComponent<Renderer>();
                    var local = _sword.lossyScale;
                    _swordCue.transform.localScale = new Vector3(.13f / local.x, .13f / local.y, .13f / local.z);
                }
                Prim.SetColor(_swordCue, color, color * .8f);
                _swordCue.enabled = true;
                if (!TryPlayPrefabCue(swordCueSound, _sword.position, .35f))
                    MonsterSpatialCue.Play(Kind, MonsterSpatialCue.Event.Warning, _sword.position);
                Hints.Show(SwordTell, HintPri.Danger);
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
