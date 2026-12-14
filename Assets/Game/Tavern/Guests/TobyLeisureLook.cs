using UnityEngine;

namespace Podz
{
    internal enum TobyPose { Stand, Read, Warm }

    // A visual layer on the existing gait and serving rig. The route, chair,
    // delivery reservation, physical bowl, and CarrySocket are never moved here.
    internal sealed class TobyLeisureLook
    {
        readonly Transform _art, _book, _page, _smile, _thought, _warm;
        readonly ArtJoint _head, _body, _legL, _legR, _shinL, _shinR;
        readonly Arm _left, _right;
        readonly Quaternion _pageRest;
        readonly Vector3 _pagePosition;
        readonly float _leafSide = 1f;
        TobyPose _lastPose;
        float _time;
        const float BookY = .766f, BookZ = .255f, PageCycle = 5.55f;

        sealed class ArtJoint
        {
            internal readonly Transform T;
            internal readonly Vector3 At;
            readonly Quaternion _restLocal, _restArt;

            internal ArtJoint(Transform transform, Transform art)
            {
                T = transform;
                At = art.InverseTransformPoint(transform.position);
                _restLocal = transform.localRotation;
                _restArt = Quaternion.Inverse(art.rotation) * transform.rotation;
            }

            internal void ResetLocal() => T.localRotation = _restLocal;

            internal void Rotate(Transform art, Quaternion change, float blend)
                => T.rotation = Quaternion.Slerp(T.rotation, art.rotation * change * _restArt, blend);
        }

        sealed class Arm
        {
            readonly ArtJoint _shoulder, _elbow, _wrist;
            readonly Vector3 _upper, _lower;
            readonly Transform _art;
            internal readonly float Side;

            internal Arm(ArtJoint shoulder, ArtJoint elbow, ArtJoint wrist, Transform art)
            {
                _shoulder = shoulder;
                _elbow = elbow;
                _wrist = wrist;
                _art = art;
                _upper = elbow.At - shoulder.At;
                _lower = wrist.At - elbow.At;
                Side = Mathf.Sign(wrist.At.x);
            }

            internal void ResetLocal()
            {
                _elbow.ResetLocal();
                _wrist.ResetLocal();
            }

            internal void Reach(Vector3 destination, Quaternion hand, float blend)
            {
                Vector3 to = destination - _shoulder.At;
                Vector3 aim = to.normalized;
                float a = _upper.magnitude, b = _lower.magnitude;
                float d = Mathf.Clamp(to.magnitude, Mathf.Abs(a - b) + .005f, a + b - .005f);
                float along = (a * a - b * b + d * d) / (2f * d);
                float height = Mathf.Sqrt(Mathf.Max(0, a * a - along * along));
                // Downward and slightly outward so elbows do not cross through the chest.
                var outwards = Vector3.ProjectOnPlane(new Vector3(.37f * Side, -.93f, -.08f), aim).normalized;
                Vector3 upper = aim * along + outwards * height;
                _shoulder.Rotate(_art, Quaternion.FromToRotation(_upper, upper), blend);
                _elbow.Rotate(_art, Quaternion.FromToRotation(_lower, aim * d - upper), blend);
                _wrist.Rotate(_art, hand, blend);
            }
        }

