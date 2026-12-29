using System.Collections.Generic;
using UnityEngine;

namespace Podz
{
    public enum MonsterKind { Slime, Mushroom, Mandrake, Basilisk, Armor, Mimic, Dragon }
    public enum Zone { Body, Head, Neck, Back, Front, Shield, Leaves, Lid, Throat, Tail }

    /// <summary>
    /// Базовый монстр (greybox: кубы, без анимаций). Конечный автомат состояний в наследниках.
    /// Жизненный цикл: Init → Register в реестре → ... → Die(причина) → отписка от событий, удаление из реестра,
    /// обнуление ссылок, Destroy(gameObject). Повторная смерть игнорируется.
    /// </summary>
    /// <summary>Шаг охоты для крупной подсказки по центру. Step/Total — вместе с шагом 1 «возьми инструмент» (его текст добавляет HuntCoach).</summary>
    public struct HuntStep
    {
        public int Step, Total;
        public string Text;
        public Transform Target;   // куда бить/хватать — подсвечивается контуром, когда Strike
        public bool Strike;        // сейчас можно бить/хватать
        public bool NoTool;        // шаг не про инструмент (схватить рукой, присесть, щит) — «возьми инструмент» не подменяет его
        public static HuntStep Of(int step, int total, string text, Transform target = null, bool strike = false, bool noTool = false)
            => new HuntStep { Step = step, Total = total, Text = text, Target = target, Strike = strike, NoTool = noTool };
    }

    public struct CardPart { public Mesh Mesh; public Material Material; public Matrix4x4 Mat; public Color Col; }

    public abstract class Monster : MonoBehaviour
    {
        public MonsterKind Kind { get; private set; }
        public int Id { get; private set; }
        public bool Initialized => _registered;
        public string State { get; private set; } = "Покой";
        public VanishEvidence CaptureVanish { get; private set; }
        public bool Dead { get; private set; }
        public bool Asleep { get; private set; }
        public Vector3 Center => transform.position + Vector3.up * Height * 0.5f;

        protected float StateTime;
        protected float Height = 0.5f;
        protected float Radius = 0.25f;
        protected DungeonManager Dungeon;
        protected Bounds Room;
        public Bounds RoomBounds => Room;
        protected Rigidbody Body;

        MonsterCache.Entry _cache; // рендеры/цвета/коллайдеры — живут только пока жив монстр
        List<Renderer> _rends => _cache.Renderers;
        List<Color> _colors => _cache.Colors;
        Color _glow;
        bool _registered;
        TextMesh _stateLabel;
        string _lastDisplayedState;
        Vector3 _wanderTarget;
        float _wanderUntil;

        protected PlayerRig P => PlayerRig.I;
        protected float DistToPlayer => P == null ? 999f : Flat(P.Feet - transform.position).magnitude;
        protected Vector3 ToPlayerFlat => P == null ? Vector3.zero : Flat(P.Feet - transform.position).normalized;

        public void Init(MonsterKind kind, DungeonManager dungeon, Bounds room)
        {
            if (_registered) return; // сохранённый экземпляр не регистрируется повторно
            Kind = kind;
            Dungeon = dungeon;
            Room = room;
            bool savedModel = BindSavedModel();
            Body = savedModel ? GetComponent<Rigidbody>() : null;
            if (Body == null) Body = gameObject.AddComponent<Rigidbody>();
            Body.isKinematic = true;
            if (!savedModel)
            {
                Build();
                MonsterLooks.Decorate(this); // прежний путь основной игры остаётся по умолчанию
            }
            global::ModelPlaytestLink.TryInstall(this);
            _stateLabel = Prim.Text(transform, new Vector3(0, Height + 0.25f, 0), "", 0.06f, new Color(1, 1, 1, 0.8f));
            // Monsters can start asleep outside the player's room. Never leave an
            // empty active world label waiting for their first awake Update.
            _stateLabel.gameObject.SetActive(false);
            _lastDisplayedState = ""; // The TextMesh above is initialized to the same empty text.
            Id = MonsterRegistry.Register(this);
            _cache = MonsterCache.Build(this, Id);
            BindBodyContacts();
            NoGlow(); // сразу зелёный свет «бить нельзя»
            // исправление 5: кольцо на полу цвета нужного инструмента (мимик — золотое, как у сундука: не выдаём его)
            if (Kind == MonsterKind.Mimic) GlowRing.Create(transform, transform.position, 0.75f, GlowRing.Gold, RingKind.Loot);
            else GlowRing.Create(transform, transform.position, Mathf.Max(0.45f, Radius * 1.5f), Tools.ColorOf(Bestiary.Get(kind).Tool), RingKind.Monster);
            _registered = true;
            GameEvents.PlayerDied += OnPlayerDied; // подписка → обязательно отписка в Cleanup
            GameEvents.RaiseMonsterSpawned(this);
            name = $"{kind}#{Id}";
        }

