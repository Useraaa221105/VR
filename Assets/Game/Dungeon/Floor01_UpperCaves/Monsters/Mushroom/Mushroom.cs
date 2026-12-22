using UnityEngine;

namespace Podz
{
    /// <summary>
    /// Ходячий гриб (−1). Куб-ножка + красная шляпка. Видит игрока → убегает зигзагом.
    /// Покой → Бегство → Устал 3 с / Загнан в угол → (сачок сверху) добыт.
    /// </summary>
    public class Mushroom : Monster
    {
        float _fleeTime, _zig, _zigSign = 1f, _blocked, _near;
        float _escapeBias; Vector3 _escapeDir; float _repath;
        float _escapeClearance = 2f, _trappedTime;
        public Vector3 EscapeDirection => _escapeDir;
        static readonly RaycastHit[] _escapeHits = new RaycastHit[32];
        [SerializeField] Transform _cap;
        [SerializeField, Tooltip("Необязательная ссылка на MeshFilter шляпки для расчёта попадания сачком. Пусто = прежний визуал или BoxCollider.")] MeshFilter captureDomeMesh;
        internal BoxCollider CaptureCap { get; private set; }
        MeshFilter _captureDome;
        Vector3[] _captureVertices;
        bool _captureShapeLoaded;
        string _lastNetTrace;
        float _nextNetTrace;
        public const float TiredTime = 3f; // пункт 12: окно «Устал» 3 с
        [SerializeField, Min(0)] float tiredTime = TiredTime;

        [Header("Движение (метры в секунду)")]
        [SerializeField, Min(0f)] float wanderSpeed = .5f;
        [SerializeField, Min(0f)] float fleeSpeed = 2.8f;
        [SerializeField, Min(0f), Tooltip("Максимальный бег маленькой сохранённой модели: ограничен реальным шагом.")]
        float compactFleeSpeed = 1f;
        [SerializeField, Min(.1f), Tooltip("Через сколько секунд гриб устаёт.")] float fleeDuration = 6f;
        [Header("Атака спорами")]
        [SerializeField, Range(0f, Dmg.Max)] float sporeDamage = Dmg.MushroomSpores;
        [SerializeField, Tooltip("Необязательный звук при выбросе спор; пусто = прежнее поведение.")] AudioClip sporeCue;
        const float SporeRange = 1f, SporeDelay = 3f, SporeWindup = .9f;
        GameObject _sporeWarning;
        Transform[] _sporeMotes;
        MushroomSporeBurst _sporeBurst;
        internal float SporeChargeVisual => _sporeWarning != null && _sporeWarning.activeInHierarchy
            ? Mathf.InverseLerp(SporeDelay - SporeWindup, SporeDelay, _near)
            : 0f;

        protected override void Build()
        {
            Height = 0.7f; Radius = 0.25f;
            _escapeBias = Random.Range(-80f,80f); _zigSign = Random.value < .5f ? -1f : 1f;
            var stem = Prim.Cube("Stem", transform, new Vector3(0, 0.2f, 0), new Vector3(0.26f, 0.4f, 0.26f), new Color(0.95f, 0.88f, 0.7f));
            var cap = Prim.Cube("Cap", transform, new Vector3(0, 0.5f, 0), new Vector3(0.6f, 0.22f, 0.6f), new Color(0.85f, 0.15f, 0.12f));
            HitZone.Add(stem, this, Zone.Body);
            HitZone.Add(cap, this, Zone.Head); _cap = cap.transform; CaptureCap = cap.GetComponent<BoxCollider>();
            Prim.Cube("Dot1", transform, new Vector3(0.15f, 0.62f, 0.1f), Vector3.one * 0.08f, Color.white, false);
            Prim.Cube("Dot2", transform, new Vector3(-0.12f, 0.62f, -0.12f), Vector3.one * 0.08f, Color.white, false);
        }

        protected override void OnSavedModelBound()
        {
            if (_cap == null || !_cap.IsChildOf(transform))
                throw new System.InvalidOperationException("Mushroom: потеряна ссылка Cap сохранённой модели.");
            CaptureCap = _cap.GetComponent<BoxCollider>();
            _escapeBias = Random.Range(-80f, 80f); _zigSign = Random.value < .5f ? -1f : 1f;
            BindSavedFootGait();
        }

