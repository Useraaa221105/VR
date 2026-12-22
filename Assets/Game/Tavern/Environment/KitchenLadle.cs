using System.Collections.Generic;
using UnityEngine;

namespace Podz
{
    // Чаша FBX открыта вдоль локальной +Y. Tip находится на 20 мм ниже её края.
    // В котле по-прежнему используется штатный жест помешивания Cauldron.StirLogic.
    internal sealed class KitchenLadle
    {
        const float Radius = .041f;
        const int Capacity = 3;
        readonly List<KitchenLoad> _contents = new List<KitchenLoad>(Capacity);
        HandController _hand;
        Vector3 _lastTip, _lastInRig;
        bool _sampled, _scooping;

        public int Count => _contents.Count;
        public void Forget(GrabItem item) => KitchenLoad.Forget(_contents, item);

        public void Empty()
        {
            // При отпускании Grip инструмент мгновенно уходит на пояс.
            // Остатки остаются в последней позе чаши в игровом мире.
            foreach (var load in _contents) load.Drop(Vector3.zero, Vector3.zero);
            _contents.Clear();
            _hand = null;
            _sampled = _scooping = false;
        }

        public void Step(KitchenBoard board, List<KitchenLoad> deck, float dt)
        {
            var tool = Tool.FindWorldTool(ToolType.Ladle);
            var hand = tool != null ? tool.Holder : null;
            if (hand != _hand || (hand == null && Count > 0)) Empty();
            if (hand == null || tool.Tip == null) return;
            _hand = hand;
            var rig = PlayerRig.I;
            if (rig == null || !hand.TrackingAvailable || dt <= 0 || DebugOverlay.VrMenuOpen || HudPanel.ModalOpen)
            {
                _sampled = _scooping = false;
                return;
            }
            var tip = tool.Tip;
            float up = tip.up.y;
            bool pouring = KitchenBoard.Tilted(up);
            for (int i = _contents.Count - 1; i >= 0; i--)
            {
                var load = _contents[i];
                if (load.Valid)
                {
                    load.Place(tip);
                    if (!pouring) continue;
                }
                load.Drop(Vector3.ClampMagnitude(tool.TipVelocity, 1.5f), Vector3.zero);
                _contents.RemoveAt(i);
            }

            var local = board.transform.InverseTransformPoint(tip.position);
            var inRig = rig.transform.InverseTransformPoint(tip.position);
            var handMotion = board.transform.InverseTransformDirection(rig.transform.TransformDirection(inRig - _lastInRig));
            var motion = local - _lastTip;
            bool sweep = _sampled && ScoopMotion(motion, handMotion);
            _sampled = true;
            _lastTip = local;
            _lastInRig = inRig;
            if (up < .8f || Vector3.Dot(tip.up, board.transform.up) < .65f ||
                Mathf.Abs(local.x) > .35f || Mathf.Abs(local.z) > .25f ||
                local.y < KitchenBoard.Top - .01f || local.y > KitchenBoard.Top + .055f)
            {
                _scooping = false;
                return;
            }
            if (!sweep) return;

            // Перенос с поднятой доски меняет опору без промежуточного падения.
            int before = Count;
            for (int i = deck.Count - 1; i >= 0 && Count < Capacity; i--)
            {
                var load = deck[i];
                if (load.Item is KitchenPiece && load.Valid && TryScoop(load, tip, true))
                    deck.RemoveAt(i);
            }
            foreach (var piece in KitchenPiece.All)
            {
                if (Count == Capacity) break;
                if (KitchenLoad.TryResting(board, piece, out var load)) TryScoop(load, tip, false);
            }
            if (Count > before && !_scooping)
            {
                InteractionFeedback.Emit(tip.position, hand);
                _scooping = true;
            }
        }

        internal static bool ScoopMotion(Vector3 relative, Vector3 handMotion)
        {
            // Require an intentional stroke in BOTH frames. Locomotion alone and bringing
            // a board to a stationary spoon change only one of these measurements.
            float r2 = relative.sqrMagnitude, h2 = handMotion.sqrMagnitude;
            if (r2 <= .000001f || h2 <= .000001f || r2 >= .0225f || h2 >= .0225f) return false;
            if (relative.y < 0 && 2f * relative.y * relative.y >= r2) return false;
            if (handMotion.y < 0 && 2f * handMotion.y * handMotion.y >= h2) return false;
            return Vector3.Dot(relative, handMotion) > .001f * Mathf.Sqrt(r2);
        }

        bool TryScoop(KitchenLoad load, Transform tip, bool carried)
        {
            var offset = tip.InverseTransformPoint(load.Item.transform.position);
            if (!Fit(_contents, offset, load.Extents, out var position, out var radius)) return false;
            load.Local = new Pose(position, Quaternion.Inverse(tip.rotation) * load.Item.transform.rotation);
            load.Extents = Vector3.one * radius;
            if (!carried) load.Attach();
            load.Place(tip);
            _contents.Add(load);
            return true;
        }

        internal static bool Fit(List<KitchenLoad> contents, Vector3 offset, Vector3 extents, out Vector3 position, out float radius)
        {
            position = Vector3.zero;
            radius = Mathf.Max(extents.x, Mathf.Max(extents.y, extents.z));
            if (offset.y < -.026f || offset.y > .052f || offset.x * offset.x + offset.z * offset.z > Radius * Radius)
                return false;
            if (radius > Radius || contents.Count >= Capacity) return false;

            // Заполняем чашу от центра к борту, без наложения частиц.
            for (int i = -1; i < 8; i++)
            {
                float angle = i * Mathf.PI * .25f;
                float r = i < 0 ? 0 : Radius - radius;
                var pos = new Vector3(Mathf.Cos(angle) * r, -.017f + radius + .4f * r, Mathf.Sin(angle) * r);
                bool free = true;
                foreach (var other in contents)
                {
                    float gap = radius + other.Extents.x;
                    if ((pos - other.Local.position).sqrMagnitude < gap * gap) { free = false; break; }
                }
                if (!free) continue;
                position = pos;
                return true;
            }
            return false;
        }
    }
}