        AudioSource _prefabCueSource;

        // Optional authored sound. An empty field leaves the original sound/route unchanged.
        protected bool TryPlayPrefabCue(AudioClip clip, Vector3 at, float volume)
        {
            if (clip == null) return false;
            if (_prefabCueSource == null)
            {
                var cue = new GameObject("MonsterPrefabCue");
                cue.transform.SetParent(transform, false);
                _prefabCueSource = cue.AddComponent<AudioSource>();
                _prefabCueSource.playOnAwake = false;
                _prefabCueSource.spatialBlend = .7f;
                _prefabCueSource.minDistance = 1.5f;
                _prefabCueSource.maxDistance = 25f;
            }
            _prefabCueSource.transform.position = at;
            _prefabCueSource.PlayOneShot(clip, volume);
            return true;
        }

        // По умолчанию всё как раньше. Только явно привязанный prefab использует сохранённый визуал.
        [SerializeField, HideInInspector] bool _savedGeometry;
        [SerializeField, HideInInspector] float _savedHeight, _savedRadius;
        public bool HasSavedGeometry => _savedGeometry;

        protected virtual bool BindSavedModel()
        {
            if (!_savedGeometry) return false;
            // Full rig scale (visual + colliders), not independent cosmetic stretching.
            var scale = transform.lossyScale;
            Height = _savedHeight * Mathf.Abs(scale.y);
            Radius = _savedRadius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            OnSavedModelBound();
            foreach (var renderer in GetComponentsInChildren<Renderer>(true))
            {
                var material = renderer.sharedMaterial;
                if (material == null) continue;
                var color = material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") :
                    material.HasProperty("_Color") ? material.GetColor("_Color") : Color.white;
                var emission = material.HasProperty("_EmissionColor") ? material.GetColor("_EmissionColor") : Color.black;
                Prim.SetColor(renderer, color, emission);
            }
            return true;
        }
        protected virtual void OnSavedModelBound() { }

#if UNITY_EDITOR
        // Editor tool only: uses the SAME Build, never Init/registry/events or a second AI.
        public void BuildGeometryForEditor(MonsterKind kind)
        {
            if (Application.isPlaying || Initialized || transform.childCount != 0)
                throw new System.InvalidOperationException("Строить можно только новый пустой Editor-объект.");
            if (!((this is Mushroom && kind == MonsterKind.Mushroom) ||
                  (this is Mandrake && kind == MonsterKind.Mandrake) ||
                  (this is Basilisk && kind == MonsterKind.Basilisk) ||
                  (this is LivingArmor && kind == MonsterKind.Armor) ||
                  (this is Mimic && kind == MonsterKind.Mimic) ||
                  (this is Dragon && kind == MonsterKind.Dragon)))
                throw new System.InvalidOperationException("Этот тип ещё не включён в группу сохранённых моделей.");
            Kind = kind;
            Build();
            _savedHeight = Height; _savedRadius = Radius; _savedGeometry = true;
        }
#endif
        protected abstract void Build();
        protected abstract void Tick(float dt);
        public abstract void OnHit(HitInfo h, Zone zone);
        public virtual void OnGrab(MonsterGrabPoint p, HandController hand) { }
        public virtual void OnGrabRelease(MonsterGrabPoint p, HandController hand, bool pulled) { }
        protected virtual bool FinishAttackWithoutSight => false;

        public string LastHuntDecision { get; private set; }
        string lastLoggedHuntDecision;
        float nextHuntLog, muteRefusalUntil, nextRefusalPulse;

