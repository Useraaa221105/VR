using System.Collections.Generic;
using UnityEngine;

namespace Podz
{
    /// <summary>Одна доска для сохранённого и процедурного стола. В режиме ПК остаётся на своём месте.</summary>
    public sealed class KitchenBoard : MonoBehaviour, IGrabbable
    {
        const float HalfWidth = .3f, HalfDepth = .2f;
        internal const float Top = .015f;
        static readonly float PourLimit = Mathf.Cos(50f * Mathf.Deg2Rad);
        readonly List<KitchenLoad> _loads = new List<KitchenLoad>(16);
        readonly List<int> _sweep = new List<int>(16);
        readonly KitchenLadle _ladle = new KitchenLadle();
        Rigidbody _body;
        Collider[] _solids;
        CharacterController _ignored;
        Pose _home, _grip;
        Vector3 _velocity, _spin;
        float _lostTime, _lastSwipe = -1f;
        bool _sampled;
        Vector3 _lastPalm, _lastInRig;

        public HandController Holder { get; private set; }
        public int Count => _loads.Count;
        public int LadleCount => _ladle.Count;
        public Vector3 WorkPoint => transform.TransformPoint(0, .135f, 0);

        internal static KitchenBoard Install(Transform station)
        {
            var deck = station.Find("Board");
            if (deck == null) return null;
            // У куба доски неравномерный масштаб. Отдельный корень в метрах
            // нужен и физике, и преобразованиям при вращении за край.
            var root = new GameObject("KitchenBoard").transform;
            root.SetParent(station, false);
            root.SetPositionAndRotation(deck.position, deck.rotation);
            foreach (string part in new[] { "Board", "BoardRimN", "BoardRimW", "BoardRimE", "Art_CuttingBoard" })
            {
                var child = station.Find(part);
                if (child != null) child.SetParent(root, true);
            }
            var board = root.gameObject.AddComponent<KitchenBoard>();
            board._home = new Pose(root.localPosition, root.localRotation);
            board._solids = root.GetComponentsInChildren<BoxCollider>();
            board._body = root.gameObject.AddComponent<Rigidbody>();
            board._body.mass = 1f;
            board._body.isKinematic = true;
            board._body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            return board;
        }

        public bool Contains(Vector3 point)
        {
            var p = transform.InverseTransformPoint(point);
            return p.y >= Top - .01f && p.y <= Top + .17f &&
                   Mathf.Abs(p.x) <= HalfWidth && Mathf.Abs(p.z) <= HalfDepth;
        }

        internal static float CutGap(bool cleaver) => cleaver ? .018f : .015f;
        internal static float CutDuration(bool cleaver) => cleaver ? .09f : .13f;
        internal static float CutAngle(bool cleaver) => cleaver ? 2.2f : 1.6f;

        // Только для самого реза. Смахивать куски через передний край по-прежнему можно.
        internal static float CutRoom(Vector3 center, Vector3 extents, Vector3 direction, float travel)
        {
            if (Mathf.Abs(direction.x) > .00001f)
                travel = Mathf.Min(travel, (Mathf.Sign(direction.x) * (HalfWidth - extents.x) - center.x) / direction.x);
            if (Mathf.Abs(direction.z) > .00001f)
                travel = Mathf.Min(travel, (Mathf.Sign(direction.z) * (HalfDepth - extents.z) - center.z) / direction.z);
            return Mathf.Max(0, travel);
        }

        // Если одной половине тесно, остаток зазора открывает другая.
        internal static Vector2 CutTravel(float roomA, float roomB, float gap)
        {
            float a = Mathf.Min(roomA, Mathf.Max(gap * .5f, gap - roomB));
            return new Vector2(a, Mathf.Min(roomB, gap - a));
        }

        static readonly Collider[] cutHits = new Collider[32];

