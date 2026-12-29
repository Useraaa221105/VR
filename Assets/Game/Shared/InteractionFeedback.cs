using UnityEngine;
using UnityEngine.XR;
namespace Podz
{
    public static class InteractionFeedback
    {
        public static void Emit(Vector3 pos, HandController hand = null, bool success = false)
            => EmitCore(pos, hand, success, true);

        internal static void EmitTool(Vector3 pos, HandController hand, bool useGenericAudio)
            => EmitCore(pos, hand, false, useGenericAudio);

        static void EmitCore(Vector3 pos, HandController hand, bool success, bool audible)
        {
            if (audible) Sfx.Play(success ? SfxId.Success : SfxId.Click, pos, .35f);
            var flash=new GameObject("InteractionFlash"); flash.transform.position=pos;
            for(int i=0;i<4;i++)Prim.Sphere("Spark",flash.transform,Quaternion.Euler(0,i*90,0)*Vector3.forward*.025f,Vector3.one*.018f,success?new Color(1f,.8f,.3f):Color.white);
            Object.Destroy(flash,.18f);
            Pulse(pos, hand);
        }

        // Hunt result feedback only goes to the controller which actually made contact.
        // Leave the common hand/kitchen interaction feedback unchanged.
        internal static void HuntPulse(HandController hand, bool accepted)
        {
            if (PlayerRig.I?.IsXR != true || hand == null || !hand.CurrentTrackingAvailable) return;
            var device = InputDevices.GetDeviceAtXRNode(hand.Node);
            if (device.TryGetHapticCapabilities(out var caps) && caps.supportsImpulse && caps.numChannels > 0)
                device.SendHapticImpulse(0, accepted ? .32f : .12f, accepted ? .09f : .035f);
        }

        // A repeated cut already has sound and a visible slice, so avoid spawning
        // the generic click and four spark meshes for each stroke.
        public static void Pulse(Vector3 pos, HandController hand = null)
        {
            if(hand==null && PlayerRig.I!=null && PlayerRig.I.IsXR)
            {
                var p=PlayerRig.I;
                hand=Vector3.Distance(p.Left.transform.position,pos)<Vector3.Distance(p.Right.transform.position,pos)?p.Left:p.Right;
            }
            if (hand == null || PlayerRig.I == null || !PlayerRig.I.IsXR) return;
            var device = InputDevices.GetDeviceAtXRNode(hand.Node);
            if (device.TryGetHapticCapabilities(out var caps) && caps.supportsImpulse) device.SendHapticImpulse(0,.25f,.07f);
        }
    }
}
