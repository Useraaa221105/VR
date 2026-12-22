using UnityEngine;

namespace Podz
{
    public class CauldronMouth : MonoBehaviour
    {
        public Cauldron Owner;
        void OnTriggerEnter(Collider c)
        {
            // XR solids are swept across the actual rim by RimPass, even for fast throws.
            if (Ingredient.VrKitchen || c.GetComponentInParent<KitchenPiece>() != null) return;
            var ing = c.GetComponentInParent<Ingredient>();
            if (ing != null && Owner != null) Owner.OnIngredient(ing);
        }
    }
}
