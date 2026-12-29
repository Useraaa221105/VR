using System.Collections.Generic;
using UnityEngine;

namespace Podz
{
    public enum SoupState { Empty, Water, Cooking, Ready, Ruined, Burnt }

    /// <summary>Число горящих поленьев и время выгорания у каждой печи свои.</summary>
    public class Hearth
    {
        public const int Capacity = 3;
        public const float BurnTime = 180f;

        // Только игровые изменения: большая ли печь, на сколько ступеней изменился жар.
        internal event System.Action<bool, int> HeatChanged;

        struct Fire
        {
            public int Logs;
            public double Elapsed; // Не накапливаем ошибку float за тысячи кадров до смены уровня.
        }

        // Два полена выдаются при создании кухни, а не при смене этапа или начале дня.
        Fire _large = new Fire { Logs = 2 }, _small = new Fire { Logs = 2 };

        ref Fire Stove(bool large)
        {
            if (large) return ref _large;
            return ref _small;
        }

        public int Count(bool large) => Stove(large).Logs;
        internal float SecondsUntilDrop(bool large)
        {
            ref var fire = ref Stove(large);
            return fire.Logs == 0 ? 0 : Mathf.Clamp((float)(BurnTime - fire.Elapsed), 0, BurnTime);
        }

        internal bool Feed(bool large)
        {
            ref var fire = ref Stove(large);
            if (fire.Logs >= Capacity) return false;
            fire.Logs++;
            fire.Elapsed = 0;
            HeatChanged?.Invoke(large, 1);
            return true;
        }

        internal bool Dampen(bool large)
        {
            ref var fire = ref Stove(large);
            if (fire.Logs == 0) return false;
            fire.Logs--;
            fire.Elapsed = 0;
            HeatChanged?.Invoke(large, -1);
            return true;
        }

        public void Tick(float dt)
        {
            if (dt <= 0 || DTime.Paused) return;
            Burn(true, dt);
            Burn(false, dt);
        }

        void Burn(bool large, float dt)
        {
            ref var fire = ref Stove(large);
            if (fire.Logs == 0) return;
            int before = fire.Logs;
            fire.Elapsed += dt;
            while (fire.Elapsed >= BurnTime && fire.Logs > 0)
            {
                fire.Elapsed -= BurnTime;
                fire.Logs--;
            }
            if (fire.Logs == 0) fire.Elapsed = 0;
            if (fire.Logs != before) HeatChanged?.Invoke(large, fire.Logs - before);
        }

        // У снимка только запасы и таймеры, без слушателей. Восстановление не меняет топку вручную.
        public Hearth Copy() => new Hearth { _large = this._large, _small = this._small };
        public void Restore(Hearth snapshot)
        {
            if (snapshot == null) return;
            _large = snapshot._large;
            _small = snapshot._small;
        }
        public static float Mul(int h) => h <= 0 ? 0f : h == 1 ? 0.5f : h == 2 ? 1f : 1.5f;
    }

    /// <summary>
    /// Котёл: Empty → Water → Cooking → Ready (большой 3 порции, маленький 1) / Ruined / Burnt. Продукт бросают в горло (триггер).
    /// Этап 2+: жар и помешивание (каждые 8 с, окно 5 с, 2 круга половником; ПК — E с половником = 1 круг).
    /// Специи нужны с первого рецепта. Качество: 0 ошибок ★★★, 1 — ★★, 2+ — ★.
    /// </summary>
    public class Cauldron : MonoBehaviour
    {
        public static readonly List<Cauldron> All = new List<Cauldron>();
        static int nextPotId;
        public int PotId { get; } = ++nextPotId;
        public SoupState State { get; private set; }
        public Recipe Recipe { get; private set; }
        public int Portions { get; private set; }
        public bool Large { get; private set; }
        [SerializeField, Min(1)] int largePortions = 3, smallPortions = 1;
        // Регулятор работает всегда. Точное совпадение жара с рецептом требуется с этапа 2.
        public bool DraftUnlocked => _stage >= 2;
        public int CurrentHeat => Kitchen.I != null ? Kitchen.I.Hearth.Count(Large) : 2;
        public int DraftLevel => CurrentHeat;
        public bool Draining { get; private set; }
        Vector3 _soupHome, _floatersHome, _soupScale, _floatersScale;
        Quaternion _floatersRotation;
        public int BatchPortions => Large ? largePortions : smallPortions;
        public Vector3 MouthPosition => transform.TransformPoint(new Vector3(0,1.2f,.05f));
        public float WorldRimY => transform.TransformPoint(new Vector3(0,RimY,0)).y;
        public int Stars => _errors == 0 ? 3 : _errors == 1 ? 2 : 1;

        readonly List<ItemId> _contents = new List<ItemId>();
        public IReadOnlyList<ItemId> Contents => _contents;
        public float Progress01 => Recipe != null && Recipe.CookTime > 0 ? Mathf.Clamp01(_progress / Recipe.CookTime) : 0f;
        readonly Seasoning _spices = new Seasoning();
        readonly List<RecipePortion> _remaining = new List<RecipePortion>();
        Recipe _displayed;
        int _shownRevision = -1;
        SoupState _shownState;