        MonsterAnim _stepAnimator;
        Transform _leftFoot, _rightFoot;
        Vector3 _leftFootRest, _rightFootRest, _stepLast, _stepDirection = Vector3.forward;
        Quaternion _leftFootRotation, _rightFootRotation;
        float _stepPhase, _stepWeight;
        float _compactStride = .16f;
        Vector3 _plantDirection = Vector3.forward;
        FootPlant _leftPlant, _rightPlant;
        bool CompactGait => _stepAnimator != null && Height < .35f && Mathf.Abs(transform.lossyScale.x) <= .5f;

        // Pose history is world-space: a supporting foot does not rotate or slide with the moving body.
        struct FootPlant
        {
            public bool Ready, Support;
            public Vector3 World, Anchor, SwingStart;
            public Quaternion Rotation, AnchorRotation, SwingRotation;
        }

        void BindSavedFootGait()
        {
            // The authored feet are separate non-collider visuals. Other models keep the old animation.
            if (!TryGetComponent<MonsterAnim>(out var anim) || anim.Owner != this || anim.Legs.Count != 2) return;
            var a = anim.Legs[0];
            var b = anim.Legs[1];
            if (a == null || b == null || a.parent != transform || b.parent != transform ||
                a.name != "ShortWalkingLeg" || b.name != "ShortWalkingLeg") return;
            var l = a.Find("Foot");
            var r = b.Find("Foot");
            if (l == null || r == null || !l.TryGetComponent<Renderer>(out _) ||
                !r.TryGetComponent<Renderer>(out _) || a.GetComponentInChildren<Collider>(true) != null ||
                b.GetComponentInChildren<Collider>(true) != null) return;
            _leftFoot = l; _rightFoot = r;
            _leftFootRest = l.localPosition; _rightFootRest = r.localPosition;
            _leftFootRotation = l.localRotation; _rightFootRotation = r.localRotation;
            _stepAnimator = anim;
            _stepLast = transform.position;
            anim.Legs.Clear(); // only these two bound channels; cap, warning and proxies stay in MonsterAnim
        }

        void LateUpdate()
        {
            if (_stepAnimator == null || _leftFoot == null || _rightFoot == null) return;
            Vector3 at = transform.position;
            Vector3 delta = at - _stepLast;
            _stepLast = at;
            float dt = DTime.Delta;
            if (dt <= 0f || Dead) return;

            bool animate = _stepAnimator.isActiveAndEnabled && _stepAnimator.Animate && _stepAnimator.LegSwing > 0f;
            // Do not turn a reposition/drop or a skipped render into a visible extra step.
            if (!animate || Mathf.Abs(delta.y) > .10f || delta.sqrMagnitude > .45f * .45f)
            {
                if (_stepWeight > 0f) ResetGaitFeet();
                return;
            }

            var travel = Flat(delta);
            float distance = travel.magnitude;
            bool moving = distance > dt * .045f;
            float oldWeight = _stepWeight;
            _stepWeight = Mathf.MoveTowards(oldWeight, moving ? 1f : 0f, dt * (moving ? 7f : 10f));
            if (!moving && _stepWeight == 0f)
            {
                if (oldWeight > 0f) ResetGaitFeet();
                return;
            }
            // Use world distance so shrinking the prefab does not multiply the step phase by four.
            float stride = .43f * Mathf.Sqrt(Mathf.Abs(transform.lossyScale.x));
            bool compact = CompactGait;
            if (compact)
            {
                // Compact leg hinge is only 4.6 cm above the floor. A 16–20 cm full
                // cycle with half-cycle support limits fore/aft reach to 4–5 cm.
                float speed = distance / dt;
                if (moving)
                {
                    float wanted = Mathf.Lerp(.16f, .20f, Mathf.InverseLerp(.5f, 1f, speed));
                    _compactStride = Mathf.MoveTowards(_compactStride, wanted, dt * .20f);
                    var desired = travel / distance;
                    _plantDirection = Vector3.Dot(_plantDirection, desired) < -.75f
                        ? desired
                        : Vector3.Lerp(_plantDirection, desired, 1f - Mathf.Exp(-24f * dt)).normalized;
                }
                stride = _compactStride;
            }
            float previousPhase = _stepPhase;
            if (moving)
            {
                _stepPhase = Mathf.Repeat(_stepPhase + distance / stride, 1f);
                _stepDirection = Vector3.Slerp(_stepDirection, transform.InverseTransformDirection(travel / distance),
                    1f - Mathf.Exp(-24f * dt)).normalized;
            }
            if (compact)
            {
                PlantedFoot(_leftFoot, _leftFootRest, _leftFootRotation, _stepPhase, stride, ref _leftPlant);
                PlantedFoot(_rightFoot, _rightFootRest, _rightFootRotation, Mathf.Repeat(_stepPhase + .5f, 1f), stride, ref _rightPlant);
            }
            else
            {
                GaitFoot(_leftFoot, _leftFootRest, _leftFootRotation, _stepPhase, stride);
                GaitFoot(_rightFoot, _rightFootRest, _rightFootRotation, Mathf.Repeat(_stepPhase + .5f, 1f), stride);
            }
            if (moving && distance < stride * .45f)
            {
                if (_stepPhase < previousPhase)
                    MonsterSpatialCue.Play(Kind, MonsterSpatialCue.Event.Step, _leftFoot.position);
                else if (Mathf.Repeat(_stepPhase + .5f, 1f) < Mathf.Repeat(previousPhase + .5f, 1f))
                    MonsterSpatialCue.Play(Kind, MonsterSpatialCue.Event.Step, _rightFoot.position);
            }
        }