        // Board-local swept AABBs. The padded starting box can already touch a
        // neighbour (which a cast alone need not report). In that case only
        // travel away from the nearest side, never farther into the neighbour.
        internal static float CutPastNeighbour(Vector3 offset, Vector3 combined, Vector3 direction, float travel)
        {
            if (Mathf.Abs(offset.y) > combined.y) return travel;
            float px = combined.x - Mathf.Abs(offset.x), pz = combined.z - Mathf.Abs(offset.z);
            if (px >= 0 && pz >= 0)
            {
                // Part rotation may move a corner up to 24% of the centre's travel.
                bool away = (px <= pz && offset.x * direction.x < 0 && Mathf.Abs(direction.x) > .24f) ||
                            (pz <= px && offset.z * direction.z < 0 && Mathf.Abs(direction.z) > .24f);
                return away ? travel : 0;
            }
            float enter = 0, exit = travel;
            bool Intersects(float c, float e, float v)
            {
                if (Mathf.Abs(v) < .00001f) return Mathf.Abs(c) <= e;
                float a = (c - e) / v, b = (c + e) / v;
                enter = Mathf.Max(enter, Mathf.Min(a, b));
                exit = Mathf.Min(exit, Mathf.Max(a, b));
                return enter <= exit;
            }
            return Intersects(offset.x, combined.x, direction.x) && Intersects(offset.z, combined.z, direction.z)
                ? enter : travel;
        }

        internal float CutClearance(Ingredient source, Vector3 center, Vector3 extents, Vector3 direction,
            float travel, KitchenPiece first = null, KitchenPiece second = null)
        {
            extents += Vector3.one * .003f;
            float room = CutRoom(center, extents, direction, travel);
            if (room <= 0) return 0;
            var halfSweep = direction * (.5f * room);
            var reach = extents + new Vector3(Mathf.Abs(halfSweep.x), 0, Mathf.Abs(halfSweep.z));
            int count = Physics.OverlapBoxNonAlloc(transform.TransformPoint(center + halfSweep), reach,
                cutHits, transform.rotation, ~0, QueryTriggerInteraction.Collide);
            if (count == cutHits.Length) return 0; // Overflow: no speculative displacement.
            var inverse = Quaternion.Inverse(transform.rotation);
            for (int i = 0; i < count && room > 0; i++)
            {
                var c = cutHits[i];
                var item = c.GetComponentInParent<KitchenGrabItem>();
                if (!item || item == source || item == first || item == second) continue;
                Vector3 other, size;
                if (c is BoxCollider box)
                {
                    var t = box.transform;
                    other = transform.InverseTransformPoint(t.TransformPoint(box.center));
                    var scale = t.lossyScale;
                    scale = new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
                    size = KitchenLoad.ProjectedExtents(inverse * t.rotation, Vector3.Scale(box.size * .5f, scale));
                }
                else
                {
                    var bounds = c.bounds;
                    other = transform.InverseTransformPoint(bounds.center);
                    size = KitchenLoad.ProjectedExtents(inverse, bounds.extents);
                }
                room = CutPastNeighbour(other - center, extents + size, direction, room);
            }
            return room;
        }

        internal bool SupportsCut(KitchenGrabItem item)
        {
            // Attached may mean board OR ladle. Only the former supports a cut.
            bool attached = item is KitchenPiece piece ? piece.Attached : item is Ingredient ing && ing.Attached;
            if (attached)
            {
                foreach (var load in _loads) if (load.Item == item) return true;
                return false;
            }
            return KitchenLoad.TryResting(this, item, out _, forCut: true);
        }

        public bool CanGrab(HandController hand)
        {
            if (Holder != null || hand == null || hand.Held != null || PlayerRig.I?.IsXR != true || !isActiveAndEnabled) return false;
            return NearRim(transform.InverseTransformPoint(hand.transform.position));
        }

        internal static bool NearRim(Vector3 p)
        {
            // Grab the edge, not food at the centre or a point behind/under the counter.
            float x = Mathf.Abs(p.x), z = Mathf.Abs(p.z);
            float dx = Mathf.Max(0f, x - HalfWidth), dz = Mathf.Max(0f, z - HalfDepth);
            return p.y >= -.04f && p.y <= Top + .07f && dx * dx + dz * dz <= .07f * .07f &&
                   (x >= HalfWidth - .075f || z >= HalfDepth - .075f);
        }

