using System;
using UnityEngine;

namespace Podz
{
    // Presentation only; the ONE real DungeonLoot is created by Monster.Capture
    // and remains registered under the dungeon root from the original capture frame.
    [DefaultExecutionOrder(120)]
    internal sealed class CapturedNetVisual : MonoBehaviour
    {
        internal const float InspectTime = 2.5f, TransitionTime = .42f;
        Tool _tool;
        NetBagVisual _bag;
        DungeonLoot _loot;
        Rigidbody _body;
        Renderer[] _visualRenders, _lootRenders;
        Collider[] _lootColliders;
        bool[] _rendererStates, _colliderStates;
        RigidbodyInterpolation _interpolation;
        Vector3 _safeDrop, _initialScale, _capLocal, _initialCap, _releaseStart, _dropTarget;
        Vector3 _baseLocalPosition;
        Quaternion _initialRotation, _releaseRotation;
        float _started, _releaseStarted = -1f, _capToFoot, _crampedSince = -1f;
        internal bool Inspecting => !_finished && _releaseStarted < 0f && _loot != null;
        bool _finished, _realHidden, _wasKinematic;

        internal static void DetachOnRelease(Tool tool)
        {
            if (tool == null || tool.Type != ToolType.Net) return;
            var caught = tool.GetComponentInChildren<CapturedNetVisual>();
            if (caught != null && !caught._finished && caught._releaseStarted < 0f)
                caught.StartRelease();
        }

        internal static bool Show(Mushroom mushroom, Tool tool, Vector3 opening, Vector3 capWorld, DungeonLoot loot)
        {
            if (mushroom == null || tool == null || loot == null) return false;
            var ghost = new GameObject("Captured mushroom (visual only)");
            try
            {
                return ShowCore(mushroom, tool, capWorld, loot, ghost);
            }
            catch (Exception e)
            {
                var view = ghost.GetComponent<CapturedNetVisual>();
                if (view != null) view.RevealAtSafeDrop();
                ghost.SetActive(false);
                Destroy(ghost);
                Debug.LogException(e);
                return false;
            }
        }

