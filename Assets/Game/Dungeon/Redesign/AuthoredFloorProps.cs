using UnityEngine;

namespace Podz
{
    public sealed class AuthoredFloorProps : MonoBehaviour
    {
        [SerializeField] string layoutKey;
        [SerializeField] Material previewMaterial;
        public string LayoutKey => layoutKey;
        public Material PreviewMaterial => previewMaterial;
        public void Configure(string key, Material material)
        {
            layoutKey = key;
            previewMaterial = material;
        }

#if UNITY_EDITOR
        public static GameObject BuildVaultPrefabSource(float width,float depth,bool hall)
            => RHEnvironment.Backdrop.BuildVaultPrefabSource(width,depth,hall);
        void OnDestroy()
        {
            // Only the hidden Play Mode capture owns transient meshes. Assets are never destroyed.
            if (!gameObject.name.StartsWith("Atlas props authoring capture")) return;
            foreach (var filter in GetComponentsInChildren<MeshFilter>(true))
                if (filter.sharedMesh != null && !UnityEditor.EditorUtility.IsPersistent(filter.sharedMesh))
                    Destroy(filter.sharedMesh);
        }
#endif
    }
}
