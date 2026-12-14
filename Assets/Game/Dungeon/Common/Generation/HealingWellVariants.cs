using UnityEngine;

namespace Podz
{
    /// <summary>One authored well per existing visual style, without coupling art to healing rules.</summary>
    [DisallowMultipleComponent]
    public sealed class HealingWellVariants : MonoBehaviour
    {
        internal const string ResourcePath = "Locations/HealingWell/HealingWell";

        [SerializeField, InspectorName("Верхние пещеры")]
        HealPickup _caves;
        [SerializeField, InspectorName("Заросшие руины")]
        HealPickup _ruins;
        [SerializeField, InspectorName("Крепость и арена")]
        HealPickup _stone;

        internal HealPickup ForFloor(int floor) => floor == 1 ? _caves : floor == 2 ? _ruins : _stone;
    }
}
