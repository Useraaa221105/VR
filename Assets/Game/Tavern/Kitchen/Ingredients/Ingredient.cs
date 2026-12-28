using System.Collections.Generic;
using UnityEngine;

namespace Podz
{
    /// <summary>
    /// Продукт на кухне. Подготовка: нож/тесак/молоток по доске, промывка под струёй воды (1 с), гриль (4 с).
    /// Неподготовленный в котле = испорченный суп. Упавший на пол НЕ исчезает: он «испорчен» — поднять E (в любом месте кухни) и выбросить в урну.
    /// Все продукты в статическом списке, который чистится в OnDestroy (кеш не копит удалённые объекты).
    /// </summary>
    public partial class Ingredient : KitchenGrabItem, IHittable
    {
        public static readonly List<Ingredient> All = new List<Ingredient>();
        public const int MaxFree = 40;

        [field: SerializeField] public ItemId Id { get; private set; }
        public bool Prepared { get; private set; }
        public bool Washed { get; private set; }
        public bool Rinsing => !Washed && _washT > 0f;
        public bool Burnt { get; private set; }
        /// <summary>Упал на пол — испорчен: в котёл и под нож нельзя, только в урну (TrashBin).</summary>
        public bool Dropped { get; private set; }
        public bool Spoiled => Dropped || Burnt;
        public bool ReturnsToFridge => !Fridge.Infinite(Id) && !Burnt && _hits == 0;
        public static int DropCount;
        public int Hits => _hits;
        int _hits;
        bool _despawning;
        public bool Cleaned { get; private set; }
        Vector3 _cleanTip;
        bool _hasCleanTip;
        float _cleanDistance;
        internal bool MushroomOnBoard => Id == ItemId.MushroomLegs && isActiveAndEnabled && !_despawning &&
            !Prepared && !Spoiled && !IsHeld && Kitchen.I != null &&
            (VrKitchen ? Kitchen.I.Board != null && Kitchen.I.Board.SupportsCut(this) : Kitchen.I.OnBoard(transform.position));

        // On desktop the hand coroutine owns the whole gesture. Only VR measures a manual scrape.
        void CleanMushroom()
        {
            var player = PlayerRig.I;
            if (Cleaned || !MushroomOnBoard || player == null || !player.IsXR) { _hasCleanTip = false; return; }
            var knife = Tool.FindWorldTool(ToolType.Knife);
            if (knife == null || knife.Holder == null || knife.Tip == null || Mathf.Abs(knife.BladeNormal.y) < .7f || Vector3.Distance(knife.Tip.position, transform.position) > .18f)
            { _hasCleanTip = false; return; }
            var tip = player.transform.InverseTransformPoint(knife.Tip.position);
            if (_hasCleanTip)
            {
                var move = tip - _cleanTip;
                // Считаем фактический путь ножа около продукта, не «длину» из вызова метода/телепорта инструмента.
                if (move.magnitude < .18f && Mathf.Abs(move.y) < .04f) _cleanDistance += new Vector2(move.x, move.z).magnitude;
            }
            _cleanTip = tip; _hasCleanTip = true;
            TavernFoodArt.UpdatePrep(_model, Id, Mathf.Clamp01(_cleanDistance / .15f));
            if (_cleanDistance >= .15f) MarkCleaned();
        }

        void MarkCleaned()
        {
            Cleaned = true;
            TavernFoodArt.UpdatePrep(_model, Id, 1);
            if (VrKitchen) InteractionFeedback.Emit(transform.position, Tool.FindWorldTool(ToolType.Knife)?.Holder);
            Hints.Show(ControlHints.ForMode("Ножки очищены — теперь два реза (ЛКМ ×2)",
                "Ножки очищены — теперь два реза ножом сверху вниз"), HintPri.Action);
            Refresh();
        }

        internal void FinishMushroomStroke(HandController hand, bool clean)
        {
            if (!MushroomOnBoard || hand == null || hand.HeldTool?.Type != ToolType.Knife) return;
            if (clean)
            {
                if (!Cleaned) MarkCleaned();
                else Hints.Show("Ножки уже очищены — режь ЛКМ", HintPri.Action);
                return;
            }
            if (!Cleaned) { Hints.Show("Сначала очисти ножки (ПКМ), затем режь (ЛКМ ×2)", HintPri.Action); return; }
            RecordCut(transform.position, hand, hand.HeldTool.BladeNormal);
        }

