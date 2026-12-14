using UnityEngine;

namespace Podz
{
    public enum DrinkKind { Empty, Water, LightAle, DarkAle }

    /// <summary>Настенный кран. На ПК выбирается лучом E, в VR — положением сосуда или курком.</summary>
    public sealed class TavernTap : MonoBehaviour
    {
        static readonly TavernTap[] Taps = new TavernTap[4];
        public static TavernTap Find(DrinkKind kind) => Taps[(int)kind];
        public DrinkKind Kind { get; private set; }
        public Vector3 Outlet => transform.TransformPoint(new Vector3(0, -.070f, .245f));
        public Vector3 RinsePoint => Outlet - Vector3.up * .35f;
        public Vector3 HandlePosition => transform.TransformPoint(new Vector3(0, .118f, .119f));
        public Pressable Interaction { get; private set; }
        public bool IsFlowing => _jet.gameObject.activeSelf;

        Transform _jet, _handle;
        Quaternion _closed;
        KitchenLiquidSound _fillSound;
        LiquidVessel _client;
        int _rinseFrame = -1;

        public static string DrinkName(DrinkKind kind) => kind switch
        {
            DrinkKind.Water => "вода",
            DrinkKind.LightAle => "светлый эль",
            DrinkKind.DarkAle => "тёмный эль",
            _ => "пусто"
        };

        internal static Color ColorOf(DrinkKind kind) => kind switch
        {
            DrinkKind.LightAle => new Color32(232, 162, 55, 255),
            DrinkKind.DarkAle => new Color32(103, 46, 25, 255),
            _ => new Color32(56, 139, 195, 255)
        };

        internal static TavernTap Create(Transform parent, Vector3 localPosition, float yaw, DrinkKind kind)
        {
            var tap = new GameObject("Tap_" + kind).AddComponent<TavernTap>();
            tap.transform.SetParent(parent, false);
            tap.transform.SetLocalPositionAndRotation(localPosition, Quaternion.Euler(0, yaw, 0));
            tap.Kind = kind;
            tap.Build();
            Taps[(int)kind] = tap;
            return tap;
        }

        void OnDestroy()
        {
            if (Taps[(int)Kind] == this) Taps[(int)Kind] = null;
        }

        void Build()
        {
            string name = Kind == DrinkKind.Water ? "TapWater" : Kind == DrinkKind.LightAle ? "TapAle" : "TapStout";
            var prefab = Resources.Load<GameObject>("PodzKitchenArt/" + name);
            if (prefab != null)
            {
                var model = Instantiate(prefab, transform, false);
                KitchenArt.PrepareModel(model);
                foreach (var t in model.GetComponentsInChildren<Transform>(true))
                    if (t.name == "Handle") { _handle = t; break; }
            }
            var color = ColorOf(Kind);
            if (prefab == null)
            {
                Prim.Cyl("Tap", transform, new Vector3(0, 0, .127f), new Vector3(.05f, .25f, .05f),
                    new Color(.73f, .47f, .21f), new Vector3(90, 0, 0));
                Prim.Cyl("Outlet", transform, new Vector3(0, -.035f, .245f), new Vector3(.043f, .07f, .043f), color);
                _handle = Prim.Cyl("Handle", transform, new Vector3(0, .072f, .119f), new Vector3(.03f, .145f, .03f), color).transform;
            }
            if (_handle != null) _closed = _handle.localRotation;

            // Не создаём дополнительную кнопку или стенку: сам кран — цель нажатия.
            var hit = gameObject.AddComponent<BoxCollider>();
            hit.isTrigger = true;
            hit.center = new Vector3(0, -.055f, .133f);
            hit.size = new Vector3(.235f, .475f, .27f);
            // Дальний луч XRI пропускает триггеры. Узкая пластина у короба, позади излива и зоны промывки.
            var plate = gameObject.AddComponent<BoxCollider>();
            plate.center = new Vector3(0, -.03f, .035f);
            plate.size = new Vector3(.32f, .52f, .006f);
            Interaction = gameObject.AddComponent<Pressable>();
            Interaction.OnPress = Activate;
            _jet = Prim.Glow(Prim.Cyl("TapStream", transform, Vector3.zero, Vector3.one, color), color * .32f).transform;
            _jet.gameObject.SetActive(false);
            _fillSound = KitchenLiquidSound.Create(transform, "VesselFill", .83f);
        }