        void ResetGaitFeet()
        {
            _stepWeight = 0f;
            _stepPhase = 0f;
            _leftPlant = default;
            _rightPlant = default;
            _compactStride = .16f;
            _plantDirection = transform.forward;
            _leftFoot.SetLocalPositionAndRotation(_leftFootRest, _leftFootRotation);
            _rightFoot.SetLocalPositionAndRotation(_rightFootRest, _rightFootRotation);
        }

        void PlantedFoot(Transform foot, Vector3 rest, Quaternion rotation, float phase, float stride, ref FootPlant history)
        {
            const float support = .5f, maxReach = .057f, liftHeight = .022f;
            var parent = foot.parent;
            var neutral = parent.TransformPoint(rest);
            var baseRotation = parent.rotation * rotation;
            bool standing = phase < support;
            if (!history.Ready)
            {
                history.Ready = true;
                history.Support = standing;
                history.World = history.Anchor = history.SwingStart = foot.position;
                history.Rotation = history.AnchorRotation = history.SwingRotation = foot.rotation;
            }
            Vector3 target;
            Quaternion targetRotation;
            if (standing)
            {
                if (!history.Support)
                {
                    // Plant the actual last airborne pose, not a phase-reset pose.
                    history.Anchor = history.World;
                    history.AnchorRotation = history.Rotation;
                }
                target = history.Anchor;
                target.y = neutral.y;
                targetRotation = history.AnchorRotation;
            }
            else
            {
                if (history.Support)
                {
                    history.SwingStart = history.World;
                    history.SwingRotation = history.Rotation;
                }
                float t = Mathf.Clamp01((phase - support) / (1f - support));
                float ease = t * t * (3f - 2f * t);
                float rise = Mathf.Sin(t * Mathf.PI);
                float lift = rise * rise;
                // Predict the touchdown relative to the moving body and update the
                // swing target as the AI changes direction. Supporting foot stays put.
                Vector3 touchdown = neutral + _plantDirection * (stride * support * .5f + stride * (1f - phase));
                target = Vector3.Lerp(history.SwingStart, touchdown, ease);
                target.y = neutral.y + liftHeight * lift;
                targetRotation = Quaternion.AngleAxis(-10f * lift, Vector3.Cross(Vector3.up, _plantDirection)) *
                    Quaternion.Slerp(history.SwingRotation, baseRotation, ease);
            }
            // A sudden obstacle/180-degree repath must never stretch a foot beyond its small leg.
            var planar = Flat(target - neutral);
            if (planar.sqrMagnitude > maxReach * maxReach)
            {
                var bounded = Vector3.ClampMagnitude(planar, maxReach);
                target.x = neutral.x + bounded.x;
                target.z = neutral.z + bounded.z;
                if (standing) history.Anchor = target;
            }
            // Limit planted yaw when a body turns faster than this little leg can twist.
            float twist = Quaternion.Angle(targetRotation, baseRotation);
            if (twist > 55f) targetRotation = Quaternion.RotateTowards(targetRotation, baseRotation, twist - 55f);
            float weight = _stepWeight * Mathf.Clamp01(_stepAnimator.LegSwing);
            history.World = Vector3.Lerp(neutral, target, weight);
            history.Rotation = Quaternion.Slerp(baseRotation, targetRotation, weight);
            history.Support = standing;
            foot.SetPositionAndRotation(history.World, history.Rotation);
        }