        internal void ReportHuntHit(HitInfo hit, string reason, string hint = null, bool accepted = false)
        {
            LastHuntDecision = reason;
            if ((Debug.isDebugBuild || XRIn.Diagnostics) &&
                (lastLoggedHuntDecision != reason || Time.unscaledTime >= nextHuntLog))
            {
                lastLoggedHuntDecision = reason;
                nextHuntLog = Time.unscaledTime + .45f;
                Debug.Log($"[Hunt] {name} state={State} tool={hit.Type} target={hit.Collider?.name ?? "-"} speed={hit.Speed:F2} result={(accepted ? "accepted" : "rejected")} reason={reason}");
            }
            if (hint != null && (accepted || Time.unscaledTime >= muteRefusalUntil)) Hints.Show(hint, accepted ? HintPri.Window : HintPri.Error, 1.5f);
            var hand = hit.Tool?.Holder;
            if (accepted)
                InteractionFeedback.HuntPulse(hand, true);
            else
            {
                if (hand != null && hint != null && hit.Speed >= .5f && reason != "environment-blocked" &&
                    Time.unscaledTime >= nextRefusalPulse && Time.unscaledTime >= muteRefusalUntil)
                {
                    InteractionFeedback.HuntPulse(hand, false);
                    nextRefusalPulse = Time.unscaledTime + .35f;
                }
                return;
            }
            muteRefusalUntil = Time.unscaledTime + .28f;
            if (Kind == MonsterKind.Slime) SlimeAudio.Play(SlimeAudio.Cue.Hit, hit.Point);
            else Sfx.Play(SfxId.Hit, hit.Point, .38f);
            var color = new Color(.93f, .79f, .32f);
            var spark = Prim.Sphere("HuntImpact", null, hit.Point, Vector3.one * .075f, color);
            Prim.SetEmission(spark.GetComponent<Renderer>(), color);
            Destroy(spark, .16f);
        }

        protected void RuinFromHit(HitInfo hit, string reason, string message)
        {
            ReportHuntHit(hit, reason);
            Ruin(message);
        }

