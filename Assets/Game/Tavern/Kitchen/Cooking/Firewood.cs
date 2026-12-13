using UnityEngine;

namespace Podz
{
    /// <summary>Сухое полено из возобновляемой поленницы. В руке нет твёрдых коллайдеров.</summary>
    public sealed class Firewood : MonoBehaviour, IGrabbable
    {
        // Сначала ближний верхний ряд: это наиболее удобная цель для указателя рецепта.
        static readonly Vector3[] Stack =
        {
            new Vector3(-.005f, .589f, .040f), new Vector3(.005f, .589f, -.040f),
            new Vector3(.008f, .520f, .080f), new Vector3(0, .520f, 0), new Vector3(-.008f, .520f, -.080f)
        };

        Transform _rack;
        BoxCollider _pickup;
        Vector3 _slot;
        Quaternion _orientation;
        public HandController Holder { get; private set; }
        public Vector3 Home => _rack.TransformPoint(_slot);

        internal static Firewood[] InstallRack(Transform room)
        {
            var rack = new GameObject("FirewoodRack").transform;
            rack.SetParent(room, false);
            rack.SetLocalPositionAndRotation(new Vector3(-3.18f, 0, -1.435f), Quaternion.Euler(0, 90, 0));
            if (!AddModel(rack, "FirewoodRack"))
                Prim.Cube("Basket", rack, new Vector3(0, .24f, 0), new Vector3(.54f, .48f, .37f),
                    new Color32(108, 68, 40, 255), false);
            var baseBox = rack.gameObject.AddComponent<BoxCollider>();
            baseBox.center = Vector3.up * .237f;
            baseBox.size = new Vector3(.53f, .474f, .355f);
            Prim.Cube("Plaque", rack, new Vector3(0, .37f, .187f), new Vector3(.32f, .085f, .02f),
                new Color32(69, 39, 27, 255), false);
            var label = Prim.Text(rack, new Vector3(0, .37f, .199f), "ДРОВА", .054f, new Color32(255, 218, 154, 255));
            label.transform.localRotation = Quaternion.Euler(0, 180, 0);

            var logs = new Firewood[Stack.Length];
            for (int i = 0; i < logs.Length; i++)
            {
                var log = new GameObject("Полено").AddComponent<Firewood>();
                log._rack = rack;
                log._slot = Stack[i];
                log._orientation = Quaternion.Euler(0, i % 2 == 0 ? 0 : 180, 0);
                AddLogArt(log.transform, false);
                log._pickup = log.gameObject.AddComponent<BoxCollider>();
                log._pickup.isTrigger = true;
                log._pickup.size = new Vector3(.40f, .078f, .078f);
                log.ReturnHome();
                logs[i] = log;
            }
            return logs;
        }

        static bool AddModel(Transform parent, string key)
        {
            var prefab = Resources.Load<GameObject>("PodzKitchenArt/" + key);
            if (prefab == null) return false;
            KitchenArt.PrepareModel(Instantiate(prefab, parent, false));
            return true;
        }

        internal static void AddLogArt(Transform parent, bool burning)
        {
            if (AddModel(parent, burning ? "FirewoodBurning" : "Firewood")) return;
            var color = burning ? new Color32(95, 42, 25, 255) : new Color32(155, 95, 46, 255);
            var log = Prim.Shape(PrimitiveType.Cylinder, "Log", parent, Vector3.zero,
                new Vector3(.08f, .20f, .08f), color, false);
            log.transform.localRotation = Quaternion.Euler(0, 0, 90);
        }

        public bool CanGrab(HandController hand) =>
            hand != null && Holder == null && !hand.Swinging && !DTime.Paused && isActiveAndEnabled;

        public void Grab(HandController hand)
        {
            Holder = hand;
            InteractionFeedback.Emit(Home, hand);
            _pickup.enabled = false;
            transform.SetParent(hand.transform, false);
            transform.SetLocalPositionAndRotation(Vector3.zero, ControlHints.XR ? Quaternion.identity : Quaternion.Euler(0, -26, 8));
            Hints.Show(ControlHints.ForMode("Полено: E по котлу или печи · Q вернуть",
                "Поднеси полено к топке и отпусти Grip"), HintPri.Action);
        }

