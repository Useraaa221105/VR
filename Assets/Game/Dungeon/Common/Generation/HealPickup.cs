using System;
using UnityEngine;
namespace Podz
{
    public class HealPickup : MonoBehaviour
    {
        [SerializeField] float _amount;
        [SerializeField] int _uses = 2;
        [SerializeField] TextMesh _label;
        [SerializeField] GlowRing _ring;
        bool _playerNear;
        public bool UsesAuthoredVisual { get; private set; }
        [field: SerializeField] public HealKind Kind { get; private set; }
        public static readonly System.Collections.Generic.List<HealPickup> All = new System.Collections.Generic.List<HealPickup>();
        public static int Used;
        public static string LastUsed;
        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { All.Clear(); Used = 0; LastUsed = null; }

        public static string KindName(HealKind k) => "целебный колодец";

        public static HealPickup Create(Transform parent, Vector3 worldPos, float amount) => Create(parent, worldPos, amount, HealKind.Well);

        public static HealPickup Create(Transform parent, Vector3 worldPos, float amount, HealKind kind)
            => Create(parent, worldPos, amount, kind, 0);

        public static HealPickup Create(Transform parent, Vector3 worldPos, float amount, HealKind kind, int floor)
        {
            if (Application.isPlaying)
            {
                var template = Resources.Load<GameObject>(HealingWellVariants.ResourcePath);
                if (template != null && template.TryGetComponent<HealingWellVariants>(out var variants))
                {
                    var source = variants.ForFloor(floor);
                    if (source != null && source._label != null && source._ring != null && source.gameObject.activeSelf)
                    {
                        var saved = Instantiate(source, worldPos, Quaternion.identity, parent);
                        saved.name = "Heal_Well";
                        saved._amount = amount;
                        saved._uses = 2;
                        saved.Kind = HealKind.Well;
                        saved._label.text = Label(amount, kind);
                        // The built-in dynamic font atlas is rebound by our shared text material.
                        saved._label.GetComponent<Renderer>().sharedMaterial = Prim.DepthTextMaterial;
                        saved._label.gameObject.SetActive(false); // Contextual HUD hint replaces the floating label.
                        saved._ring.RandomizePhase(); // same one Random draw as GlowRing.Create
                        saved.UsesAuthoredVisual = true;
                        return saved;
                    }
                }
            }
            return CreateProcedural(parent, worldPos, amount, kind, floor);
        }

        static string Label(float amount, HealKind kind) => $"+{amount:0} здоровья ({KindName(kind)})";

        // Original geometry is the editor recipe and fallback if the visual asset is unavailable.
        static HealPickup CreateProcedural(Transform parent, Vector3 worldPos, float amount, HealKind kind, int floor)
        {
            var go = new GameObject("Heal_Well");
            go.transform.SetParent(parent, true);
            go.transform.position = worldPos;
            var t = go.transform;
            Prim.Cyl("WellRing", t, new Vector3(0, 0.35f, 0), new Vector3(1.0f, 0.7f, 1.0f), new Color(0.5f, 0.48f, 0.42f));
            Prim.Glow(Prim.Cyl("Water", t, new Vector3(0, 0.71f, 0), new Vector3(0.8f, 0.02f, 0.8f), new Color(0.3f, 0.7f, 1f)), new Color(0.2f, 0.5f, 0.9f) * 1.2f);
            for (int s = -1; s <= 1; s += 2) Prim.Part(PrimitiveType.Cube, "Post", t, new Vector3(s * 0.45f, 1.0f, 0), new Vector3(0.08f, 0.9f, 0.08f), new Color(0.4f, 0.28f, 0.15f));
            Prim.Part(PrimitiveType.Cube, "Roof", t, new Vector3(0, 1.5f, 0), new Vector3(1.1f, 0.08f, 0.6f), new Color(0.5f, 0.2f, 0.12f));
            var label = Prim.Text(t, new Vector3(0, 1.75f, 0), Label(amount, kind), 0.06f, new Color(0.6f, 1f, 0.6f));
            label.gameObject.AddComponent<FaceViewer>();
            label.gameObject.SetActive(false);
            var h = go.AddComponent<HealPickup>();
            h._amount = amount; h.Kind = HealKind.Well; h._uses = 2;
            h._label = label;
            h._ring = GlowRing.Create(go.transform, worldPos, 0.9f, GlowRing.HealGreen, RingKind.Heal);
            ApplyProceduralStyle(t, floor);
            return h;
        }

        static void ApplyProceduralStyle(Transform root, int floor)
        {
            if (floor != 1 && floor != 2) return;
            bool ruins = floor == 2;
            root.Find("WellRing").GetComponent<Renderer>().enabled = false;
            if (ruins)
            {
                root.Find("Roof").GetComponent<Renderer>().enabled = false;
                foreach (var renderer in root.GetComponentsInChildren<Renderer>())
                    if (renderer.name == "Post") renderer.enabled = false;
            }

            int count = ruins ? 14 : 12;
            for (int j = 0; j < count; j++)
            {
                float a = j * Mathf.PI / (count * .5f);
                var at = new Vector3(Mathf.Cos(a) * (ruins ? .47f : .43f), ruins ? .34f : .35f,
                    Mathf.Sin(a) * (ruins ? .47f : .43f));
                GameObject stone;
                if (ruins)
                    stone = OvergrownRuins.Box("OldWellStone", root, at, new Vector3(.22f, .68f, .20f), OvergrownRuins.Stone);
                else
                {
                    stone = Prim.Cube("WellStone", root, at, new Vector3(.24f, .65f, .19f), Color.white);
                    var renderer = stone.GetComponent<Renderer>();
                    renderer.sharedMaterial = CavePrototype.Rock;
                    renderer.SetPropertyBlock(null);
                }
                stone.transform.localRotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0);
            }

            var water = root.Find("Water");
            water.localPosition = new Vector3(0, ruins ? .35f : .24f, 0);
            var waterRenderer = water.GetComponent<Renderer>();
            waterRenderer.sharedMaterial = ruins ? OvergrownRuins.Water : UpperCaves.Water;
            waterRenderer.SetPropertyBlock(null);
        }

        void Update()
        {
            var P = PlayerRig.I;
            if (P == null || P.Health == null || P.Health.IsDead || DTime.Paused || DragonAdventure.I?.DeathOpen == true) return;
            var d = P.Feet - transform.position; d.y = 0;
            bool near = d.sqrMagnitude < 1.6f * 1.6f;
            if (near && !_playerNear)
                Hints.Show($"{KindName(Kind)}: до +{_amount:0} здоровья. Осталось использований: {_uses}.", HintPri.Action);
            _playerNear = near;
            if (d.sqrMagnitude < 1.1f * 1.1f && P.Health.HP < PlayerHealth.Max)
            {
                float before = P.Health.HP;
                P.Health.Heal(_amount, PlayerHealth.HealSource.Well);
                float restored = P.Health.HP - before;
                Used++; LastUsed = KindName(Kind);
                _uses--;
                Hints.Show($"+{restored:0.#} здоровья ({KindName(Kind)}){(_uses > 0 ? $". Осталось {_uses}" : "")}", HintPri.Error);
                if (_uses <= 0) Destroy(gameObject);
            }
        }
    }
}
