using UnityEngine;

namespace Podz
{
    // Both authored cauldrons and the runtime fallback use the same local stove anchors.
    internal static class TavernStoveArt
    {
        internal static void Install(Cauldron pot)
        {
            var root = pot.transform;
            string model = pot.Large ? "KitchenStove" : "KitchenStoveSmall";
            string mount = "Art_" + model;
            if (root.Find(mount) != null) return;

            // The cooking surface stays at y=.5, centred beneath the feet and live flames.
            KitchenArt.Facing(root, model, new Vector3(0, 0, .05f), 180f,
                "Base", "Seam", "HearthStone", "Log");

            // An imported stove includes a carved shelf. Leave the fallback shelf intact
            // if the FBX is missing or invalid. Never replace Panel, its buttons or physics.
            var installed = root.Find(mount);
            if (installed == null || !installed.gameObject.activeSelf) return;
            var shelf = root.Find("Panel/ButtonShelf");
            if (shelf != null && shelf.TryGetComponent<MeshRenderer>(out var oldShelf))
                oldShelf.enabled = false;
        }
    }
}
