#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.XR;

namespace Podz
{
    [DefaultExecutionOrder(100)]
    internal sealed class VrMotionDiagnostics : MonoBehaviour
    {
        const int Capacity = 192;
        const float SampleInterval = 5f;
        static VrMotionDiagnostics _active;

        readonly Queue<string> _lines = new Queue<string>(Capacity);
        readonly List<(PlayerRig rig, HandController hand, string action, string details)> _handEvents =
            new List<(PlayerRig, HandController, string, string)>(16);
        readonly List<XRInputSubsystem> _subsystems = new List<XRInputSubsystem>();
        XRInputSubsystem _inputSubsystem;
        TrackingOriginModeFlags _lastOrigin;
        bool? _lastPoseValid, _lastCrouch;
        float _lastEyeY, _nextHeight;
        bool _dirty, _writeFailed;
        string _path;
        float _nextSample, _nextFlush, _nextUnexpected;

        void Awake()
        {
            if (!DebugOverlay.TestMode) { enabled = false; return; }
            _active = this;
            _path = Path.Combine(SaveSystem.ProfileDirectory, "podz-vr-movement.log");
            PreservePreviousSession();
        }

        void LateUpdate()
        {
            var rig = PlayerRig.I;
            if (rig != null && rig.IsXR)
            {
                var origin = OriginMode();
                if (_lastOrigin != origin)
                {
                    Append(rig, "origin-mode", $"previous={_lastOrigin}");
                    _lastOrigin = origin;
                }

                if (_lastPoseValid != rig.HasValidHeadPose)
                {
                    Append(rig, rig.HasValidHeadPose ? "tracking-valid" : "tracking-invalid");
                    _lastPoseValid = rig.HasValidHeadPose;
                }

                if (rig.HasValidHeadPose && _lastCrouch != rig.Crouched)
                {
                    _lastCrouch = rig.Crouched;
                    _lastEyeY = rig.Cam.transform.localPosition.y;
                    Append(rig, rig.Crouched ? "crouch" : "upright", mirror: false);
                }
                else if (rig.HasValidHeadPose && Time.unscaledTime >= _nextHeight &&
                    Mathf.Abs(rig.Cam.transform.localPosition.y - _lastEyeY) >= .15f)
                {
                    _nextHeight = Time.unscaledTime + .25f;
                    _lastEyeY = rig.Cam.transform.localPosition.y;
                    Append(rig, "height", mirror: false);
                }

                if (Time.unscaledTime >= _nextSample)
                {
                    _nextSample = Time.unscaledTime + SampleInterval;
                    WatchTrackingOrigin();
                    Append(rig, "sample", mirror: false);
                }
            }
            else _lastPoseValid = _lastCrouch = null;

            foreach (var sample in _handEvents)
            {
                if (sample.rig == null || sample.hand == null) continue;
                var arm = sample.hand.IsLeft ? sample.rig.Avatar?.left : sample.rig.Avatar?.right;
                Append(sample.rig, sample.action, sample.details + " visualAfter=" + TransformSample(arm?.wrist));
            }
            _handEvents.Clear();

            if (_dirty && Time.unscaledTime >= _nextFlush)
            {
                _nextFlush = Time.unscaledTime + 2f;
                Flush();
            }
        }

        void WatchTrackingOrigin()
        {
            SubsystemManager.GetSubsystems(_subsystems);
            var active = _subsystems.Find(subsystem => subsystem.running);
            if (active == _inputSubsystem) return;
            if (_inputSubsystem != null) _inputSubsystem.trackingOriginUpdated -= OnTrackingOriginUpdated;
            _inputSubsystem = active;
            if (_inputSubsystem != null) _inputSubsystem.trackingOriginUpdated += OnTrackingOriginUpdated;
        }

        void OnTrackingOriginUpdated(XRInputSubsystem subsystem) =>
            Record(PlayerRig.I, "origin-updated", $"subsystem={subsystem.GetTrackingOriginMode()}");

        static TrackingOriginModeFlags OriginMode() =>
            VrRig.On ? VrRig.I.Origin.CurrentTrackingOriginMode : TrackingOriginModeFlags.Unknown;

        internal static void Record(PlayerRig rig, string action, string details = "")
        {
            if (_active != null && rig != null && rig.IsXR) _active.Append(rig, action, details);
        }

