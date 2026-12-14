using UnityEngine;

namespace Podz
{
    // All measurements are stall-local metres. Only this character moves: the sales
    // display, counter, stairs and customer routes stay where the hall placed them.
    internal sealed class TavernMerchantMotion
    {
        internal const float LaneZ = -.872f;
        const float LaneMin = -2.59f, LaneMax = -.50f;
        const float Pace = .51f, Acceleration = 2.6f;
        const float LookEnter = 2.78f, LookExit = 3.20f;
        const float Release = .23f, AirTime = .68f, Catch = Release + AirTime, Finish = Catch + .22f;
        const float HalfStep = .137f;

        sealed class Pivot
        {
            internal readonly Transform T;
            internal readonly Vector3 Rest;

            internal Pivot(string name, Transform parent, Transform mesh)
            {
                T = new GameObject(name).transform;
                T.SetParent(parent, false);
                Rest = parent.InverseTransformPoint(mesh.position);
                T.localPosition = Rest;
                mesh.SetParent(T, true);
            }

            internal void Angle(float pitch, float yaw = 0, float roll = 0)
                => T.localRotation = Quaternion.Euler(pitch, yaw, roll);

            internal void Step(float phase, float blend)
            {
                float u = Mathf.Repeat(phase * 2f, 1f);
                bool onFloor = phase < .5f;
                float sweep = onFloor ? 1f - 2f * u : -1f + u * (-2f + u * (12f - 8f * u));
                float s = -sweep * HalfStep * blend / Rest.y;
                float c = Mathf.Sqrt(1f - s * s);
                // Toe/heel distances are from the hip origin to the authored sole.
                // Do not lift or drive a stance boot through the plank floor.
                var p = Rest;
                float lift = Mathf.Sin(u * Mathf.PI);
                p.y = Rest.y * c + Mathf.Max(s * .202f, -s * .109f)
                    + (onFloor ? 0 : .042f * lift * lift * blend);
                T.SetLocalPositionAndRotation(p, Quaternion.AngleAxis(Mathf.Asin(s) * Mathf.Rad2Deg, Vector3.right));
            }
        }

        readonly Transform _root, _stall, _torso;
        readonly Pivot _legL, _legR, _armL, _armR, _head, _wrist, _coin;
        Vector3 _releasePoint;
        Quaternion _releaseRotation;
        float _yaw, _speed, _phase, _gait, _wait, _lookLost, _flick;
        float _destination = LaneMin, _toss = -1f;
        bool _walking, _tossed, _attention;
        float _lookPitch, _lookSide;
        const float HipY = .69f;

        internal TavernMerchantMotion(Transform figure)
        {
            _root = figure;
            _stall = figure.parent;
            var parts = figure.GetComponentsInChildren<Transform>(true);
            _torso = new GameObject("MerchantTorsoPivot").transform;
            _torso.SetParent(figure, false);
            _torso.localPosition = Vector3.up * HipY;
            var body = Find("Body");
            if (body) body.SetParent(_torso, true);
            _head = Bind("Head", _torso);
            _legL = Bind("LegL", figure);
            _legR = Bind("LegR", figure);
            _armL = Bind("ArmL", _torso);
            _armR = Bind("ArmR", _torso);
            _wrist = Bind("CoinWrist", _armL?.T ?? _torso);
            _coin = Bind("Coin", _wrist?.T ?? _torso);

            Transform Find(string name)
            {
                foreach (var part in parts) if (part.name == name) return part;
                return null;
            }

            Pivot Bind(string name, Transform parent)
            {
                var mesh = Find(name);
                return mesh ? new Pivot(name + "Pivot", parent, mesh) : null;
            }
        }

