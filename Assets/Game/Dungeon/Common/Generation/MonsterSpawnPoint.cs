using UnityEngine;

namespace Podz
{
    /// <summary>A preferred encounter position authored in the room prefab. Has no collider or creature of its own.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Podz/Подземелье/Точка появления монстра")]
    public sealed class MonsterSpawnPoint : MonoBehaviour
    {
        [SerializeField, InspectorName("При входе на этаж")]
        [Tooltip("Точка может использоваться при первоначальном заселении комнаты.")]
        bool _initial = true;

        [SerializeField, InspectorName("При пополнении")]
        [Tooltip("Точка может использоваться при возвращении монстров. Дистанция до игрока и остальные ограничения сохраняются.")]
        bool _refill = true;

        internal bool AppliesTo(bool refill) => isActiveAndEnabled && (refill ? _refill : _initial);

#if UNITY_EDITOR
        void OnDrawGizmosSelected()
        {
            var p = transform.position;
            Gizmos.color = new Color(.30f, .94f, .62f);
            Gizmos.DrawWireSphere(p + Vector3.up * .15f, .15f);
            Gizmos.DrawLine(p, p + Vector3.up * .85f);
        }
#endif
    }
}