        public bool Despawning => _despawning;
        float _washT, _grillT, _floorT;
        Renderer _r;
        [SerializeField] Transform _model;
        DesktopSlices _slices;
        internal DesktopSlices DesktopCutParts => _slices;
        public int Pieces => Fragmented ? Portion.Ledger.Total : VrKitchen ? 1 : (_slices?.Count ?? 1);
        [SerializeField] TextMesh _label;
        ItemInfo _info;

        public static Ingredient Spawn(ItemId id, Vector3 pos)
        {
            if (All.Count >= MaxFree) { Hints.Show($"На кухне уже {MaxFree} продуктов — используй их", HintPri.Error); return null; }
            var info = Items.Get(id);
            var prefab = SavedDungeonAssets.Active?.FindIngredient(id);
            if (prefab != null && prefab._model != null && prefab._label != null)
            {
                var saved = Instantiate(prefab, pos, Quaternion.identity);
                saved._info = info;
                saved.Rb = saved.GetComponent<Rigidbody>();
                saved.InstallModel();
                saved.Prepared = info.Prep == PrepKind.None;
                SavedDungeonAssets.RestoreText(saved.gameObject);
                saved.Refresh();
                All.Add(saved);
                return saved;
            }
            // корень без масштаба: невидимый коллайдер-коробка + узнаваемая фигурка продукта (FoodModels)
            var go = new GameObject(info.Name);
            go.transform.position = pos;
            var bc = go.AddComponent<BoxCollider>(); bc.size = new Vector3(0.14f, 0.1f, 0.14f);
            var ing = go.AddComponent<Ingredient>();
            ing.Id = id; ing._info = info;
            ing.SetupPhysics(0.3f);
            ing._model = FoodModels.Build(id, go.transform, 0.14f);
            ing._model.localPosition = new Vector3(0, -0.05f, 0);
            ing.InstallModel();
            ing._label = Prim.Text(go.transform, new Vector3(0, 0.16f, 0), "", 0.03f, Color.white);
            ing.Prepared = info.Prep == PrepKind.None;
            ing.Refresh();
            All.Add(ing);
            return ing;
        }

        void OnDestroy()
        {
            _slices?.Dispose();
            All.Remove(this);
            if (!_despawning) Portion?.Dispose();
        }

        public string Status => Id == ItemId.MushroomLegs && !Cleaned && !Spoiled ? ControlHints.ForMode("ПКМ — очистить, ЛКМ ×2 — нарезать", "провести ножом плашмя 15 см, потом 2 реза") : Burnt ? "сгорело — в урну" : Dropped ? "упал — в урну" : Prepared ? "готово" : _info.Prep == PrepKind.WashThenKnife && !Washed ? "помыть" : _info.Prep == PrepKind.WashOnly ? "промыть" :
            _info.Prep == PrepKind.Grill ? "на гриль" : $"{_hits}/{_info.Hits}";

        void Refresh()
        {
            if (_label != null) _label.text = $"{_info.Name}\n({Status})";
            if (_slices == null) return;
            // Preserve desktop shapes across a temporary input switch, without
            // adding any colliders/ingredients or interfering with the XR ledger.
            bool display = !VrKitchen && _slices.Count > 1;
            _slices.Show(display);
            _model.gameObject.SetActive(!display);
        }