        internal static void Item(PlayerRig rig, string action, HandController hand, IGrabbable item,
            Vector3? contact = null, string reason = "")
        {
            if (_active == null || !rig.IsXR || _active._handEvents.Count >= 16) return;
            var component = item as Component;
            string name = component != null ? component.name : item?.GetType().Name ?? "n/a";
            var arm = hand.IsLeft ? rig.Avatar?.left : rig.Avatar?.right;
            var raw = XRIn.ControllerSample(hand.Node);
            string toolGrip = "n/a";
            if (item is Tool tool && rig.Avatar != null && rig.Avatar.toolGrips != null)
                foreach (var grip in rig.Avatar.toolGrips)
                    if (grip != null && grip.tool == tool.Type)
                    {
                        toolGrip = tool.transform.TransformPoint(action == "grip-support" ?
                            grip.supportGripPoint : grip.gripPoint).ToString("F3");
                        break;
                    }
            string details = $"hand={(hand.IsLeft ? "L" : "R")} item={name} reason={reason} device={raw.layout ?? "n/a"} " +
                $"tracked={raw.tracked?.ToString() ?? "n/a"} controllerState={raw.state?.ToString() ?? "n/a"} " +
                $"rawLocal={raw.position?.ToString("F3") ?? "n/a"}/{raw.rotation?.ToString("F3") ?? "n/a"} " +
                $"controllerWorld={TransformSample(hand.transform)} visualBefore={TransformSample(arm?.wrist)} " +
                $"itemWorld={TransformSample(component != null ? component.transform : null)} " +
                $"contact={contact?.ToString("F3") ?? "n/a"} toolGripWorld={toolGrip}";
            _active._handEvents.Add((rig, hand, action, details));
        }

        internal static void BackpackChoice(PlayerRig rig, HandController hand, IGrabbable selected, string reason)
        {
            var bag = BackpackView.I;
            if (_active == null || !rig.IsXR || !Tools.InDungeon || bag == null) return;

            var point = hand.transform.position;
            float bagDistance = Vector3.Distance(point, bag.NearestGrabPoint(point));
            Tool closest = null, next = null;
            float first = float.PositiveInfinity, second = float.PositiveInfinity;
            foreach (var tool in rig.Tools.Values)
            {
                if (!tool.IsHome || !tool.CanGrab(hand)) continue;
                float distance = Vector3.Distance(point, tool.Home.position);
                if (distance < first)
                {
                    next = closest; second = first;
                    closest = tool; first = distance;
                }
                else if (distance < second) { next = tool; second = distance; }
            }

            string Candidate(Tool tool, float distance) => tool != null ? $"{tool.Type}@{distance:F3}m" : "none";
            string choice = selected is Component component ? component.name : "none";
            _active.Append(rig, "backpack-choice",
                $"hand={(hand.IsLeft ? "L" : "R")} distance={bagDistance:F3}m ready={bag.CanGrab(hand)} " +
                $"tools={Candidate(closest, first)},{Candidate(next, second)} selected={choice} reason={reason}");
        }

        internal static void BackpackDeposit(PlayerRig rig, HandController hand, ItemId item, int added, int remaining, string result)
        {
            if (_active == null || rig == null || !rig.IsXR || hand == null) return;
            _active.Append(rig, "backpack-deposit",
                $"hand={(hand.IsLeft ? "L" : "R")} item={item} added={added} remaining={remaining} " +
                $"total={Inventory.Backpack.Total}/{Inventory.Backpack.Capacity} result={result}");
        }

        static string TransformSample(Transform value) =>
            value != null ? $"{value.position:F3}/{value.rotation:F3}" : "n/a";

        internal static void CheckRootMotion(PlayerRig rig, Vector3 requested, Vector3 actual)
        {
            if (_active == null || Time.unscaledTime < _active._nextUnexpected) return;
            var wanted = new Vector2(requested.x, requested.z);
            var moved = new Vector2(actual.x, actual.z);
            if (moved.magnitude <= wanted.magnitude + .05f && actual.y <= Mathf.Max(requested.y, 0f) + .05f) return;
            _active._nextUnexpected = Time.unscaledTime + .5f;
            _active.Append(rig, "root-unexpected", $"requested={requested:F3} moved={actual:F3}");
        }