        void GaitFoot(Transform foot, Vector3 rest, Quaternion rotation, float phase, float stride)
        {
            const float support = .56f;
            float half = stride * support * .5f;
            float advance, lift = 0f;
            if (phase < support)
                advance = half - stride * phase; // step backward relative to the body, cancelling straight translation
            else
            {
                float t = (phase - support) / (1f - support), t2 = t * t, t3 = t2 * t;
                float tangent = -stride * (1f - support);
                // Match the stance tangent at both ends; no heel snap at plant/lift.
                advance = -half * (2f * t3 - 3f * t2 + 1f) + half * (-2f * t3 + 3f * t2)
                    + tangent * (2f * t3 - 3f * t2 + t);
                float rise = Mathf.Sin(t * Mathf.PI);
                lift = rise * rise;
            }
            float weight = _stepWeight * Mathf.Clamp01(_stepAnimator.LegSwing);
            var axis = foot.parent.InverseTransformDirection(transform.TransformDirection(
                Vector3.Cross(Vector3.up, _stepDirection).normalized));
            float liftHeight = .056f * Mathf.Sqrt(Mathf.Abs(transform.lossyScale.y));
            var localOffset = foot.parent.InverseTransformVector(transform.TransformDirection(
                (advance * _stepDirection + liftHeight * lift * Vector3.up) * weight));
            foot.SetLocalPositionAndRotation(rest + localOffset, Quaternion.AngleAxis(-11f * lift * weight, axis) * rotation);
        }

        // Full-stick / keyboard crouch is 1.8 m/s in both input modes. Allow a small
        // measured-head-speed margin, but keep fast physical VR movement audible.
        const float QuietCrouchSpeed = 1.95f;

        bool Detects()
        {
            float range = P.Crouched && P.Speed <= QuietCrouchSpeed ? 2f : 5f;
            return DistToPlayer < range && CanSeePlayer(range);
        }

        protected override void Tick(float dt)
        {
            switch (State)
            {
                case "Покой":
                    NoGlow();
                    if (Detects()) StartFlee();
                    else Wander(wanderSpeed, dt);
                    break;

                case "Бегство":
                {
                    NoGlow();
                    _fleeTime += dt;
                    _zig -= dt;
                    if (_zig <= 0) { _zig = 0.6f; _zigSign = -_zigSign; }
                    _repath -= dt;
                    if (_repath <= 0) { _escapeDir = ChooseEscape(); _repath = .2f + (Id % 4) * .025f; }
                    var dir = _escapeDir;
                    bool moved = Move(dir, CompactGait ? Mathf.Min(fleeSpeed, compactFleeSpeed) : fleeSpeed, dt);
                    if (!moved) { _repath = 0; _escapeBias = Mathf.Repeat(_escapeBias + _zigSign * 47f + 180f, 360f) - 180f; }
                    _blocked = moved ? 0f : _blocked + dt;
                    // In a real corner a tiny successful step can reset _blocked
                    // every frame although no direction offers even one compact stride.
                    _trappedTime = CompactGait && _escapeClearance < .20f ? _trappedTime + dt : 0f;
                    Face(dir, dt, 270f);
                    if (_blocked > 0.5f || _trappedTime > 0.5f) { SetState("Загнан в угол"); Hints.Show("Гриб загнан в угол! Накрой сачком сверху", HintPri.Window); }
                    else if (_fleeTime > fleeDuration) { SetState("Устал"); Hints.Show($"Гриб устал — {tiredTime:0} секунды! Накрой сачком сверху", HintPri.Window); }
                    else if (DistToPlayer > 10f) SetState("Покой");
                    break;
                }

                case "Устал":
                    Window();
                    WindowTimer(tiredTime - StateTime, tiredTime);
                    if (StateTime > tiredTime) { if (DistToPlayer < 5f) StartFlee(); else SetState("Покой"); }
                    break;

                case "Загнан в угол":
                    Window();
                    WindowTimer(tiredTime - StateTime, tiredTime);
                    if (StateTime > tiredTime) StartFlee();
                    else if (DistToPlayer > 4f) SetState("Покой");
                    break;
            }

            TickSpores(dt);
        }