        protected virtual void OnPlayerDied() { CancelAttack(); }
        protected virtual void CancelAttack()
        {
            AttackGate.Release(this);
            string idle = Kind == MonsterKind.Dragon ? "Ждёт" : Kind == MonsterKind.Slime ? "Покой" : Kind == MonsterKind.Mimic ? "Раскрыт" : "Патруль";
            SetState(idle);
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCounters() { CapturedTotal = 0; RuinedTotal = 0; LastCapturedName = null; }

        void Update()
        {
            if (!_registered || Dead || P == null)
            {
                if (_stateLabel != null && _stateLabel.gameObject.activeSelf) _stateLabel.gameObject.SetActive(false);
                return;
            }
            // «сон» дальних монстров — экономия CPU на Quest
            float playerDistance = DistToPlayer;
            Asleep = playerDistance > (Kind == MonsterKind.Dragon ? 60f : 25f);
            if (_stateLabel != null)
            {
                // Close-range gameplay assistance only; no stale labels on sleeping,
                // disguised or distant monsters. Hide before the sleep early return.
                bool near = !Asleep && playerDistance < 9f && !Disguised && HintsToggle.On && !BestiaryCard.Open;
                if (_stateLabel.gameObject.activeSelf != near) _stateLabel.gameObject.SetActive(near);
                if (near)
                {
                    if (_lastDisplayedState != State) { _stateLabel.text = State; _lastDisplayedState = State; }
                    Prim.FaceTo(_stateLabel.transform, P.HeadPos);
                }
            }
            if (Asleep) { AttackGate.Release(this); return; }
            float dt = DTime.Delta;
            if (dt <= 0f || P.Health.IsDead) return;
            // Retry revives the player before the old boss is unloaded in the fade.
            if (Kind == MonsterKind.Dragon && Fader.I?.Busy == true) return;
            if (IsAttackState(State))
            {
                // Дракон завершает ограниченную атаку за укрытием; сам урон всё равно проверяет LOS.
                if (!FinishAttackWithoutSight && !CanSeePlayer(16f) && State != "На лице" && Kind != MonsterKind.Dragon) { CancelAttack(); return; }
                if (!AttackGate.Request(this)) { CancelAttack(); return; }
            }
            // Ждущие не являются физической стеной; попадания/ручной захват работают и по trigger.
            if (_cache != null && Kind != MonsterKind.Dragon)
            {
                bool trigger = !AttackGate.Holds(this);
                foreach (var c in _cache.Colliders)
                    if (c != null && c.isTrigger != trigger) c.isTrigger = trigger;
            }
            StateTime += dt;
            _deferGlow = Kind != MonsterKind.Dragon;
            Tick(dt);
            if (HasGroundBody && Kind != MonsterKind.Mandrake && !Disguised && WaitingTurn &&
                _walkFrame != Time.frameCount && Dungeon != null &&
                Dungeon.TryDoorwayYield(transform.position, P.Feet, Id, out var retreat))
                Move(retreat, 1.0f, dt);
            if (!Dead && (Kind == MonsterKind.Dragon ? Hunt().Strike : ExtraStrikeGlow)) Window();
            if (_deferGlow)
            {
                _deferGlow = false;
                if (!Dead) ApplyGlow();
            }
            if (!Dead && !Disguised && !Bestiary.Seen(Kind) && DistToPlayer < CardDistance && CanSeePlayer(CardDistance)) Bestiary.MarkSeen(Kind);
        }

        /// <summary>С какого расстояния открывается карточка бестиария при первой встрече (большие монстры — дальше).</summary>
        protected virtual float CardDistance => 9f; // пункт 8: карточка первой встречи — когда монстр виден с 8–10 м

        /// <summary>Только для автотеста/отладки: принудительно выставить состояние.</summary>
        public void DebugSetState(string s) => SetState(s, true);
        bool _waitingTurn;
        /// <summary>Хотел напасть, но ждёт очереди (другой монстр атакует или идёт общая пауза).</summary>
        public bool WaitingTurn => _waitingTurn && !Dead;
        public float StateAge => StateTime;
        /// <summary>Сколько монстров было добыто/испорчено за сессию (для подсказок и тестов).</summary>
        public static int CapturedTotal, RuinedTotal;
        public static Monster LastCaptured; public static string LastCapturedName; public static Vector3 LastCapturedPos;

        /// <summary>Пункт 7: состояния нападения — на них нужен «жетон» AttackGate (ровно один атакующий, общий перерыв после атаки).</summary>
        public static bool IsAttackState(string s) => s == "Готовится" || s == "Прыжок" || s == "На лице" || s == "Замах" || s == "Клевок" || s == "Вдох" || s == "Огонь" || s == "Лапа: замах" || s == "Хвост: замах" || s == "Дождь" || Dragon.AttackState(s);

        protected void SetState(string s) => SetState(s, false);
        void SetState(string s, bool force)
        {
            if (State == s) return;
            bool atk = IsAttackState(s);
            if (atk && !force && !AttackGate.Request(this)) { _waitingTurn = true; return; } // очередь: кружит рядом
            if (!atk) AttackGate.Release(this);
            _waitingTurn = false;
            var from = State;
            State = s;
            StateTime = 0f;
            OnStateChanged(from, s);
            MonsterSpatialCue.StateChanged(Kind, from, s, Center);
        }

        /// <summary>Вызывается при каждой смене состояния (наследник может вернуть то, что включал/выключал).</summary>
        protected virtual void OnStateChanged(string from, string to) { }

        // ---------- живая подсказка по шагам (пункт 3) ----------
        /// <summary>Какой шаг охоты сейчас (шаг 1 «возьми инструмент» добавляет HuntCoach сам). Total = 0 — не подсказывать (напр. мимик в маскировке).</summary>
        public virtual HuntStep Hunt() => default;
        protected bool IsXR => P != null && P.IsXR;
        /// <summary>«ЖМИ E» на ПК, «ХВАТАЙ рукой (Grip)» в VR.</summary>
        protected string GrabCmd => IsXR ? "ХВАТАЙ рукой (Grip)" : "ЖМИ E";
        protected string Lmb => IsXR ? "сильный замах сверху" : "ЛКМ";
        protected string Rmb => IsXR ? "горизонтальный замах" : "ПКМ";
        protected string CrouchCmd => IsXR ? "пригнись" : $"присядь ({Tools.CrouchKey})";

        // ---------- таймер-полоска окна над монстром ----------
        /// <summary>Сколько секунд осталось в текущем окне (для подсказок и автотеста); 0 — окна нет.</summary>
        public float WindowLeft { get; private set; }
        public float WindowTotal { get; private set; }
        public bool WindowBarVisible => false; // Compatibility: world-space timer labels stay disabled.
        /// <summary>Показать над монстром полоску «сколько осталось» (вызывать каждый кадр, пока идёт окно).</summary>
        protected void WindowTimer(float left, float total)
        {
            // Внутреннее окно механики сохранено; таймеры/секунды над монстрами запрещены.
            WindowLeft = Mathf.Max(0, left); WindowTotal = total;
        }

        /// <summary>Пункт 8: детали тела для портрета на карточке (меш, положение относительно монстра, цвет).</summary>
        public void PortraitParts(List<CardPart> list)
        {
            if (_cache == null) return;
            var inv = transform.worldToLocalMatrix;
            for (int i = 0; i < _rends.Count; i++)
            {
                var r = _rends[i] as MeshRenderer;
                if (r == null || r.forceRenderingOff) continue;
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                list.Add(new CardPart { Mesh = mf.sharedMesh, Material = r.sharedMaterial, Mat = inv * r.transform.localToWorldMatrix, Col = i < _colors.Count ? _colors[i] : Color.gray });
            }
        }

        // ---------- визуальные сигналы ----------
        /// <summary>Пункт 9: «светофор» монстра. ЗЕЛЁНЫЙ — бить нельзя (лут испортится), ЖЁЛТЫЙ — можно (оглушён, устал, клюв/меч застрял,
        /// треснул, перегрев), КРАСНЫЙ — сейчас ударит. Мимик в маскировке не светится (иначе выдаст себя).</summary>
        public static readonly Color SafeGreen = new Color(0.1f, 0.85f, 0.25f) * 0.55f;
        public static readonly Color StrikeYellow = new Color(1f, 0.85f, 0.05f) * 1.1f;
        public static readonly Color DangerRed = new Color(1f, 0.1f, 0.05f) * 1.2f;
        public enum Light3 { None, Green, Yellow, Red }
        /// <summary>Какой свет сейчас у монстра (для автотеста и карточки).</summary>
        public Light3 LightNow { get; private set; }
        protected virtual bool Disguised => false;
        internal bool HiddenForHuntGuide => Disguised;
        protected virtual bool ExtraStrikeGlow => false;
        Light _lamp;
        bool _deferGlow;
        Color _appliedGlow;
        Color _prevGlow;

        protected void Glow(Color c)
        {
            if (c == Color.black && !Disguised) c = SafeGreen;
            _glow = c;
            LightNow = c == SafeGreen ? Light3.Green : c == StrikeYellow ? Light3.Yellow : c == DangerRed ? Light3.Red : c == Color.black ? Light3.None : LightNow;
            if (!_deferGlow) ApplyGlow();
        }

        void ApplyGlow()
        {
            if (_cache == null || (_lamp != null && Kind != MonsterKind.Dragon && _appliedGlow == _glow)) return;
            var c = _glow;
            _appliedGlow = c;
            for (int i = 0; i < _rends.Count; i++) if (_rends[i] != null) Prim.SetEmission(_rends[i], c * (LightNow==Light3.Yellow ? .28f : LightNow==Light3.Red ? .18f : .045f));
            if (_lamp == null)
            {
                _lamp = Prim.PointLight(transform, new Vector3(0, Height + 0.3f, 0), Color.green, Mathf.Min(1.1f, Mathf.Max(.55f,Height*.65f)), .12f);
                _lamp.shadows = LightShadows.None;
            }
            bool on = LightNow==Light3.Yellow || LightNow==Light3.Red;
            if (_lamp.enabled != on) _lamp.enabled = on;
            if (on) { var lc = (c / c.maxColorComponent); if (_lamp.color != lc) _lamp.color = lc; }
        }
        protected void Telegraph() => Glow(DangerRed);   // красное: сейчас ударит
        protected void Window() => Glow(StrikeYellow);   // жёлтое: «Сейчас!» — можно бить нужным инструментом
        protected void NoGlow() => Glow(Color.black);    // = зелёное «бить нельзя» (мимик в маскировке — без света)
        public void Highlight(bool on) { if (on) { _prevGlow = _glow; Glow(Color.white * 0.5f); } else Glow(_prevGlow); }

        protected void Tint(float k)
        {
            if (_cache == null) return;
            for (int i = 0; i < _rends.Count; i++) if (_rends[i] != null) Prim.SetColor(_rends[i], _colors[i] * k, _glow * (LightNow==Light3.Yellow ? .28f : LightNow==Light3.Red ? .18f : .045f));
        }

        // ---------- движение (без NavMesh: прямое управление + проверка стен SphereCast) ----------
        static readonly RaycastHit[] _hits = new RaycastHit[12];

        float _walkingSpeed;
        int _walkFrame = -2;

        protected bool Move(Vector3 dir, float speed, float dt)
        {
            dir = Flat(dir);
            if (dir.sqrMagnitude < 1e-4f) return true;
            dir.Normalize();
            if (Kind != MonsterKind.Dragon)
            {
                if (Time.frameCount > _walkFrame + 1) _walkingSpeed = 0f;
                _walkFrame = Time.frameCount;
                _walkingSpeed = Mathf.MoveTowards(_walkingSpeed, speed, speed * dt / .15f);
                speed = _walkingSpeed;
            }
            float dist = speed * dt;
            if (Dungeon != null && Dungeon.BlocksPortalStep(Kind, transform.position, transform.position + dir * dist))
            {
                float angle = Id % 2 == 0 ? 70f : -70f;
                if (TryMove(Quaternion.AngleAxis(angle, Vector3.up) * dir, dist) ||
                    TryMove(Quaternion.AngleAxis(-angle, Vector3.up) * dir, dist) ||
                    TryMove(Quaternion.AngleAxis(angle * 1.5f, Vector3.up) * dir, dist) ||
                    TryMove(Quaternion.AngleAxis(-angle * 1.5f, Vector3.up) * dir, dist)) return true;
                _walkingSpeed = 0f;
                return false;
            }
            return TryMove(dir, dist);
        }

        // AttackGate changes hit colliders into triggers while a creature is waiting.
        // Keep its ground footprint independent of attack ownership. Slime attachment,
        // falling and flight are intentional and the dragon has its own collision rules.
        bool HasGroundBody => _registered && !Dead && isActiveAndEnabled && Kind != MonsterKind.Dragon &&
            (Kind != MonsterKind.Slime || (State != "Прыжок" && State != "На лице" && State != "В руке" && State != "Падает"));

        readonly List<BoxCollider> _bodyContacts = new List<BoxCollider>(2);
        float _bodyExtent;

        void BindBodyContacts()
        {
            if (Kind == MonsterKind.Dragon) return;
            _bodyExtent = Radius * (Kind == MonsterKind.Basilisk ? 1.36f : 1f);
            foreach (var collider in _cache.Colliders)
            {
                if (collider is not BoxCollider box || !box.TryGetComponent<HitZone>(out var hit) ||
                    (hit.Zone != Zone.Body && !(Kind == MonsterKind.Mushroom && hit.Zone == Zone.Head) &&
                     !(Kind == MonsterKind.Mandrake && hit.Zone == Zone.Leaves))) continue;
                _bodyContacts.Add(box);
                var half = box.size * .5f;
                var t = box.transform;
                float extent = Flat(t.TransformPoint(box.center) - transform.position).magnitude +
                    t.TransformVector(Vector3.right * half.x).magnitude +
                    t.TransformVector(Vector3.up * half.y).magnitude +
                    t.TransformVector(Vector3.forward * half.z).magnitude;
                _bodyExtent = Mathf.Max(_bodyExtent, extent);
            }
            _bodyExtent += .35f; // bounded margin for the rotating animated parts.
        }

        float ContactRadius(Vector3 towardActor, float feetY, float headY)
        {
            // Do not count a basilisk's tail or a weapon as its solid body.
            float r = Radius * (Kind == MonsterKind.Basilisk ? 1.36f : 1f);
            foreach (var box in _bodyContacts)
            {
                if (box == null || !box.enabled || !box.gameObject.activeInHierarchy) continue;
                var half = box.size * .5f;
                var t = box.transform;
                var center = t.TransformPoint(box.center);
                var x = t.TransformVector(Vector3.right * half.x);
                var y = t.TransformVector(Vector3.up * half.y);
                var z = t.TransformVector(Vector3.forward * half.z);
                float reachY = Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y);
                if (center.y - reachY >= headY || center.y + reachY <= feetY) continue;
                float reach = Vector3.Dot(center - transform.position, towardActor) +
                    Mathf.Abs(Vector3.Dot(x, towardActor)) + Mathf.Abs(Vector3.Dot(y, towardActor)) +
                    Mathf.Abs(Vector3.Dot(z, towardActor));
                r = Mathf.Max(r, reach);
            }
            return r;
        }