        public void Grab(HandController hand)
        {
            if (hand == null || Holder != null) return;
            Holder = hand;
            _grip = new Pose(hand.transform.InverseTransformPoint(transform.position),
                Quaternion.Inverse(hand.transform.rotation) * transform.rotation);
            _velocity = _spin = Vector3.zero;
            _lostTime = 0f;
            _lastSwipe = -1f;
            _sampled = false;
            _body.interpolation = RigidbodyInterpolation.None;
            _body.isKinematic = true;
            _ignored = PlayerRig.I.CollisionCapsule;
            if (_ignored != null)
                foreach (var c in _solids) if (c.enabled) Physics.IgnoreCollision(c, _ignored);
            if (!Pouring)
            {
                foreach (var part in KitchenPiece.All) TryCarry(part);
                foreach (var ingredient in Ingredient.All) TryCarry(ingredient);
            }
            InteractionFeedback.Emit(hand.transform.position, hand);
        }

        internal static bool Tilted(float upY) => upY <= PourLimit + .000001f;
        bool Pouring => Tilted(transform.up.y);

        public static void RestCut(KitchenPiece piece)
        {
            var board = Kitchen.I != null ? Kitchen.I.Board : null;
            if (board != null && board.Holder != null && !board.Pouring)
                board.TryCarry(piece, true);
        }

        void TryCarry(KitchenGrabItem item, bool freshCut = false)
        {
            if (KitchenLoad.TryResting(this, item, out var load, freshCut))
            {
                load.Attach();
                _loads.Add(load);
            }
        }

        public void Release(HandController hand, Vector3 throwVelocity)
        {
            if (hand != Holder) return;
            if (hand.TrackingAvailable) Follow(hand, DTime.Delta);
            Holder = null;
            _sampled = false;
            _velocity = Vector3.ClampMagnitude(throwVelocity + Vector3.Cross(_spin,
                transform.position - hand.transform.position), 3f);
            Unload();
            _body.position = transform.position;
            _body.rotation = transform.rotation;
            _body.isKinematic = false;
            _body.interpolation = RigidbodyInterpolation.Interpolate;
            GrabItem.SetVelocity(_body, _velocity);
            _body.angularVelocity = _spin;
            _body.WakeUp();
        }

        void Follow(HandController hand, float dt)
        {
            var pos = hand.transform.TransformPoint(_grip.position);
            var rot = hand.transform.rotation * _grip.rotation;
            if (dt > .0001f)
            {
                var delta = rot * Quaternion.Inverse(transform.rotation);
                delta.ToAngleAxis(out float degrees, out var axis);
                if (degrees > 180f) degrees -= 360f;
                float blend = 1f - Mathf.Exp(-22f * dt);
                _spin = Vector3.Lerp(_spin, Vector3.ClampMagnitude(axis * (degrees * Mathf.Deg2Rad / dt), 7f), blend);
                _velocity = Vector3.Lerp(_velocity, Vector3.ClampMagnitude((pos - transform.position) / dt, 3f), blend);
            }
            transform.SetPositionAndRotation(pos, rot);
        }

