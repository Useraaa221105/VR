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
        Vector3 _from, _to;
        float _floorY;
        Vector3 _visualRest;
        float _compression;
        int _shake;
        MonsterGrabPoint _faceGrip;
        HandController _faceHand;
        Vector3 _gripStart;
        Renderer _faceMarker;
        TextMesh _faceInstruction;
        static readonly Color FaceReady = new Color(.88f, 1f, .30f);
        static readonly Color FaceHeld = new Color(.30f, 1f, .76f);
        const float SafeHeadDistance = .30f;
        internal bool IsFaceGrip(MonsterGrabPoint point) => point == _faceGrip && State == "На лице";
        const float DetachTravel = .18f;
        float _stunnedAt = -10f;
        public const float StunTime = 2f;
        public const float MinimumSpatulaSpeed = 1.5f;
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
                    Wander(0.4f, dt);
                    if (CanSeePlayer(6f)) SetState("Преследует");
                    break;
                case "Преследует":
                    NoGlow();
                    Face(ToPlayerFlat, dt);
                    if (DistToPlayer > 9f) SetState("Покой");
                    else if (DistToPlayer < 2.2f) SetState("Готовится");
                    else Move(ToPlayerFlat, 1.1f, dt);
                    break;
                case "Готовится":
                    Telegraph();
                    if (StateTime > 1f)
                    {
                        _from = transform.position; _floorY = _from.y;
                        SetState("Прыжок");
                    }
                    break;
                case "Прыжок":
                {
                    NoGlow();
                    float t = Mathf.Clamp01(StateTime / 0.5f);
                    var p = Vector3.Lerp(_from, _to, t);
                    p.y += Mathf.Sin(t * Mathf.PI) * 0.5f;
                    if (Rays.Blocked(transform.position, p, transform))
                    {
                        _from = transform.position;
                        SetState("Падает");
                        break;
                    }
                    transform.position = p;
                    if (t >= 1f)
                    {
                        if ((P.HeadPos - Vector3.up * 0.2f - _to).magnitude < 0.6f) SetState("На лице");
                        else { _from = transform.position; SetState("Падает"); }
                    }
                    break;
                }
                case "На лице":
                {
                    UpdateFacePose();
                    DamagePlayer(Dmg.SlimePerSec * dt, IsXR ? "слайм душит" : "слайм душит (E ×3 — сорвать)");
                    if (Dead || State != "На лице") return;

                    if (IsXR)
                    {
                        if (_faceHand != null && CanDetach())
                        {
                            SetState("В руке");
                            Hints.Show("Слайм оторван. Отпусти грип, чтобы уронить его", HintPri.Window);
                        }
                    }
                    else
                    {
                        if (DIn.Down(Key.E)) _shake++;
                        if (_shake >= 3 || StateTime > 6f)
                            StartFalling(P.HeadPos + Flat(P.HeadForward).normalized * .9f);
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
            var zone = Prim.Sphere("FaceGrip", transform, Vector3.zero, Vector3.one * .095f, FaceReady);
            _faceMarker = Prim.Hud(zone.GetComponent<Renderer>());
            Prim.SetOverlayColor(_faceMarker, FaceReady);
            _faceInstruction = Prim.Text(zone.transform, Vector3.zero, "", .25f, Color.white);
            _faceInstruction.transform.localPosition = Vector3.up * .86f;
            _faceInstruction.GetComponent<Renderer>().sharedMaterial = Prim.HudTextMaterial;
            zone.AddComponent<SphereCollider>().isTrigger = true;
            _faceGrip = MonsterGrabPoint.Add(zone, this, false);
            _faceGrip.GrabFilter = hand => IsXR && State == "На лице" && hand != null && hand.Held == null &&
                Vector3.Distance(hand.transform.position, P.HeadPos) >= SafeHeadDistance;
            zone.SetActive(false);
        }

        void UpdateFacePose()
        {
            var cam = P.Cam.transform;
            transform.position = IsXR ? cam.TransformPoint(new Vector3(0f, -.53f, .36f)) : cam.position + cam.forward * .15f - Vector3.up * .2f;
            var offset = new Vector3(0f, -.16f, .55f);
            _faceGrip.transform.SetPositionAndRotation(cam.TransformPoint(offset), cam.rotation);
        }

        Vector3 HandFromHead() =>
            P.transform.InverseTransformVector(_faceHand.transform.position - P.HeadPos);

        bool CanDetach()
        {
            var offset = HandFromHead();
            // The hand and head are compared in tracking space, so moving the rig cannot pull the slime.
            return Vector3.Dot(offset - _gripStart, _gripStart.normalized) >= DetachTravel;
        }

        public override void OnGrab(MonsterGrabPoint point, HandController hand)
        {
            if (point != _faceGrip || State != "На лице" || hand.Held != point) return;
            _faceHand = hand;
            _gripStart = HandFromHead();
            UpdateGripCue(true);
            InteractionFeedback.Emit(point.transform.position, hand, true);
            Hints.Show("Держи грип и оттяни руку от лица", HintPri.Danger);
        }

        public override void OnGrabRelease(MonsterGrabPoint point, HandController hand, bool pulled)
        {
            if (point != _faceGrip || hand != _faceHand) return;
            if (State == "В руке") StartFalling(hand.transform.position - Vector3.up * .15f);
            else if (State == "На лице") Hints.Show("Грип отпущен — схвати метку и потяни снова", HintPri.Danger);
            _faceHand = null;
            if (_faceGrip != null && _faceGrip.gameObject.activeSelf) UpdateGripCue(false);
        }

        void UpdateGripCue(bool held)
        {
            var color = held ? FaceHeld : FaceReady;
            Prim.SetOverlayColor(_faceMarker, color);
            _faceInstruction.text = held ? "Оттяни руку от лица" : "Схвати · Grip";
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
            if (_faceGrip != null && _faceGrip.gameObject.activeSelf) UpdateGripCue(false);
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
                "Готовится" => .28f * Mathf.Clamp01(StateTime),
                "Прыжок" => -.22f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(StateTime / .5f)),
                "Падает" => -.10f,
                "Оглушён" => .26f,
                "Преследует" => Mathf.Sin(DTime.Now * 13f) * .13f,
                _ => Mathf.Sin(DTime.Now * 4f) * .05f
            };
            _compression = Mathf.Lerp(_compression, shape, 1f - Mathf.Exp(-18f * dt));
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
                _col.enabled = false;
                UpdateFacePose();
                _faceGrip.Active = IsXR;
                _faceGrip.gameObject.SetActive(IsXR);
                if (IsXR) UpdateGripCue(false);
                Hints.Show(IsXR ? "Слайм на лице! Схвати светлую метку перед собой свободной рукой" : "Слайм на лице! Нажми E три раза", HintPri.Danger);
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
                transform.position = new Vector3(transform.position.x, _floorY, transform.position.z);
            SetState("Покой");
        }

        protected override void OnCleanup() => ClearFaceGrip();
    }
}
