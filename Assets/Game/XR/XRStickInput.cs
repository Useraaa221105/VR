using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;

namespace Podz
{
    // XRI 3.x input readers on each authored controller. PlayerRig remains the only locomotion driver.
    [DisallowMultipleComponent, AddComponentMenu("Podz/XR Stick Input")]
    public sealed class XRStickInput : MonoBehaviour
    {
        [SerializeField] XRNode _hand = XRNode.LeftHand;
        [SerializeField] XRInputValueReader<Vector2> _axis = new XRInputValueReader<Vector2>("Thumbstick");
        [SerializeField] XRInputButtonReader _click = new XRInputButtonReader("Thumbstick Click");
        public XRNode Hand => _hand;
        public XRInputValueReader<Vector2> Axis => _axis;
        public XRInputButtonReader Click => _click;
        public bool Configured => _axis != null && _axis.inputSourceMode == XRInputValueReader.InputSourceMode.InputAction &&
            _axis.inputAction != null && _axis.inputAction.bindings.Count == 1 &&
            _click != null && _click.inputSourceMode == XRInputButtonReader.InputSourceMode.InputAction &&
            _click.inputActionPerformed != null && _click.inputActionPerformed.bindings.Count == 1;

        public void Configure(XRNode hand)
        {
            if (Configured && _hand == hand) return;
            if (isActiveAndEnabled) DisableActions();
            _hand = hand;
            var side = hand == XRNode.LeftHand ? "LeftHand" : "RightHand";
            var prefix = "<XRController>{" + side + "}/";
            _axis = new XRInputValueReader<Vector2>(side + " Stick", XRInputValueReader.InputSourceMode.InputAction);
            _axis.inputAction.AddBinding(prefix + "{Primary2DAxis}");
            _click = new XRInputButtonReader(side + " Stick Click", side + " Stick Click Value", true, XRInputButtonReader.InputSourceMode.InputAction);
            _click.inputActionPerformed.AddBinding(prefix + "{Primary2DAxisClick}");
            _click.inputActionValue.AddBinding(prefix + "{Primary2DAxisClick}");
            if (isActiveAndEnabled && Application.isPlaying) EnableActions();
        }

        public Vector2 Value => isActiveAndEnabled && Configured ? _axis.ReadValue() : Vector2.zero;
        public bool Pressed => isActiveAndEnabled && Configured && _click.ReadIsPerformed();

        void EnableActions() { _axis.EnableDirectActionIfModeUsed(); _click.EnableDirectActionIfModeUsed(); }
        void DisableActions() { _axis?.DisableDirectActionIfModeUsed(); _click?.DisableDirectActionIfModeUsed(); }
        void OnEnable() { if (Configured) EnableActions(); }
        void OnDisable() => DisableActions();
        void OnDestroy() { _axis?.inputAction?.Dispose(); _click?.inputActionPerformed?.Dispose(); _click?.inputActionValue?.Dispose(); }
    }
}
