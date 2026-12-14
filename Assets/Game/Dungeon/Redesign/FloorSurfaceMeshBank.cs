using UnityEngine;

namespace Podz
{
    // Keep the native vertex and index buffers binary even if the project
    // serializes scenes and prefabs as text, so large maps remain manageable.
    [PreferBinarySerialization]
    public sealed class FloorSurfaceMeshBank : ScriptableObject { }
}
