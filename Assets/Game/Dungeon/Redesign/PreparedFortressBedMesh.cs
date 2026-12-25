using UnityEngine;

namespace Podz
{
    // Each key is one native binary asset, loaded independently by resource path.
    [PreferBinarySerialization]
    public sealed class PreparedFortressBedMesh : ScriptableObject
    {
        public int key;
        public Mesh mesh;
    }
}