        internal bool Tick(float delta, PlayerRig player, bool canVisit, bool speaking, float nod, float laugh)
        {
            if (delta <= 0) return false;
            // Don't teleport a step or an entire throw after a frame hitch.
            float dt = Mathf.Min(delta, .05f);
            var pos = _root.localPosition;
            var feet = canVisit ? _stall.InverseTransformPoint(player.Feet) : Vector3.one * 100f;
            var eye = canVisit ? _stall.InverseTransformPoint(player.HeadPos) : Vector3.one * 100f;
            var gaze = eye - pos;
            bool groundFloor = canVisit && Mathf.Abs(feet.y) < .76f;
            bool front = groundFloor && feet.z >= .30f && feet.x >= -3.60f && feet.x <= .96f;
            float reach = _attention ? LookExit : LookEnter;
            if (front && gaze.x * gaze.x + gaze.z * gaze.z <= reach * reach &&
                !Rays.Blocked(player.HeadPos, _root.TransformPoint(new Vector3(0, 1.48f, .14f)), _root))
            {
                _attention = true;
                _lookLost = 0;
            }
            else if (_attention && (!front || (_lookLost += dt) > .22f)) _attention = false;

            // Someone may walk behind the counter via the open service lane. Yield
            // before the moving belly collider reaches their capsule.
            bool giveWay = groundFloor && Mathf.Abs(feet.z - pos.z) < .70f &&
                Mathf.Abs(feet.x - pos.x) < .86f;
            bool watch = (_attention || speaking) && canVisit;
            bool stop = watch || giveWay || speaking;

            float oldToss = _toss;
            if (stop && _toss >= 0f && _toss < Release)
            {
                _toss = -1f; // Coin never left the hand; ease the wind-up back to rest.
                _wait = 0f;
            }
            if (_toss >= 0f) _toss += dt;
            if (_toss >= Finish)
            {
                _toss = -1f;
                _wait = 0f;
            }

            // At an end, face the room, flip the coin once, then turn and walk
            // to the other end. An approach holds us at the place of meeting.
            float moveYaw = _destination == LaneMin ? -90f : 90f;
            bool air = _toss >= Release && _toss < Catch;
            float desiredYaw = watch ? Mathf.Clamp(Mathf.Atan2(gaze.x, gaze.z) * Mathf.Rad2Deg, -78f, 78f)
                : _walking ? moveYaw : 0f;
            float beforeYaw = _yaw;
            _yaw = Mathf.MoveTowardsAngle(_yaw, desiredYaw, (air && watch ? 95f : 218f) * dt);

            float remaining = Mathf.Abs(pos.x - _destination);
            float pace = _walking && !stop && Mathf.Abs(Mathf.DeltaAngle(_yaw, moveYaw)) < 23f
                ? Mathf.Min(Pace, Mathf.Sqrt(2f * Acceleration * remaining)) : 0f;
            _speed = speaking ? 0f : Mathf.MoveTowards(_speed, pace, Acceleration * dt);
            float x = Mathf.MoveTowards(pos.x, _destination, Mathf.Min(remaining, _speed * dt));
            if (_walking && remaining < .001f && !stop)
            {
                _walking = false;
                _destination = _destination == LaneMin ? LaneMax : LaneMin;
                _speed = _wait = 0f;
                _tossed = false;
            }

            if (!_walking && !stop && _toss < 0f && Mathf.Abs(Mathf.DeltaAngle(_yaw, 0f)) < 9f)
            {
                _wait += dt;
                if (!_tossed && _coin != null && _wait >= .45f) _toss = 0f;
                else if ((_tossed || _coin == null) && _wait >= .42f) _walking = true;
            }

            float moved = Mathf.Abs(x - pos.x);
            pos.x = x;
            bool colliderMoved = moved > 0f || !Mathf.Approximately(beforeYaw, _yaw);
            if (colliderMoved)
                _root.SetLocalPositionAndRotation(pos, Quaternion.Euler(0, _yaw, 0));

            // Foot phase follows distance rather than game clock; anchor the stance
            // foot and shorten the step when slowing or yielding to a customer.
            _phase = Mathf.Repeat(_phase + moved / (4f * HalfStep), 1f);
            _gait = Mathf.MoveTowards(_gait, Mathf.Clamp01(_speed / Pace), dt * 6f);
            _legL?.Step(_phase, _gait);
            _legR?.Step(Mathf.Repeat(_phase + .5f, 1f), _gait);
            float step = _phase * (2f * Mathf.PI);
            float sway = Mathf.Sin(step) * _gait;
            float bounce = (.5f - .5f * Mathf.Cos(2f * step)) * _gait;
            _torso.SetLocalPositionAndRotation(new Vector3(.004f * sway, HipY + .011f * bounce, 0),
                Quaternion.Euler(.85f * _gait, 1.7f * sway, 1.3f * sway));
            _armR?.Angle(8f * sway);
            AnimateCoin(oldToss, air, sway, dt);
            AnimateHead(gaze, watch, nod, laugh, dt);
            return colliderMoved;
        }