        internal IReadOnlyList<RecipePortion> Remaining(Recipe recipe)
        {
            if (_displayed != recipe || Revision != _shownRevision || State != _shownState)
            {
                _displayed = recipe;
                _shownRevision = Revision;
                _shownState = State;
                if (State == SoupState.Burnt || State == SoupState.Ruined) _remaining.Clear();
                else RecipePortion.Collect(_remaining, recipe, _contents, _spices);
            }
            return _remaining;
        }
        internal Spice? NextSpice => Recipe == null ? null : _spices.Next(Recipe);
        public bool WaitingForSpices => State == SoupState.Cooking && Recipe != null && _progress >= Recipe.CookTime;
        internal bool AcceptsSpices => !Draining && isActiveAndEnabled &&
            (State == SoupState.Water || State == SoupState.Cooking);
        internal int Revision { get; private set; }
        public bool Oversalted => _oversalted;
        RecipeIcons _floating;
        float _progress, _stirAt, _stirWindowUntil, _angleAcc, _lastAngle;
        int _stirs, _errors;
        bool _heatWarned, _oversalted, _unwashed, _hasLastAngle;
        [SerializeField] Renderer _soup;
        LadleCurrent _current;
        Transform _serveSpot;
        int _stage;

        public static Cauldron Create(Transform parent, Vector3 localPos, float yaw, Transform serveSpot, bool large = true)
        {
            var assets = SavedDungeonAssets.Active;
            var prefab = large ? assets?.LargeCauldron : assets?.SmallCauldron;
            if (prefab != null && prefab._soup != null && prefab._icons != null)
            {
                var saved = Instantiate(prefab, parent, false);
                saved.transform.SetLocalPositionAndRotation(localPos, Quaternion.Euler(0, yaw, 0));
                saved._serveSpot = serveSpot;
                saved.Large = large;
                saved.FitBottomCollider();
                saved.Reset(SoupState.Empty);
                All.Add(saved);
                return saved;
            }
            var go = new GameObject("Cauldron");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            var c = go.AddComponent<Cauldron>();
            c._serveSpot = serveSpot; c.Large = large; go.name = large ? "Большой казан" : "Маленький котёл";
            c.Build();
            go.transform.localScale = large ? new Vector3(1.3f,1.05f,1.3f) : new Vector3(.82f,1f,.82f);
            c.FitBottomCollider();
            All.Add(c);
            return c;
        }

        // A PhysX SphereCollider uses the largest axis of a nonuniform scale.
        // The old flattened sphere therefore blocked a drop ABOVE the big pot's rim.
        // Use the static bottom mesh itself: its top stays below the soup and its
        // sides still stop physical objects. Do not change the mouth or its trigger.
        void FitBottomCollider()
        {
            var bottom = transform.Find("PotBottom");
            if (bottom == null || !bottom.TryGetComponent<SphereCollider>(out var sphere) ||
                !sphere.enabled || !bottom.TryGetComponent<MeshFilter>(out var filter) || filter.sharedMesh == null) return;
            var surface = bottom.gameObject.AddComponent<MeshCollider>();
            surface.sharedMesh = filter.sharedMesh;
            surface.sharedMaterial = sphere.sharedMaterial;
            surface.contactOffset = sphere.contactOffset;
            sphere.enabled = false;
        }

        void OnDisable() => _current?.Stop();
        void OnDestroy() { _current?.Dispose(); All.Remove(this); }

        // ---------- внешний вид (баг-лист, пункт 3): каменная печь с открытым огнём + чугунный казан на ножках ----------
        [SerializeField] Transform _flames, _floaters, _steam, _bubbles, _icons;
        [SerializeField] Light _fireLight;
        [SerializeField] TextMesh _heatText;
        [SerializeField] List<Transform> _flameParts = new List<Transform>();
        readonly List<ItemId> _shownFloaters = new List<ItemId>();
        bool _starterFloaters;
        // Retain the authored spacing instead of integrating drift on each piece.
        readonly List<Vector2> _floaterOrigins = new List<Vector2>(24);
        public static readonly Color WaterColor = new Color(0.2f, 0.55f, 1f);
        /// <summary>Цвет содержимого сейчас (для автотеста: вода синяя, суп меняет цвет).</summary>
        public Color ContentColor { get; private set; }
        public int FlameLevel { get; private set; }
        public int FloaterCount => _floaters != null ? _floaters.childCount : 0;
        public bool SteamOn => _steam != null && _steam.gameObject.activeSelf;
        public bool BubblesOn => _bubbles != null && _bubbles.gameObject.activeSelf;
        public string HeatTextNow => _heatText != null ? _heatText.text : "";
        internal void HideLegacyHeatLabel()
        {
            if (_heatText != null) _heatText.gameObject.SetActive(false);
        }
        public int IconsMissing => _floating?.Count ?? 0;
        public const float RimY = 1.14f;
        public bool StirNow => !Draining && _stirWindowUntil > 0 && CurrentHeat > 0;
        /// <summary>К3: сколько кругов половником нужно за одно окно «Мешай!» и сколько длится окно.</summary>
        public const int StirsNeeded = 2;
        public const float StirWindow = 5f, StirNagAfter = 2.5f;
        public int Stirs => _stirs;
        /// <summary>Автотест: открыть окно «Мешай!» прямо сейчас (не ждать 8 с).</summary>
        public void DebugStirSoon() { if (State == SoupState.Cooking) _stirAt = DTime.Now; }
        /// <summary>Нужно ли по рецепту мешать (на этапе 1 — нет).</summary>
        public bool NeedsStir => _stage >= 2;
        /// <summary>Сколько секунд уже открыто окно «Мешай!» (для тренера «Помешай суп — …»).</summary>
        public float StirOpenFor => StirNow ? StirWindow - (_stirWindowUntil - DTime.Now) : 0f;
        /// <summary>Какую клавишу жать, чтобы мешать: с половником в руке — E, иначе сначала взять половник.</summary>
        public static string StirKey()
        {
            var P = PlayerRig.I;
            if (P != null && P.IsXR) return "крути половником в котле";
            bool ladle = P != null && P.Right != null && P.Right.HeldTool != null && P.Right.HeldTool.Type == ToolType.Ladle;
            return ladle ? "E" : $"{Tools.KitchenKey(ToolType.Ladle)}, потом E";
        }