        internal TobyLeisureLook(Transform owner, Transform art)
        {
            _art = art;
            var nodes = art.GetComponentsInChildren<Transform>(true);
            // Geometry is exported flat (to avoid grandchild axis conversions in FBX).
            // Bind the authored splits before the established walk/serving driver captures
            // its pivots, so any arm swing still moves the entire arm and its fingers.
            var head = Find(nodes, "Head");
            Transform Chain(string piece, Transform pivot)
            {
                var part = Find(nodes, piece);
                if (part && pivot && part.parent != pivot) part.SetParent(pivot, true);
                return part;
            }
            ArtJoint Joint(Transform t) => t ? new ArtJoint(t, art) : null;
            Arm BindArm(string suffix)
            {
                var shoulder = Find(nodes, "Arm" + suffix);
                var elbow = Chain("Forearm" + suffix, shoulder);
                var wrist = Chain("Hand" + suffix, elbow);
                return shoulder && elbow && wrist ? new Arm(Joint(shoulder), Joint(elbow), Joint(wrist), art) : null;
            }

            _head = Joint(head);
            _body = Joint(Find(nodes, "Body"));
            _smile = Chain("FaceSmile", head);
            _thought = Chain("FaceRead", head);
            _warm = Chain("FaceWarm", head);
            _left = BindArm("L");
            _right = BindArm("R");
            var l = Find(nodes, "LegL");
            var r = Find(nodes, "LegR");
            _legL = Joint(l);
            _legR = Joint(r);
            _shinL = Joint(Chain("ShinL", l));
            _shinR = Joint(Chain("ShinR", r));

            var prefab = Resources.Load<GameObject>("PodzVisitorArt/TobyStorybook");
            if (prefab)
            {
                _book = new GameObject("TobyReadingBook").transform;
                _book.SetParent(art, false);
                var instance = Object.Instantiate(prefab, _book, false);
                KitchenArt.PrepareModel(instance);
                _page = Find(instance.GetComponentsInChildren<Transform>(true), "BookLeaf");
                if (_page)
                {
                    _page.SetParent(_book, true);
                    _pageRest = _page.localRotation;
                    _pagePosition = _page.localPosition;
                    // FBX axis conversion can mirror the side of an asymmetric mesh.
                    // Start the matching hand there, and always sweep outward/upward.
                    var paper = _page.GetComponent<MeshRenderer>();
                    if (paper) _leafSide = Mathf.Sign(_book.InverseTransformPoint(paper.bounds.center).x);
                    Show(_page, false);
                }
                Show(_book, false);
            }
            Expression(0);
        }

        internal void Apply(TobyPose pose, float blend, float dt, bool carrying)
        {
            // In the same frame as a new tray load, snap the secondary pose layer
            // back to the neutral rig; no shoulder or book pose shifts that bowl.
            if (carrying) { pose = TobyPose.Stand; blend = 0f; }
            if (pose != _lastPose) _time = 0;
            _lastPose = pose;
            _time += Mathf.Min(Mathf.Max(0f, dt), .06f);
            _left?.ResetLocal();
            _right?.ResetLocal();
            _shinL?.ResetLocal();
            _shinR?.ResetLocal();
            if (_body != null) _body.T.position = _art.TransformPoint(_body.At);
            if (pose == TobyPose.Stand || blend <= .002f)
            {
                Expression(0);
                Show(_book, false);
                Show(_page, false);
                return;
            }

            float weight = Mathf.SmoothStep(0f, 1f, blend);
            if (_body != null) _body.T.position = _art.TransformPoint(_body.At +
                Vector3.down * (pose == TobyPose.Read ? .009f * weight : 0f));
            if (pose == TobyPose.Read) Read(weight);
            else Warm(weight);
        }

        void Read(float weight)
        {
            float leafTime = Mathf.Repeat(_time, PageCycle);
            float turn = Mathf.Clamp01((leafTime - 4.12f) / .82f);
            float reaching = Ease((leafTime - 3.83f) / .36f) * Ease((5.23f - leafTime) / .34f);
            float flip = Ease(turn);
            float pageLift = Mathf.Sin(flip * Mathf.PI);
            float scanning = Mathf.Sin(_time * 1.6f);
            // Short legs dangle from the front of the first-floor chair (.46 m seat).
            // The +Z position is a perch on the seat, not a change to navigation.
            _art.localPosition += new Vector3(0, .110f, .145f) * weight;
            _legL?.Rotate(_art, Quaternion.Euler(-97f, 0, -4f), weight);
            _legR?.Rotate(_art, Quaternion.Euler(-96f, 0, 4f), weight);
            _shinL?.Rotate(_art, Quaternion.Euler(-13f + 2.6f * scanning, 0, -3f), weight);
            _shinR?.Rotate(_art, Quaternion.Euler(-13f - 2.3f * scanning, 0, 3f), weight);
            // Look up just as the page rises. This keeps the leaf clear of the face.
            _head?.Rotate(_art, Quaternion.Euler(31f - 15.5f * pageLift, 5.8f * scanning, -2f), weight);
            Expression(weight > .43f ? 1 : 0);

            float rise = .003f * Mathf.Sin(_time * 2.0f);
            float further = .027f * pageLift;
            ReadHand(_left, rise, reaching, flip, further, weight);
            ReadHand(_right, rise, reaching, flip, further, weight);
            if (!_book) return;
            Show(_book, weight > .34f);
            _book.SetLocalPositionAndRotation(new Vector3(0, BookY + rise, BookZ + further),
                Quaternion.Euler(-24f + 8f * pageLift, 0f, .7f * scanning));
            _book.localScale = Vector3.one * Ease((weight - .32f) / .52f);
            if (_page)
            {
                bool airborne = weight > .84f && turn > .012f && turn < .985f;
                Show(_page, airborne);
                _page.SetLocalPositionAndRotation(_pagePosition,
                    Quaternion.AngleAxis(179f * flip * _leafSide, Vector3.forward) * _pageRest);
            }
        }

