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
        [SerializeField, Min(.1f), Tooltip("Через сколько секунд гриб устаёт.")] float fleeDuration = 6f;
        [Header("Атака спорами")]
        [SerializeField, Range(0f, Dmg.Max)] float sporeDamage = Dmg.MushroomSpores;
        [SerializeField, Tooltip("Необязательный звук при выбросе спор; пусто = прежнее поведение.")] AudioClip sporeCue;
        const float SporeRange = 1f, SporeDelay = 3f, SporeWindup = .9f;
        GameObject _sporeWarning;
        Transform[] _sporeMotes;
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

            var local = transform.InverseTransformVector(Flat(delta));
            float distance = local.magnitude;
            bool moving = distance > dt * .045f;
            float oldWeight = _stepWeight;
            _stepWeight = Mathf.MoveTowards(oldWeight, moving ? 1f : 0f, dt * (moving ? 7f : 10f));
            if (!moving && _stepWeight == 0f)
            {
                if (oldWeight > 0f) ResetGaitFeet();
                return;
            }
            const float stride = .43f;
            if (moving)
            {
                _stepPhase = Mathf.Repeat(_stepPhase + distance / stride, 1f);
                _stepDirection = Vector3.Slerp(_stepDirection, local / distance, 1f - Mathf.Exp(-24f * dt)).normalized;
            }
            GaitFoot(_leftFoot, _leftFootRest, _leftFootRotation, _stepPhase, stride);
            GaitFoot(_rightFoot, _rightFootRest, _rightFootRotation, Mathf.Repeat(_stepPhase + .5f, 1f), stride);
        }

        void ResetGaitFeet()
        {
            _stepWeight = 0f;
            _stepPhase = 0f;
            _leftFoot.SetLocalPositionAndRotation(_leftFootRest, _leftFootRotation);
            _rightFoot.SetLocalPositionAndRotation(_rightFootRest, _rightFootRotation);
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
            var localOffset = foot.parent.InverseTransformVector(transform.TransformVector(
                (advance * _stepDirection + .056f * lift * Vector3.up) * weight));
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
                    bool moved = Move(dir, fleeSpeed, dt);
                    if (!moved) { _repath = 0; _escapeBias = Mathf.Repeat(_escapeBias + _zigSign * 47f + 180f, 360f) - 180f; }
                    _blocked = moved ? 0f : _blocked + dt;
                    Face(dir, dt, 270f);
                    if (_blocked > 0.5f) { SetState("Загнан в угол"); Hints.Show("Гриб загнан в угол! Накрой сачком сверху", HintPri.Window); }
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
                Sfx.Play(SfxId.Warn, Center, .55f);
            }

            float progress = Mathf.InverseLerp(warningStarts, SporeDelay, _near);
            float radius = Mathf.Lerp(.12f, .36f, progress);
            for (int i = 0; i < _sporeMotes.Length; ++i)
            {
                float angle = (i / (float)_sporeMotes.Length + progress * .38f) * 2f * Mathf.PI;
                float height = Height + Mathf.Lerp(.04f, .32f, progress) + (i % 2) * .06f;
                _sporeMotes[i].localPosition = new Vector3(Mathf.Cos(angle) * radius, height, Mathf.Sin(angle) * radius);
            }

            if (_near < SporeDelay) return;

            ResetSporeWarning();
            // Предупреждение не занимает очередь атак. Только сам выброс запрашивает жетон.
            if (!AttackGate.MayHurt(this)) return;
            P.Health.Apply(Status.Spores, 4f);
            TryPlayPrefabCue(sporeCue, Center, .65f);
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
                var mote = Prim.Shape(PrimitiveType.Sphere, "Spore", _sporeWarning.transform, Vector3.zero,
                    Vector3.one * .09f, color, false);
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
            base.OnPlayerDied();
        }

        protected override void OnCleanup() => ResetSporeWarning();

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
            Vector3 best = preferred; float bestScore = -999;
            for (int i=0; i<16; i++)
            {
                Vector3 dir = Quaternion.Euler(0,i*22.5f,0)*Vector3.forward;
                float clearance = 2f;
                int n = Physics.SphereCastNonAlloc(transform.position + Vector3.up*.3f, Radius*.9f, dir, _escapeHits, 2f, ~0, QueryTriggerInteraction.Ignore);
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
                if (score > bestScore) { bestScore = score; best = dir; }
            }
            return best;
        }

        void StartFlee()
        {
            _fleeTime = 0f; _blocked = 0f; _repath = 0f;
            SetState("Бегство");
            Hints.Show("Гриб убегает! Загони в угол или дай устать", HintPri.Action);
        }

        internal bool DomeFitsHoop(Vector3 opening, Vector3 normal, float radius)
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
            bool Fits(Vector3 worldPoint) =>
                Vector3.ProjectOnPlane(worldPoint - opening, normal).sqrMagnitude <= radiusSquared;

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

        internal void TryNetCatch(Vector3 velocity, bool inside)
        {
            if (Dead) return;
            var hit = new HitInfo { Type = ToolType.Net, Velocity = velocity, Speed = velocity.magnitude,
                Collider = CaptureCap, Point = CaptureCap.bounds.center };
            if (!hit.Down) { ReportNetDirection(velocity, CaptureCap); return; }
            if (hit.Speed < 1f) { TraceNet("too-slow", velocity); ReportHuntHit(hit, "too-slow", "Опусти сачок быстрее"); return; }
            if (!inside) { TraceNet("outside-hoop", velocity); ReportHuntHit(hit, "outside-hoop", "Совмести обод со шляпкой"); return; }
            if (State == "Устал" || State == "Загнан в угол" || State == "Покой")
            {
                TraceNet("mushroom-caught", velocity, accepted: true);
                ReportHuntHit(hit, "mushroom-caught", accepted: true);
                Capture(ItemId.MushroomLegs);
            }
            else
            {
                TraceNet("window-closed", velocity);
                ReportHuntHit(hit, "window-closed", "Загони гриб в угол или дай ему устать");
                _fleeTime += 1.5f;
            }
        }

        public override void OnHit(HitInfo h, Zone zone)
        {
            if (h.Type != ToolType.Net && h.IsHuntingTool && h.Speed >= 1f)
                RuinFromHit(h, "wrong-tool", "Гриб раздавлен. Для него нужен сачок");
        }
    }
}
