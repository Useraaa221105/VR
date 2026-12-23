using System.Collections.Generic;
using UnityEngine;

namespace Podz
{
    /// <summary>Настенная подсказка использует те же порции, что и ближайший котёл.</summary>
    public class RecipeScreen : MonoBehaviour
    {
        public static readonly List<RecipeScreen> All = new List<RecipeScreen>();
        public const float W = 1.6f, H = 1.22f;

        public Cauldron Cauldron { get; private set; }
        public Recipe Recipe => Cauldron ? Cauldron.DisplayRecipe : null;
        public int MissingCount => _icons?.Count ?? 0;
        public bool Visible => _root != null && _root.gameObject.activeSelf;
        public Vector3 Center => _root.position;

        [SerializeField] Transform _root;
        RecipeIcons _icons;

        public static RecipeScreen Create(Transform parent, Cauldron c, Vector3 localPos, float yaw)
        {
            var template = Application.isPlaying ? SavedDungeonAssets.Active?.RecipeDisplay : null;
            bool useSaved = template != null && template._root != null;
            var s = useSaved ? Instantiate(template, parent, false) :
                SavedUi.CreateRoot("RecipeScreen").AddComponent<RecipeScreen>();
            if (!useSaved) s.transform.SetParent(parent, false);
            s.Cauldron = c;
            if (!useSaved)
            {
                s._root = new GameObject("Screen").transform;
                s._root.SetParent(s.transform, false);
                s.Build();
            }
            s._root.localPosition = localPos;
            s._root.localRotation = Quaternion.Euler(0, yaw, 0);
            if (Application.isPlaying) All.Add(s);
            return s;
        }
        void OnDestroy() { All.Remove(this); }

        void Build()
        {
            var t = _root;
            Prim.Cube("Frame", t, new Vector3(0, 0, 0.02f), new Vector3(W + 0.08f, H + 0.08f, 0.02f), new Color(0.42f, 0.27f, 0.14f), false);
            var bg = Prim.Cube("Bg", t, new Vector3(0, 0, 0.005f), new Vector3(W, H, 0.01f), new Color(0.09f, 0.08f, 0.07f), false);
            Prim.SetEmission(bg.GetComponent<Renderer>(), new Color(0.03f, 0.025f, 0.02f));
            _root.gameObject.SetActive(false);
        }

        /// <summary>Шаг рецепта → продукт (для шагов-ингредиентов), иначе null.</summary>
        public static ItemId? StepItem(Recipe r, int step) => step >= 1 && step <= r.Items.Length ? r.Items[step - 1] : (ItemId?)null;

        void LateUpdate()
        {
            bool show = Cauldron && Cauldron.isActiveAndEnabled && !Cauldron.Draining &&
                !(DungeonManager.I != null && DungeonManager.I.InDungeon);
            if (show != Visible) _root.gameObject.SetActive(show);
            if (show) Refresh();
        }

        public void Refresh()
        {
            _icons ??= new RecipeIcons(_root, true);
            _icons.Draw(Cauldron, Recipe);
        }
    }

    /// <summary>
    /// Подсветка текущего шага в мире: жёлтая подпрыгивающая стрелка и пульсирующее кольцо там, что делать сейчас
    /// (кувшин, кран воды, полка ледника, доска/гриль, горло котла, стопка мисок, миска, окно, колокольчик).
    /// </summary>
    public class StepMarker : MonoBehaviour
    {
        public static StepMarker I;
        public bool Shown { get; private set; }
        public Vector3 Target { get; private set; }
        public string TargetName { get; private set; } = "";
        Transform _arrow, _ring;
        Cauldron _last;
        static readonly Color Col = new Color(1f, 0.85f, 0.15f);

        public static StepMarker Create(Transform parent)
        {
            var go = new GameObject("StepMarker");
            go.transform.SetParent(parent, false);
            var m = go.AddComponent<StepMarker>();
            I = m;
            m.Build();
            return m;
        }
        void OnDestroy() { if (I == this) I = null; }

        GameObject Bar(Transform p, Vector3 pos, Vector3 size, float rotZ)
        {
            var g = Prim.Cube("MarkBar", p, pos, size, Col, false);
            g.transform.localRotation = Quaternion.Euler(0, 0, rotZ);
            Prim.SetEmission(g.GetComponent<Renderer>(), Col * 1.6f);
            return g;
        }