        void LateUpdate()
        {
            var rig = PlayerRig.I;
            if (Holder == null && _ignored != null) RestorePlayerCollision();
            if (rig == null || !rig.IsXR || ToolRules.InDungeon || Kitchen.I == null ||
                (Holder != null && (!Holder.isActiveAndEnabled || !ReferenceEquals(Holder.Held, this))) ||
                (Holder == null && _loads.Count != 0))
            {
                if (Holder != null || !_body.isKinematic || _ladle.Count != 0 || _loads.Count != 0) ResetBoard();
                return;
            }
            var dt = DTime.Delta;
            if (Holder != null)
            {
                if (Holder.TrackingAvailable) Follow(Holder, dt);
                else _velocity = _spin = Vector3.zero;
                bool active = dt > 0 && Holder.TrackingAvailable && !DebugOverlay.VrMenuOpen;
                if (active && Pouring) Unload();
                else MoveLoads(rig, active, dt);
            }
            else if (!_body.isKinematic)
            {
                // Вернуть упавшую или застрявшую за пределами рабочей зоны
                // доску, не отнимая её при обычной постановке на стол.
                var p = transform.position;
                bool lost = !Kitchen.I.InKitchen(p) || p.y < Kitchen.I.FloorY + .35f ||
                    p.y > Kitchen.I.FloorY + 2.3f || (_body.IsSleeping() && transform.up.y < .2f);
                _lostTime = lost ? _lostTime + dt : 0;
                if (_lostTime > 1.25f || p.y < -1f) ReturnHome();
            }
            _ladle.Step(this, _loads, dt);
        }

        // Относительное движение ладони не должно срабатывать при ходьбе,
        // повороте игрока или подносе доски к неподвижной второй руке.
        bool Swipe(PlayerRig rig, bool active, out Vector3 from, out Vector3 delta)
        {
            from = delta = Vector3.zero;
            var hand = Holder.IsLeft ? rig.Right : rig.Left;
            if (!active || hand == null || !hand.TrackingAvailable || hand.Held != null || hand.ElixirOut)
            {
                _sampled = false;
                return false;
            }
            var local = transform.InverseTransformPoint(hand.transform.position);
            var inRig = rig.transform.InverseTransformPoint(hand.transform.position);
            from = _lastPalm;
            delta = local - from;
            var motion = transform.InverseTransformDirection(rig.transform.TransformDirection(inRig - _lastInRig));
            if (_sampled && delta.sqrMagnitude < .000009f && motion.sqrMagnitude < .000009f) return false;
            _lastPalm = local;
            _lastInRig = inRig;
            bool use = _sampled;
            _sampled = true;
            return use && SwipeMotion(local.y, motion, ref delta);
        }

        internal static bool SwipeMotion(float height, Vector3 motion, ref Vector3 delta)
        {
            if (height < Top - .02f || height > Top + .14f ||
                delta.sqrMagnitude >= .04f || motion.sqrMagnitude >= .04f) return false;
            delta.y = motion.y = 0f;
            float length = delta.magnitude;
            if (length < .002f) return false;
            float handTravel = Vector3.Dot(delta, motion) / length;
            if (handTravel < .002f) return false;
            delta *= Mathf.Min(1f, handTravel / length);
            return true;
        }

        void MoveLoads(PlayerRig rig, bool active, float dt)
        {
            bool swipe = Swipe(rig, active, out var from, out var delta);
            if (swipe) FindPushed(_loads, _sweep, from, delta);
            for (int i = _loads.Count - 1; i >= 0; i--)
            {
                var load = _loads[i];
                if (!load.Valid)
                {
                    load.Drop(Vector3.zero, Vector3.zero);
                    _loads.RemoveAt(i);
                    continue;
                }
                if (swipe && load.Pushed)
                {
                    if (load.Item is KitchenPiece pushed) pushed.StopCutMotion();
                    load.Pushed = false;
                    if (DTime.Now - _lastSwipe > .2f)
                        InteractionFeedback.Emit(transform.TransformPoint(load.Local.position), Holder.IsLeft ? rig.Right : rig.Left);
                    _lastSwipe = DTime.Now;
                    if (Push(ref load, delta))
                    {
                        var push = Vector3.ClampMagnitude(transform.TransformDirection(delta) / dt, 1.4f);
                        ReleaseLoad(load, push);
                        _loads.RemoveAt(i);
                        continue;
                    }
                    _loads[i] = load;
                }
                else if (active && load.Item is KitchenPiece piece && piece.AdvanceCut(dt, ref load.Local))
                {
                    load.Extents = piece.Extents(load.Local.rotation);
                    _loads[i] = load;
                }
                load.Place(transform);
            }
        }