        void Build()
        {
            var t = transform;
            var stone = new Color(0.46f, 0.43f, 0.4f);
            var iron = new Color(0.13f, 0.13f, 0.14f);
            // каменная печь: блок из камней + камни-кольцо очага сверху + дрова
            Prim.Cube("Base", t, new Vector3(0, 0.25f, 0.05f), new Vector3(0.95f, 0.5f, 0.95f), stone);
            for (int i = 0; i < 6; i++) // «кладка» — тёмные швы
                Prim.Cube("Seam", t, new Vector3(0, 0.08f + i * 0.08f, -0.427f), new Vector3(0.96f, 0.012f, 0.01f), stone * 0.6f, false);
            for (int i = 0; i < 10; i++)
            {
                float a = i * Mathf.PI * 2f / 10f;
                Prim.Shape(PrimitiveType.Sphere, "HearthStone", t, new Vector3(Mathf.Sin(a) * 0.4f, 0.53f, 0.05f + Mathf.Cos(a) * 0.4f), new Vector3(0.17f, 0.1f, 0.15f), stone * (0.85f + 0.1f * (i % 3)), false);
            }
            // открытый огонь между печью и казаном: языки пламени, размер = сила огня (1 маленький, 2 средний, 3 большой)
            _flames = new GameObject("Flames").transform; _flames.SetParent(t, false); _flames.localPosition = new Vector3(0, 0.56f, 0.05f);
            for (int i = 0; i < 7; i++)
            {
                float a = i * Mathf.PI * 2f / 6f;
                var pos = i == 6 ? Vector3.zero : new Vector3(Mathf.Sin(a) * 0.16f, 0, Mathf.Cos(a) * 0.16f);
                var col = i % 2 == 0 ? new Color(1f, 0.45f, 0.08f) : new Color(1f, 0.8f, 0.2f);
                var f = Prim.Shape(PrimitiveType.Sphere, "Flame", _flames, pos, new Vector3(0.1f, 0.22f, 0.1f), col, false);
                Prim.SetEmission(f.GetComponent<Renderer>(), col * 2.2f);
                _flameParts.Add(f.transform);
            }
            _fireLight = Prim.PointLight(t, new Vector3(0, 0.75f, -0.3f), new Color(1f, 0.55f, 0.2f), 3f, 1.2f);
            // ножки-тренога казана
            for (int i = 0; i < 3; i++)
            {
                float a = i * Mathf.PI * 2f / 3f + 0.5f;
                var leg = Prim.Shape(PrimitiveType.Cylinder, "PotLeg", t, new Vector3(Mathf.Sin(a) * 0.27f, 0.64f, 0.05f + Mathf.Cos(a) * 0.27f), new Vector3(0.04f, 0.12f, 0.04f), iron, false);
                leg.transform.localRotation = Quaternion.Euler(Mathf.Cos(a) * 12f, 0, -Mathf.Sin(a) * 12f);
            }
            // круглый чугунный казан: шарообразное дно + стенки + толстый обод + две «ушки» + дужка-ручка
            Prim.Shape(PrimitiveType.Sphere, "PotBottom", t, new Vector3(0, 0.86f, 0.05f), new Vector3(0.7f, 0.34f, 0.7f), iron);
            Prim.Shape(PrimitiveType.Cylinder, "PotWall", t, new Vector3(0, 0.96f, 0.05f), new Vector3(0.7f, 0.12f, 0.7f), iron, false);
            for (int i = 0; i < 20; i++)
            {
                float a = i * Mathf.PI * 2f / 20f;
                var seg = Prim.Cube("PotRim", t, new Vector3(Mathf.Sin(a) * 0.35f, RimY - 0.03f, 0.05f + Mathf.Cos(a) * 0.35f), new Vector3(0.12f, 0.06f, 0.05f), iron * 1.4f, false);
                seg.transform.localRotation = Quaternion.Euler(0, a * Mathf.Rad2Deg, 0);
            }
            for (int sd = -1; sd <= 1; sd += 2)
                Prim.Cube("PotEar", t, new Vector3(sd * 0.39f, 1.07f, 0.05f), new Vector3(0.06f, 0.06f, 0.1f), iron * 1.4f, false);
            for (int i = 0; i <= 10; i++)
            {
                float a = Mathf.PI * i / 10f;
                var h = Prim.Cube("PotHandle", t, new Vector3(Mathf.Cos(a) * 0.39f, 1.07f + Mathf.Sin(a) * 0.3f, 0.05f), new Vector3(0.025f, 0.08f, 0.025f), iron * 1.6f, false);
                h.transform.localRotation = Quaternion.Euler(0, 0, a * Mathf.Rad2Deg);
            }
            // содержимое: диск жидкости сверху (видно сверху), плавающие фигурки продуктов, пар, пузыри
            _soup = SoupVisual.Disc(t, new Vector3(0, 1.085f, .05f), .32f, new Color(.08f,.08f,.08f));
            _floaters = new GameObject("Floaters").transform; _floaters.SetParent(t, false); _floaters.localPosition = new Vector3(0, 1.1f, 0.05f);
            _steam = new GameObject("Steam").transform; _steam.SetParent(t, false); _steam.localPosition = new Vector3(0, 1.15f, 0.05f);
            for (int i = 0; i < 5; i++)
            {
                var puff=Prim.Shape(PrimitiveType.Sphere,"Puff",_steam,new Vector3(Mathf.Sin(i*1.3f)*.12f,i*.12f,Mathf.Cos(i*1.7f)*.12f),Vector3.one*.06f,Color.white,false);
                var renderer=puff.GetComponent<Renderer>();renderer.sharedMaterial=GameAssets.I.overlay;
                Prim.SetOverlayColor(renderer,new Color(.9f,.93f,.96f,.13f));
            }
            _bubbles = new GameObject("Bubbles").transform; _bubbles.SetParent(t, false); _bubbles.localPosition = new Vector3(0, 1.09f, 0.05f);
            for (int i = 0; i < 6; i++) Prim.Shape(PrimitiveType.Sphere, "Bubble", _bubbles, new Vector3(Mathf.Sin(i * 2.4f) * 0.2f, 0, Mathf.Cos(i * 2.4f) * 0.2f), Vector3.one * 0.04f, new Color(0.85f, 0.9f, 1f), false);
            var mouth = new GameObject("Mouth");
            mouth.transform.SetParent(t, false);
            mouth.transform.localPosition = new Vector3(0, 1.2f, 0.05f);
            var bc = mouth.AddComponent<BoxCollider>();
            bc.isTrigger = true; bc.size = new Vector3(0.62f, 0.3f, 0.62f);
            mouth.AddComponent<CauldronMouth>().Owner = this;
            _icons = new GameObject("NeedIcons").transform; _icons.SetParent(t, false); _icons.localPosition = new Vector3(0, 1.5f, -0.1f);
            // Панель нужна для шкалы жара и регулятора тяги.
            var panel = new GameObject("Panel").transform;
            panel.SetParent(t, false);
            panel.localPosition = new Vector3(0, 0, -0.52f);
            Prim.Cube("ButtonShelf", panel, new Vector3(0, 0.6f, 0.04f), new Vector3(0.98f, 0.04f, 0.16f), new Color(0.4f, 0.27f, 0.15f), false);
            _heatText = Prim.Text(panel, new Vector3(0f, 0.81f, -0.035f), "", 0.04f, new Color(1f, 0.8f, 0.4f));
            Reset(SoupState.Empty);
        }

