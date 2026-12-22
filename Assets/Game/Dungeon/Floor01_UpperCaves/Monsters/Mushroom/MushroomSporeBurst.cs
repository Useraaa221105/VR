using UnityEngine;

namespace Podz
{
    // One dynamic, shadow-free mesh per active burst; no colliders, damage or particle allocations.
    // Keep trajectories in world metres so the compact non-uniform prefab scale does not shrink the cloud.
    internal sealed class MushroomSporeBurst : MonoBehaviour
    {
        const int Count = 32;
        const float Duration = 1.15f;
        readonly Vector3[] _vertices = new Vector3[Count * 6];
        readonly Vector3[] _end = new Vector3[Count];
        readonly float[] _size = new float[Count];
        readonly RaycastHit[] _hits = new RaycastHit[24];
        Mesh _mesh;
        MeshRenderer _renderer;
        Vector3 _origin;
        float _elapsed;
        bool _active;

        internal void Burst(Vector3 origin, float radius, Transform owner)
        {
            if (_mesh == null) Init();
            _origin = origin;
            _elapsed = 0f;
            _active = true;
            _renderer.enabled = true;
            for (int i = 0; i < Count; ++i)
            {
                float angle = i * 2.39996323f;
                float band = (i % 7) / 6f;
                Vector3 travel = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (radius * Mathf.Lerp(.36f, .97f, band));
                travel.y = Mathf.Lerp(.14f, .88f, ((i * 13) % Count) / (float)(Count - 1));
                float length = travel.magnitude;
                Vector3 dir = travel / length;
                float max = length;
                int n = Physics.RaycastNonAlloc(origin, dir, _hits, length, ~0, QueryTriggerInteraction.Ignore);
                for (int j = 0; j < n; ++j)
                {
                    var hit = _hits[j];
                    if (hit.collider == null || hit.transform.IsChildOf(owner) ||
                        hit.collider.GetComponentInParent<Monster>() != null ||
                        (PlayerRig.I != null && hit.transform.IsChildOf(PlayerRig.I.transform))) continue;
                    max = Mathf.Min(max, Mathf.Max(0, hit.distance - .035f));
                }
                _end[i] = dir * max;
                _size[i] = Mathf.Lerp(.009f, .021f, ((i * 11) % Count) / (float)(Count - 1));
            }
            Paint(0f);
        }

        void Init()
        {
            _mesh = new Mesh { name = "Mushroom spores - pooled octahedra" };
            _mesh.MarkDynamic();
            // Front outward-wound faces; all particles share one renderer/material.
            int[] face = { 2, 0, 4, 2, 4, 1, 2, 1, 5, 2, 5, 0, 3, 4, 0, 3, 1, 4, 3, 5, 1, 3, 0, 5 };
            int[] triangles = new int[Count * face.Length];
            Vector3[] normals = new Vector3[Count * 6];
            Vector3[] axes = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            for (int i = 0; i < Count; ++i)
            {
                for (int j = 0; j < face.Length; ++j)
                    triangles[i * face.Length + j] = i * 6 + face[j % 3 == 0 ? j : j % 3 == 1 ? j + 1 : j - 1];
                for (int j = 0; j < 6; ++j) normals[i * 6 + j] = axes[j];
            }
            _mesh.vertices = _vertices;
            _mesh.normals = normals;
            _mesh.triangles = triangles;
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = gameObject.AddComponent<MeshRenderer>();
            _renderer.sharedMaterial = GameAssets.I.lit;
            _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            Prim.SetColor(_renderer, new Color(.93f, .80f, .42f), new Color(.26f, .21f, .07f));
            _renderer.enabled = false;
        }

        void LateUpdate()
        {
            if (!_active) return;
            _elapsed += DTime.Delta;
            if (_elapsed >= Duration) { Clear(); return; }
            Paint(_elapsed / Duration);
        }

        void Paint(float t)
        {
            float drift = 1f - Mathf.Pow(1f - t, 2.3f);
            float fade = Mathf.Clamp01((1f - t) / .32f);
            var matrix = transform.worldToLocalMatrix;
            for (int i = 0; i < Count; ++i)
            {
                float s = _size[i] * Mathf.Lerp(.45f, 1f, Mathf.Clamp01(t * 7f)) * fade;
                var c = _origin + _end[i] * Mathf.Lerp(.04f, 1f, drift);
                int o = i * 6;
                _vertices[o] = matrix.MultiplyPoint3x4(c + Vector3.right * s);
                _vertices[o + 1] = matrix.MultiplyPoint3x4(c - Vector3.right * s);
                _vertices[o + 2] = matrix.MultiplyPoint3x4(c + Vector3.up * s);
                _vertices[o + 3] = matrix.MultiplyPoint3x4(c - Vector3.up * s);
                _vertices[o + 4] = matrix.MultiplyPoint3x4(c + Vector3.forward * s);
                _vertices[o + 5] = matrix.MultiplyPoint3x4(c - Vector3.forward * s);
            }
            _mesh.vertices = _vertices;
            _mesh.RecalculateBounds();
        }

        internal void Clear()
        {
            _active = false;
            if (_renderer != null) _renderer.enabled = false;
        }

        void OnDestroy() { if (_mesh != null) Destroy(_mesh); }
    }
}