        void Build()
        {
            _arrow = new GameObject("Arrow").transform; _arrow.SetParent(transform, false);
            Bar(_arrow, new Vector3(0, 0.12f, 0), new Vector3(0.05f, 0.2f, 0.03f), 0);
            Bar(_arrow, new Vector3(-0.045f, 0.02f, 0), new Vector3(0.05f, 0.14f, 0.03f), 45f);
            Bar(_arrow, new Vector3(0.045f, 0.02f, 0), new Vector3(0.05f, 0.14f, 0.03f), -45f);
            _ring = new GameObject("Ring").transform; _ring.SetParent(transform, false);
            for (int i = 0; i < 14; i++)
            {
                float a = i * Mathf.PI * 2f / 14f;
                var g = Prim.Cube("RingSeg", _ring, new Vector3(Mathf.Sin(a) * 0.17f, 0, Mathf.Cos(a) * 0.17f), new Vector3(0.07f, 0.012f, 0.025f), Col, false);
                g.transform.localRotation = Quaternion.Euler(0, a * Mathf.Rad2Deg, 0);
                Prim.SetEmission(g.GetComponent<Renderer>(), Col * 1.6f);
            }
            Show(false);
        }

        void Show(bool on)
        {
            Shown = on;
            if (_arrow.gameObject.activeSelf != on) _arrow.gameObject.SetActive(on);
            if (_ring.gameObject.activeSelf != on) _ring.gameObject.SetActive(on);
        }

        /// <summary>Котёл, для которого подсвечиваем шаг: ближний, иначе последний, пока игрок на кухне.</summary>
        public Cauldron Current
        {
            get
            {
                var P = PlayerRig.I;
                if (P == null || Kitchen.I == null || !Kitchen.I.InKitchen(P.Feet)) { _last = null; return null; }
                var c = Guide.ActiveCauldron();
                if (c != null) _last = c;
                else if (_last == null)
                    foreach (var x in Cauldron.All) if (x != null && x.gameObject.activeInHierarchy && x.State != SoupState.Empty) { _last = x; break; }
                // К4: пришёл заказ, а игрок далеко от котла — всё равно ведём по шагам (к леднику) от первого котла
                if (_last == null && (AnyOrderWaiting() || (WaterPitcher.I != null && WaterPitcher.I.Holder != null)
                    || (Guide.I != null && Guide.I.Tutorial.Active && Guide.I.Tutorial.Step == 6)))
                    foreach (var x in Cauldron.All) if (x != null && x.gameObject.activeInHierarchy) { _last = x; break; }
                return _last;
            }
        }

        public static bool AnyOrderWaiting()
        {
            var gm = GuestManager.I;
            if (gm == null) return false;
            foreach (var g in gm.Guests) if (g != null && g.Waiting && !g.Assigned) return true;
            return false;
        }