        // Стрелка показывает реальное количество топлива. Регулятор может
        // только пригасить одну ступень, но не зажечь огонь из ничего.
        public static int FireButtonPresses;
        internal void LowerDraft()
        {
            if (DTime.Paused || !isActiveAndEnabled || Kitchen.I == null) return;
            FireButtonPresses++;
            if (!Kitchen.I.Hearth.Dampen(Large))
            {
                Hints.Show("Топка пуста. Возьми полено рядом с малой печью", HintPri.Action);
                return;
            }
            Hints.Show(CurrentHeat == 0 ? "Топка погасла. Положи полено, чтобы продолжить" :
                $"Тяга убавлена. Жар {CurrentHeat}/3", HintPri.Action);
        }

        public void SetStage(int stage) => _stage = stage;

        void Reset(SoupState s)
        {
            _current?.Stop();
            KitchenPortion.Drain(this);
            State = s; Recipe = null; Portions = 0; _progress = 0; _errors = 0; _stirs = 0;
            Revision++;
            _suggestion = null;
            _contents.Clear(); _spices.Clear(); _oversalted = false; _unwashed = false; _heatWarned = false;
            _stirWindowUntil = 0;
            ContentColor = s == SoupState.Water ? WaterColor : new Color(0.08f, 0.08f, 0.08f);
            Prim.SetColor(_soup, ContentColor, Color.black);
        }

        void SetContent(Color c, float glow)
        {
            ContentColor = c;
            Prim.SetColor(_soup, c, Color.black);
        }

        internal bool CanAddWater()
        {
            if (Draining) { Hints.Show("Подожди окончания слива", HintPri.Action); return false; }
            if (State == SoupState.Empty) return true;
            var reason = State == SoupState.Water ? "Вода уже налита — клади продукты в котёл" : "Котёл занят — выбери пустой";
            Hints.Show(reason, HintPri.Error);
            KitchenCoach.Forbid(reason);
            return false;
        }

        internal bool TryAddWater(bool playDefaultSound = true)
        {
            if (!CanAddWater()) return false;
            Reset(SoupState.Water);
            if (playDefaultSound) Sfx.Play(SfxId.Pour, transform.position, .6f);
            Hints.Good(ControlHints.ForMode("Вода налита! Q — вернуть кувшин", "Вода налита! Отпусти Grip"));
            return true;
        }

        // До закрытия общего крана сохраняем состояние и состав, но не даём
        // готовить, разливать или занимать даже тот котёл, который уже пуст.
        internal void BeginDrain()
        {
            if (Draining) return;
            _current?.Stop();
            Draining = true;
            _soupHome = _soup.transform.localPosition;
            _soupScale = _soup.transform.localScale;
            _floatersHome = _floaters.localPosition;
            _floatersScale = _floaters.localScale;
            _floatersRotation = _floaters.localRotation;
            _soup.enabled = State != SoupState.Empty;
            _steam.gameObject.SetActive(false);
            _bubbles.gameObject.SetActive(false);
            _icons.gameObject.SetActive(false);
        }