        void TickSpores(float dt)
        {
            // Don't charge spores behind cover; only cast the sight ray at spore range.
            if (P.Health.IsDead || P.Health.EntryProtected || DistToPlayer >= SporeRange ||
                Rays.Blocked(Center, CoverAwarePlayerTarget(), transform))
            {
                ResetSporeWarning();
                return;
            }

            _near += dt;
            const float warningStarts = SporeDelay - SporeWindup;
            if (_near < warningStarts) return;

            if (_sporeWarning == null || !_sporeWarning.activeSelf)
            {
                EnsureSporeWarning();
                _near = warningStarts; // Даже после длинного кадра остаётся полное окно для уклонения.
                _sporeWarning.SetActive(true);
                MonsterSpatialCue.Play(Kind, MonsterSpatialCue.Event.Warning, Center);
            }

            float progress = Mathf.InverseLerp(warningStarts, SporeDelay, _near);
            float radius = Mathf.Lerp(.12f, .36f, progress);
            for (int i = 0; i < _sporeMotes.Length; ++i)
            {
                float angle = (i / (float)_sporeMotes.Length + progress * .38f) * 2f * Mathf.PI;
                // Height is already in world metres. Do not apply the scaled root a second time.
                float height = Height + Mathf.Lerp(.04f, .32f, progress) + (i % 2) * .06f;
                _sporeMotes[i].position = transform.position + transform.right * (Mathf.Cos(angle) * radius)
                    + Vector3.up * height + transform.forward * (Mathf.Sin(angle) * radius);
            }

            if (_near < SporeDelay) return;

            ResetSporeWarning();
            // Предупреждение не занимает очередь атак. Только сам выброс запрашивает жетон.
            if (!AttackGate.MayHurt(this)) return;
            if (_sporeBurst == null)
            {
                var visual = new GameObject("MushroomSporeBurst");
                visual.transform.SetParent(transform, false);
                _sporeBurst = visual.AddComponent<MushroomSporeBurst>();
            }
            _sporeBurst.Burst(transform.position + Vector3.up * (Height + .04f), SporeRange, transform);
            P.Health.Apply(Status.Spores, 4f);
            if (!TryPlayPrefabCue(sporeCue, Center, .65f))
                MonsterSpatialCue.Play(Kind, MonsterSpatialCue.Event.Contact, Center);
            P.Health.Damage(sporeDamage, "споры гриба");
            if (P.Health.IsDead) return;
            Hints.Show("Споры! Не стой вплотную к грибу", HintPri.Danger);
            if (State == "Загнан в угол") StartFlee();
        }

        void EnsureSporeWarning()
        {
            if (_sporeWarning != null) return;

            // Независимое FX: ни визуальная шляпка, ни коллайдер, по которому ловит сачок, не меняются.
            _sporeWarning = new GameObject("MushroomSporeWarning");
            _sporeWarning.transform.SetParent(transform, false);
            _sporeMotes = new Transform[4];
            var color = Color.Lerp(DangerRed, Color.white, .4f);
            for (int i = 0; i < _sporeMotes.Length; ++i)
            {
                var scale = transform.lossyScale;
                var mote = Prim.Shape(PrimitiveType.Sphere, "Spore", _sporeWarning.transform, Vector3.zero,
                    new Vector3(.06f / Mathf.Abs(scale.x), .06f / Mathf.Abs(scale.y), .06f / Mathf.Abs(scale.z)), color, false);
                Prim.Glow(mote, color);
                _sporeMotes[i] = mote.transform;
            }
        }

