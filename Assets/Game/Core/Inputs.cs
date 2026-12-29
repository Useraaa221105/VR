using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using UnityEngine.XR.Management;
using UnityEngine.InputSystem.XR;
using UnityEngine.InputSystem.Controls;
using InputDevice = UnityEngine.InputSystem.InputDevice;

namespace Podz
{
    /// <summary>Клавиатура/мышь (Input System) — режим без шлема для проверки в редакторе.</summary>
    public static class DIn
    {
        public static bool Held(Key k) => Keyboard.current != null && Keyboard.current[k].isPressed;
#if UNITY_EDITOR
        public static bool Down(Key k) => (Keyboard.current != null && Keyboard.current[k].wasPressedThisFrame) || (_fakeKey == k && _fakeFrame == Time.frameCount);
        public static bool LMB => (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) || (_fakeKey == Key.None && _fakeClick && _fakeFrame == Time.frameCount);
        // автотест: «нажать» клавишу/щелчок в следующем кадре (в пакетном режиме у окна нет фокуса, настоящие события не доходят)
        static Key _fakeKey; static bool _fakeClick; static int _fakeFrame = -1;
        public static void DebugTap(Key k) { _fakeKey = k; _fakeClick = false; _fakeFrame = Time.frameCount + 1; }
        public static void DebugClick() { _fakeKey = Key.None; _fakeClick = true; _fakeFrame = Time.frameCount + 1; }
#else
        public static bool Down(Key k) => Keyboard.current != null && Keyboard.current[k].wasPressedThisFrame;
        public static bool LMB => Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
#endif
        public static bool RMB => Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame;
        public static bool MMB => Mouse.current != null && Mouse.current.middleButton.wasPressedThisFrame;
        public static Vector2 MouseDelta => Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;
    }

    /// <summary>
    /// Шлем и контроллеры через Input System (OpenXR на Quest 3 и XR Device Simulator из XR Interaction Toolkit
    /// дают одинаковые устройства XRHMD/XRController). Один вход для всей игры: позы, grip, trigger, кнопки, стики.
    /// </summary>
    public static class XRIn
    {
        public enum LaunchMode { Desktop, Link, Standalone, Simulator }
        public static LaunchMode Mode { get; private set; }
        public static bool SmoothTurn { get; private set; }
        public static bool Diagnostics { get; private set; }
        static XRManagerSettings _ownedManager;

        static bool HasArgument(string name) =>
            System.Array.Exists(System.Environment.GetCommandLineArgs(), arg => arg == name);

        static void SelectLaunchMode()
        {
            Mode = LaunchMode.Desktop;
#if UNITY_EDITOR
            if (SaveSystem.VrLabProfileActive) return; // Isolated input host owns the simulator; do not activate Link or sample.
#endif
            SmoothTurn = HasArgument("-podz-smooth-turn");
            Diagnostics = HasArgument("-podz-xr-diagnostics");
#if UNITY_ANDROID && !UNITY_EDITOR
            Mode = LaunchMode.Standalone;
#elif UNITY_EDITOR_WIN
            if (!HasArgument("-podz-desktop") && !DebugOverlay.DesktopEditorTest)
            {
                bool windows = UnityEditor.EditorUserBuildSettings.activeBuildTarget == UnityEditor.BuildTarget.StandaloneWindows64;
                if (windows && HasArgument("-podz-vr"))
                    Mode = LaunchMode.Link;
                else if (HasArgument("-podz-simulator"))
                    Mode = LaunchMode.Simulator;
                else if (windows && UnityEditor.EditorPrefs.GetBool("PodzVrLink", false))
                    Mode = LaunchMode.Link;
                else if (!Application.isBatchMode && UnityEditor.EditorPrefs.GetBool("PodzVrSimulator", false))
                    Mode = LaunchMode.Simulator;
            }
#elif UNITY_STANDALONE_WIN
            if (!HasArgument("-podz-desktop"))
            {
                if (HasArgument("-podz-vr")) Mode = LaunchMode.Link;
                else if (HasArgument("-podz-simulator")) Mode = LaunchMode.Simulator;
            }
#endif
            Debug.Log($"[Podz XR] requested mode={Mode}, smoothTurn={SmoothTurn}");
        }