        internal void DrainTo(float amount)
        {
            if (!Draining || State == SoupState.Empty) return;
            var drop = Vector3.down * (.30f * amount);
            // Сначала уходит уровень, затем у дна сужается воронка.
            float width = 1f - .96f * amount * amount;
            _soup.transform.localPosition = _soupHome + drop;
            _soup.transform.localScale = _soupScale * width;
            _floaters.localPosition = _floatersHome + drop;
            _floaters.localScale = _floatersScale * width;
            _floaters.localRotation = Quaternion.AngleAxis(-145f * amount, Vector3.up) * _floatersRotation;
        }

        internal void EndDrain()
        {
            if (!Draining) return;
            Reset(SoupState.Empty);
            _soup.enabled = false;
            _soup.transform.localPosition = _soupHome;
            _soup.transform.localScale = _soupScale;
            _floaters.SetLocalPositionAndRotation(_floatersHome, _floatersRotation);
            _floaters.localScale = _floatersScale;
            ClearFloaters();
            Draining = false;
        }

        void ClearFloaters()
        {
            for (int i = _floaters.childCount - 1; i >= 0; i--)
            {
                var child = _floaters.GetChild(i);
                child.gameObject.SetActive(false);
                child.SetParent(null);
                Destroy(child.gameObject);
            }
            _shownFloaters.Clear();
            _floaterOrigins.Clear();
            _starterFloaters = false;
        }

        internal bool AddSpice(Spice kind)
        {
            if (!AcceptsSpices || DTime.Paused) return false;
            _spices.Add(kind);
            Revision++;
            if (WaitingForSpices) CheckReady();
            return true;
        }

        public void OnIngredient(Ingredient ing)
        {
            if (ing == null || ing.IsHeld || ing.Despawning || ing.Fragmented || ing.Attached) return;
            if (Draining) { Bounce(ing); Hints.Show("Идёт слив. Продукт на столе разлива", HintPri.Action); return; }
            if (ing.Spoiled) { Hints.Show($"{Items.Name(ing.Id)}: {(ing.Dropped ? "упал на пол" : "сгорел")} — в котёл нельзя! {TrashBin.Tip}", HintPri.Error, 4f); KitchenCoach.Forbid("В котёл нельзя: продукт упал/испорчен — в урну"); Bounce(ing); return; }
            if (State == SoupState.Empty) { Hints.Show("Нужна вода: кувшин → левый кран «Вода» → котёл", HintPri.Error); KitchenCoach.Forbid("Сначала налей воду из кувшина"); Bounce(ing); return; }
            if (State != SoupState.Water) { Hints.Show("Котёл занят — слей или дождись готовности", HintPri.Error); Bounce(ing); return; }
            var id = ing.Id;
            bool ok = ing.Prepared;
            if (id == ItemId.MandrakeRoot && !ing.Washed) _unwashed = true;
            ing.Despawn(false); // продукт «утонул» и удалён — ссылка больше нигде не хранится
            AddProduct(id, ok);
        }

        internal void OnPiece(KitchenPiece piece)
        {
            if (piece == null || piece.Spent || piece.Attached || piece.IsHeld) return;
            if (Draining || State != SoupState.Water || piece.Spoiled)
            {
                Bounce(piece);
                Hints.Show(piece.Spoiled ? TrashBin.Tip : Draining ? "Идёт слив" :
                    State == SoupState.Empty ? "Сначала налей воду" : "Котёл занят", HintPri.Error);
                return;
            }
            var ingredient = piece.Source;
            if (!ingredient.Portion.Receive(piece, this)) return;
            AddProduct(ingredient.Id, ingredient.Prepared);
        }

        void AddProduct(ItemId id, bool ok)
        {
            if (!ok) { DragonAdventure.Spoil(1); Ruin($"{Items.Name(id)} не подготовлен(о)"); return; }
            _contents.Add(id);
            _suggestion = null;
            Revision++;
            bool dragon = GameFlow.I != null && GameFlow.I.Save.dragonDefeated;
            var r = Recipes.Match(_contents, _stage, dragon);
            if (r != null)
            {
                Recipe = r; State = SoupState.Cooking; _progress = 0;
                KitchenPortion.Drain(this);
                _stirAt = DTime.Now + 8f;
                SetContent(SoupVisual.IsStarter(r) ? SoupVisual.CookingColor(r, 0) : Color.Lerp(WaterColor, r.SoupColor, 0.35f), 0.4f);
                Hints.Good($"{ShortName(id)} добавлен{Ending(id)}! Варится: {r.Name}", 2.2f);
                if (NextSpice.HasValue) Hints.Show(Guide.SpiceHint(this), HintPri.Tutorial, 4f);
                else if (_stage >= 2) Hints.Show($"Жар: {Recipes.HeatName(r.Heat)}", HintPri.Tutorial, 4f);
            }
            else if (!Recipes.CanBecome(_contents, _stage, dragon)) Ruin("лишний ингредиент — такого рецепта нет");
            else { SetContent(Color.Lerp(WaterColor, ItemTint(id), 0.25f * _contents.Count), 0.5f); Hints.Good($"{ShortName(id)} добавлен{Ending(id)}!"); }
        }