        void ResetSporeWarning()
        {
            _near = 0f;
            if (_sporeWarning != null && _sporeWarning.activeSelf) _sporeWarning.SetActive(false);
        }

        protected override void OnPlayerDied()
        {
            ResetSporeWarning();
            if (_sporeBurst != null) _sporeBurst.Clear();
            base.OnPlayerDied();
        }

        protected override void OnCleanup()
        {
            ResetSporeWarning();
            if (_sporeBurst != null) _sporeBurst.Clear();
        }

        public override HuntStep Hunt()
        {
            switch (State)
            {
                case "Устал": case "Загнан в угол": return HuntStep.Of(3, 3, $"СЕЙЧАС! Накрой гриба сачком сверху — {Lmb}!", _cap, true);
                case "Бегство": return HuntStep.Of(2, 3, $"Гони гриба в угол — или жди: устанет через {Mathf.Max(1, Mathf.CeilToInt(fleeDuration - _fleeTime))} с", _cap, false);
                default: return HuntStep.Of(2, 3, $"Подкрадись: {CrouchCmd} — и накрой сачком сверху ({Lmb})", _cap, DistToPlayer < 2.2f);
            }
        }

        Vector3 ChooseEscape()
        {
            Vector3 away = -ToPlayerFlat, separation = Vector3.zero;
            foreach (var m in MonsterRegistry.Alive)
            {
                if (m == this || m == null || m.Kind != MonsterKind.Mushroom) continue;
                var delta = Flat(transform.position - m.transform.position);
                float dd = delta.sqrMagnitude;
                if (dd < 4f) separation += dd > .001f ? delta / dd : Quaternion.Euler(0, Id*137f,0)*Vector3.forward;
            }
            var preferred = (Quaternion.Euler(0,_escapeBias,0)*away + separation*1.4f).normalized;
            Vector3 best = preferred; float bestScore = -999, bestClearance = 2f;
            for (int i=0; i<16; i++)
            {
                Vector3 dir = Quaternion.Euler(0,i*22.5f,0)*Vector3.forward;
                float clearance = 2f;
                int n = Physics.SphereCastNonAlloc(transform.position + Vector3.up * Mathf.Min(.3f, Height * .5f), Radius*.9f, dir, _escapeHits, 2f, ~0, QueryTriggerInteraction.Ignore);
                for (int j=0;j<n;j++)
                {
                    var h = _escapeHits[j];
                    if (h.collider.transform.IsChildOf(transform) || h.collider.GetComponentInParent<Monster>() != null) continue;
                    clearance = Mathf.Min(clearance,h.distance);
                }
                var next = transform.position + dir * .65f;
                if (next.x < Room.min.x+.4f || next.x > Room.max.x-.4f || next.z < Room.min.z+.4f || next.z > Room.max.z-.4f) clearance = 0;
                float score = clearance*2.5f + Vector3.Dot(dir,away) + Vector3.Dot(dir,preferred)*1.8f;
                if (clearance < .25f) score -= 20f;
                if (score > bestScore) { bestScore = score; best = dir; bestClearance = clearance; }
            }
            _escapeClearance = bestClearance;
            return best;
        }

        void StartFlee()
        {
            _fleeTime = 0f; _blocked = 0f; _repath = 0f; _trappedTime = 0f; _escapeClearance = 2f;
            SetState("Бегство");
            Hints.Show("Гриб убегает! Загони в угол или дай устать", HintPri.Action);
        }

        internal bool DomeFitsHoop(Vector3 opening, Vector3 normal, float radius)
            => DomeFitsOpening(opening, normal, radius, null, default);

        internal bool DomeFitsOval(Vector3 opening, Transform net, Vector2 radii)
            => net != null && radii.x > 0f && radii.y > 0f &&
                DomeFitsOpening(opening, Vector3.zero, 0f, net, radii);