        public static System.Collections.IEnumerator StartLink()
        {
            if (Mode != LaunchMode.Link) yield break;
            var manager = XRGeneralSettings.Instance?.Manager;
            if (manager == null)
            {
                Debug.LogError("[Podz XR] XR Manager is missing for Windows.");
                yield break;
            }
            if (manager.activeLoader == null)
            {
                yield return manager.InitializeLoader();
                if (manager.activeLoader == null)
                {
                    Debug.LogWarning("[Podz XR] No OpenXR loader. Start Meta Horizon Link in the headset before launching.");
                    yield break;
                }
                _ownedManager = manager;
                Application.quitting += StopLink;
                manager.StartSubsystems();
            }
            Debug.Log($"[Podz XR] Link loader={manager.activeLoader.name}");
        }

        public static void StopLink()
        {
            Application.quitting -= StopLink;
            var manager = _ownedManager;
            _ownedManager = null;
            if (manager != null && manager.activeLoader != null)
                manager.DeinitializeLoader(); // Also stops the running subsystems.
        }

        /// <summary>Контролы одной руки, найденные по стандартным usage (одинаковы у OpenXR Touch и симулятора XRI).</summary>
        class Hand
        {
            public XRController Dev;
            public Vector3Control Pos; public QuaternionControl Rot;
            public ButtonControl Tracked; public IntegerControl TrackingState;
            public AxisControl Grip, Trig; public ButtonControl Prim, Sec, StickClick; public Vector2Control Stick;
        }
        static readonly Hand[] _h = { new Hand(), new Hand() };
        static XRHMD _hmdDev;
        static ButtonControl _headTracked;
        static IntegerControl _headTrackingState;
        static Vector3Control _hp; static QuaternionControl _hr;

        static T ByUsage<T>(InputDevice d, string usage) where T : InputControl
        {
            foreach (var c in d.allControls) if (c is T t) foreach (var u in c.usages) if (u == usage) return t;
            return null;
        }

        static T ByName<T>(InputDevice d, string name) where T : InputControl => d.TryGetChildControl<T>(name);

        static Hand GetHand(int i)
        {
            var dev = i == 0 ? XRController.leftHand : XRController.rightHand;
            var h = _h[i];
            if (h.Dev == dev) return h;
            h.Dev = dev;
            if (dev == null) { h.Pos = null; h.Rot = null; h.Tracked = null; h.TrackingState = null; h.Grip = h.Trig = null; h.Prim = h.Sec = h.StickClick = null; h.Stick = null; return h; }
            h.Pos = ByName<Vector3Control>(dev, "devicePosition") ?? ByUsage<Vector3Control>(dev, "DevicePosition");
            h.Rot = ByName<QuaternionControl>(dev, "deviceRotation") ?? ByUsage<QuaternionControl>(dev, "DeviceRotation");
            h.Tracked = ByName<ButtonControl>(dev, "isTracked");
            h.TrackingState = ByName<IntegerControl>(dev, "trackingState");
            h.Grip = ByUsage<AxisControl>(dev, "Grip");
            h.Trig = ByUsage<AxisControl>(dev, "Trigger");
            h.Prim = ByUsage<ButtonControl>(dev, "PrimaryButton");
            h.Sec = ByUsage<ButtonControl>(dev, "SecondaryButton");
            h.Stick = ByUsage<Vector2Control>(dev, "Primary2DAxis");
            h.StickClick = ByUsage<ButtonControl>(dev, "Primary2DAxisClick");
            return h;
        }

        static XRHMD Hmd()
        {
            var d = InputSystem.GetDevice<XRHMD>();
            if (d != _hmdDev)
            {
                _hmdDev = d;
                _hp = d == null ? null : (ByName<Vector3Control>(d, "centerEyePosition") ?? ByName<Vector3Control>(d, "devicePosition"));
                _hr = d == null ? null : (ByName<QuaternionControl>(d, "centerEyeRotation") ?? ByName<QuaternionControl>(d, "deviceRotation"));
                _headTracked = d == null ? null : ByName<ButtonControl>(d, "isTracked");
                _headTrackingState = d == null ? null : ByName<IntegerControl>(d, "trackingState");
            }
            return d;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            ForceActive = false;
            _hmdDev = null; _hp = null; _hr = null;
            _headTracked = null; _headTrackingState = null;
            _h[0] = new Hand(); _h[1] = new Hand();
            SelectLaunchMode();
        }

        /// <summary>Автотест/симулятор: считать, что шлем надет, даже если XR-подсистема не запущена.</summary>
        public static bool ForceActive;

        /// <summary>Шлем подключён: настоящий (OpenXR) или симулятор XRI (XRSimulatedHMD — наследник XRHMD).</summary>
        public static bool Active => ForceActive || (Mode != LaunchMode.Desktop &&
            (XRSettings.isDeviceActive || InputSystem.GetDevice<XRHMD>() != null));