        public void ReturnHome()
        {
            if (Holder != null) Holder.ClearIfHolding(this);
            Holder = null;
            transform.SetParent(_rack, false);
            transform.SetLocalPositionAndRotation(_slot, _orientation);
            _pickup.enabled = true;
        }

        public void Release(HandController hand, Vector3 velocity)
        {
            if (Holder != hand) return;
            TryFeedNearby();
            if (Holder != null) ReturnHome(); // мимо, нет отслеживания либо топка уже полна
        }

        internal bool TryFeedNearby()
        {
            if (Holder == null || !Holder.TrackingAvailable || DTime.Paused) return false;
            foreach (var pot in Cauldron.All)
            {
                if (pot == null || !pot.isActiveAndEnabled) continue;
                // Считаем и концы полена. Контроллер не нужно просовывать в коллайдер печи.
                var p = transform.position;
                var end = transform.right * .18f;
                if (!Firebox.Contains(pot, p) && !Firebox.Contains(pot, p + end) && !Firebox.Contains(pot, p - end)) continue;
                TryFeed(pot);
                return true;
            }
            return false;
        }

        public bool TryFeed(Cauldron pot)
        {
            if (Holder == null || !Holder.TrackingAvailable || DTime.Paused || Kitchen.I == null ||
                pot == null || !pot.isActiveAndEnabled) return false;
            if (!Kitchen.I.Hearth.Feed(pot.Large))
            {
                Hints.Show(ControlHints.ForMode("Топка полна: 3/3. Q — вернуть полено, E по регулятору — убавить жар",
                    "Топка полна: 3/3. Убавь тягу или подожди"), HintPri.Action);
                return false;
            }

            var at = Firebox.WorldPosition(pot);
            InteractionFeedback.Emit(at, Holder, true);
            Sfx.Play(SfxId.Sizzle, at, .52f);
            Hints.Good($"{(pot.Large ? "Большая" : "Малая")} печь: жар {pot.CurrentHeat}/3");
            ReturnHome();
            return true;
        }

        void OnDestroy() { if (Holder != null) Holder.ClearIfHolding(this); }
    }

    /// <summary>Три гнезда в нижней топке. Графика всегда следует за числом поленьев в Hearth.</summary>
    internal sealed class Firebox
    {
        static readonly Vector3 Entrance = new Vector3(0, .17f, -.58f);
        static readonly Vector3[] Sockets =
        {
            new Vector3(-.026f, .120f, -.478f), new Vector3(.035f, .148f, -.400f), new Vector3(0, .19627f, -.46183f)
        };
        readonly Transform[] _fuel = new Transform[Hearth.Capacity];
        readonly Transform[] _flame = new Transform[3];
        readonly Transform _opening;
        int _shown = -1;
        float _slide, _time;
        public Vector3 Position => _opening.position;
        public static Vector3 WorldPosition(Cauldron pot) => pot.transform.TransformPoint(Entrance);

        internal Firebox(Cauldron pot)
        {
            var root = pot.transform;
            foreach (Transform child in root)
                if (child.name == "Log" && child.TryGetComponent<Renderer>(out var renderer))
                    renderer.enabled = false; // в старых префабах дрова были несменяемой декорацией

            _opening = new GameObject("Firebox").transform;
            _opening.SetParent(root, false);
            _opening.localPosition = Entrance;
            // Область перед проёмом для прицела стоящего игрока. Не задевает специи и не толкает игрока.
            var hit = _opening.gameObject.AddComponent<BoxCollider>();
            hit.isTrigger = true;
            hit.size = new Vector3(.54f, .206f, .24f);
            for (int i = 0; i < Sockets.Length; i++)
            {
                var log = new GameObject("BurningLog" + (i + 1)).transform;
                log.SetParent(root, false);
                log.SetLocalPositionAndRotation(Sockets[i], Quaternion.Euler(0, i == 1 ? 180 : 0, 0));
                Firewood.AddLogArt(log, true);
                _fuel[i] = log;
            }
            for (int i = 0; i < _flame.Length; i++)
            {
                var color = i == 1 ? new Color(1f, .72f, .12f) : new Color(1f, .30f, .04f);
                var f = Prim.Shape(PrimitiveType.Sphere, "FireboxFlame", root,
                    new Vector3((i - 1) * .102f, .17f, -.448f), Vector3.one * .05f, color, false);
                Prim.SetEmission(f.GetComponent<Renderer>(), color * 2.2f);
                _flame[i] = f.transform;
            }
            Step(pot.CurrentHeat, 0);
        }

