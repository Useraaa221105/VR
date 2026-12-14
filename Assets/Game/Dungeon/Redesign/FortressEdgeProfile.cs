using UnityEngine;

namespace Podz
{
    /// <summary>Only the visible skirt. Doorways, physical shell and floor probes are not changed.</summary>
    public sealed class FortressEdgeProfile : ScriptableObject
    {
        public const string ResourceKey = "Locations/FortressEdgeProfile";
        [Tooltip("Цвет основания и дополнительных деталей у стыка.")] [SerializeField] Color stone = new(.216f,.192f,.168f);
        [Tooltip("Целевая длина видимого участка в метрах. Коллайдеры не меняются.")]
        [SerializeField, Range(.85f,2.75f)] float segmentLength = 1.85f;
        [Tooltip("Ширина верхней кромки основания.")] [SerializeField, Range(.1f,.75f)] float width = .28f;
        [Tooltip("Насколько меняется ширина вдоль прохода.")] [SerializeField, Range(0,.4f)] float variation = .23f;
        [Tooltip("Высота внешней стенки ниже уровня пола.")] [SerializeField, Range(.5f,2f)] float drop = 1.17f;
        [Tooltip("Детали поверх основания. Сама подгонка стыка остаётся включённой.")]
        [SerializeField] bool trim = true;
        internal Color Stone => stone;
        internal float SegmentLength => Mathf.Clamp(segmentLength,.85f,2.75f);
        internal float Width => Mathf.Clamp(width,.1f,.75f);
        internal float Variation => Mathf.Clamp(variation,0,.4f);
        internal float Drop => Mathf.Clamp(drop,.5f,2f);
        internal bool Trim => trim;
    }
}