        void AnimateCoin(float oldToss, bool air, float sway, float dt)
        {
            // One short anticipation, quick fingertip release, a two-turn
            // ballistic arc, and a small follow-through into the catching fingers.
            float age = _toss;
            float flick = age < 0f ? 0f : age < .16f ? 15f * Smooth(age / .16f)
                : age < Release ? Mathf.Lerp(15f, -19f, Smooth((age - .16f) / (Release - .16f)))
                : age < Release + .18f ? Mathf.Lerp(-19f, 0f, Smooth((age - Release) / .18f))
                : age < Catch ? 0f : 10f * Mathf.Sin(Mathf.PI * Mathf.Clamp01((age - Catch) / (Finish - Catch)));
            _flick = Mathf.MoveTowards(_flick, flick, 550f * dt);
            _armL?.Angle(-7f * sway + .21f * _flick);
            _wrist?.Angle(_flick, 0, .15f * _flick);
            if (_coin == null) return;

            // Wrists can move while turning; leaving the scene never creates an
            // inventory item and nothing collides with the player or the counter.
            _coin.T.SetLocalPositionAndRotation(_coin.Rest, Quaternion.identity);
            if (!air) return;
            if (oldToss < Release)
            {
                _releasePoint = _coin.T.position;
                _releaseRotation = _coin.T.rotation;
                _tossed = true;
            }
            float u = Mathf.Clamp01((age - Release) / AirTime);
            Vector3 hand = _coin.T.position;
            Vector3 outside = Mathf.Sign(_root.InverseTransformPoint(hand).x) * _root.right;
            Vector3 arc = Vector3.Lerp(_releasePoint, hand, Smooth(u)) +
                Vector3.up * (.34f * 4f * u * (1f - u)) + outside * (.036f * Mathf.Sin(Mathf.PI * u));
            var rotation = Quaternion.Slerp(_releaseRotation, _coin.T.rotation, u) *
                Quaternion.AngleAxis(720f * u, Vector3.right);
            _coin.T.SetPositionAndRotation(arc, rotation);
        }

        void AnimateHead(Vector3 gaze, bool watch, float nod, float laugh, float dt)
        {
            float pitch = watch ? Mathf.Clamp(-Mathf.Atan2(gaze.y - 1.47f,
                Mathf.Max(.25f, new Vector2(gaze.x, gaze.z).magnitude)) * Mathf.Rad2Deg, -14f, 14f) : 0f;
            float lookSide = watch ? Mathf.Clamp(Mathf.DeltaAngle(_yaw,
                Mathf.Atan2(gaze.x, gaze.z) * Mathf.Rad2Deg), -26f, 26f) : 0f;
            _lookPitch = Mathf.MoveTowards(_lookPitch, pitch, 85f * dt);
            _lookSide = Mathf.MoveTowards(_lookSide, lookSide, 195f * dt);
            float t = DTime.Now;
            float noticeCoin = _toss >= Release && _toss < Catch ? 3f * Mathf.Sin(Mathf.PI * (_toss - Release) / AirTime) : 0;
            _head?.Angle(_lookPitch + 1.1f * Mathf.Sin(t * 1.52f) + nod - noticeCoin,
                _lookSide + (watch ? 1.1f : 4.5f) * Mathf.Sin(t * .86f),
                1.55f * Mathf.Sin(t * .64f) - 1.8f * laugh);
        }

        static float Smooth(float t) => Mathf.SmoothStep(0f, 1f, t);
    }
}