        public static string DiagnosticStatus()
        {
            var manager = XRGeneralSettings.Instance?.Manager;
            var loader = manager?.activeLoader;
            var display = loader?.GetLoadedSubsystem<XRDisplaySubsystem>();
            string State(InputDevice device) => device == null ? "missing" :
                $"{device.layout}/tracked={device.TryGetChildControl<ButtonControl>("isTracked")?.isPressed}";
            string HandValues(XRNode hand) => $"stick={Stick(hand)} grip={Grip(hand):F2} trigger={Trigger(hand):F2}";
            return $"mode={Mode} active={Active} loader={loader?.name ?? "none"} initialized={manager?.isInitializationComplete} " +
                $"display={display?.running == true} HMD={State(Hmd())} L={State(GetHand(0).Dev)} {HandValues(XRNode.LeftHand)} " +
                $"R={State(GetHand(1).Dev)} {HandValues(XRNode.RightHand)}";
        }

        static int H(XRNode n) => n == XRNode.LeftHand ? 0 : 1;
        public static bool HeadPose(out Vector3 p, out Quaternion r)
        {
            Hmd();
            return ReadTrackedPose(_hp, _hr, _headTracked, _headTrackingState, out p, out r);
        }

        static bool ReadTrackedPose(Vector3Control position, QuaternionControl rotation, ButtonControl tracked,
            IntegerControl trackingState, out Vector3 p, out Quaternion r)
        {
            p = Vector3.zero;
            r = Quaternion.identity;
            if (position == null || rotation == null || tracked?.isPressed == false) return false;
            const int required = (int)(InputTrackingState.Position | InputTrackingState.Rotation);
            if (trackingState != null && (trackingState.ReadValue() & required) != required) return false;
            p = position.ReadValue();
            r = rotation.ReadValue();
            return float.IsFinite(p.x) && float.IsFinite(p.y) && float.IsFinite(p.z) &&
                float.IsFinite(r.x) && float.IsFinite(r.y) && float.IsFinite(r.z) && float.IsFinite(r.w) &&
                Quaternion.Dot(r, r) > .0001f;
        }

        internal static (bool? tracked, int? state) HeadTracking()
        {
            Hmd();
            return (_headTracked?.isPressed, _headTrackingState?.ReadValue());
        }

        public static bool Pose(XRNode n, out Vector3 p, out Quaternion r)
        {
            var h = GetHand(H(n));
            return ReadTrackedPose(h.Pos, h.Rot, h.Tracked, h.TrackingState, out p, out r);
        }

        internal static (string layout, Vector3? position, Quaternion? rotation, bool? tracked, int? state) ControllerSample(XRNode node)
        {
            var h = GetHand(H(node));
            return (h.Dev?.layout, h.Pos?.ReadValue(), h.Rot?.ReadValue(), h.Tracked?.isPressed, h.TrackingState?.ReadValue());
        }

        static XRStickInput StickComponent(XRNode n) => PlayerRig.I == null ? null :
            (n == XRNode.LeftHand ? PlayerRig.I.Left : PlayerRig.I.Right)?.StickInput;
        public static bool StickClick(XRNode n) => StickComponent(n) is { } source ? source.Pressed : GetHand(H(n)).StickClick?.isPressed == true;

        public static float Grip(XRNode n) { var h = GetHand(H(n)); return h.Grip != null ? h.Grip.ReadValue() : 0f; }
        public static float Trigger(XRNode n) { var h = GetHand(H(n)); return h.Trig != null ? h.Trig.ReadValue() : 0f; }
        public static bool Primary(XRNode n) { var h = GetHand(H(n)); return h.Prim != null && h.Prim.isPressed; }
        public static bool Secondary(XRNode n) { var h = GetHand(H(n)); return h.Sec != null && h.Sec.isPressed; }
        public static Vector2 Stick(XRNode n)
        {
            if (StickComponent(n) is { } source) return source.Value;
            var h = GetHand(H(n)); return h.Stick != null ? h.Stick.ReadValue() : Vector2.zero;
        }

        static readonly List<XRInputSubsystem> _subs = new List<XRInputSubsystem>();

        public static void SetFloorOrigin()
        {
            _subs.Clear();
            SubsystemManager.GetSubsystems(_subs);
            foreach (var s in _subs) s.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor);
        }
    }

    /// <summary>Детектор нажатия (переход false→true) для кнопок/осей.</summary>
    public struct Edge
    {
        bool _prev;
        public bool Down { get; private set; }
        public bool Up { get; private set; }
        public bool Held { get; private set; }
        public void Update(bool now) { Down = now && !_prev; Up = !now && _prev; Held = now; _prev = now; }
    }
}