        static bool ShowCore(Mushroom mushroom, Tool tool, Vector3 capWorld, DungeonLoot loot, GameObject ghost)
        {
            var root = ghost.transform;
            root.SetParent(tool.transform, false);
            root.SetPositionAndRotation(mushroom.transform.position, mushroom.transform.rotation);
            root.localScale = mushroom.transform.lossyScale;
            var inverse = mushroom.transform.worldToLocalMatrix;
            int pieces = 0;
            foreach (var src in mushroom.GetComponentsInChildren<MeshRenderer>())
            {
                if (!src.enabled || src.forceRenderingOff ||
                    !src.TryGetComponent<MeshFilter>(out var filter) || filter.sharedMesh == null) continue;
                var child = src.transform;
                while (child.parent != mushroom.transform && child.parent != null) child = child.parent;
                string partName = child.name;
                if (!partName.StartsWith("RoundedRedBrownCap", StringComparison.Ordinal) &&
                    !partName.StartsWith("PlumpPaleBody", StringComparison.Ordinal) &&
                    !partName.StartsWith("ShortWalkingLeg", StringComparison.Ordinal) &&
                    !partName.StartsWith("DarkEye", StringComparison.Ordinal) &&
                    !partName.StartsWith("EyeGlint", StringComparison.Ordinal) &&
                    !partName.StartsWith("SmallMouth", StringComparison.Ordinal)) continue;
                var m = inverse * src.localToWorldMatrix;
                var part = new GameObject(src.name).transform;
                part.SetParent(root, false);
                part.SetLocalPositionAndRotation(m.MultiplyPoint3x4(Vector3.zero), m.rotation);
                part.localScale = m.lossyScale;
                part.gameObject.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                var renderer = part.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = src.sharedMaterials;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var props = new MaterialPropertyBlock();
                src.GetPropertyBlock(props);
                renderer.SetPropertyBlock(props);
                pieces++;
            }
            if (pieces == 0) { Destroy(ghost); return false; }
            var prev = tool.GetComponentInChildren<CapturedNetVisual>();
            if (prev != null && !prev._finished && prev._releaseStarted < 0f)
                prev.StartRelease();
            var view = ghost.AddComponent<CapturedNetVisual>();
            view._tool = tool;
            view._visualRenders = root.GetComponentsInChildren<Renderer>(true);
            view._baseLocalPosition = root.localPosition;
            view._bag = tool.GetComponent<NetBagVisual>();
            view._loot = loot;
            view._initialScale = root.localScale;
            view._capLocal = mushroom.transform.InverseTransformPoint(capWorld);
            view._initialCap = tool.transform.InverseTransformPoint(capWorld);
            view._initialRotation = root.localRotation;
            // Seat the actual lowest point of the captured model, not an arbitrary cap offset.
            float minY = view._capLocal.y;
            foreach (var renderer in view._visualRenders)
            {
                var b = renderer.localBounds;
                var m = root.worldToLocalMatrix * renderer.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                    minY = Mathf.Min(minY, m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents,
                        new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))).y);
            }
            view._capToFoot = (view._capLocal.y - minY) * Mathf.Abs(view._initialScale.y);
            view._started = Time.time;
            view._safeDrop = loot.transform.position;
            view.HideReal();
            view._bag?.HoldCapture(InspectTime + TransitionTime);
            if (view._bag != null) tool.Holder?.NotifyNetCapture(view);
            return true;
        }

        void HideReal()
        {
            _lootRenders = _loot.GetComponentsInChildren<Renderer>(true);
            _lootColliders = _loot.GetComponentsInChildren<Collider>(true);
            _rendererStates = new bool[_lootRenders.Length];
            _colliderStates = new bool[_lootColliders.Length];
            for (int i = 0; i < _lootRenders.Length; i++) _rendererStates[i] = _lootRenders[i].enabled;
            for (int i = 0; i < _lootColliders.Length; i++) _colliderStates[i] = _lootColliders[i].enabled;
            _realHidden = true;
            _loot.DeferredCapturePresentation = true;
            for (int i = 0; i < _lootRenders.Length; i++) _lootRenders[i].enabled = false;
            for (int i = 0; i < _lootColliders.Length; i++) _lootColliders[i].enabled = false;
            _body = _loot.GetComponent<Rigidbody>();
            if (_body != null)
            {
                _wasKinematic = _body.isKinematic;
                _interpolation = _body.interpolation;
                _body.isKinematic = true;
                _body.interpolation = RigidbodyInterpolation.None;
            }
        }

        void LateUpdate()
        {
            if (_finished) return;
            if (_loot == null) { _finished = true; Destroy(gameObject); return; }
            if (_tool == null) { RevealAtSafeDrop(); return; }
            float age = Time.time - _started;
            if (_releaseStarted < 0f)
            {
                // Preserve visible continuity at capture: begin in exact world
                // pose of the real mushroom, then draw it into the bag.
                // Do not squeeze the real-sized model through a compressed bag at a wall/floor.
                // Give the player's lifting motion time, then use the same safe reward release.
                if (age > .35f && _bag != null && !_bag.CanSeat(_capToFoot))
                {
                    if (_crampedSince < 0f) _crampedSince = Time.time;
                    else if (Time.time - _crampedSince > .12f) { StartRelease(); return; }
                }
                else _crampedSince = -1f;
                var axis = _bag != null ? _bag.Axis : Vector3.up;
                var pocket = _bag != null ? _bag.SettledPocket(_capToFoot) : new Vector3(0, .080f, .465f);
                float entering = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(age / .30f));
                float wiggle = Mathf.Sin(age * 19f) * Mathf.Sin(Mathf.Clamp01((age-.18f)/2.21f) * Mathf.PI);
                // Keep the feet toward the bottom; preserve a stable heading on inversion.
                var up = -axis;
                var forward = Vector3.ProjectOnPlane(Vector3.forward, up);
                if (forward.sqrMagnitude < .01f) forward = Vector3.ProjectOnPlane(Vector3.right, up);
                var desired = Quaternion.LookRotation(forward.normalized, up) * Quaternion.Euler(2f * wiggle, 0, 3f * wiggle);
                transform.localRotation = Quaternion.Slerp(_initialRotation, desired, entering);
                var cap = Vector3.Lerp(_initialCap, pocket, entering) + new Vector3(.004f * wiggle, 0, 0) * entering;
                _baseLocalPosition = cap - transform.localRotation * Vector3.Scale(_initialScale, _capLocal);
                ApplyNetPresentation();
                if (age >= InspectTime || (age > .30f && _tool.Holder == null))
                    StartRelease();
                return;
            }

            float t = Mathf.Clamp01((Time.time - _releaseStarted) / TransitionTime);
            // Transform visibly into the actual harvest drop at its release
            // position. Only the original reward appears; no second item.
            float ease = Mathf.SmoothStep(0f, 1f, t);
            transform.position = Vector3.Lerp(_releaseStart, _dropTarget, ease) + Vector3.up * (.055f * Mathf.Sin(Mathf.PI * t));
            transform.rotation = Quaternion.Slerp(_releaseRotation, Quaternion.identity, ease);
            transform.localScale = _initialScale * Mathf.Lerp(1f, .06f, ease);
            if (t >= 1f) Reveal(_dropTarget, true);
        }

        void ApplyNetPresentation()
        {
            if (_tool == null) return;
            // Captive follows the same legal visual offset as the rigid tool.
            // Raw tracking/hit poses and the real reward remain untouched.
            transform.localPosition = _baseLocalPosition +
                _tool.transform.InverseTransformVector(_tool.RuinsRenderOffset);
            if (_visualRenders != null)
                foreach (var renderer in _visualRenders)
                    if (renderer != null) renderer.forceRenderingOff = !_tool.RuinsRenderVisible;
        }

        void StartRelease()
        {
            if (_finished || _releaseStarted >= 0f) return;
            if (_bag != null) _bag.ReleaseCapture();
            if (_loot == null) { _finished = true; Destroy(gameObject); return; }
            ApplyNetPresentation();
            // The blocked net is hidden for a reason. Do not animate the
            // captive out of a raw hand inside masonry.
            if (_tool != null && !_tool.RuinsRenderVisible)
            {
                Reveal(_safeDrop, true);
                return;
            }
            _releaseStarted = Time.time;
            _releaseStart = transform.position;
            _releaseRotation = transform.rotation;
            transform.SetParent(_loot.transform.parent, true);
            if (_visualRenders != null)
                foreach (var renderer in _visualRenders)
                    if (renderer != null) renderer.forceRenderingOff = false;
            _initialScale = transform.localScale;
            var candidate = _releaseStart + Vector3.up * .02f;
            // Keep the normal original drop if the net entered an obstructed
            // spot, was stowed, or was carried out of the capture room.
            _dropTarget = _safeDrop;
            if (_tool != null && _tool.Holder != null &&
                Vector3.Distance(candidate, _safeDrop) < 1.35f &&
                !Rays.Blocked(_safeDrop + Vector3.up * .15f, candidate, _loot.transform))
            {
                var safe = UpperCaves.SafeDrop(candidate);
                if (Vector3.Distance(candidate, safe) < .16f)
                    _dropTarget = new Vector3(safe.x, Mathf.Max(safe.y, _safeDrop.y), safe.z);
            }
            // The visual transition must not cross masonry to reach a safe fallback.
            // Check both halves of the actual shallow arc. The real reward stays at
            // the original safe drop with the ordinary capture sparkle if obstructed.
            Vector3 arcMid = Vector3.Lerp(_releaseStart, _dropTarget, .5f) + Vector3.up * .055f;
            if (Rays.Blocked(_releaseStart, arcMid, _loot.transform) ||
                Rays.Blocked(arcMid, _dropTarget, _loot.transform))
                Reveal(_safeDrop, true);
        }

        void RevealAtSafeDrop() => Reveal(_safeDrop, false);

        void Reveal(Vector3 point, bool effects)
        {
            if (_finished) return;
            _finished = true;
            gameObject.SetActive(false);
            RestoreReal(point);
            if (effects) FX.Sparkle(point, new Color(.9f,.8f,.3f));
            Destroy(gameObject);
        }

        void RestoreReal(Vector3 point)
        {
            if (!_realHidden) return;
            _realHidden = false;
            if (_loot == null) return;
            _loot.transform.SetPositionAndRotation(point, Quaternion.identity);
            if (_body != null)
            {
                _body.position = point; _body.rotation = Quaternion.identity;
                _body.isKinematic = _wasKinematic;
                _body.interpolation = _interpolation;
                if (!_wasKinematic) GrabItem.SetVelocity(_body, Vector3.zero);
            }
            for (int i = 0; i < _lootRenders.Length; i++) if (_lootRenders[i] != null) _lootRenders[i].enabled = _rendererStates[i];
            for (int i = 0; i < _lootColliders.Length; i++) if (_lootColliders[i] != null) _lootColliders[i].enabled = _colliderStates[i];
            _loot.DeferredCapturePresentation = false;
            Physics.SyncTransforms();
        }

        void OnDisable()
        {
            if (!_finished)
            {
                _finished = true;
                RestoreReal(_safeDrop);
                Destroy(gameObject);
            }
        }
    }
}
