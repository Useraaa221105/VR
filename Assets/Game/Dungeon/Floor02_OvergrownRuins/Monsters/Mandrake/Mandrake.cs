using UnityEngine;

namespace Podz
{
    /// <summary>Мандрагора (−2). Листья над землёй. Спит → Настороже → Схвачена → Срезана → корень рукой.</summary>
    public class Mandrake : Monster
    {
        [SerializeField] MonsterGrabPoint _leaves, _root;
        [SerializeField] GameObject _leavesGo, _rootGo;
        HandController _leafHand;
        internal BoxCollider CutZone { get; private set; }
        public const float HoldTime = 3f;   // пункт 12: окно — 3 с держишь листья до среза
        [SerializeField, Min(0)] float holdTime = HoldTime;
        public const float WiltTime = 3f;  // через сколько завянет срезанный корень
        [SerializeField, Min(0)] float wiltTime = WiltTime;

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
            SetState("Спит");
        }

        protected override void OnSavedModelBound()
        {
            if (_leaves == null || _root == null || _leavesGo == null || _rootGo == null ||
                _leaves.Owner != this || _root.Owner != this ||
                !_leavesGo.transform.IsChildOf(transform) || !_rootGo.transform.IsChildOf(transform))
                throw new System.InvalidOperationException("Mandrake: потеряны ссылки Leaves/Root сохранённой модели.");
            CreateCutZone();
            SetState("Спит");
        }

        void CreateCutZone()
        {
            var zone = new GameObject("MandrakeCutZone");
            zone.transform.SetParent(transform, false);
            zone.transform.localPosition = new Vector3(0f, .045f, 0f);
            CutZone = zone.AddComponent<BoxCollider>();
            CutZone.size = new Vector3(.14f, .06f, .14f);
            CutZone.isTrigger = true;
            HitZone.Add(zone, this, Zone.Leaves);
        }

        bool _standingInRange;
        void CheckApproach()
        {
            // Дополнительное правило пользователя: стоя в прежней зоне3м, даже медленно.
            // Это звук предупреждения, НЕ атака. Захват/срез не переводим в другое состояние.
            bool standing = DistToPlayer < 3f && !P.Crouched;
            bool entered = standing && !_standingInRange;
            _standingInRange = standing;
            if (!entered || (State != "Спит" && State != "Настороже" && State != "Схвачена")) return;
            if (State != "Схвачена") SetState("Настороже"); // захват в том же кадре не отменяем
            MandrakeCry.Enqueue(transform.position + Vector3.up * .35f, 0f,
                Dungeon != null ? Dungeon.WorldRoot : null, Id, true);
            Hints.Show("Мандрагора кричит: присядь для тихого подхода", HintPri.Action);
        }

        protected override void Tick(float dt)
        {
            CheckApproach();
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
                    if (_leaves.Held && _leaves.PullUp > 0.25f) { Scream(Dmg.MandrakePulled); Ruin("ты выдернул её, не срезав листья — она закричала и испортилась. Сначала срежь тесаком (клавиша 3)"); return; }
                    if (StateTime >= holdTime) ExpireGrip();
                    break;
                case "Срезана":
                    Window();
                    WindowTimer(wiltTime - StateTime, wiltTime);
                    if (StateTime > wiltTime) Ruin("корень слишком долго ждал и завял. Срезал листья — сразу вытягивай корень (E)");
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
            MandrakeCry.Enqueue(transform.position+Vector3.up*.35f,dmg,Dungeon!=null?Dungeon.WorldRoot:null,Id);
            FX.Sparkle(Center,new Color(.9f,.75f,.35f));
            Hints.Show("А-А-А-А! Крик мандрагоры", HintPri.Danger);
        }

        void ExpireGrip()
        {
            _leaves.ForceDrop();
            _leafHand = null;
            Scream(Dmg.MandrakeScream);
            SetState("Настороже");
            Hints.Show("Не успел срезать — схвати листья снова", HintPri.Error);
        }

        public override void OnGrab(MonsterGrabPoint p, HandController hand)
        {
            if (hand == null || hand.Held != p) return;
            if (p == _leaves && (State == "Спит" || State == "Настороже"))
            {
                _leafHand = hand;
                SetState("Схвачена");
                Hints.Show($"Держишь! Срежь тесаком горизонтально — {holdTime:0} с (ПК: ПКМ)", HintPri.Window);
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
            if (pulled) { Scream(Dmg.MandrakePulled); Ruin("ты выдернул её, не срезав листья — она закричала и испортилась. Сначала срежь тесаком (клавиша 3)"); }
            else SetState("Настороже");
        }

        public override void OnHit(HitInfo h, Zone zone)
        {
            if (h.Type == ToolType.Cleaver)
            {
                if (State == "Срезана" || Dead) return;
                if (h.Speed < 1.5f) { Hints.Show("Слишком слабо — режь тесаком от 1,5 м/с", HintPri.Error); return; }
                if (State != "Схвачена" || !_leaves.Held || _leafHand == null || _leafHand.Held != _leaves)
                {
                    Ruin("Листья не удерживаются — сначала схвати их свободной рукой");
                    return;
                }
                if (_leaves.PullUp > .25f) { Scream(Dmg.MandrakePulled); Ruin("Не выдёргивай листья до среза"); return; }
                if (StateTime >= holdTime) { ExpireGrip(); return; }
                var cutter = h.Tool != null ? h.Tool.Holder : null;
                if (cutter == null || cutter == _leafHand || cutter.Held != h.Tool)
                { Hints.Show("Удерживай листья одной рукой, режь тесаком другой", HintPri.Error); return; }
                if (!h.Horizontal) { Hints.Show("Режь горизонтально, слева направо или наоборот", HintPri.Error); return; }
                if (!h.Edge) { Hints.Show("Режь лезвием, а не плашмя", HintPri.Error); return; }
                if (zone != Zone.Leaves || h.Collider != CutZone)
                { Hints.Show("Целься в основание листьев у земли", HintPri.Error); return; }
                _leaves.ForceDrop();
                _leafHand = null;
                CutZone.enabled = false;
                _leavesGo.SetActive(false);
                _rootGo.transform.localPosition = new Vector3(0, 0.15f, 0);
                _rootGo.GetComponent<Renderer>().enabled = true;
                _rootGo.GetComponent<Collider>().enabled = true;
                _root.Active = true;
                SetState("Срезана");
                Hints.Show("Срезано! Вытяни корень рукой (ПК: E)", HintPri.Window);
            }
            else if (h.IsHuntingTool && h.Speed >= 1f) Ruin("этим инструментом её разбили в щепки. Мандрагору срезают только тесаком (клавиша 3)");
        }
    }
}
