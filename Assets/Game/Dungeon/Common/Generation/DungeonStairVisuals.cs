using UnityEngine;

namespace Podz
{
    /// <summary>Editable staircase renderers. Landing position, physics and the portal still belong to DungeonManager.</summary>
    [DisallowMultipleComponent]
    public sealed class DungeonStairVisuals : MonoBehaviour
    {
        internal const string ResourcePath = "Locations/StairVisuals/StairVisuals";
        internal const string RuntimeName = "SavedStairVisuals";

        [SerializeField, InspectorName("Верхние пещеры")] Transform _caves;
        [SerializeField, InspectorName("Заросшие руины")] Transform _ruins;
        [SerializeField, InspectorName("Крепость")] Transform _fortress;

        public Transform ForFloor(int floor) => floor == 1 ? _caves : floor == 2 ? _ruins : floor == 3 ? _fortress : null;

        internal static Transform CreateLanding(Transform parent, Vector3 position, Quaternion rotation, int floor)
        {
            var landing = new GameObject(floor == 2 ? "RuinsThreeStepsAndWallLanding" : "ThreeStepsAndPlatform").transform;
            landing.SetParent(parent, true);
            landing.SetPositionAndRotation(position, rotation);
            var prefab = Resources.Load<GameObject>(ResourcePath);
            if (prefab != null && prefab.TryGetComponent<DungeonStairVisuals>(out var visuals))
            {
                var source = visuals.ForFloor(floor);
                if (source != null && source.gameObject.activeSelf &&
                    source.GetComponentInChildren<MeshRenderer>(true) != null && source.GetComponentInChildren<Collider>(true) == null)
                {
                    var art = Instantiate(source, landing, false);
                    art.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                    art.name = RuntimeName;
                    for (int i = 0; i <= 3; ++i) AddCollider(landing, floor, i);
                    return landing;
                }
            }

            BuildBaseline(landing, floor, true);
            return landing;
        }

#if UNITY_EDITOR
        public static void Part
#else
        internal static void Part
#endif
        (int floor, int index, out string name, out Vector3 center, out Vector3 size)
        {
            if (index == 3)
            {
                name = floor == 2 ? "FlatWallLanding" : "FlatUpperPlatform";
                center = new Vector3(0, .3f, .9f);
                size = new Vector3(3.2f, .6f, 2f);
                return;
            }
            float height = .2f * (index + 1);
            name = "Step_" + (index + 1);
            center = new Vector3(0, height * .5f, -1.6f + index * .6f);
            size = new Vector3(2.6f, height, .6f);
        }

        static void AddCollider(Transform landing, int floor, int index)
        {
            Part(floor, index, out var name, out var center, out var size);
            var collider = new GameObject(name);
            var t = collider.transform;
            t.SetParent(landing, false);
            t.localPosition = center;
            t.localScale = size;
            collider.AddComponent<BoxCollider>();
        }

#if UNITY_EDITOR
        public static void BuildBaseline
#else
        internal static void BuildBaseline
#endif
        (Transform landing, int floor, bool solid)
        {
            for (int i = 0; i <= 3; ++i)
            {
                Part(floor, i, out var name, out var center, out var size);
                if (floor == 2)
                    OvergrownRuins.Box(name, landing, center, size, OvergrownRuins.Stone, solid);
                else
                {
                    var part = Prim.Cube(name, landing, center, size, floor == 1 ? Color.white : new Color(.4f,.38f,.33f), solid);
                    if (floor != 1) continue;
                    var renderer = part.GetComponent<Renderer>();
                    renderer.sharedMaterial = CavePrototype.Rock;
                    renderer.SetPropertyBlock(null);
                }
            }
        }

#if UNITY_EDITOR
        public void SetStyles(Transform caves, Transform ruins, Transform fortress)
        {
            _caves = caves; _ruins = ruins; _fortress = fortress;
        }
#endif
    }
}
