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
        static readonly float[] PositionZ = { .052f, .046f, .038f, .040f, -.035f }; // T04: 5 mm toward pommel; cuff clears wrap start
        static readonly float[] Roll = { 1.5f, 4f, 0f, 2.5f, 0f };
        // Source dimensions: Kitchen/Utensils/build_utensils.py, distinct from dungeon artwork.
        // The small cook's knife and ladle have ~10–11mm half-widths; the cleaver is
        // 14.55 x 16.05mm and the wrapped mallet is ~18mm radius.
        internal static bool KitchenTool(Tool tool)
        {
            return tool != null && !ToolRules.InDungeon &&
                (ToolRules.IsKitchenTool(tool.Type) || tool.Type == ToolType.Cleaver || tool.Type == ToolType.Hammer);
        }

        static readonly float[,] KitchenFlex = {
            { 21, 54, 0, 47, 83, 66, 49, 88, 68, 46, 84, 66, 49, 73, 62 }, // knife
            { 14, 34, 0, 36, 76, 62, 38, 81, 64, 37, 77, 63, 37, 64, 58 }, // cleaver
            { 15.6f,45.8f,0,41.3f,75.4f,62.1f,39.3f,81.1f,64.4f,40.4f,76.9f,62.1f,46.4f,65.1f,54.2f }, // mallet
            { 20, 54, 0, 48, 84, 66, 50, 88, 68, 48, 85, 67, 50, 75, 63 }, // ladle
        };
        static int KitchenIndex(ToolType type) => type == ToolType.Knife ? 0 :
            type == ToolType.Cleaver ? 1 : type == ToolType.Hammer ? 2 : 3;

        internal static void KitchenRefine(ToolType type, int side, ref Vector3 point,
            ref Vector3 contact, ref Quaternion rotation)
        {
            int k = KitchenIndex(type);
            point = new Vector3(0, 0, k == 0 ? .045f : k == 1 ? .055f : k == 2 ? .052f : .066f);
            contact = new Vector3(0, k == 1 ? -.033f : k == 2 ? -.0314f : -.026f,
                k == 1 ? .0361f : k == 2 ? .0298f : .032f);
            rotation = Quaternion.Euler(0, -side * 90f, k == 2 ? side * 2.5f : 0f);
        }

        internal static Quaternion KitchenCurl(ToolType type, int side, int joint, float squeeze)
        {
            int k = KitchenIndex(type);
            float pressure = Mathf.Lerp(.97f, 1f, Mathf.Clamp01((squeeze - .6f) / .4f));
            float flex = KitchenFlex[k, joint] * pressure;
            return joint == 0 ? Quaternion.Euler(flex, (k == 1 ? 34f : k == 2 ? 50.8f : 36f) * side * pressure,
                (k == 1 ? 17f : 5f) * side * pressure) : Quaternion.Euler(flex, 0, 0);
        }

        // Food portions are not tools. A shallow pinch on little pieces, an enclosing grip
        // on larger ingredients; board supports a wide opposed rim grasp.
        internal static Quaternion LooseCurl(IGrabbable item, int side, int joint, float amount)
        {
            int finger = joint / 3, part = joint % 3;
            if (item is KitchenBoard)
            {
                float f = finger == 0 ? (part == 0 ? 20 : 37) : part == 0 ? 34 : part == 1 ? 61 : 40;
                return joint == 0 ? Quaternion.Euler(f, side * 46, side * 8) : Quaternion.Euler(f, 0, 0);
            }
            if (item is KitchenGrabItem food && food.TryGetComponent<BoxCollider>(out var box))
            {
                Vector3 size = box.size;
                float width = Mathf.Min(size.x, Mathf.Min(size.y,size.z));
                float pinch = 1f - Mathf.InverseLerp(.025f,.075f,width);
                float bend = finger == 0 ? (part == 0 ? 18 : 42) :
                    Mathf.Lerp(part == 0 ? 42 : part == 1 ? 75 : 55,
                        finger == 1 ? (part == 0 ? 29 : part == 1 ? 81 : 65) :
                        finger == 2 ? (part == 0 ? 35 : part == 1 ? 72 : 54) :
                        (part == 0 ? 24 : part == 1 ? 40 : 30),pinch);
                return joint == 0 ? Quaternion.Euler(bend,side * Mathf.Lerp(36,58,pinch),side * 9) :
                    Quaternion.Euler(bend,0,0);
            }
            return Quaternion.Euler((finger == 0 ? 42 : part == 0 ? 64 : part == 1 ? 76 : 52) * amount,0,0);
        }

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