        internal bool OverlapsGroundBody(Vector3 feet, float actorRadius, float actorHeight)
        {
            if (!HasGroundBody) return false;
            var toward = feet - transform.position;
            if (toward.y >= Height || toward.y + actorHeight <= 0f) return false;
            toward.y = 0f;
            float squared = toward.sqrMagnitude;
            float broad = actorRadius + _bodyExtent;
            if (squared >= broad * broad) return false;
            if (squared < 1e-9f) return true;
            float keep = actorRadius + ContactRadius(toward.normalized, feet.y, feet.y + actorHeight);
            return squared < keep * keep;
        }

        internal bool LimitBodyStep(Vector3 feet, float playerRadius, float playerHeight,
            ref Vector3 step, bool shortenOnly)
        {
            if (!HasGroundBody) return false;
            var toward = transform.position - feet;
            if (toward.y >= playerHeight || toward.y + Height <= 0f) return false;
            toward.y = 0f;
            float squared = toward.sqrMagnitude;
            if (squared < 1e-9f) return false; // allow escape from a coincident spawn
            float projection = Vector3.Dot(toward, step);
            if (projection <= 0f) return false; // backing out and sidesteps are free
            float broad = playerRadius + _bodyExtent + Mathf.Abs(step.x) + Mathf.Abs(step.z);
            if (squared >= broad * broad) return false;
            float distance = Mathf.Sqrt(squared);
            float keep = playerRadius + ContactRadius(-toward / distance, feet.y, feet.y + playerHeight);
            float allowed = Mathf.Max(0f, distance - keep) * distance;
            if (projection <= allowed + 1e-7f) return false;
            if (shortenOnly)
            {
                float ratio = allowed / projection;
                step.x *= ratio;
                step.z *= ratio;
            }
            else step -= toward * ((projection - allowed) / squared);
            return true;
        }

