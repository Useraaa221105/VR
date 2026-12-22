using System.Linq;
using UnityEngine;

namespace Podz
{
    internal static class ApprovedToolDisplays
    {
        internal const string ArtName = "ApprovedToolArt";

        static bool HasRotatedPrimitive(Transform stand, string name)
        {
            // Prim.Cyl with an Euler rotation creates a dedicated meter-scale holder.
            var holder = stand.Find(name + "_Holder");
            if (holder == null || holder.childCount != 1) return false;
            var primitive = holder.GetChild(0);
            return primitive.name == name && primitive.childCount == 0 &&
                primitive.TryGetComponent<MeshRenderer>(out _);
        }

        internal static void Apply(Kitchen kitchen)
        {
            if (kitchen == null || SavedDungeonAssets.Active == null) return;
            var shops = kitchen.GetComponentsInChildren<TavernMerchantShop>(true);
            if (shops.Length != 1) return;
            foreach (var type in new[] { ToolType.Cleaver, ToolType.Hammer, ToolType.Shield })
            {
                var stand = shops[0].transform.Find("Sample_" + type);
                var tool = SavedDungeonAssets.Active.FindTool(type);
                var art = tool == null ? null : tool.transform.Find(ArtName);
                if (stand == null || art == null || stand.Find(ArtName) != null ||
                    stand.Find("Plinth") == null || stand.Find("Trim") == null ||
                    art.GetComponentsInChildren<Component>(true).Any(c => !(c is Transform || c is MeshFilter || c is MeshRenderer)))
                    continue;
                var visual = art.GetComponentsInChildren<MeshRenderer>(true);
                if (visual.Length != 1 || visual[0].GetComponent<MeshFilter>()?.sharedMesh == null) continue;
                var oldArt = stand.Cast<Transform>().Where(child =>
                    child.name != "Plinth" && child.name != "Trim" && child.name != "Support").ToArray();
                var expected = type == ToolType.Shield
                    ? oldArt.Length == 5 && oldArt.Count(x => x.name == "Handle" && x.childCount == 0) == 2 &&
                      oldArt.Count(x => x.name == "Boss" && x.childCount == 0) == 1 &&
                      HasRotatedPrimitive(stand, "Rim") && HasRotatedPrimitive(stand, "Shield")
                    : oldArt.Length == 1 && oldArt[0].name == "Kitchen" + type + "(Clone)";
                if (!expected) continue;
                var previous = oldArt.SelectMany(t => t.GetComponentsInChildren<Renderer>(true)).ToArray();
                if (previous.Length == 0) continue;
                var sample = Object.Instantiate(art, stand, false);
                sample.name = ArtName;
                sample.SetLocalPositionAndRotation(Vector3.zero, type == ToolType.Shield
                    ? Quaternion.identity : Quaternion.Euler(0, 0, type == ToolType.Cleaver ? -25f : 24f) * Quaternion.Euler(-90, 0, 0));
                sample.localRotation *= art.localRotation;
                var renderer = sample.GetComponentInChildren<MeshRenderer>();
                var corners = renderer.localBounds;
                var m = stand.worldToLocalMatrix * renderer.localToWorldMatrix;
                var bounds = new Bounds(m.MultiplyPoint3x4(corners.center), Vector3.zero);
                for (int i = 0; i < 8; i++)
                {
                    var e = corners.extents;
                    bounds.Encapsulate(m.MultiplyPoint3x4(corners.center + Vector3.Scale(e,
                        new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
                }
                float longest = Mathf.Max(bounds.size.x, bounds.size.y);
                if (longest < .01f || !renderer.enabled)
                {
                    Object.Destroy(sample.gameObject);
                    continue;
                }
                float scale = (type == ToolType.Shield ? .35f : .31f) / longest;
                sample.localScale *= scale;
                sample.localPosition = (type == ToolType.Shield ? new Vector3(0, .228f, .022f)
                    : new Vector3(0, .21f, .02f)) - bounds.center * scale;
                foreach (var item in previous) item.enabled = false;
            }
        }
    }
}
