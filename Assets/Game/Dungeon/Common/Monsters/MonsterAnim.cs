using System.Collections.Generic;
using UnityEngine;

namespace Podz
{
    /// <summary>Прежняя процедурная анимация; ссылки теперь сериализуются для сохранённого prefab.</summary>
    public class MonsterAnim : MonoBehaviour
    {
        public Monster Owner;
        [Tooltip("Idle/movement animation only. Hidden proxy suppression stays active even when unchecked.")]
        public bool Animate = true;
        public List<Renderer> Hidden = new List<Renderer>();       // скрытые игровые кубы
        public List<Renderer> HiddenAlways = new List<Renderer>(); // кубы, которые код монстра может включить — держим выключенными
        public List<Transform> Legs = new List<Transform>();
        public List<Transform> Wings = new List<Transform>();
        public Transform Squash, Wobble;
        [Header("Пластика визуальной модели")]
        [Range(0f, 2f)] public float LegSwing = 1f;
        [Range(0f, 2f)] public float WingFlap = 1f;
        [Range(0f, 2f)] public float WobbleWeight = 1f;
        [Range(0f, 2f)] public float SquashWeight = 1f;
        Vector3 _last;
        float _phase, _speed;
        Transform _mushroomPhaseReference, _mushroomOppositeLeg;
        Mushroom _sporeChargeOwner;
        Transform _sporeChargeCap;
        Vector3 _sporeChargeRestScale;
        bool _sporeCapInflated;
        Basilisk _basiliskTail;
        Quaternion _basiliskTailSwing = Quaternion.identity;
        readonly Dictionary<Transform, Quaternion> _rest = new Dictionary<Transform, Quaternion>();
        readonly Dictionary<Transform, Vector3> _restScale = new Dictionary<Transform, Vector3>();

        void Start()
        {
            foreach (var r in Hidden) if (r != null) r.enabled = false;
            foreach (var r in HiddenAlways) if (r != null) r.enabled = false;
            foreach (var t in Legs) if (t != null) _rest[t] = t.localRotation;
            // Only the two visual hinges on the saved F1 Mushroom. Its sibling indexes differ by one radian.
            if (Owner is Mushroom && Owner.HasSavedGeometry && Legs.Count == 2 &&
                Legs[0] != null && Legs[1] != null && Legs[0].parent == transform && Legs[1].parent == transform &&
                Legs[0].name == "ShortWalkingLeg" && Legs[1].name == "ShortWalkingLeg")
            {
                _mushroomPhaseReference = Legs[0];
                _mushroomOppositeLeg = Legs[1];
            }
            foreach (var t in Wings) if (t != null) { _rest[t] = t.localRotation; }
            if (Wobble != null)
            {
                _rest[Wobble] = Wobble.localRotation;
                // The authored renderer group is not the separate gameplay "Cap" hitbox.
                if (Owner is Mushroom mushroom && Owner.HasSavedGeometry && Wobble != Squash &&
                    Wobble.name == "RoundedRedBrownCap" && Wobble.GetComponentInChildren<Collider>(true) == null)
                {
                    _sporeChargeOwner = mushroom;
                    _sporeChargeCap = Wobble;
                    _sporeChargeRestScale = Wobble.localScale;
                }
                // Other wobble rigs and alternate model fallbacks keep the existing pose path.
                if (Wobble.name == "LivingSnakeTailVisual") _basiliskTail = Owner as Basilisk;
            }
            if (Squash != null) _restScale[Squash] = Squash.localScale;
            _last = transform.position;
        }

        public float Speed => _speed;

        void SetSporeChargeVisual(float charge)
        {
            if (_sporeChargeCap == null) return;
            if (charge <= 0f)
            {
                if (_sporeCapInflated) _sporeChargeCap.localScale = _sporeChargeRestScale;
                _sporeCapInflated = false;
                return;
            }
            float t = Mathf.SmoothStep(0f, 1f, charge);
            _sporeChargeCap.localScale = Vector3.Scale(_sporeChargeRestScale,
                new Vector3(1f + .055f * t, 1f + .09f * t, 1f + .055f * t));
            _sporeCapInflated = true;
        }

