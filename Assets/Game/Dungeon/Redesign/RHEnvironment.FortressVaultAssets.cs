using UnityEngine;

namespace Podz
{
    internal static partial class RHEnvironment
    {
        internal sealed partial class Backdrop
        {
            bool _bakingFortressVault;
            int _authoredVaultCount;

            internal static string FortressVaultId(float w, float d, bool hall)
                => $"Vault_{Mathf.RoundToInt(w):00}x{Mathf.RoundToInt(d):00}_{(hall ? "Hall" : "Room")}";

            bool TryAppendFortressVault(Bounds room, bool hall)
            {
                if (_bakingFortressVault) return false;
#if UNITY_EDITOR
                if (UnityEditor.SessionState.GetBool("Podz.SkipAuthoredFortressVault",false)) return false;
#endif
                string key = FortressVaultId(room.size.x, room.size.z, hall);
                var source = Resources.Load<GameObject>("Locations/FortressVaults/" + key + "/" + key);
                if (source == null || !source.TryGetComponent<AuthoredFloorProps>(out var module)
                    || module.LayoutKey != key)
                    return false;
                AppendPrefabMeshes(module.transform, module.PreviewMaterial, room.center);
                _authoredVaultCount++;
                return true;
            }

#if UNITY_EDITOR
            internal static GameObject BuildVaultPrefabSource(float width, float depth, bool hall)
            {
                var root = new GameObject(FortressVaultId(width,depth,hall));
                var builder = new Backdrop(root.transform,root.transform,null,3,Vector3.zero);
                builder.SetAtlas(3);
                builder._propsStage = root.transform;
                builder._propsRooms = new Transform[builder.Rooms.Length+1];
                builder._captureProps = true;
                builder._bakingFortressVault = true;
                root.AddComponent<AuthoredFloorProps>().Configure(root.name,builder._material);
                builder.FortVault(new Bounds(Vector3.zero,new Vector3(width,0,depth)),hall);
                return root;
            }
#endif
        }
    }
}