        // Сдвигаем ряд соприкасающихся кусочков вместе. Все контакты проверяются
        // до изменения поз, иначе порядок выдачи из пула повлиял бы на результат.
        internal static void FindPushed(List<KitchenLoad> loads, List<int> sweep, Vector3 from, Vector3 delta)
        {
            sweep.Clear();
            for (int step = -1; step < sweep.Count; step++)
            {
                var start = step < 0 ? from : loads[sweep[step]].Local.position;
                var extent = step < 0 ? new Vector3(.044f, .045f, .044f) : loads[sweep[step]].Extents;
                for (int i = 0; i < loads.Count; i++)
                {
                    var next = loads[i];
                    if (next.Pushed || !next.Touched(start, delta, extent)) continue;
                    next.Pushed = true;
                    loads[i] = next;
                    sweep.Add(i);
                }
            }
        }

        internal static bool Push(ref KitchenLoad load, Vector3 delta)
        {
            var p = load.Local.position + delta;
            // Передний край открыт, с остальных трёх сторон есть бортики высотой 27,5 мм.
            p.x = Mathf.Clamp(p.x, -HalfWidth + load.Extents.x, HalfWidth - load.Extents.x);
            p.z = Mathf.Min(p.z, HalfDepth - load.Extents.z);
            load.Local.position = p;
            return p.z <= -HalfDepth;
        }

        void ReleaseLoad(KitchenLoad load, Vector3 extra)
        {
            if (load.Valid) load.Place(transform);
            var offset = transform.TransformDirection(load.Local.position);
            load.Drop(_velocity + Vector3.Cross(_spin, offset) + extra, _spin);
        }

        void Unload()
        {
            foreach (var load in _loads) ReleaseLoad(load, Vector3.zero);
            _loads.Clear();
        }

        // Перед захватом, повторным разрезом и возвратом в пул отсоединить
        // именно этот экземпляр. В списках не остаётся старой позы.
        public static void Forget(GrabItem item)
        {
            var board = Kitchen.I != null ? Kitchen.I.Board : null;
            if (board == null || item == null) return;
            KitchenLoad.Forget(board._loads, item);
            board._ladle.Forget(item);
        }

        void RestorePlayerCollision()
        {
            if (_ignored == null || !_ignored.enabled) return;
            var clearance = _ignored.bounds;
            clearance.Expand(2f * (_ignored.skinWidth + .01f));
            foreach (var c in _solids) if (c != null && c.enabled && c.bounds.Intersects(clearance)) return;
            foreach (var c in _solids) if (c != null && c.enabled) Physics.IgnoreCollision(c, _ignored, false);
            _ignored = null;
        }

        void ReturnHome()
        {
            _body.isKinematic = true;
            _body.interpolation = RigidbodyInterpolation.None;
            transform.SetLocalPositionAndRotation(_home.position, _home.rotation);
            _body.position = transform.position;
            _body.rotation = transform.rotation;
            _lostTime = 0;
            RestorePlayerCollision();
        }

        internal static void ReleaseForModeChange(HandController hand)
        {
            // Release before SetMode reparents the hand to the camera/XR origin.
            if (Kitchen.I == null || ToolRules.InDungeon || hand == null) return;
            if (hand.Held is KitchenBoard board) board.ResetBoard();
            else if (hand.Held is Tool tool && tool.Type == ToolType.Ladle)
            {
                if (Kitchen.I.Board != null) Kitchen.I.Board._ladle.Empty();
                hand.ForceRelease();
            }
            else if (hand.Held is Ingredient || hand.Held is KitchenPiece) hand.ForceRelease();
        }

        void ResetBoard()
        {
            if (Holder != null) Holder.ClearIfHolding(this);
            Holder = null;
            _velocity = _spin = Vector3.zero;
            Unload();
            _ladle.Empty();
            if (_body != null) ReturnHome();
        }

        void OnDisable() => ResetBoard();
    }
}
