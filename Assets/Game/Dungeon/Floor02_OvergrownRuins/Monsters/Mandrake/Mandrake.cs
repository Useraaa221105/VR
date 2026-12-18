using UnityEngine;

namespace Podz
{
    /// <summary>Мандрагора (−2). Листья над землёй. Спит → Настороже → Схвачена → Срезана → корень рукой.</summary>
    public class Mandrake : Monster
    {
        [SerializeField] MonsterGrabPoint _leaves, _root;
        [SerializeField] GameObject _leavesGo, _rootGo;
        HandController _leafHand;
        const float LeafPullHeight = .25f;
        internal BoxCollider CutZone { get; private set; }
        public const float HoldTime = 3f;   // пункт 12: окно — 3 с держишь листья до среза
        [SerializeField, Min(0)] float holdTime = HoldTime;
        public const float WiltTime = 3f;  // через сколько завянет срезанный корень
        [SerializeField, Min(0)] float wiltTime = WiltTime;
        public float HoldWindowSeconds => holdTime;
        public float RootWindowSeconds => wiltTime;

        [Header("Мандрагора не ходит. Настройки реакции и крика")]
        [SerializeField, Min(0f), Tooltip("Радиус предупреждения при подходе стоя; не наносит урон.")] float standingAlertRange = 3f;
        [SerializeField, Range(0f, Dmg.Max)] float timeoutCryDamage = Dmg.MandrakeScream;
        [SerializeField, Range(0f, Dmg.Max)] float pulledCryDamage = Dmg.MandrakePulled;
        [SerializeField, Tooltip("Замена 3D-крика. Пусто = прежний лицензированный крик; очередь атак и слышимость сохраняются.")] AudioClip cryClip;
        [Header("Коллайдер основания листьев")]
        [SerializeField, Tooltip("После выпечки можно изменить BoxCollider в режиме Prefab. Пусто = прежний резервный коллайдер.")] BoxCollider authoredCutZone;

        protected override void Build()
        {
            Height = 0.3f; Radius = 0.18f;
            _leavesGo = Prim.Cube("Leaves", transform, new Vector3(0, 0.13f, 0), new Vector3(0.3f, 0.25f, 0.3f), new Color(0.25f, 0.75f, 0.2f));
            HitZone.Add(_leavesGo, this, Zone.Leaves);
            _leaves = MonsterGrabPoint.Add(_leavesGo, this);
            _rootGo = Prim.Cube("Root", transform, new Vector3(0, -0.2f, 0), new Vector3(0.18f, 0.3f, 0.18f), new Color(0.85f, 0.65f, 0.4f));
            _rootGo.GetComponent<Renderer>().enabled = false;
            _rootGo.GetComponent<Collider>().enabled = false;
            _root = MonsterGrabPoint.Add(_rootGo, this, false);
            CreateCutZone();
            PrepareLeafCue();
            SetState("Спит");
        }

        protected override void OnSavedModelBound()
        {
            if (_leaves == null || _root == null || _leavesGo == null || _rootGo == null ||
                _leaves.Owner != this || _root.Owner != this ||
                !_leavesGo.transform.IsChildOf(transform) || !_rootGo.transform.IsChildOf(transform))
                throw new System.InvalidOperationException("Mandrake: потеряны ссылки Leaves/Root сохранённой модели.");
            if (authoredCutZone == null) CreateCutZone();
            else
            {
                var hitZone = authoredCutZone.GetComponent<HitZone>();
                if (!authoredCutZone.transform.IsChildOf(transform) || hitZone == null || hitZone.Owner != this || hitZone.Zone != Zone.Leaves)
                    throw new System.InvalidOperationException("Мандрагора: коллайдер среза должен иметь собственный HitZone листьев.");
                CutZone = authoredCutZone;
            }
            PrepareLeafCue();
            SetState("Спит");
        }

#if UNITY_EDITOR
        public void BakeCutZoneForEditor()
        {
            if (Application.isPlaying || !HasSavedGeometry)
                throw new System.InvalidOperationException("Нужен сохранённый префаб мандрагоры вне Play Mode.");
            if (authoredCutZone == null) CreateCutZone();
        }
#endif

        void CreateCutZone()
        {
            var zone = new GameObject("MandrakeCutZone");
            zone.transform.SetParent(transform, false);
            zone.transform.localPosition = new Vector3(0f, .045f, 0f);
            CutZone = zone.AddComponent<BoxCollider>();
            CutZone.size = new Vector3(.14f, .06f, .14f);
            CutZone.isTrigger = true;
            HitZone.Add(zone, this, Zone.Leaves);
#if UNITY_EDITOR
            if (!Application.isPlaying) authoredCutZone = CutZone;
#endif
        }