        /// <summary>Куда показывать для текущего шага. false — показывать нечего.</summary>
        public bool Compute(out Vector3 pos, out string name)
        {
            pos = Vector3.zero; name = "";
            var P = PlayerRig.I;
            var c = Current;
            if (c == null || P == null) return false;
            var k0 = Kitchen.I;
            var controls = CauldronControls.I;
            if (controls != null)
            {
                if (controls.Draining) return false;
                if (c.State == SoupState.Ruined || c.State == SoupState.Burnt)
                { pos = controls.DrainPosition; name = "рычаг слива обоих котлов"; return true; }
                if (Guide.NeedsHeatChange(c))
                {
                    if (c.CurrentHeat > c.Recipe.Heat)
                    { pos = controls.DraftPosition(c); name = "убавить тягу"; return true; }
                    if (Guide.HoldingFirewood)
                    { pos = ControlHints.XR ? controls.FirePosition(c) : c.MouthPosition; name = "подбросить полено"; return true; }
                    pos = controls.WoodPosition(c); name = "взять полено"; return true;
                }
            }
            // миска уже есть — сначала донести её: миска → окно → колокольчик (как у тренера «Последний шаг»)
            foreach (var b0 in Bowl.All)
            {
                if (b0 == null || b0.Courier != null || b0.ServedTo != null) continue;
                var guest = GuestManager.I != null ? GuestManager.I.Guests.Find(x => x != null && x.Waiting && !x.Assigned && x.Order == b0.Recipe) : null;
                if (b0.IsHeld) { pos = guest != null ? k0.WindowSlot(guest.Table) : k0.WindowPos; name = guest != null ? $"Стол {guest.Table + 1}" : "окно"; return true; }
                if (!k0.InWindow(b0.transform.position)) { pos = b0.transform.position + Vector3.up * 0.05f; name = "миска"; return true; }
                pos = k0.BellPos; name = "колокольчик"; return true;
            }
            var ready = Guide.ReadyPot(c);
            if (ready != null && Bowl.Clean != null)
            {
                bool held = Bowl.Clean.IsHeld;
                pos = held ? ready.MouthPosition : Bowl.CleanPosition;
                name = held ? "зачерпнуть суп" : "взять миску";
                return true;
            }
            if (!c.StirNow && c.NextSpice is Spice kind && SpiceShaker.Find(kind) is SpiceShaker jar)
            {
                pos = jar.Holder ? c.MouthPosition : jar.transform.position + Vector3.up * .23f;
                name = jar.Holder ? "котёл" : Recipes.SpiceName(kind);
                return true;
            }
            var r = c.DisplayRecipe;
            var steps = Guide.RecipeSteps(c, r);
            int cur = Guide.CurrentStep(c, r, steps);
            if (cur < 0) return false;
            var k = Kitchen.I;
            Vector3 mouth = c.transform.position + Vector3.up * 0.95f;
            if (cur == 0)
            {
                var pitcher = WaterPitcher.I;
                if (pitcher == null) return false;
                switch (Guide.NextWaterAction)
                {
                    case Guide.WaterAction.Fill:
                        pos = k.WaterTap.HandlePosition;
                        name = "кран «Вода»";
                        break;
                    case Guide.WaterAction.Pour:
                        pos = c.MouthPosition;
                        name = "котёл";
                        break;
                    default:
                        pos = pitcher.Home + Vector3.up * .2f;
                        name = "кувшин";
                        break;
                }
                return true;
            }
            var item = RecipeScreen.StepItem(r, cur);
            if (item.HasValue)
            {
                var id = item.Value; var info = Items.Get(id);
                Ingredient held = (P.Right.Held as Ingredient);
                if (held == null || held.Id != id) held = P.Left != null ? P.Left.Held as Ingredient : null;
                if (held != null && held.Id != id) held = null;
                if (held != null)
                {
                    if (held.Prepared) { pos = mouth; name = "котёл"; return true; }
                    if (info.Prep == PrepKind.WashOnly || (info.Prep == PrepKind.WashThenKnife && !held.Washed))
                    {
                        pos = P.IsXR ? k.WashPos : k.WaterTap.HandlePosition;
                        name = "кран «Вода»";
                        return true;
                    }
                    if (info.Prep == PrepKind.Grill) { pos = k.GrillPos; name = "гриль"; return true; }
                    pos = k.BoardPos; name = "доска"; return true;
                }
                // продукт уже лежит на кухне — показать на него (подготовленный — в первую очередь)
                Ingredient best = null;
                foreach (var i in Ingredient.All) if (i != null && i.Id == id && i.Available && !i.IsHeld && (best == null || (i.Prepared && !best.Prepared))) best = i;
                if (best != null) { pos = best.FoodPosition + Vector3.up * 0.05f; name = "продукт"; return true; }
                if (Fridge.I != null && Fridge.Count(id) > 0 && Fridge.I.Slots.TryGetValue(id, out var slot)) { pos = slot.transform.position; name = "ледник"; return true; }
                return false; // продукта нет — показывать некуда, экран говорит, где добыть
            }
            if (c.State == SoupState.Cooking || c.State == SoupState.Water) { pos = mouth; name = "котёл"; return true; }
            Bowl bowl = null;
            foreach (var b in Bowl.All) if (b != null && b.Courier == null && b.ServedTo == null) { bowl = b; break; }
            if (bowl == null) return false;
            if (!k.InWindow(bowl.transform.position) || bowl.IsHeld)
            {
                if (bowl.IsHeld) { pos = k.WindowPos; name = "окно"; }
                else { pos = bowl.transform.position + Vector3.up * 0.05f; name = "миска"; }
                return true;
            }
            pos = k.BellPos; name = "колокольчик"; return true;
        }

        void LateUpdate()
        {
            bool modal = HudPanel.ModalOpen || FridgeScreen.IsOpen || BestiaryCard.Open;
            if (modal || !Compute(out var pos, out var name)) { Show(false); TargetName = ""; return; }
            var player = PlayerRig.I;
            if (player != null && player.IsXR && Vector3.Distance(player.HeadPos, pos) < .75f)
            {
                Show(false);
                TargetName = "";
                return;
            }
            Show(true);
            Target = pos; TargetName = name;
            float t = Time.unscaledTime;
            float lift = ControlHints.XR ? .16f : .22f;
            _arrow.position = pos + Vector3.up * (lift + Mathf.Abs(Mathf.Sin(t * 4f)) * .05f);
            var cam = PlayerRig.I != null ? PlayerRig.I.HeadPos : pos + Vector3.back;
            var d = cam - _arrow.position; d.y = 0;
            if (d.sqrMagnitude > 0.001f) _arrow.rotation = Quaternion.LookRotation(-d.normalized);
            _ring.position = pos + Vector3.up * 0.01f;
            _arrow.localScale = Vector3.one * (ControlHints.XR ? .58f : 1f);
            _ring.localScale = Vector3.one * (ControlHints.XR ? .72f : 1f) * (1f + .1f * Mathf.Sin(t * 5f));
            _ring.Rotate(0, 60f * Time.unscaledDeltaTime, 0, Space.World);
        }
    }
}