        bool DomeFitsOpening(Vector3 opening, Vector3 normal, float radius, Transform ovalFrame, Vector2 radii)
        {
            if (!_captureShapeLoaded)
            {
                _captureShapeLoaded = true;
                _captureDome = captureDomeMesh != null ? captureDomeMesh : transform.Find("RoundedRedBrownCap/DomedCap")?.GetComponent<MeshFilter>();
                if (_captureDome != null && _captureDome.transform.IsChildOf(transform) &&
                    _captureDome.sharedMesh != null && _captureDome.sharedMesh.isReadable)
                    _captureVertices = _captureDome.sharedMesh.vertices;
            }

            float radiusSquared = radius * radius;
            bool Fits(Vector3 worldPoint)
            {
                var delta = worldPoint - opening;
                if (ovalFrame == null) return Vector3.ProjectOnPlane(delta, normal).sqrMagnitude <= radiusSquared;
                var local = ovalFrame.InverseTransformVector(delta);
                float x = local.x / radii.x, z = local.z / radii.y;
                return x * x + z * z <= 1f;
            }

            // Projection and the circular opening are convex: testing the mesh vertices covers its faces too.
            if (_captureVertices != null && _captureVertices.Length > 0 && _captureDome != null)
            {
                var matrix = _captureDome.transform.localToWorldMatrix;
                foreach (var vertex in _captureVertices)
                    if (!Fits(matrix.MultiplyPoint3x4(vertex))) return false;
                return true;
            }

            // An unrecognized cap keeps the conservative collider test.
            var half = CaptureCap.size * .5f;
            for (int i = 0; i < 8; i++)
            {
                var corner = CaptureCap.center + new Vector3((i & 1) == 0 ? -half.x : half.x,
                    (i & 2) == 0 ? -half.y : half.y, (i & 4) == 0 ? -half.z : half.z);
                if (!Fits(CaptureCap.transform.TransformPoint(corner))) return false;
            }
            return true;
        }

        internal void TraceNet(string reason, Vector3 velocity, bool accepted = false)
        {
            if (!DebugOverlay.TestMode || (_lastNetTrace == reason && Time.unscaledTime < _nextNetTrace)) return;
            _lastNetTrace = reason;
            _nextNetTrace = Time.unscaledTime + .45f;
            VrMotionDiagnostics.Record(P, "mushroom-net",
                $"reason={reason} accepted={accepted} state={State} speed={velocity.magnitude:F2}");
        }

        internal void ReportNetDirection(Vector3 velocity, Collider cap)
        {
            TraceNet("wrong-direction", velocity);
            ReportHuntHit(new HitInfo { Type = ToolType.Net, Collider = cap, Speed = velocity.magnitude },
                "wrong-direction", "Веди сачок сверху вниз");
        }

        internal bool TryNetCatch(Vector3 velocity, bool inside, System.Func<DungeonLoot, bool> presentation = null)
        {
            if (Dead) return false;
            var hit = new HitInfo { Type = ToolType.Net, Velocity = velocity, Speed = velocity.magnitude,
                Collider = CaptureCap, Point = CaptureCap.bounds.center };
            if (!hit.Down) { ReportNetDirection(velocity, CaptureCap); return false; }
            if (hit.Speed < 1f) { TraceNet("too-slow", velocity); ReportHuntHit(hit, "too-slow", "Опусти сачок быстрее"); return false; }
            if (!inside) { TraceNet("outside-hoop", velocity); ReportHuntHit(hit, "outside-hoop", "Совмести обод со шляпкой"); return false; }
            if (State == "Устал" || State == "Загнан в угол" || State == "Покой")
            {
                TraceNet("mushroom-caught", velocity, accepted: true);
                ReportHuntHit(hit, "mushroom-caught", accepted: true);
                Capture(ItemId.MushroomLegs, presentation: presentation);
                return true;
            }
            else
            {
                TraceNet("window-closed", velocity);
                ReportHuntHit(hit, "window-closed", "Загони гриб в угол или дай ему устать");
                _fleeTime += 1.5f;
                return false;
            }
        }

        public override void OnHit(HitInfo h, Zone zone)
        {
            if (h.Type != ToolType.Net && h.IsHuntingTool && h.Speed >= 1f)
                RuinFromHit(h, "wrong-tool", "Гриб раздавлен. Для него нужен сачок");
        }
    }
}
