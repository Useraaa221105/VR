using System.Collections.Generic;
using System.Linq;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Podz
{
    /// <summary>
    /// VR-обвязка игрока на XR Interaction Toolkit 3: XR Origin, менеджер взаимодействий, Near-Far Interactor в каждой руке
    /// (grip — взять, trigger — действие) и мост «кнопка игры ↔ XRI»: любую кнопку (Pressable) можно нажать лучом издалека
    /// или рукой вблизи. Удары и хват инструментов считаются своим HitDetector/HandController (ТЗ 8.3), а XRI отвечает за
    /// трекинг-обвязку и взаимодействие с кнопками/меню.
    /// </summary>
    public class VrRig : MonoBehaviour
    {
        public static VrRig I { get; private set; }
        public static bool On => I != null && I.enabled;
        public XROrigin Origin { get; private set; }
        public XRInteractionManager Manager { get; private set; }
        public NearFarInteractor LeftInteractor { get; private set; }
        public NearFarInteractor RightInteractor { get; private set; }
        /// <summary>Сколько раз кнопка игры нажата через XRI (для автотеста).</summary>
        public static int XriPresses;
        static int _dungeonUiPressFrame = -1, _merchantUiPressFrame=-1;
        internal static bool MerchantPressedThisFrame=>_merchantUiPressFrame==Time.frameCount;

        static readonly List<Pressable> _pending = new List<Pressable>();
        readonly List<InputAction> _actions = new List<InputAction>();
        PodzHeadPoseDriver _headPose;

        internal bool RefreshHeadPose() => _headPose != null && _headPose.RefreshPose();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { I = null; XriPresses = 0; _dungeonUiPressFrame = _merchantUiPressFrame = -1; _pending.Clear(); }

        /// <summary>Включить VR-обвязку на игроке (вызывается PlayerRig при обнаружении шлема или симулятора).</summary>
        public static VrRig Attach(PlayerRig rig)
        {
            var v = rig.GetComponent<VrRig>();
            if (v == null) v = rig.gameObject.AddComponent<VrRig>();
            v.enabled = true;
            return v;
        }

        public static void Detach(PlayerRig rig)
        {
            var v = rig != null ? rig.GetComponent<VrRig>() : null;
            if (v != null) v.enabled = false;
        }

        void Awake()
        {
            I = this;
            var rig = GetComponent<PlayerRig>();
            _headPose = rig.Cam.gameObject.AddComponent<PodzHeadPoseDriver>();

            // Configure the origin before its Awake, without disabling the active player or camera.
            var host = new GameObject("XR Origin");
            host.SetActive(false);
            host.transform.SetParent(rig.Offset.parent, false);
            Origin = host.AddComponent<XROrigin>();
            Origin.Origin = gameObject;
            Origin.Camera = rig.Cam;
            Origin.CameraYOffset = 0f;
            Origin.CameraFloorOffsetObject = rig.Offset.gameObject;
            host.SetActive(true);
            // The new parent is active and identity relative to the old one; preserve the local pose.
            rig.Offset.SetParent(host.transform, false);
            Origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Floor;

            Manager = FindAnyObjectByType<XRInteractionManager>();
            if (Manager == null) Manager = new GameObject("XR Interaction Manager").AddComponent<XRInteractionManager>();

            LeftInteractor = MakeInteractor(rig.Left, "{LeftHand}");
            RightInteractor = MakeInteractor(rig.Right, "{RightHand}");

            foreach (var p in FindObjectsByType<Pressable>()) Bridge(p);
        }

        NearFarInteractor MakeInteractor(HandController hand, string usage)
        {
            var go = new GameObject("NearFarInteractor");
            go.SetActive(false); // настроить ввод до OnEnable
            go.transform.SetParent(hand.transform, false);
            var it = go.AddComponent<NearFarInteractor>();
            it.interactionManager = Manager;
            it.selectInput.inputSourceMode = XRInputButtonReader.InputSourceMode.InputAction;
            it.selectInput.inputActionPerformed = Button($"<XRController>{usage}/{{GripButton}}", $"<XRController>{usage}/{{Grip}}");
            it.selectInput.inputActionValue = Value($"<XRController>{usage}/{{Grip}}");
            it.activateInput.inputSourceMode = XRInputButtonReader.InputSourceMode.InputAction;
            it.activateInput.inputActionPerformed = Button($"<XRController>{usage}/{{TriggerButton}}", $"<XRController>{usage}/{{Trigger}}");
            it.activateInput.inputActionValue = Value($"<XRController>{usage}/{{Trigger}}");
            go.SetActive(true);
            return it;
        }

        InputAction Button(params string[] paths)
        {
            var a = new InputAction(type: InputActionType.Button);
            foreach (var p in paths) a.AddBinding(p);
            a.Enable(); _actions.Add(a);
            return a;
        }

        InputAction Value(string path)
        {
            var a = new InputAction(type: InputActionType.Value, binding: path, expectedControlType: "Axis");
            a.Enable(); _actions.Add(a);
            return a;
        }

        void OnEnable()
        {
            I = this;
            if (_headPose != null) _headPose.enabled = true;
            if (LeftInteractor != null) LeftInteractor.gameObject.SetActive(true);
            if (RightInteractor != null) RightInteractor.gameObject.SetActive(true);
            foreach (var a in _actions) a.Enable();
        }

        void OnDisable()
        {
            if (_headPose != null) _headPose.enabled = false;
            if (LeftInteractor != null) LeftInteractor.gameObject.SetActive(false);
            if (RightInteractor != null) RightInteractor.gameObject.SetActive(false);
            foreach (var a in _actions) a.Disable();
        }

        void OnDestroy()
        {
            foreach (var a in _actions) a.Dispose();
            _actions.Clear();
            if (I == this) I = null;
        }

        void Update()
        {
            // кнопки, созданные после включения VR (новые этажи, магазин), подключаем к XRI порциями — без поиска по сцене
            for (int i = _pending.Count - 1; i >= 0; i--) { Bridge(_pending[i]); _pending.RemoveAt(i); }
        }

        internal static bool IsHovering(Pressable target)
        {
            if (!On || target == null) return false;
            return Hovered(I.LeftInteractor) || Hovered(I.RightInteractor);

            bool Hovered(NearFarInteractor interactor)
            {
                if (interactor == null) return false;
                var hovered = interactor.interactablesHovered;
                for (int i = 0; i < hovered.Count; i++)
                    if (hovered[i] is Component component && component.GetComponent<Pressable>() == target)
                        return true;
                return false;
            }
        }

        // Touch and XRI ray must agree on which panel owns the dungeon trigger.
        internal static bool AllowsTriggerPress(Pressable p)
        {
            if (GameMenu.Blocking || BackpackView.Open || MerchantPressedThisFrame || p == null || !p.isActiveAndEnabled || !p.Interactable || !DebugOverlay.AllowsPress(p) || !TavernMerchantMenu.AllowsPress(p)) return false;
            if (!ToolRules.InDungeon) return true;
            if (!p.isActiveAndEnabled || _dungeonUiPressFrame == Time.frameCount ||
                (Fader.I != null && Fader.I.Busy) || DragonAdventure.I?.DeathOpen == true) return false;
            if (DebugOverlay.VrMenuOpen || TavernMerchantMenu.IsOpen) return true; // Already filtered to this panel.
            if (DungeonSettings.Open) return p.GetComponentInParent<DungeonSettings>() != null;
            return !ToolRules.HuntActionsBlocked; // Book, tutorial, backpack or other blocking state.
        }

        internal static void DispatchTriggerPress(Pressable p)
        {
            // A close button must not let the other hand click through in the same frame.
            if(!AllowsTriggerPress(p))return;
            if(TavernMerchantMenu.IsOpen) _merchantUiPressFrame=Time.frameCount;
            if (ToolRules.InDungeon && HudPanel.ModalOpen) _dungeonUiPressFrame = Time.frameCount;
            p.Press();
        }

        public static void PressHovered(HandController hand)
        {
            if (!On) return;
            if (TavernMerchantMenu.HandleRay(hand)) return;
            var it = hand.IsLeft ? I.LeftInteractor : I.RightInteractor;
            if (it == null) return;
            var hovered = it.interactablesHovered;
            for (int i = 0; i < hovered.Count; i++)
            {
                var c = hovered[i] as Component;
                var p = c != null ? c.GetComponent<Pressable>() : null;
                if (!AllowsTriggerPress(p) || !hand.AllowsRuinsWorldPress(p)) continue;
                XriPresses++;
                DispatchTriggerPress(p);
                return;
            }
        }

        /// <summary>Вызывается из Pressable.Start: зарегистрировать кнопку для XRI.</summary>
        public static void Register(Pressable p) { if (On) _pending.Add(p); }

        static void Bridge(Pressable p)
        {
            if (p == null || p.GetComponent<XRSimpleInteractable>() != null) return;
            var col = p.GetComponent<Collider>();
            if (col == null) return;
            var target = p.gameObject.AddComponent<XRSimpleInteractable>();
            // Grip must not capture the conversation target or a shop button.
            // Selection suppresses subsequent hover even when the trigger is aimed correctly.
            if (p.GetComponentInParent<TavernMerchant>() != null || p.GetComponentInParent<TavernMerchantMenu>() != null)
                target.selectFilters.Add(new XRSelectFilterDelegate((_, _) => false));
        }

        /// <summary>Автотест: передать наведение через XRI и вызвать тот же путь нажатия, что у trigger.</summary>
        public bool DebugPressViaXri(Pressable p, bool left = false)
        {
            if (p == null) return false;
            Bridge(p);
            var si = p.GetComponent<XRSimpleInteractable>();
            var it = left ? LeftInteractor : RightInteractor;
            if (si == null || it == null || Manager == null) return false;
            int before = XriPresses;
            var simulatedHover = !it.interactablesHovered.Contains(si);
            if (simulatedHover) Manager.HoverEnter((IXRHoverInteractor)it, si);
            var rig = GetComponent<PlayerRig>();
            PressHovered(left ? rig.Left : rig.Right);
            if (simulatedHover) Manager.HoverExit((IXRHoverInteractor)it, si);
            return XriPresses > before;
        }
    }

    // Keep Podz's pose validity and device fallback in one real camera driver.
    // The player calls it in gameplay and before render, in the same order as hand/body updates.
    internal sealed class PodzHeadPoseDriver : TrackedPoseDriver
    {
        protected override void OnUpdate() { }
        protected override void OnBeforeRender() { }

        internal bool RefreshPose()
        {
            if (!isActiveAndEnabled || !XRIn.HeadPose(out var position, out var rotation)) return false;
            transform.SetLocalPositionAndRotation(position, rotation);
            return true;
        }
    }
}