        Transform _leafVisual;
        Renderer _leafVeins, _leafBlades;
        Color _veinBase, _bladeBase;
        Quaternion _leafRest;
        float _leafCue;
        void PrepareLeafCue()
        {
            _leaves.VerticalReleasePullHeight = LeafPullHeight;
            _leafVisual = _leavesGo.transform.Find("BroadMandrakeLeafVisual");
            if (_leafVisual == null) return;
            _leafRest = _leafVisual.localRotation;
            _leafVeins = _leafVisual.Find("MergedLeafVeins")?.GetComponent<Renderer>();
            if (_leafVeins != null && _leafVeins.sharedMaterial != null)
                _veinBase = _leafVeins.sharedMaterial.color;
            else _leafVeins = null;
            _leafBlades = _leafVisual.Find("PointedBroadLeaves")?.GetComponent<Renderer>();
            if (_leafBlades != null && _leafBlades.sharedMaterial != null)
                _bladeBase = _leafBlades.sharedMaterial.color;
            else _leafBlades = null;
            var mound = _leafVisual.Find("SoftEarthMound")?.GetComponent<Renderer>();
            if (mound != null) Prim.SetColor(mound, new Color(.255f,.201f,.121f));
        }

        void UpdateLeafCue(float dt)
        {
            if (_leafVisual == null) return;
            // The silhouette stays camouflaged at a distance. Near the player,
            // only the rendered leaves rustle; the grip and cut colliders stay put.
            float target = State == "Настороже" || State == "Спит"
                ? 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.85f, 2.35f, DistToPlayer)) : 0f;
            float old = _leafCue;
            _leafCue = Mathf.MoveTowards(old, target, dt * 3.5f);
            if (_leafCue == 0 && old == 0) return;
            float phase = Time.time * 6f + Id * .73f;
            _leafVisual.localRotation = _leafRest * Quaternion.Euler(
                Mathf.Sin(phase) * 4.5f * _leafCue, 0f, Mathf.Sin(phase * .64f) * 5.5f * _leafCue);
            if (_leafVeins != null)
                Prim.SetColor(_leafVeins, Color.Lerp(_veinBase, new Color(.43f,.63f,.19f), _leafCue * .42f));
            if (_leafBlades != null)
                Prim.SetColor(_leafBlades, Color.Lerp(_bladeBase, new Color(.305f,.449f,.156f), _leafCue * .58f));
        }

        bool _standingInRange;
        void CheckApproach()
        {
            // Дополнительное правило пользователя: стоя в прежней зоне3м, даже медленно.
            // Это звук предупреждения, НЕ атака. Захват/срез не переводим в другое состояние.
            bool standing = DistToPlayer < standingAlertRange && !P.Crouched;
            bool entered = standing && !_standingInRange;
            _standingInRange = standing;
            if (!entered || (State != "Спит" && State != "Настороже" && State != "Схвачена")) return;
            if (State != "Схвачена") SetState("Настороже"); // захват в том же кадре не отменяем
            MandrakeCry.Enqueue(transform.position + Vector3.up * .35f, 0f,
                Dungeon != null ? Dungeon.WorldRoot : null, Id, true, cryClip);
            Hints.Show("Мандрагора кричит: присядь для тихого подхода", HintPri.Action);
        }

        protected override void Tick(float dt)
        {
            CheckApproach();
            UpdateLeafCue(dt);
            switch (State)
            {
                case "Спит":
                    NoGlow();
                    // Вход стоя обработан однократно в CheckApproach; расстояние присевшего не тревожит её.
                    break;
                case "Настороже":
                    NoGlow(); // пункт 9: бить ещё нельзя — зелёный
                    if (StateTime > 2f) SetState("Спит"); // стоя рядом не запускаем новую атаку/крик каждые2с
                    break;
                case "Схвачена":
                    Window(); // пункт 9: листья схвачены — жёлтый, режь тесаком (таймер над ней)
                    WindowTimer(holdTime - StateTime, holdTime);
                    if (_leaves.Held && _leaves.PullUp > LeafPullHeight) { Scream(pulledCryDamage); Ruin(ControlHints.ForMode("Выдернул рано. Сначала срежь листья тесаком (3).", "Выдернул рано. Удерживай листья и срежь их тесаком.")); return; }
                    if (StateTime >= holdTime) ExpireGrip();
                    break;
                case "Срезана":
                    Window();
                    WindowTimer(wiltTime - StateTime, wiltTime);
                    if (StateTime > wiltTime) Ruin(ControlHints.ForMode("Корень завял. Срезал листья — сразу схвати корень (E).", "Корень завял. После среза сразу схвати его кнопкой Grip."));
                    break;
            }
        }

        public override HuntStep Hunt()
        {
            switch (State)
            {
                case "Схвачена": return HuntStep.Of(3, 4, $"Держишь! Срежь основание листьев тесаком — {Rmb}!", CutZone.transform, true);
                case "Срезана": return HuntStep.Of(4, 4, $"Срезано! {GrabCmd} — вытяни корень!", _rootGo.transform, true, true);
                default: return HuntStep.Of(2, 4, $"Подойди тихо ({CrouchCmd}) и {(IsXR ? "схвати листья рукой" : "ЖМИ E — схвати листья")}", _leavesGo.transform, DistToPlayer < 2f);
            }
        }

        float _lastCry = -99f;
        void Scream(float dmg)
        {
            if(Time.time-_lastCry<3f) return;
            _lastCry=Time.time;
            MandrakeCry.Enqueue(transform.position+Vector3.up*.35f,dmg,Dungeon!=null?Dungeon.WorldRoot:null,Id,clip:cryClip);
            FX.Sparkle(Center,new Color(.9f,.75f,.35f));
            Hints.Show("А-А-А-А! Крик мандрагоры", HintPri.Danger);
        }

        void ExpireGrip()
        {
            _leaves.ForceDrop();
            _leafHand = null;
            Scream(timeoutCryDamage);
            SetState("Настороже");
            Hints.Show("Не успел срезать — схвати листья снова", HintPri.Error);
        }

        public override void OnGrab(MonsterGrabPoint p, HandController hand)
        {
            if (hand == null || !ReferenceEquals(hand.Held, p)) return;
            if (p == _leaves && (State == "Спит" || State == "Настороже"))
            {
                _leafHand = hand;
                SetState("Схвачена");
                Hints.Show($"Держишь! Срежь тесаком горизонтально — {holdTime:0} с{ControlHints.ForMode(" (ПКМ)", "")}", HintPri.Window);
            }
            else if (p == _root && State == "Срезана")
            {
                if (StateTime < wiltTime) Capture(ItemId.MandrakeRoot);
                else Ruin("Корень завял — хватай его сразу после среза");
            }
        }

        public override void OnGrabRelease(MonsterGrabPoint p, HandController hand, bool pulled)
        {
            if (p != _leaves || State != "Схвачена") return;
            _leafHand = null;
            if (pulled) { Scream(pulledCryDamage); Ruin(ControlHints.ForMode("Выдернул рано. Сначала срежь листья тесаком (3).", "Выдернул рано. Удерживай листья и срежь их тесаком.")); }
            else SetState("Настороже");
        }

        public override void OnHit(HitInfo h, Zone zone)
        {
            if (h.Type == ToolType.Cleaver)
            {
                if (Dead) return;
                if (State == "Срезана") { ReportHuntHit(h, "grab-window", "Вытяни открытый корень"); return; }
                if (h.Speed < 1.5f) { ReportHuntHit(h, "too-slow", "Размахнись сильнее перед срезом"); return; }
                if (State != "Схвачена" || !_leaves.Held || _leafHand == null || !ReferenceEquals(_leafHand.Held, _leaves))
                {
                    RuinFromHit(h, "leaves-not-held", "Сначала схвати листья свободной рукой");
                    return;
                }
                if (_leaves.PullUp > LeafPullHeight) { Scream(pulledCryDamage); RuinFromHit(h, "leaves-pulled", "Не выдёргивай листья до среза"); return; }
                if (StateTime >= holdTime) { ReportHuntHit(h, "window-closed"); ExpireGrip(); return; }
                var cutter = h.Tool != null ? h.Tool.Holder : null;
                if (cutter == null || cutter == _leafHand || !ReferenceEquals(cutter.Held, h.Tool))
                { ReportHuntHit(h, "wrong-hand", "Держи листья одной рукой, режь другой"); return; }
                if (!h.Horizontal) { ReportHuntHit(h, "wrong-direction", "Режь горизонтально в любую сторону"); return; }
                if (!h.Edge) { ReportHuntHit(h, "wrong-edge", "Режь лезвием, не плашмя"); return; }
                if (zone != Zone.Leaves || h.Collider != CutZone)
                { ReportHuntHit(h, "wrong-zone", "Целься в основание листьев"); return; }
                _leaves.ForceDrop();
                _leafHand = null;
                CutZone.enabled = false;
                _leavesGo.SetActive(false);
                _rootGo.transform.localPosition = new Vector3(0, 0.15f, 0);
                _rootGo.GetComponent<Renderer>().enabled = true;
                _rootGo.GetComponent<Collider>().enabled = true;
                _root.Active = true;
                SetState("Срезана");
                ReportHuntHit(h, "mandrake-cut", IsXR ? "Срезано! Вытяни корень рукой" : "Срезано! Вытяни корень · E", true);
            }
            else if (h.IsHuntingTool && h.Speed >= 1f) RuinFromHit(h, "wrong-tool", "Мандрагора испорчена. Листья срезают тесаком");
        }
    }
}
