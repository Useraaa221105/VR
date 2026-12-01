using UnityEngine;

namespace Podz
{
    /// <summary>Редактируемые границы площади и ориентиры четвёртого этажа.</summary>
    public sealed class DragonArenaLayout : MonoBehaviour
    {
        [Min(12)] public float InteriorSize = 36;
        [Min(6)] public float WallHeight = 12;
        public Transform Entrance, VictoryPortal;
        public Transform[] Ground = new Transform[0];
        public Transform[] Perches = new Transform[0];

        public Bounds Room => new Bounds(transform.position + Vector3.up * (WallHeight * .5f),
            new Vector3(InteriorSize, WallHeight, InteriorSize));

        public Vector3 GroundAt(int index) => Ground.Length > index && Ground[index] != null
            ? Ground[index].position : transform.TransformPoint(DragonLair.GroundPoints[index]);

        public Vector3 PerchAt(int index) => Perches.Length > index && Perches[index] != null
            ? Perches[index].position : transform.TransformPoint(DragonLair.Perches[index]);

        void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(.35f, .8f, .7f);
            Gizmos.DrawWireCube(Vector3.up * (WallHeight * .5f), new Vector3(InteriorSize, WallHeight, InteriorSize));
        }
    }
}