        void Update()
        {
            if (Fragmented) { Portion.Tick(); return; }
            SyncInputShape(true);
            _slices?.Step(DTime.Delta);
            if (_label != null && PlayerRig.I != null)
            {
                Prim.FaceTo(_label.transform, PlayerRig.I.HeadPos);
                _label.gameObject.SetActive((PlayerRig.I.HeadPos - transform.position).sqrMagnitude < 9f);
            }
            if (DTime.Delta <= 0) return;
            var k = Kitchen.I;
            if (k == null) return;
            CleanMushroom();
            // Только реальная струя питьевой воды. Прервали контакт или
            // заняли излив сосудом — нужна новая непрерывная секунда.
            if (!Washed && !Spoiled && !_despawning &&
                (_info.Prep == PrepKind.WashOnly || _info.Prep == PrepKind.WashThenKnife) &&
                k.WaterTap != null && k.WaterTap.TryRinse(transform.position))
            {
                _washT += DTime.Delta;
                TavernFoodArt.UpdatePrep(_model, Id, Mathf.Clamp01(_washT));
                if (_washT >= 1f)
                {
                    Washed = true;
                    if (_info.Prep == PrepKind.WashOnly) Prepared = true;
                    Hints.Show($"{_info.Name}: " + (Prepared ? "промыто" : "промыто, теперь на доску"), HintPri.Action);
                    Sfx.Play(SfxId.Splash, transform.position, 0.5f);
                    if (VrKitchen) InteractionFeedback.Pulse(transform.position, Holder);
                    Refresh();
                }
            }
            else if (_washT > 0f)
            {
                _washT = 0f;
                if (!Washed) TavernFoodArt.UpdatePrep(_model, Id, 0f);
            }
            // гриль
            if (_info.Prep == PrepKind.Grill && !IsHeld && k.OnGrill(transform.position) && !Burnt)
            {
                _grillT += DTime.Delta;
                TavernFoodArt.UpdatePrep(_model, Id, _grillT <= 4f ? _grillT / 4f : 1f + (_grillT - 4f) / 8f);
                if (!Prepared && _grillT >= 4f && VrKitchen) InteractionFeedback.Emit(transform.position, null, true);
                if (Mathf.Repeat(_grillT, 0.8f) < DTime.Delta) Sfx.Play(SfxId.Sizzle, transform.position, 0.5f);
                if (!Prepared && _grillT >= 4f) { Prepared = true; Hints.Show("Драконье мясо обжарено — снимай!", HintPri.Window); Refresh(); }
                else if (_grillT >= 12f) { Burnt = true; Prepared = false; Hints.Show("Мясо сгорело!", HintPri.Error); Refresh(); }
            }
            // упало на пол → испорчено (не исчезает: поднять E и выбросить в урну)
            if (!IsHeld && !Attached && transform.position.y < k.FloorY + 0.3f && k.InKitchen(transform.position))
            {
                _floorT += DTime.Delta;
                if (!Dropped && _floorT > 0.15f) MarkDropped();
            }
            else _floorT = 0;
            // вылетел из кухни (сквозь стену, в зал) — вернуть на пол перед столом, чтобы его можно было поднять
            if (!IsHeld && (transform.position.y < -2f || (transform.position.y < 0.5f && !k.InKitchen(transform.position) && !k.InWindow(transform.position))))
                PlaceAt(k.transform.TransformPoint(new Vector3(-0.6f, 0.1f, 1.9f)));
        }

        public void MarkDropped()
        {
            if (Dropped) return;
            Dropped = true; DropCount++;
            Hints.Show($"{_info.Name} упал на пол! Подними{ControlHints.ForMode(" (E)", " кнопкой Grip")} — {TrashBin.Tip.ToLower()}", HintPri.Error, 4f);
            Refresh();
        }

        /// <summary>Убрать продукт. Если это мясо монстра и оно не испорчено — вернуть в ледник.</summary>
        public void Despawn(bool returnToFridge)
        {
            if (_despawning) return;
            _despawning = true;
            KitchenBoard.Forget(this);
            Portion?.Dispose();
            _slices?.Dispose();
            All.Remove(this);
            foreach (var col in GetComponentsInChildren<Collider>()) col.enabled = false;
            if (returnToFridge && ReturnsToFridge) Inventory.Fridge.Add(Id, 1);
            if (IsHeld) Holder.ForceRelease();
            Destroy(gameObject);
        }