        internal bool ObstructsTrackedHead(Vector3 eye)
        {
            if (!HasGroundBody || _cache == null || (eye - transform.position).sqrMagnitude > 12f) return false;
            foreach (var c in _cache.Colliders)
            {
                if (c == null || !c.enabled || !c.isTrigger || !c.gameObject.activeInHierarchy) continue;
                if ((c.ClosestPoint(eye) - eye).sqrMagnitude < .10f * .10f) return true;
            }
            return false;
        }

        bool TryMove(Vector3 dir, float dist)
        {
            // Monsters move through scripted transforms, so also check the inverse
            // relative step when an enemy walks toward a stationary player.
            if (P != null && P.CollisionCapsule != null && P.CollisionCapsule.enabled)
            {
                var inverse = -dir * dist;
                if (LimitBodyStep(P.Feet, P.CollisionCapsule.radius, P.CollisionCapsule.height, ref inverse, true))
                {
                    _walkingSpeed = 0f;
                    return false;
                }
            }
            if (Dungeon != null && Dungeon.BlocksPortalStep(Kind, transform.position, transform.position + dir * dist)) return false;
            if (HasGroundBody)
            {
                // An enemy's combat hitboxes can be triggers while it waits,
                // but neighbours still cannot walk straight through its body.
                var monsters = MonsterRegistry.Alive;
                for (int i = 0; i < monsters.Count; ++i)
                {
                    var other = monsters[i];
                    if (other == null || other == this) continue;
                    var displacement = dir * dist;
                    if (!other.LimitBodyStep(transform.position, Radius, Height, ref displacement, true)) continue;
                    _walkingSpeed = 0f;
                    return false;
                }
            }
            var origin = transform.position + Vector3.up * Mathf.Min(0.3f, Height * 0.5f);
            int n = Physics.SphereCastNonAlloc(origin, Radius * 0.9f, dir, _hits, dist + 0.08f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var t = _hits[i].collider.transform;
                if (t.IsChildOf(transform)) continue;
                if (P != null && t.IsChildOf(P.transform)) continue;
                if (_hits[i].distance <= 0f) continue;
                _walkingSpeed = 0f;
                return false;
            }
            transform.position += dir * dist;
            return true;
        }

