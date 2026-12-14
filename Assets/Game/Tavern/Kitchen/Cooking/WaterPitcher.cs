using UnityEngine;

namespace Podz
{
    /// <summary>В котёл идёт только полная порция воды. В VR наклон и попадание задаёт сам игрок.</summary>
    public sealed class WaterPitcher : LiquidVessel
    {
        // Локальные координаты Blender-модели в метрах, дно в нуле, носик смотрит по +Z.
        static readonly Vector3 Lip = new Vector3(0, .339f, .160f);
        protected override Vector3 Grip => new Vector3(0, .191f, -.166f);
        protected override float Height => .35f;
        protected override string VesselName => "Кувшин";
        protected override bool InUse => _target != null;

        public static WaterPitcher I { get; private set; }
        public Vector3 Spout => transform.TransformPoint(Lip);
        public bool IsPouring => _stream.gameObject.activeSelf;

        Transform _stream;
        KitchenLiquidSound _pourSound;
        Cauldron _target;
        float _elapsed;
        readonly Transform[] _jet = new Transform[4];
        readonly Transform[] _drops = new Transform[3];

        internal static WaterPitcher Create(Transform counter, Vector3 localHome)
        {
            var p = new GameObject("WaterPitcher").AddComponent<WaterPitcher>();
            p.BuildStream();
            p._pourSound = KitchenLiquidSound.Create(counter, "VesselPour", .86f);
            p.Build(counter, localHome, "WaterPitcher", new Vector3(0, .175f, -.01f), new Vector3(.233f, .35f, .34f));
            I = p;
            return p;
        }

        protected override void BuildFallback()
        {
            var glaze = new Color(.15f, .46f, .56f);
            Prim.Sphere("Body", transform, Vector3.up * .14f, new Vector3(.23f, .28f, .23f), glaze);
            Prim.Cyl("Neck", transform, Vector3.up * .27f, new Vector3(.16f, .14f, .16f), glaze);
            Prim.Cyl("Lip", transform, new Vector3(0, .30f, .092f), new Vector3(.062f, .15f, .062f), glaze, new Vector3(60, 0, 0));
            Prim.Cyl("Handle", transform, Grip, new Vector3(.034f, .17f, .034f), glaze);
            for (int side = -1; side <= 1; side += 2)
                Prim.Cyl("Loop", transform, Grip + new Vector3(0, side * .076f, .05f), new Vector3(.035f, .12f, .035f), glaze, new Vector3(90, 0, 0));
        }

        void BuildStream()
        {
            _stream = new GameObject("PitcherWaterStream").transform;
            _stream.SetParent(transform, false);
            var water = new Color(.24f, .73f, 1f);
            for (int i = 0; i < _jet.Length; i++)
                _jet[i] = Prim.Glow(Prim.Cyl("Jet", _stream, Vector3.zero, Vector3.one, water), water * .36f).transform;
            for (int i = 0; i < _drops.Length; i++)
                _drops[i] = Prim.Sphere("Splash", _stream, Vector3.zero, Vector3.one * .017f, Color.Lerp(water, Color.white, .45f)).transform;
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (_pourSound != null) Destroy(_pourSound.gameObject);
            if (I == this) I = null;
        }

        bool HasWater()
        {
            if (Contents == DrinkKind.Water) return true;
            Hints.Show("Для котла нужна вода. Подставь кувшин под кран «Вода»", HintPri.Error);
            return false;
        }

        public override bool TryPour(Cauldron pot)
        {
            if (Holder == null || Tracked || DTime.Paused || AtTap || InUse || pot == null ||
                !pot.isActiveAndEnabled || !HasWater() || !pot.CanAddWater()) return false;
            _target = pot;
            _elapsed = 0;
            return true;
        }

        protected override void AdvanceUse(float dt)
        {
            if (Tracked) TrackedPour(dt);
            else DesktopPour(dt);
        }

        protected override void StopUse()
        {
            _target = null;
            _elapsed = 0;
            if (IsPouring)
            {
                _stream.gameObject.SetActive(false);
                _pourSound?.Stop();
            }
        }