        static readonly Dictionary<ItemId, (string name, string end)> Names = new Dictionary<ItemId, (string, string)>
        {
            { ItemId.SlimeJelly, ("Желе", "о") }, { ItemId.MushroomLegs, ("Ножки гриба", "ы") }, { ItemId.MandrakeRoot, ("Мандрагора", "а") },
            { ItemId.BasiliskMeat, ("Мясо василиска", "о") }, { ItemId.ShellfishMeat, ("Моллюски", "ы") }, { ItemId.MimicMeat, ("Мясо мимика", "о") },
            { ItemId.DragonMeat, ("Мясо дракона", "о") }, { ItemId.Cabbage, ("Капуста", "а") }, { ItemId.Potato, ("Картофель", "") },
            { ItemId.Carrot, ("Морковь", "а") }, { ItemId.Onion, ("Лук", "") },
        };
        public static string ShortName(ItemId id) => Names.TryGetValue(id, out var n) ? n.name : Items.Name(id);
        public static string Ending(ItemId id) => Names.TryGetValue(id, out var n) ? n.end : "";
        /// <summary>Каким цветом продукт подкрашивает воду (суп меняет цвет с каждым продуктом).</summary>
        public static Color ItemTint(ItemId id)
        {
            switch (id)
            {
                case ItemId.SlimeJelly: return new Color(0.55f, 0.95f, 0.6f);
                case ItemId.MushroomLegs: return new Color(0.85f, 0.7f, 0.5f);
                case ItemId.MandrakeRoot: return new Color(0.8f, 0.65f, 0.4f);
                case ItemId.Cabbage: return new Color(0.5f, 0.85f, 0.35f);
                case ItemId.Potato: return new Color(0.95f, 0.85f, 0.55f);
                case ItemId.Carrot: return new Color(1f, 0.55f, 0.15f);
                case ItemId.Onion: return new Color(0.95f, 0.9f, 0.75f);
                default: return new Color(0.75f, 0.4f, 0.3f);
            }
        }

        void Bounce(GrabItem ing)
        {
            if (ing == null) return; // вернуть на стол раздачи рядом (не на пол — иначе продукт «упадёт» и испортится)
            var p = _serveSpot != null ? _serveSpot.position + new Vector3(Random.Range(-0.1f, 0.1f), 0.05f, Random.Range(-0.1f, 0.1f)) : transform.position + transform.rotation * new Vector3(0.6f, 1.0f, -0.6f);
            ing.PlaceAt(p);
        }

        void Ruin(string why)
        {
            State = SoupState.Ruined;
            KitchenPortion.Drain(this);
            DragonAdventure.Spoil(_contents.Count);
            SetContent(new Color(0.35f, 0.38f, 0.25f), 0.1f);
            Hints.Show($"Суп испорчен: {why}. Рычаг на стене опустошит оба котла", HintPri.Error, 4f);
        }

        /// <summary>Один круг половником (ПК: E по котлу с половником в руке).</summary>
        public void StirOnce()
        {
            if (Draining || State == SoupState.Empty) return;
            // A spoon can move water or finished broth too; only the existing
            // cooking-state branch below may credit a stir or affect a recipe.
            if (!ControlHints.XR && !DTime.Paused)
            {
                var ladle = Tool.FindWorldTool(ToolType.Ladle);
                if (ladle && ladle.Holder && !ladle.Holder.Swinging && ladle.Tip)
                {
                    foreach (var other in All) if (other && other != this) other._current?.EndDesktop();
                    (_current ??= new LadleCurrent(_soup)).DesktopTurn(ladle);
                }
            }
            if (State != SoupState.Cooking || WaitingForSpices) return;
            if (CurrentHeat == 0) { Hints.Show("Огонь погас. Подложи полено", HintPri.Action); return; }
            if (_stage < 2) { Hints.Show("В этом рецепте мешать не нужно — просто жди", HintPri.Action, 1.5f); return; }
            if (DTime.Now < _stirWindowUntil) { _stirs++; if (_stirs >= StirsNeeded) { _stirWindowUntil = 0; _stirAt = DTime.Now + 8f; Hints.Good($"Помешано {_stirs}/{StirsNeeded} — отлично!"); } else Hints.Show($"Помешано {_stirs}/{StirsNeeded}", HintPri.Action, 1f); }
            else Hints.Show("Сейчас мешать не нужно — жди сигнала «Мешать»", HintPri.Action, 1.5f);
        }

        void Update()
        {
            if (DungeonManager.I != null && DungeonManager.I.InDungeon)
            {
                _current?.Stop();
                return;
            }
            float dt = DTime.Delta;
            int heat = CurrentHeat;
            if (!Draining && dt > 0 && State == SoupState.Cooking && Recipe != null && !WaitingForSpices)
            {
                _progress += dt * Hearth.Mul(heat);
                if (heat == 0)
                {
                    // Пустая топка останавливает и варку, и отсчёт до помешивания.
                    _stirAt += dt;
                    if (_stirWindowUntil > 0) _stirWindowUntil += dt;
                    _hasLastAngle = false;
                }
                else if (_stage >= 2)
                {
                    if (!_heatWarned && heat != Recipe.Heat && _progress > 2f) { _heatWarned = true; _errors++; Hints.Show($"Жар не тот: нужен {Recipes.HeatName(Recipe.Heat)} (−★)", HintPri.Error); }
                    StirLogic(heat);
                }
                if (WaitingForSpices) CheckReady();
            }
            Visuals(heat);
        }

        /// <summary>Котёл, у которого сейчас показывается табличка: ближайший активный к игроку (табличка ОДНА на кухне).</summary>
        public static Cauldron LabelOwner()
        {
            var P = PlayerRig.I;
            if (P == null || Kitchen.I == null || !Kitchen.I.InKitchen(P.Feet)) return null;
            Cauldron best = null; float bd = 4.5f;
            foreach (var c in All)
            {
                if (c == null || !c.gameObject.activeInHierarchy) continue;
                float d = (c.transform.position - P.Feet).magnitude;
                if (d < bd) { bd = d; best = c; }
            }
            return best;
        }