        protected void Face(Vector3 dir, float dt, float degPerSec = 360f)
        {
            dir = Flat(dir);
            if (dir.sqrMagnitude < 1e-4f) return;
            var target = Quaternion.LookRotation(dir.normalized, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, degPerSec * dt);
        }

        protected void Wander(float speed, float dt)
        {
            if (DTime.Now > _wanderUntil || Flat(_wanderTarget - transform.position).magnitude < 0.4f)
            {
                _wanderTarget = new Vector3(Random.Range(Room.min.x + 1f, Room.max.x - 1f), transform.position.y, Random.Range(Room.min.z + 1f, Room.max.z - 1f));
                _wanderUntil = DTime.Now + Random.Range(3f, 6f);
            }
            var d = _wanderTarget - transform.position;
            Face(d, dt, 180f);
            if (!Move(d, speed, dt)) _wanderUntil = 0;
        }

        protected bool CanSeePlayer(float range)
        {
            if (P == null || DistToPlayer > range) return false;
            var eye = transform.position + Vector3.up * (Height + 0.05f);
            return !Rays.Blocked(eye, CoverAwarePlayerTarget(), transform);
        }

        protected bool PlayerInFront(float cosAngle)
        {
            return Vector3.Dot(transform.forward, ToPlayerFlat) > cosAngle;
        }

        protected static Vector3 Flat(Vector3 v) { v.y = 0; return v; }

