using UnityEngine;

namespace Podz
{
    // Visual-only anatomical grip calibration. Coordinates and angles follow the authored
    // five compact tools and Hunter's +Z digit bones; no tracking or hit geometry is changed.
    internal static class DungeonGripPose
    {
        // Thumb opposition and each finger's MCP/PIP/DIP flexion, in degrees. The thumb has
        // two bound joints. The middle/ring/little fingers use different arc lengths.
        static readonly float[,] Flex = {
            { 20.8f, 53.8f, 0, 41.7f, 81.9f, 65, 42, 87, 67, 40.8f, 82.9f, 65.6f, 43.9f, 71.8f, 61 }, // spatula
            { 11.3f, 45.4f, 0, 45.4f, 75.6f, 63.3f, 32.9f, 86.6f, 64.9f, 40.7f, 77.9f, 64.9f, 48.4f, 64.1f, 55.5f }, // net
            { 13.4f, 32.5f, 0, 40.5f, 79.2f, 65.5f, 41.1f, 85.2f, 67, 40, 81, 65.7f, 39.8f, 67.3f, 60.4f }, // cleaver
            { 15.6f, 45.8f, 0, 41.3f, 75.4f, 62.1f, 39.3f, 81.1f, 64.4f, 40.4f, 76.9f, 62.1f, 46.4f, 65.1f, 54.2f }, // mallet
            { 16.4f, 36.4f, 0, 59, 54, 53, 54.1f, 45.2f, 58, 44.3f, 45.2f, 55, 56.2f, 58.4f, 46.6f }, // flat shield strap
        };
        // Baked hand vertices + prefab bind poses were fitted against the actual shaft cross
        // sections, including the mirrored thumb. Avoid rotating the thumb through the wood.
        static readonly float[] Opposition = { 32.9f, 39.5f, 30.7f, 50.8f, 64.6f };
        static readonly float[] ThumbRoll = { 2.8f, 4.8f, 18.4f, 6.1f, 23.6f };
        static readonly float[] PalmY = { -.0284f, -.0305f, -.0292f, -.0314f, -.0271f };
        static readonly float[] PalmZ = { .0313f, .0333f, .0361f, .0298f, .0339f };
        // Grip near the rear of each actual handle; keeps the forearm cuff away from the shaft.
        static readonly float[] PositionZ = { .052f, .046f, .058f, .045f, -.035f };
        static readonly float[] Roll = { 1.5f, 4f, 0f, 2.5f, 0f };
        static int Index(ToolType type) => (int)type - (int)ToolType.Spatula;
        internal static void Refine(ToolType type, int side, bool support, ref Vector3 point,
            ref Vector3 palmContact, ref Quaternion rotation)
        {
            int k = Index(type);
            if ((uint)k >= 5u) return;
            point = new Vector3(0, 0, support ? .015f : PositionZ[k]);
            palmContact = new Vector3(0, PalmY[k], PalmZ[k]);
            if (k == 4)
            {
                // Strap is asymmetric (buckle and its curved mount). Keep both hands behind
                // the bowl, with independent wrist offsets rather than mirroring the buckle.
                point.x = side < 0 ? -.0059f : .0169f;
                if (side > 0) palmContact = new Vector3(0, -.0286f, .0314f);
            }
            // The bowl's internal leather strap crosses X. A normal handle is Z-aligned.
            // Rotate the forearm behind, not through, the shield's convex front.
            rotation = k == 4
                ? Quaternion.Euler(-90f, 0f, 0f)
                : Quaternion.AngleAxis(side * Roll[k], Vector3.forward) *
                    Quaternion.Euler(0f, -side * 90f, 0f);
        }

        internal static bool TryCurl(ToolType type, int side, bool support, int joint, float squeeze,
            ref Quaternion delta)
        {
            int k = Index(type);
            if ((uint)k >= 5u) return false;
            // A held item is already enclosed at the acquisition threshold. Use just subtle
            // pressure modulation to avoid driving finger pads through the handle.
            float pressure = Mathf.Lerp(.97f, 1f, Mathf.Clamp01((squeeze - .6f) / .4f));
            float flex = Flex[k, joint] * pressure;
            if (joint == 0)
                delta = Quaternion.Euler(flex, side * Opposition[k] * pressure,
                    side * ThumbRoll[k] * pressure);
            else
                delta = Quaternion.Euler(flex, 0f, 0f);
            return true;
        }
    }
}
