using System;
using UnityEngine;
namespace Podz
{
    public class Portal : MonoBehaviour
    {
        public Func<bool> CanUse;
        public Action OnUse;
        public string Label;
        [SerializeField] float _radius = 0.9f; float _stay;
        bool _armed;
        internal float ActivationRadius => _radius;
        [SerializeField] TextMesh _text;

        // Label и имя GameObject остаются прежними: они используются тестами и выбором маршрута.
        static string DisplayLabel(string label)
        {
            switch (label)
            {
                case "На −2": return DungeonManager.FloorDisplayName(2);
                case "На −3": return DungeonManager.FloorDisplayName(3);
                case "На −4":
                case "В логово": return DungeonManager.FloorDisplayName(4);
                default: return label;
            }
        }

        static string RingDestination(string label)
        {
            switch(label)
            {
                case "На −1": return "UpperCaves";
                case "На −2": return "Ruins";
                case "На −3": return "Fortress";
                case "На −4":
                case "В логово": return "Lair";
                case "В таверну":
                case "Домой": return "Tavern";
                case "Дальше": return "Results";
                default: return null;
            }
        }

        // Local -Z is the intended reading side. Explicit approach orientation is
        // assigned by DungeonManager, never changed per-frame or towards the HMD.
        bool _floorInscription;

        public static Portal Create(Transform parent, Vector3 worldPos, string label, Color color, Action onUse, Func<bool> canUse = null, Quaternion? readingRotation = null)
        {
            var destination = RingDestination(label);
            int floor = Mathf.Clamp(DungeonManager.I != null ? DungeonManager.I.Level : 1, 1, 4);
            var art = destination != null && onUse != null
                ? Resources.Load<GameObject>($"Locations/PortalRings/{floor}_{destination}") : null;
            if (art != null)
            {
                // Visual-only prefab; the same original Portal component owns the
                // activation radius, dwell, gate, and callback. No new trigger/collider.
                var root = new GameObject("Portal_" + label);
                root.transform.SetParent(parent, true);
                root.transform.SetPositionAndRotation(worldPos, readingRotation ?? Quaternion.identity);
                var portal = root.AddComponent<Portal>();
                portal.Label = label; portal.OnUse = onUse; portal.CanUse = canUse; portal._floorInscription = true;
                var visual = Instantiate(art, root.transform, false);
                visual.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                return portal;
            }
            if (destination != null && onUse != null)
                Debug.LogWarning("[Portal] Каменный префаб не найден: " + floor + "_" + destination + "; используется совместимый резервный портал.");
            var assets = SavedDungeonAssets.Active;
            var recipe = label == "В таверну" || label == "Домой" ? assets?.ReturnPortal : assets?.DescentPortal;
            if (recipe != null && recipe.LastPrefab != null && recipe.LastPrefab.GetComponentInChildren<Portal>() != null)
            {
                var instance = Instantiate(recipe.LastPrefab, worldPos, Quaternion.identity, parent);
                var saved = instance.GetComponentInChildren<Portal>();
                var discRenderer = saved.transform.Find("Disc")?.GetComponent<Renderer>();
                if (discRenderer != null) Prim.SetColor(discRenderer, color, color * 1.5f);
                var light = saved.GetComponentInChildren<Light>();
                if (light != null) light.color = color;
                saved.Label = label;
                saved.OnUse = onUse;
                saved.CanUse = canUse;
                saved.name = "Portal_" + label;
                if (saved._text != null)
                {
                    saved._text.text = DisplayLabel(label);
                    if (saved._text.text != label) Prim.FitWidth(saved._text, 1.65f);
                    saved._text.GetComponent<Renderer>().sharedMaterial = Prim.DepthTextMaterial;
                }
                return saved;
            }
            var go = new GameObject("Portal_" + label);
            go.transform.SetParent(parent, true);
            go.transform.position = worldPos;
            var p = go.AddComponent<Portal>();
            p.Label = label; p.OnUse = onUse; p.CanUse = canUse;
            var disc = FX.Disc(go.transform, Vector3.up * 0.02f, p._radius, color);
            Prim.SetEmission(disc.GetComponent<Renderer>(), color * 1.5f);
            Prim.PointLight(go.transform, Vector3.up * 1.2f, color, 4f, 2f);
            p._text = Prim.Text(go.transform, Vector3.up * 2.1f, DisplayLabel(label), 0.12f, Color.white);
            if (p._text.text != label) Prim.FitWidth(p._text, 1.65f);
            return p;
        }

        void Update()
        {
            var P = PlayerRig.I;
            if (P == null || P.Health.IsDead || DTime.Paused || HudPanel.ModalOpen)
            {
                _stay = 0f;
                return;
            }
            var d = P.Feet - transform.position; d.y = 0;
            bool inside = d.magnitude < _radius && Mathf.Abs(P.Feet.y - transform.position.y) < .25f;
            if (!inside) { _armed = true; _stay = 0; return; }
            if (!_armed || Fader.I == null || Fader.I.Busy) return;
            _stay += Time.deltaTime;
            if (_stay < 0.6f) return;
            _stay = 0; _armed = false;
            if (CanUse != null && !CanUse()) return;
            OnUse?.Invoke();
        }

        // надпись поворачиваем в LateUpdate — после всех перемещений игрока за кадр
        // (и после телепорта), поэтому она читается с любой стороны и никогда не бывает зеркальной
        void LateUpdate() { if (!_floorInscription) FaceNow(); }

        public void FaceNow()
        {
            if (_text != null && PlayerRig.I != null) Prim.FaceTo(_text.transform, PlayerRig.I.HeadPos);
        }

        /// <summary>Насколько надпись смотрит на игрока: 1 — ровно на него (читается), −1 — спиной (зеркально).</summary>
        public float TextFacing
        {
            get
            {
                if (PlayerRig.I == null) return 0f;
                if (_floorInscription)
                {
                    var toward = PlayerRig.I.HeadPos - transform.position; toward.y = 0;
                    return Vector3.Dot(toward.normalized, -transform.forward);
                }
                if (_text == null) return 0f;
                var d = _text.transform.position - PlayerRig.I.HeadPos; d.y = 0;
                var f = _text.transform.forward; f.y = 0;
                return Vector3.Dot(d.normalized, f.normalized);
            }
        }

        public static readonly System.Collections.Generic.List<Portal> All = new System.Collections.Generic.List<Portal>();
        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        void OnDestroy() { OnUse = null; CanUse = null; }
    }
}