        void Activate()
        {
            var player = PlayerRig.I;
            if (DTime.Paused || player == null) return;
            if (!player.IsXR && player.Right.Held is Ingredient item)
            {
                var prep = Items.Get(item.Id).Prep;
                if (Kind != DrinkKind.Water) Hints.Show("Для промывки нужен кран с водой", HintPri.Error);
                else if (prep != PrepKind.WashOnly && prep != PrepKind.WashThenKnife)
                    Hints.Show("Этот продукт мыть не нужно", HintPri.Action);
                else item.PlaceAt(RinsePoint);
                return;
            }

            var vessel = player.Right.Held as LiquidVessel;
            var left = player.Left.Held as LiquidVessel;
            if (left != null && (vessel == null ||
                (left.Opening - Outlet).sqrMagnitude < (vessel.Opening - Outlet).sqrMagnitude)) vessel = left;
            if (vessel != null) vessel.BeginFill(this, true);
            else Hints.Show("Сначала возьми кувшин или кружку", HintPri.Action);
        }

        internal bool Above(LiquidVessel vessel)
        {
            var d = Outlet - vessel.Opening;
            return isActiveAndEnabled && vessel.transform.up.y > .88f && d.y >= .005f && d.y <= .30f &&
                   d.x * d.x + d.z * d.z <= .075f * .075f;
        }

        internal static TavernTap Over(LiquidVessel vessel)
        {
            foreach (var tap in Taps) if (tap != null && tap.Above(vessel)) return tap;
            return null;
        }

        internal bool Claim(LiquidVessel vessel)
        {
            if (_client != null) return false;
            _client = vessel;
            _rinseFrame = -1;
            Close();
            return true;
        }

        internal void Release(LiquidVessel vessel, bool completed = false)
        {
            if (_client != vessel) return;
            // A long frame can finish a valid transfer before a stream frame renders.
            if (completed && !IsFlowing) _fillSound?.PlayAt(RinsePoint);
            if (!completed) _fillSound?.Stop();
            _client = null;
            Close();
        }

        internal void FillTo(Vector3 destination)
        {
            // FlowTo is also used by the water tap for washing ingredients;
            // only a validated vessel fill starts this recording.
            if (!IsFlowing)
                _fillSound?.PlayAt(Outlet + Vector3.ClampMagnitude(destination - Outlet, .4f));
            FlowTo(destination);
        }

        public bool TryRinse(Vector3 worldPoint)
        {
            if (Kind != DrinkKind.Water || _client != null || !isActiveAndEnabled || DTime.Paused) return false;
            var d = Outlet - worldPoint;
            if (d.x * d.x + d.z * d.z > .09f * .09f || d.y < .04f || d.y > .417f) return false;
            _rinseFrame = Time.frameCount;
            FlowTo(worldPoint);
            return true;
        }

        void LateUpdate()
        {
            if (_client == null && IsFlowing && !DTime.Paused && _rinseFrame != Time.frameCount) Close();
        }

        internal void FlowTo(Vector3 destination)
        {
            if (!IsFlowing)
            {
                _jet.gameObject.SetActive(true);
                if (_handle != null) _handle.rotation = Quaternion.AngleAxis(28f, transform.right) * _handle.rotation;
            }
            var v = destination - Outlet;
            _jet.SetPositionAndRotation(Outlet + v * .5f, Quaternion.FromToRotation(Vector3.up, v));
            float thickness = .016f + .0015f * Mathf.Sin(30f * DTime.Now);
            _jet.localScale = new Vector3(thickness, v.magnitude * .5f, thickness);
        }

        void Close()
        {
            if (IsFlowing) _jet.gameObject.SetActive(false);
            if (_handle != null) _handle.localRotation = _closed;
        }
    }
}