        int _shownHeat = -1;
        void Visuals(int heat)
        {
            float t = Time.time;
            bool heatChanged = _shownHeat != heat;
            _shownHeat = heat;
            // огонь: размер языков = сила огня
            FlameLevel = heat;
            float size = heat <= 0 ? 0f : heat == 1 ? 0.45f : heat == 2 ? 0.75f : 1.1f;
            if (_flames.gameObject.activeSelf != heat > 0) _flames.gameObject.SetActive(heat > 0);
            if (heat > 0 || heatChanged) for (int i = 0; i < _flameParts.Count; i++)
            {
                float fl = 1f + 0.18f * Mathf.Sin(t * 9f + i * 1.7f);
                _flameParts[i].localScale = new Vector3(0.1f * size, 0.24f * size * fl, 0.1f * size);
                var lp = _flameParts[i].localPosition; lp.y = 0.1f * size * fl; _flameParts[i].localPosition = lp;
            }
            if (_fireLight != null && (heat > 0 || heatChanged)) _fireLight.intensity = heat * 0.6f * (1f + 0.1f * Mathf.Sin(t * 13f));
            if (_heatText != null && heatChanged) _heatText.text = $"Жар {heat}/3 · {(heat <= 0 ? "погас" : heat == 1 ? "маленький" : heat == 2 ? "средний" : "большой")}";
            // вода/суп: цвет меняется по мере варки
            if (State == SoupState.Cooking && Recipe != null) SetContent(SoupVisual.IsStarter(Recipe) ? SoupVisual.CookingColor(Recipe, Progress01) : Color.Lerp(Color.Lerp(WaterColor, Recipe.SoupColor, 0.35f), Recipe.SoupColor, Progress01), 0.35f + 0.1f * Mathf.Sin(t * 3f));
            else if (State == SoupState.Water) Prim.SetColor(_soup, ContentColor, Color.black);
            // плавающие продукты — видно, что уже в котле
            bool hasLiquid = State != SoupState.Empty;
            int want = hasLiquid ? _contents.Count : 0;
            if (_soup.enabled != hasLiquid) _soup.enabled = hasLiquid;
            bool starter = SoupVisual.IsStarter(Recipe);
            bool same = want == _shownFloaters.Count && starter == _starterFloaters;
            for (int i = 0; same && i < want; i++) if (_shownFloaters[i] != _contents[i]) same = false;
            if (!same)
            {
                ClearFloaters();
                _starterFloaters = starter;
                if (starter)
                {
                    SoupVisual.Chunks(_floaters, Recipe.Items, Vector3.zero, .29f);
                    _shownFloaters.AddRange(_contents);
                }
                else for (int i = 0; i < want; i++)
                {
                    var m = FoodModels.BuildPieces(_contents[i], _floaters, 0.13f, 3);
                    foreach (var col in m.GetComponentsInChildren<Collider>()) Destroy(col);
                    float a = i * 2.2f;
                    m.localPosition = new Vector3(Mathf.Cos(a) * 0.15f, 0, Mathf.Sin(a) * 0.15f);
                    _shownFloaters.Add(_contents[i]);
                }
            }
            if (_floaterOrigins.Count != _floaters.childCount)
            {
                _floaterOrigins.Clear();
                for (int i = 0; i < _floaters.childCount; i++)
                {
                    var p = _floaters.GetChild(i).localPosition;
                    _floaterOrigins.Add(new Vector2(p.x, p.z));
                }
            }
            // Both controls drive the same current from the real ladle tip. The
            // current is cosmetic and never advances a recipe or a stir window.
            float dt = DTime.Delta;
            bool moving = false;
            if (!Draining && hasLiquid && dt > 0)
            {
                var ladle = ControlHints.XR || (_current != null && _current.AnimatingHand) ? Tool.FindWorldTool(ToolType.Ladle) : null;
                if (ladle && ladle.Holder && ControlHints.XR) _current ??= new LadleCurrent(_soup);
                moving = _current != null && _current.Step(ladle, dt, ContentColor);
            }
            else if (dt <= 0) _current?.Suspend();
            for (int i = 0; i < _floaters.childCount; i++)
            {
                var ch = _floaters.GetChild(i);
                var lp = ch.localPosition;
                lp.y = (_starterFloaters ? .003f : .015f) * Mathf.Sin(t * 2.5f + i);
                ch.localPosition = moving ? _current.Carry(_floaterOrigins[i], lp.y) : lp;
                ch.Rotate(0, (_starterFloaters ? 4f : 20f) * dt, 0, Space.Self);
            }
            // пар и пузыри: при воде на огне и при варке
            bool hot = !Draining && hasLiquid && heat > 0 && State != SoupState.Ruined;
            if (_steam.gameObject.activeSelf != hot) _steam.gameObject.SetActive(hot);
            bool boil = hot && (State == SoupState.Cooking || State == SoupState.Water || State == SoupState.Ready);
            if (_bubbles.gameObject.activeSelf != boil) _bubbles.gameObject.SetActive(boil);
            if (hot)
                for (int i = 0; i < _steam.childCount; i++)
                {
                    var ch = _steam.GetChild(i);
                    float ph = Mathf.Repeat(t * 0.35f + i / 5f, 1f);
                    ch.localPosition = new Vector3(Mathf.Sin(i * 1.3f + ph * 2f) * 0.13f, ph * 0.6f, Mathf.Cos(i * 1.7f) * 0.12f);
                    ch.localScale = new Vector3(1f,1.6f,1f) * (.04f + ph * .08f) * (1f - ph * .6f);
                    Prim.SetOverlayColor(ch.GetComponent<Renderer>(),new Color(.9f,.93f,.96f,.13f*(1f-ph)));
                }
            if (boil)
                for (int i = 0; i < _bubbles.childCount; i++)
                {
                    var ch = _bubbles.GetChild(i);
                    float ph = Mathf.Repeat(t * (0.8f + heat * 0.3f) + i * 0.37f, 1f);
                    ch.localScale = Vector3.one * (0.015f + 0.05f * ph);
                }
        }