        // У декоративного FBX нет коллайдеров. Обод, ушки, ножки и резную панель
        // учитываем только для ПК с поленом, не создавая преград остальным предметам.
        static readonly Bounds[] ArtTargets =
        {
            new Bounds(new Vector3(0, .82f, .05f), new Vector3(.77f, .64f, .77f)),
            new Bounds(new Vector3(0, 1.07f, .05f), new Vector3(.95f, .10f, .25f)),
            new Bounds(new Vector3(0, .53f, -.50f), new Vector3(.98f, .49f, .21f))
        };

        internal static Cauldron AimedStove(Ray view, float reach, RaycastHit first)
        {
            var hit = first.collider;
            var target = hit != null ? hit.GetComponentInParent<Cauldron>() : null;
            // Общий рычаг и предметы на соседнем столике сохраняют прямое попадание.
            if (hit != null && target == null && (hit.GetComponentInParent<Pressable>() != null ||
                hit.GetComponentInParent<IGrabbable>() != null)) return null;

            float limit = hit != null ? first.distance : reach;
            foreach (var pot in Cauldron.All)
            {
                if (pot == null || pot == target || !pot.isActiveAndEnabled) continue;
                // У котлов разный неравномерный масштаб. Сравниваем вход в объём
                // с первым физическим препятствием и другими котлами в мировых метрах.
                var t = pot.transform;
                var direction = t.InverseTransformVector(view.direction);
                var ray = new Ray(t.InverseTransformPoint(view.origin), direction);
                float unitsPerMetre = direction.magnitude;
                foreach (var part in ArtTargets)
                {
                    if (!part.IntersectRay(ray, out float d) || d < 0 || d >= limit * unitsPerMetre) continue;
                    limit = d / unitsPerMetre;
                    target = pot;
                }
            }
            return target;
        }

        internal static bool Contains(Cauldron pot, Vector3 world)
        {
            var p = pot.transform.InverseTransformPoint(world);
            if (Mathf.Abs(p.x) > .32f) return false;
            bool lower = p.y >= .035f && p.y <= .325f && p.z >= -.77f && p.z <= -.28f;
            bool upper = p.y >= .48f && p.y <= .72f && p.z >= -.36f && p.z <= .28f;
            return lower || upper;
        }

        internal void Step(int heat, float dt)
        {
            if (heat != _shown)
            {
                _slide = _shown >= 0 && heat > _shown ? 1f : 0f;
                _shown = heat;
                for (int i = 0; i < _fuel.Length; i++)
                {
                    _fuel[i].gameObject.SetActive(i < heat);
                    _fuel[i].localPosition = Sockets[i];
                }
                foreach (var flame in _flame) flame.gameObject.SetActive(heat > 0);
            }
            if (heat == 0) return;
            if (_slide > 0)
            {
                _slide = Mathf.MoveTowards(_slide, 0, dt / .23f);
                _fuel[heat - 1].localPosition = Sockets[heat - 1] + Vector3.back * (.13f * _slide * _slide);
            }
            _time += dt;
            for (int i = 0; i < _flame.Length; i++)
            {
                float size = .035f + heat * .018f + .013f * Mathf.Sin(_time * 11f + i * 2.4f);
                _flame[i].localScale = new Vector3(.026f, size, .018f);
                _flame[i].localPosition = new Vector3((i - 1) * .102f, .149f + .53f * size, -.448f);
            }
        }
    }
}
