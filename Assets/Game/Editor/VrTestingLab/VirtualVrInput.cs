#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;

namespace Podz.EditorLab
{
    [Serializable]
    public struct VrPose
    {
        public Vector3 position;
        public Quaternion rotation;
        public bool tracked;
        public VrPose(Vector3 position, Quaternion rotation, bool tracked = true)
        { this.position = position; this.rotation = rotation; this.tracked = tracked; }
    }

    [Serializable]
    public struct VrHand
    {
        public VrPose pose;
        public Vector2 stick;
        public float grip, trigger;
        public bool primary, secondary, stickClick;
    }

    [Serializable]
    public sealed class VrInputFrame
    {
        public string label;
        public int frames = 1;
        public VrPose head;
        public VrHand left, right;
        public VrInputFrame Copy() => (VrInputFrame)MemberwiseClone();
        public static VrInputFrame Neutral() => new VrInputFrame
        {
            label = "neutral",
            head = new VrPose(new Vector3(0, 1.63f, 0), Quaternion.identity),
            left = new VrHand { pose = new VrPose(new Vector3(-.31f, 1.22f, .34f), Quaternion.identity) },
            right = new VrHand { pose = new VrPose(new Vector3(.34f, 1.26f, .34f), Quaternion.identity) },
        };
    }

    [Serializable]
    public sealed class VrInputRecording
    {
        public int schemaVersion = 1;
        public string title;
        public bool isCheatProfile;
        public int seed;
        public int fps = 72;
        public VrInputFrame[] frames;
    }

    /// Sends XRI device state only; it does not call game mechanics or control native OpenXR.
    public sealed class VirtualVrInput : IDisposable
    {
        XRSimulatedHMD head;
        XRSimulatedController left, right;
        readonly bool previousForce;
        bool disposed;
        const int PositionAndRotation = 3;

        public VirtualVrInput()
        {
            if (!Application.isPlaying || !SaveSystem.VrLabProfileActive)
                throw new InvalidOperationException("Start isolated VR Testing Lab Play Mode first.");
            if (InputSystem.GetDevice<XRHMD>() != null || XRController.leftHand != null || XRController.rightHand != null)
                throw new InvalidOperationException("An XR device is already present. Stop hardware, Mock, and XR Device Simulator first.");
            previousForce = XRIn.ForceActive;
            try
            {
                if (!InputSystem.ListLayouts().Contains("XRSimulatedHMD"))
                    InputSystem.RegisterLayout<XRSimulatedHMD>();
                if (!InputSystem.ListLayouts().Contains("XRSimulatedController"))
                    InputSystem.RegisterLayout<XRSimulatedController>();
                head = InputSystem.AddDevice<XRSimulatedHMD>();
                left = InputSystem.AddDevice<XRSimulatedController>();
                right = InputSystem.AddDevice<XRSimulatedController>();
                InputSystem.SetDeviceUsage(left, "LeftHand");
                InputSystem.SetDeviceUsage(right, "RightHand");
                XRIn.ForceActive = true;
                Queue(VrInputFrame.Neutral());
            }
            catch { Dispose(); throw; }
        }

        public bool OwnsActiveDevices => !disposed && InputSystem.GetDevice<XRHMD>() == head
            && XRController.leftHand == left && XRController.rightHand == right;

        public void Queue(VrInputFrame frame)
        {
            if (disposed || !OwnsActiveDevices)
                throw new InvalidOperationException("Lost ownership of virtual devices; no event was queued.");
            if (frame == null || !Valid(frame.head) || !Valid(frame.left) || !Valid(frame.right))
                throw new ArgumentException("Pose/input contains invalid or unbounded values.", nameof(frame));
            var h = frame.head;
            var q = h.rotation.normalized;
            var hmd = new XRSimulatedHMDState
            {
                devicePosition = h.position, centerEyePosition = h.position,
                deviceRotation = q, centerEyeRotation = q,
                leftEyePosition = h.position + q * new Vector3(-.032f, 0, 0),
                rightEyePosition = h.position + q * new Vector3(.032f, 0, 0),
                leftEyeRotation = q, rightEyeRotation = q, isTracked = h.tracked,
                trackingState = h.tracked ? PositionAndRotation : 0
            };
            InputSystem.QueueStateEvent(head, hmd);
            InputSystem.QueueStateEvent(left, State(frame.left));
            InputSystem.QueueStateEvent(right, State(frame.right));
        }

        public static VrPose FromWorldPose(Vector3 position, Quaternion orientation)
        {
            Transform offset = PlayerRig.I?.Offset;
            if (offset == null) throw new InvalidOperationException("XR origin is not ready.");
            return new VrPose(offset.InverseTransformPoint(position), Quaternion.Inverse(offset.rotation) * orientation);
        }

        internal static bool IsValidFrame(VrInputFrame value) => value != null && value.frames > 0
            && value.frames <= 36000 && Valid(value.head) && Valid(value.left) && Valid(value.right);
        static bool Valid(VrPose p) => Finite(p.position.x) && Finite(p.position.y) && Finite(p.position.z)
            && p.position.sqrMagnitude < 2500f && Finite(p.rotation.x) && Finite(p.rotation.y)
            && Finite(p.rotation.z) && Finite(p.rotation.w) && Quaternion.Dot(p.rotation,p.rotation) > .0001f
            && Quaternion.Dot(p.rotation,p.rotation) < 100f;
        static bool Valid(VrHand h) => Valid(h.pose) && Finite(h.stick.x) && Finite(h.stick.y)
            && Finite(h.trigger) && Finite(h.grip);
        static bool Finite(float value) => !float.IsInfinity(value) && !float.IsNaN(value);

        static XRSimulatedControllerState State(VrHand hand)
        {
            var state = new XRSimulatedControllerState
            {
                devicePosition = hand.pose.position, deviceRotation = hand.pose.rotation.normalized,
                isTracked = hand.pose.tracked, trackingState = hand.pose.tracked ? PositionAndRotation : 0,
                primary2DAxis = Vector2.ClampMagnitude(hand.stick, 1f),
                grip = Mathf.Clamp01(hand.grip), trigger = Mathf.Clamp01(hand.trigger)
            };
            return state.WithButton(ControllerButton.PrimaryButton, hand.primary)
                        .WithButton(ControllerButton.SecondaryButton, hand.secondary)
                        .WithButton(ControllerButton.Primary2DAxisClick, hand.stickClick)
                        .WithButton(ControllerButton.GripButton, state.grip > .6f)
                        .WithButton(ControllerButton.TriggerButton, state.trigger > .6f);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            XRIn.ForceActive = previousForce;
            if (head != null && head.added) InputSystem.RemoveDevice(head);
            if (left != null && left.added) InputSystem.RemoveDevice(left);
            if (right != null && right.added) InputSystem.RemoveDevice(right);
        }
    }
}
#endif