        void LateUpdate()
        {
            bool show = !Draining && LabelOwner() == this && !(DungeonManager.I != null && DungeonManager.I.InDungeon);
            if (_icons.gameObject.activeSelf != show) _icons.gameObject.SetActive(show);
            if (!show) return;
            Prim.FaceTo(_icons, PlayerRig.I.HeadPos);
            _floating ??= new RecipeIcons(_icons, false);
            _floating.Draw(this, DisplayRecipe);
        }

        // Оба вида подсказок читают один выбор рецепта, даже до начала варки.
        Recipe _suggestion;
        float _nextSuggestion;
        internal Recipe DisplayRecipe
        {
            get
            {
                if (Recipe != null) return Recipe;
                if (_suggestion == null || Time.unscaledTime >= _nextSuggestion)
                {
                    _suggestion = Guide.CookableRecipe(this);
                    _nextSuggestion = Time.unscaledTime + .15f;
                }
                return _suggestion;
            }
        }

        void StirLogic(int heat)
        {
            if (_stirWindowUntil == 0 && DTime.Now >= _stirAt) { _stirWindowUntil = DTime.Now + StirWindow; _stirs = 0; _angleAcc = 0; _hasLastAngle = false; Hints.Show(ControlHints.ForMode(
                $"Помешай! {Tools.KitchenKey(ToolType.Ladle)} → E по котлу",
                $"Помешай половником: {StirsNeeded} круга внутри котла"), HintPri.Action); }
            if (_stirWindowUntil > 0)
            {
                // ПК уже засчитал нажатие E. Анимацию руки не засчитываем как второй круг.
                var ladle = ControlHints.XR ? Tool.FindWorldTool(ToolType.Ladle) : null;
                if (ladle != null && ladle.Holder != null)
                {
                    var local = transform.InverseTransformPoint(ladle.Tip.position);
                    if (Mathf.Abs(local.x) < 0.3f && Mathf.Abs(local.z) < 0.3f && local.y > .96f && local.y < 1.35f)
                    {
                        float a = Mathf.Atan2(local.z, local.x) * Mathf.Rad2Deg;
                        if (_hasLastAngle) _angleAcc += Mathf.Abs(Mathf.DeltaAngle(_lastAngle, a));
                        _lastAngle = a; _hasLastAngle = true;
                        if (_angleAcc >= 360f) { _angleAcc -= 360f; StirOnce(); } // один круг —360°, остаток не теряем
                    }
                    else _hasLastAngle = false;
                }
                if (_stirWindowUntil > 0 && DTime.Now > _stirWindowUntil)
                {
                    _stirWindowUntil = 0; _stirAt = DTime.Now + 8f;
                    if (heat >= 3) { State = SoupState.Burnt; DragonAdventure.Spoil(_contents.Count); SetContent(new Color(0.05f, 0.04f, 0.03f), 0f); Hints.Show("Пригорело! Рычаг на стене опустошит оба котла", HintPri.Error, 4f); return; }
                    _errors++;
                    Hints.Show("Не помешал (−★)", HintPri.Error);
                }
            }
        }

        void CheckReady()
        {
            _progress = Recipe.CookTime;
            _stirWindowUntil = 0;
            _hasLastAngle = false;
            if (NextSpice.HasValue) return;

            _oversalted = _spices.Oversalted(Recipe);
            State = SoupState.Ready;
            DragonAdventure.Dish();
            Portions = BatchPortions; // объём котла, независимо от заказов: 3 / 1
            Sfx.Play(SfxId.Ding, transform.position, .6f);
            SetContent(Recipe.SoupColor, 0f);
            Hints.Show($"Готово: {Recipe.Name} {new string('★', Stars)}{(_oversalted ? " (пересолено)" : "")} · {Guide.BowlHint()}", HintPri.Window, 4f);
        }

        internal bool ReadyToScoop => isActiveAndEnabled && !Draining &&
            State == SoupState.Ready && Portions > 0 && Recipe != null;

        internal bool CanScoop()
        {
            if (ReadyToScoop) return true;
            var reason = Draining ? "Идёт слив обоих котлов" : WaitingForSpices ? Guide.SpiceHint(this) :
                State == SoupState.Cooking ? "Суп ещё варится" : "Сначала свари суп";
            Hints.Show(reason, HintPri.Action);
            return false;
        }

        internal bool TryScoop(Bowl bowl)
        {
            if (DTime.Paused || bowl == null || !CanScoop() ||
                !bowl.Fill(Recipe, Stars, _oversalted || _unwashed)) return false;
            Portions--;
            if (Portions == 0) Reset(SoupState.Empty);
            Sfx.Play(SfxId.Pour, MouthPosition, .6f);
            InteractionFeedback.Emit(MouthPosition, bowl.Holder, true);
            Hints.Good("Суп в миске! Поставь её под номером стола на окне раздачи");
            return true;
        }

        // И служебный вход идёт через обычное действие, без выдачи порции в обход миски.
        public void ServePortion()
        {
            if (Bowl.Clean != null && Bowl.Clean.IsHeld) Bowl.Clean.BeginScoop(this);
            else Hints.Show(Guide.BowlHint(), HintPri.Action);
        }
    }
}