        void ReadHand(Arm arm, float rise, float reach, float turn, float further, float weight)
        {
            if (arm == null) return;
            float z = .164f + further, y = BookY - .055f + rise;
            var wrist = new Vector3(arm.Side * .133f, y, z);
            var rotation = Quaternion.Euler(6f, arm.Side * -10f, arm.Side * -7f);
            if (arm.Side * _leafSide > 0f)
            {
                // Reach to the leaf, lift, follow the turn, then let the other
                // hand support the spine while these fingers settle back.
                float arch = Mathf.Sin(turn * Mathf.PI);
                var over = new Vector3(arm.Side * Mathf.Lerp(.116f, -.113f, turn), BookY + .026f + .097f * arch, .197f + further);
                wrist = Vector3.Lerp(wrist, over, reach);
                rotation = Quaternion.Slerp(rotation, Quaternion.Euler(15f - 19f * arch,
                    arm.Side * Mathf.Lerp(-12f, -28f, turn), arm.Side * (-9f - 29f * arch)), reach);
            }
            arm.Reach(wrist, rotation, weight);
        }

        void Warm(float weight)
        {
            Show(_book, false);
            Show(_page, false);
            float period = Mathf.Repeat(_time, 5.36f);
            float rub = Ease((period - 3.43f) / .37f) * Ease((5.16f - period) / .40f);
            float breaths = Mathf.Sin(2.3f * _time);
            _head?.Rotate(_art, Quaternion.Euler(12f + 3f * breaths + 8f * rub, -4f * rub, 2f * breaths), weight);
            Expression(weight > .48f && period < 4.65f ? 2 : 0);
            WarmHand(_left, rub, breaths, weight);
            WarmHand(_right, rub, breaths, weight);
        }

        void WarmHand(Arm arm, float rub, float wave, float weight)
        {
            if (arm == null) return;
            float s = arm.Side;
            var extend = new Vector3(s * .115f, .754f + .010f * wave, .272f);
            var rubTogether = new Vector3(s * .056f, .763f + s * .012f * Mathf.Sin(_time * 15.8f),
                .174f + s * .018f * Mathf.Sin(_time * 15.8f));
            var stretch = Quaternion.Euler(48f, -10f * s, 10f * s);
            var inward = Quaternion.Euler(16f, -17f * s, -71f * s);
            arm.Reach(Vector3.Lerp(extend, rubTogether, rub), Quaternion.Slerp(stretch, inward, rub), weight);
        }

        void Expression(int kind)
        {
            if (!_smile) return;
            Show(_thought, kind == 1);
            Show(_warm, kind == 2);
            Show(_smile, (kind != 1 || !_thought) && (kind != 2 || !_warm));
        }

        static float Ease(float u) => Mathf.SmoothStep(0f, 1f, u);

        static Transform Find(Transform[] nodes, string name)
        {
            foreach (var t in nodes) if (t.name == name) return t;
            return null;
        }

        static void Show(Transform t, bool on)
        {
            if (t && t.gameObject.activeSelf != on) t.gameObject.SetActive(on);
        }
    }
}