        public void OnToolHit(HitInfo h)
        {
            if (_despawning || Fragmented || VrKitchen) return;
            if (Spoiled) { if (h.Speed > 0.5f) Hints.Show($"{_info.Name}: {(Dropped ? "упал на пол" : "сгорел")} — выброси в урну и возьми новый", HintPri.Error); return; }
            if (Prepared) return;
            var k = Kitchen.I;
            bool onBoard = k != null && !IsHeld && k.OnBoard(transform.position);
            PrepKind need = _info.Prep == PrepKind.WashThenKnife ? PrepKind.Knife : _info.Prep;
            ToolType? tool = need == PrepKind.Knife ? ToolType.Knife : need == PrepKind.Cleaver ? ToolType.Cleaver : need == PrepKind.Hammer ? ToolType.Hammer : (ToolType?)null;
            if (tool == null) { if (h.Speed > 0.5f) Hints.Show($"{_info.Name}: {_info.PrepText}", HintPri.Action); return; }
            if (h.Type != tool.Value)
            {
                if (h.Speed > 0.5f)
                {
                    Hints.Show($"{_info.Name}: нужен {Tools.Name(tool.Value)}", HintPri.Error);
                    string verb = tool.Value == ToolType.Knife ? "не режут" : tool.Value == ToolType.Cleaver ? "не рубят" : "не отбивают";
                    string key = ControlHints.ForMode(" (" + Tools.KitchenKey(tool.Value) + ")", "");
                    KitchenCoach.Forbid($"Этим {verb} — возьми {Tools.Name(tool.Value).ToLower()}{key}");
                }
                return;
            }
            if (!onBoard) { Hints.Show("Положи на разделочную доску", HintPri.Error); KitchenCoach.Forbid(ControlHints.ForMode("Не на весу — сначала положи продукт на доску (E)", "Сначала положи продукт на доску и отпусти Grip")); return; }
            // A desktop sweep aimed at a neighbour must not prepare these stems incidentally.
            if (Id == ItemId.MushroomLegs && h.Tool != null && h.Tool.Holder != null && PlayerRig.I != null && !PlayerRig.I.IsXR) return;
            if (Id == ItemId.MushroomLegs && !Cleaned) { Hints.Show(ControlHints.ForMode("Ножки на доске: сначала ПКМ, потом режь", "Сначала проведи ножом плашмя 15 см"), HintPri.Action); return; }
            if (tool == ToolType.Knife && (!h.Down || !h.Edge || Mathf.Abs(h.BladeNormal.y) > .5f))
            {
                string correction = !h.Down ? "Веди нож сверху вниз" : "Поверни лезвие вертикально и режь кромкой";
                Hints.Show(ControlHints.ForMode("Режь ножом сверху вниз (ЛКМ)", correction), HintPri.Error);
                return;
            }
            if (_info.Prep == PrepKind.WashThenKnife && !Washed) { Hints.Show("Сначала промой под краном «Вода»", HintPri.Error); KitchenCoach.Forbid("Сначала промой под краном «Вода», потом режь"); return; }
            float min = tool == ToolType.Knife ? 0.8f : 1.5f;
            if (h.Speed < min) { Hints.Show("Рез слишком медленный — проведи инструментом быстрее", HintPri.Error); return; }
            RecordCut(h.Point, h.Tool?.Holder, h.BladeNormal);
        }

        void RecordCut(Vector3 point, HandController hand, Vector3 bladeNormal)
        {
            bool hammer = _info.Prep == PrepKind.Hammer;
            if (!hammer && CutSurface && CutSurface.sharedMesh)
            {
                _slices ??= new DesktopSlices(this, CutSurface);
                // Geometry and preparation are committed together. Merely
                // refreshing a label, grabbing or switching modes never cuts.
                if (!_slices.Split(point, bladeNormal)) return;
            }
            _hits++;
            InteractionFeedback.Emit(point, hand);
            if (hammer) TavernFoodArt.UpdatePrep(_model, Id, (float)_hits / _info.Hits, point);
            Sfx.Play(hammer ? SfxId.Strike : SfxId.Chop, transform.position);
            if (_hits >= _info.Hits)
            {
                Prepared = true;
                Hints.Show(hammer ? "Панцирь расколот — неси мясо в котёл" : $"{_info.Name}: нарезано — неси в котёл", HintPri.Action);
            }
            Refresh();
        }
    }
}