        void DesktopPour(float dt)
        {
            var cam = PlayerRig.I.Cam.transform;
            var hand = Holder.transform;
            var rest = RestPosition;
            var upright = Upright;
            if (_target == null || !_target.isActiveAndEnabled ||
                (_target.MouthPosition - cam.position).sqrMagnitude > 3.2f * 3.2f)
            {
                if (_target != null || IsPouring) StopUse();
                hand.SetPositionAndRotation(rest, upright);
                return;
            }

            float last = _elapsed - ReachTime;
            if (last < PourTime && (Contents != DrinkKind.Water || !_target.CanAddWater()))
            {
                StopUse();
                hand.SetPositionAndRotation(rest, upright);
                return;
            }
            _elapsed += dt;
            float t = _elapsed - ReachTime;
            float blend = t < 0 ? _elapsed / ReachTime : 1f - (t - PourTime) / ReturnTime;
            blend = Mathf.SmoothStep(0, 1, Mathf.Clamp01(blend));
            // Льём сбоку: ручка в ладони, носик над отверстием, струя видна из камеры.
            var facing = Vector3.ProjectOnPlane(_target.MouthPosition - cam.position, Vector3.up).normalized;
            if (facing.sqrMagnitude < .001f) facing = upright * Vector3.forward;
            var tilt = Quaternion.LookRotation(facing) * Quaternion.Euler(62, -62, 0);
            var end = _target.MouthPosition + Vector3.up * .20f + Vector3.Cross(Vector3.up, facing) * .075f - facing * .05f;
            var grip = end - tilt * (Lip - Grip);
            hand.SetPositionAndRotation(Vector3.Lerp(rest, grip, blend), Quaternion.Slerp(upright, tilt, blend));
            if (t >= 0 && t < PourTime) Flow(t);
            else if (t >= PourTime)
            {
                if (last < PourTime) FinishPour();
                if (t >= PourTime + ReturnTime) StopUse();
            }
        }

        void TrackedPour(float dt)
        {
            // Носик должен смотреть вниз. Лёгкий наклон, неверная сторона или потеря трекинга не наливают воду.
            if (!Holder.TrackingAvailable || transform.up.y > .68f || transform.forward.y > -.4f)
            { StopUse(); return; }
            Cauldron under = null;
            foreach (var c in Cauldron.All)
            {
                if (c == null || !c.isActiveAndEnabled) continue;
                var p = c.transform.InverseTransformPoint(Spout);
                p.z -= .05f;
                if (p.y < Cauldron.RimY + .01f || p.y > Cauldron.RimY + .72f ||
                    p.x * p.x + p.z * p.z > .29f * .29f) continue;
                under = c;
                break;
            }
            if (under != _target)
            {
                StopUse();
                _target = under;
                if (under != null && (!HasWater() || !under.CanAddWater())) _elapsed = PourTime;
            }
            if (under == null || _elapsed >= PourTime) return;
            if (Contents != DrinkKind.Water || !under.CanAddWater())
            {
                StopUse();
                _target = under; // latch the rejected target until the hand moves away
                _elapsed = PourTime;
                return;
            }
            _elapsed += dt;
            if (_elapsed >= PourTime) FinishPour();
            else Flow(_elapsed);
        }

        void FinishPour()
        {
            bool hadStream = IsPouring;
            _stream.gameObject.SetActive(false);
            if (Contents != DrinkKind.Water || !_target.TryAddWater(playDefaultSound: _pourSound == null))
            {
                _pourSound?.Stop();
                return;
            }
            if (!hadStream) _pourSound?.PlayAt(_target.MouthPosition);
            Empty();
            InteractionFeedback.Emit(_target.MouthPosition, Holder, true);
        }

        void Flow(float time)
        {
            if (!IsPouring)
            {
                _stream.gameObject.SetActive(true);
                _pourSound?.PlayAt(_target.MouthPosition);
            }
            var from = Spout;
            var center = _target.transform.TransformPoint(new Vector3(0, 1.085f, .05f));
            var to = Vector3.Lerp(from, center, .24f);
            to.y = center.y;
            var start = from;
            for (int i = 0; i < _jet.Length; i++)
            {
                float u = (i + 1f) / _jet.Length;
                var end = Vector3.Lerp(from, to, u);
                end.y = Mathf.Lerp(from.y, to.y, u * u);
                var delta = end - start;
                _jet[i].SetPositionAndRotation((start + end) * .5f, Quaternion.FromToRotation(Vector3.up, delta));
                float w = .023f - .007f * u + .002f * Mathf.Sin(28f * time - i);
                _jet[i].localScale = new Vector3(w, .5f * delta.magnitude + .002f, w);
                start = end;
            }
            for (int i = 0; i < _drops.Length; i++)
            {
                float t = Mathf.Repeat(time * 4f + i * .33f, 1f);
                _drops[i].position = to + Quaternion.Euler(0, 120f * i, 0) * new Vector3(.065f * t, .22f * t * (1f - t), 0);
            }
        }
    }
}