        void Append(PlayerRig rig, string action, string details = "", bool mirror = true)
        {
            var head = rig.Cam.transform;
            var capsule = rig.CollisionCapsule;
            var (isTracked, state) = XRIn.HeadTracking();
            var source = UnityEngine.InputSystem.InputSystem.GetDevice<UnityEngine.InputSystem.XR.XRHMD>();
            var rawEye = source?.centerEyePosition?.ReadValue();
            var rawDevice = source?.devicePosition?.ReadValue();
            var origin = VrRig.On ? VrRig.I.Origin.RequestedTrackingOriginMode.ToString() : "n/a";
            int floor = DungeonManager.I?.InDungeon == true ? DungeonManager.I.Level : 0;
            var root = rig.transform;
            var line = $"{Time.unscaledTime:F3}s floor={floor} {action} {details} " +
                $"origin={OriginMode()}/{origin} tracked={isTracked?.ToString() ?? "n/a"} state={state?.ToString() ?? "n/a"} " +
                $"valid={rig.HasValidHeadPose} hmdLocal={head.localPosition:F3} hmdWorld={head.position:F3} " +
                $"rawCenterEye={rawEye?.ToString("F3") ?? "n/a"} rawDevice={rawDevice?.ToString("F3") ?? "n/a"} " +
                $"camLocal={head.localPosition:F3} camWorld={head.position:F3} eyeAboveFeet={head.position.y - rig.Feet.y:F3} rootMinusFeetY={root.position.y - rig.Feet.y:F3} " +
                $"root={root.position:F3} yaw={root.eulerAngles.y:F1} offset={rig.Offset.localPosition:F3} " +
                $"body={capsule.transform.position:F3} height={capsule.height:F3} center={capsule.center:F3} " +
                $"grounded={capsule.isGrounded} left={rig.Left.transform.position:F3} right={rig.Right.transform.position:F3}";
            if (_lines.Count == Capacity) _lines.Dequeue();
            _lines.Enqueue(line);
            _dirty = true;
            if (mirror) Debug.Log("[Podz VR motion] " + line);
        }

        void PreservePreviousSession()
        {
            if (!File.Exists(_path)) return;
            try
            {
                if (File.Exists(_path + ".previous")) File.Copy(_path + ".previous", _path + ".older", true);
                File.Copy(_path, _path + ".previous", true);
            }
            catch (IOException error) { Debug.LogWarning("[Podz VR motion] Previous session: " + error.Message); }
            catch (System.UnauthorizedAccessException error) { Debug.LogWarning("[Podz VR motion] Previous session: " + error.Message); }
        }

        void Flush()
        {
            if (!_dirty || _writeFailed) return;
            try
            {
                var pending = _path + ".pending";
                File.WriteAllLines(pending, _lines);
                if (File.Exists(_path)) File.Replace(pending, _path, null);
                else File.Move(pending, _path);
                _dirty = false;
            }
            catch (IOException error) { WriteFailed(error.Message); }
            catch (System.UnauthorizedAccessException error) { WriteFailed(error.Message); }
        }

        void WriteFailed(string message)
        {
            _writeFailed = true;
            Debug.LogWarning("[Podz VR motion] " + message);
        }

        void OnApplicationPause(bool paused) { if (paused) Flush(); }
        void OnApplicationQuit() => Flush();

        void OnDestroy()
        {
            if (_inputSubsystem != null) _inputSubsystem.trackingOriginUpdated -= OnTrackingOriginUpdated;
            Flush();
            if (_active == this) _active = null;
        }
    }
}
#else
namespace Podz
{
    // Conditional stubs keep all diagnostics and argument evaluation out of Release.
    internal static class VrMotionDiagnostics
    {
        [System.Diagnostics.Conditional("UNITY_EDITOR"), System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
        internal static void Record(PlayerRig rig, string action, string details = "") { }
        [System.Diagnostics.Conditional("UNITY_EDITOR"), System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
        internal static void Item(PlayerRig rig, string action, HandController hand, IGrabbable item, UnityEngine.Vector3? contact = null, string reason = "") { }
        [System.Diagnostics.Conditional("UNITY_EDITOR"), System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
        internal static void BackpackChoice(PlayerRig rig, HandController hand, IGrabbable selected, string reason) { }
        [System.Diagnostics.Conditional("UNITY_EDITOR"), System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
        internal static void BackpackDeposit(PlayerRig rig, HandController hand, ItemId item, int added, int remaining, string result) { }
        [System.Diagnostics.Conditional("UNITY_EDITOR"), System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
        internal static void CheckRootMotion(PlayerRig rig, UnityEngine.Vector3 requested, UnityEngine.Vector3 actual) { }
    }
}
#endif