        // Keep real headset tracking untouched. If a solid stops the body but the
        // tracked head leans through it, monsters test the reachable body side.
        protected Vector3 CoverAwarePlayerTarget()
        {
            var head = P.HeadPos;
            var world = Dungeon != null ? Dungeon.WorldRoot : null;
            if (!P.IsXR || world == null || Flat(head - P.Feet).sqrMagnitude <= .035f * .035f)
                return head;
            if (FloorOneReach.TryArmAnchor(P, head, out var anchor) &&
                !FloorOneReach.ArmClear(world, P, head, transform))
                return anchor;
            return head;
        }

        protected void DamagePlayer(float dmg, string src)
        {
            if (P != null && !Rays.Blocked(Center, CoverAwarePlayerTarget(), transform) && AttackGate.MayHurt(this))
                P.Health.Damage(dmg, src, Kind == MonsterKind.Slime);
        }

        // ---------- результат охоты ----------
        protected void Capture(ItemId loot, int count = 1, System.Func<DungeonLoot, bool> presentation = null)
        {
            if (Dead) return;
            var drop = DungeonLoot.Create(loot, count, Dungeon != null ? Dungeon.WorldRoot : null, new Vector3(Center.x, Mathf.Max(transform.position.y, DungeonManager.Origin.y) + .12f, Center.z));
            bool shown = presentation != null && presentation(drop);
            Banner.Captured(Kind, loot, count);
            if (!shown) FX.Sparkle(Center, new Color(.9f,.8f,.3f));
            if (!shown) CaptureVanish = FX.Vanish(Center, Mathf.Max(0.5f, Height), _colors.Count > 0 ? _colors[0] : Color.white); // монстр исчезает в облачке
            if (Kind == MonsterKind.Slime) SlimeAudio.Play(SlimeAudio.Cue.Win, Center);
            else Sfx.Play(SfxId.Capture, Center, 0.4f);
            CapturedTotal++; LastCapturedName = name; LastCapturedPos = Center;
            Die(DeathReason.Captured);
        }

        protected void Ruin(string why)
        {
            if (Dead) return;
            Banner.Ruined(Kind, why);
            if (Kind == MonsterKind.Slime) SlimeAudio.Play(SlimeAudio.Cue.Hit, Center);
            else Sfx.Play(SfxId.Ruin, transform.position, 0.5f);
            FX.Splat(transform.position, _colors.Count > 0 ? _colors[0] : Color.gray);
            FX.Vanish(Center, Mathf.Max(0.5f, Height), Color.gray);
            RuinedTotal++;
            Die(DeathReason.Ruined);
        }

        /// <summary>Единственная точка смерти монстра. Чистит всё, что на него ссылается.</summary>
        public void Die(DeathReason reason) => ResolveDefeat(reason, false);

        protected void ResolveDefeat(DeathReason reason, bool keepBody)
        {
            if (Dead) return;
            Dead = true;
            StopAllCoroutines();
            GameEvents.RaiseMonsterDied(this, reason); // DungeonManager / BestiaryCard убирают его из своих списков
            Cleanup();
            Debug.Log($"[Monster] {name} удалён ({reason}). Живых в реестре: {MonsterRegistry.AliveCount}, в кеше: {MonsterRegistry.CacheCount}");
            if (!keepBody) Destroy(gameObject);
        }

        void Cleanup()
        {
            GameEvents.PlayerDied -= OnPlayerDied;
            AttackGate.Release(this);
            if (_registered) { MonsterRegistry.Unregister(this, Id); _registered = false; }
            // руки игрока не должны держать части мёртвого монстра
            foreach (var gp in GetComponentsInChildren<MonsterGrabPoint>())
            {
                if (P != null) { P.Left.ClearIfHolding(gp); P.Right.ClearIfHolding(gp); }
            }
            OnCleanup();
            MonsterCache.Release(Id, name); // ← очистка кеша убитого монстра
            _cache = null;
            Dungeon = null;
            Body = null;
            _stateLabel = null; _lastDisplayedState = null;
        }

        protected virtual void OnCleanup() { }

        /// <summary>Страховка: объект уничтожен вместе с этажом, а Die не вызывался.</summary>
        protected virtual void OnDestroy()
        {
            // Editor-генерация/Prefab Mode не должны посылать игровые события и чистить живой реестр.
            if (!_registered) return; // у Editor-предпросмотра Init не вызывался; runtime cleanup при выходе из Play сохраняется
            if (!Dead)
            {
                Dead = true;
                GameEvents.RaiseMonsterDied(this, DeathReason.Despawned);
                Cleanup();
            }
        }
    }

}