        void OnDisable() => SetSporeChargeVisual(0f);

        void LateUpdate()
        {
            if (Owner == null || Owner.Dead) { SetSporeChargeVisual(0f); return; }
            foreach (var r in HiddenAlways) if (r != null && r.enabled) r.enabled = false;
            if (!Animate) { SetSporeChargeVisual(0f); return; }
            if (_sporeChargeOwner != null) SetSporeChargeVisual(_sporeChargeOwner.SporeChargeVisual);
            float dt = DTime.Delta;
            if (dt <= 0f) return;
            var d = transform.position - _last; d.y = 0;
            _speed = Mathf.Lerp(_speed, d.magnitude / dt, 0.2f);
            _last = transform.position;
            string st = Owner.State;
            bool windup = st == "Готовится" || st == "Замах" || st == "Вдох" || st == "Лапа: замах" || st == "Хвост: замах";
            bool stunned = st == "Оглушён" || st == "Устал" || st == "Перегрев" || st == "На колене" || st == "Треснул" || st == "Клюв застрял" || st == "Меч застрял";
            _phase += dt * (2f + _speed * 6f) * (windup ? 3f : 1f);

            if (Owner.Kind != MonsterKind.Armor || st != "На колене")
                foreach (var t in Legs)
                    if (t != null)
                    {
                        float phaseOffset = ReferenceEquals(t, _mushroomOppositeLeg)
                            ? _mushroomPhaseReference.GetSiblingIndex() + Mathf.PI : t.GetSiblingIndex();
                        t.localRotation = _rest[t] * Quaternion.Euler(Mathf.Sin(_phase * 2f + phaseOffset) * Mathf.Clamp01(_speed) * 35f * LegSwing, 0, 0);
                    }
            foreach (var t in Wings)
                if (t != null)
                {
                    float flap = windup ? 25f : stunned ? 2f : 8f;
                    float side = t.localPosition.x >= 0 ? 1 : -1;
                    t.localRotation = _rest[t] * Quaternion.Euler(0, 0, side * Mathf.Sin(_phase * (windup ? 3f : 1f)) * flap * WingFlap);
                }
            if (Wobble != null && (Owner.Kind != MonsterKind.Armor || st != "На колене"))
            {
                var pose = Owner.Kind == MonsterKind.Mushroom && stunned
                    ? Quaternion.Euler(19f, 0, 7f)
                    : Quaternion.Euler(Mathf.Sin(_phase * 1.3f) * (windup ? 10f : 4f), 0, Mathf.Cos(_phase) * (windup ? 10f : 4f));
                if (WobbleWeight != 1f) pose = Quaternion.SlerpUnclamped(Quaternion.identity, pose, WobbleWeight);
                if (_basiliskTail != null)
                {
                    // Add attack sway in the authored local frame; recover without a snap.
                    if (_basiliskTail.TryGetTailSwing(out var swing)) _basiliskTailSwing = swing;
                    else _basiliskTailSwing = Quaternion.Slerp(_basiliskTailSwing, Quaternion.identity,
                        1f - Mathf.Exp(-16f * dt));
                    Wobble.localRotation = _rest[Wobble] * _basiliskTailSwing * pose;
                }
                else Wobble.localRotation = Owner.Kind == MonsterKind.Mushroom
                    ? Quaternion.Slerp(Wobble.localRotation, _rest[Wobble] * pose, 1f - Mathf.Exp(-10f * dt))
                    : _rest[Wobble] * pose;
            }
            if (Squash != null)
            {
                float k = stunned ? 0.25f : windup ? 0.18f : 0.08f + Mathf.Clamp01(_speed) * 0.1f;
                float s = Mathf.Sin(_phase * (windup ? 4f : 2f)) * k * SquashWeight;
                var b = _restScale[Squash];
                Squash.localScale = new Vector3(b.x * (1 + s * 0.5f), b.y * (1 - s), b.z * (1 + s * 0.5f));
            }
        }
    }
}
