using System.Collections.Generic;
using UnityEngine;

namespace Podz
{
    // Tavern art only. Legacy colliders, slots, buttons and simulation stay on their original objects.
    internal static class KitchenArt
    {
        const string ResourceRoot = "PodzKitchenArt/";
        static readonly Dictionary<Material, Material> Materials = new Dictionary<Material, Material>();
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int ColorProperty = Shader.PropertyToID("_Color");
        static readonly int Metallic = Shader.PropertyToID("_Metallic");
        static readonly int Smoothness = Shader.PropertyToID("_Smoothness");

        internal static void Ground(Transform parent, string model, Vector3 at, params string[] parts)
            => Replace(parent, model, at, 0, Vector3.zero, false, parts);

        // A Blender -Y facing prop imports facing Unity +Z; some stations face the opposite way.
        internal static void Facing(Transform parent, string model, Vector3 at, float yaw, params string[] parts)
            => Replace(parent, model, at, yaw, Vector3.zero, false, parts);

        // Measure from the structural wall to the UI plane, not the centre of the
        // FBX. Leave 7 mm for the oak cladding and 5 mm between it and the back.
        internal const float WallClearance = .012f;
        const float FrameDepth = .052f, FaceGap = .005f;
        internal const float BoardStandOff = WallClearance + FrameDepth + FaceGap;

        internal static void Board(Transform parent, string model, float centerY, Vector2 size)
            => Replace(parent, model, new Vector3(0, centerY, FaceGap + FrameDepth * .5f), 180f,
                new Vector3(size.x, size.y, FrameDepth), true, "Board");

        static void Replace(Transform parent, string name, Vector3 at, float yaw, Vector3 size,
            bool centered, params string[] parts)
        {
            if (parent == null) return;
            var prefab = Resources.Load<GameObject>(ResourceRoot + name);
            if (prefab == null) return;
            var original = new List<Renderer>();
            // Match only direct children, never nested food, walls, interactive doors or labels.
            foreach (Transform child in parent)
                foreach (string part in parts)
                    if (child.name == part && child.TryGetComponent<Renderer>(out var renderer))
                    { original.Add(renderer); break; }
            if (original.Count == 0) return;

            var root = new GameObject("Art_" + name);
            root.transform.SetParent(parent, false);
            root.transform.SetLocalPositionAndRotation(at, Quaternion.Euler(0, yaw, 0));
            var mesh = Object.Instantiate(prefab, root.transform, false);
            var renderers = mesh.GetComponentsInChildren<MeshRenderer>(true);
            if (renderers.Length == 0)
            {
                root.SetActive(false);
                Object.Destroy(root);
                return;
            }

            if (centered && TryBounds(mesh, root.transform, out var bounds))
            {
                var extent = bounds.size;
                if (extent.x > .0001f && extent.y > .0001f && extent.z > .0001f)
                {
                    // Keep the entire imported mesh behind the existing text and button planes.
                    var scale = new Vector3(size.x / extent.x, size.y / extent.y, size.z / extent.z);
                    var holder = new GameObject("Fit").transform;
                    holder.SetParent(root.transform, false);
                    holder.localScale = scale;
                    holder.localPosition = -Vector3.Scale(bounds.center, scale);
                    mesh.transform.SetParent(holder, false);
                }
            }

            PrepareModel(mesh);
            foreach (var r in original) r.enabled = false;
        }

        // Decorative FBXs never add gameplay colliders. A layout may add simple, intentional blockers.
        internal static void PrepareModel(GameObject mesh)
        {
            foreach (var r in mesh.GetComponentsInChildren<MeshRenderer>(true))
            {
                var slots = r.sharedMaterials;
                for (int j = 0; j < slots.Length; ++j) slots[j] = Lit(slots[j]);
                r.sharedMaterials = slots;
            }
            foreach (var collider in mesh.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
        }

        static bool TryBounds(GameObject mesh, Transform reference, out Bounds bounds)
        {
            bounds = default;
            bool found = false;
            foreach (var mf in mesh.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var b = mf.sharedMesh.bounds;
                var matrix = reference.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var point = matrix.MultiplyPoint3x4(new Vector3(
                        (i & 1) == 0 ? b.min.x : b.max.x,
                        (i & 2) == 0 ? b.min.y : b.max.y,
                        (i & 4) == 0 ? b.min.z : b.max.z));
                    if (!found) { bounds = new Bounds(point, Vector3.zero); found = true; }
                    else bounds.Encapsulate(point);
                }
            }
            return found;
        }

        static Material Lit(Material source)
        {
            var template = GameAssets.I.lit;
            if (source == null || template == null) return source;
            if (Materials.TryGetValue(source, out var shared) && shared != null) return shared;
            var mat = new Material(template) { name = "Kitchen_" + source.name };
            var c = source.HasProperty(BaseColor) ? source.GetColor(BaseColor)
                : source.HasProperty(ColorProperty) ? source.GetColor(ColorProperty) : Color.white;
            // The FBX slot suffix records the authored display color even if Unity's importer substitutes its default.
            int separator = source.name.LastIndexOf('_');
            if (separator >= 0 && source.name.Length - separator == 7
                && ColorUtility.TryParseHtmlString("#" + source.name.Substring(separator + 1), out var authored))
                c = authored;
            c.a = 1f;
            if (mat.HasProperty(BaseColor)) mat.SetColor(BaseColor, c);
            if (mat.HasProperty(ColorProperty)) mat.SetColor(ColorProperty, c);
            if (mat.HasProperty(Metallic) && source.HasProperty(Metallic))
                mat.SetFloat(Metallic, source.GetFloat(Metallic));
            if (mat.HasProperty(Smoothness) && source.HasProperty(Smoothness))
                mat.SetFloat(Smoothness, source.GetFloat(Smoothness));
            if (source.name.StartsWith("Hall_") && (source.name.Contains("Flame") || source.name.Contains("Ember") || source.name.Contains("Core"))
                && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", c.linear * .85f);
            }
            Materials[source] = mat;
            return mat;
        }
    }
}
