using System.Collections.Generic;
using UnityEngine;

namespace Podz
{
    // One dynamic clone of the approved woven mesh. The shaft, lashings and hoop
    // are untouched; only vertices in the rope tile of the authored atlas move.
    [DefaultExecutionOrder(70)]
    internal sealed class NetBagVisual : MonoBehaviour
    {
        const float Depth = .320f, CenterZ = .465f;
        const int Rows = 33;
        static readonly Vector3 Center = new Vector3(0, 0, CenterZ);
        static readonly RaycastHit[] GroundHits = new RaycastHit[16];
        Tool _tool;
        MeshFilter _filter;
        Mesh _asset, _mesh;
        Vector3[] _rest, _verts, _normals0, _normals;
        Vector4[] _tangents0, _tangents;
        int[] _rope, _rowForVertex;
        Quaternion[] _rowRotation = new Quaternion[Rows];
        Quaternion _swing = Quaternion.identity, _lastMeshSwing = Quaternion.identity;
        Vector3 _lastCenter, _velocity;
        float _catchUntil, _nextMesh, _compression = 1f, _lastCompression = -1f;
        bool _lastPose, _handsNearLast, _loadedLast;
        Vector3 _loadedWorldAxis;
        Vector3 SimAxis => _swing * Vector3.up;
        internal Vector3 Axis => (_lastCompression >= 0f ? _lastMeshSwing : _swing) * Vector3.up;
        internal float DisplayCompression => _lastCompression >= 0f ? _lastCompression : _compression;
        internal bool CanSeat(float capToFoot) => Depth * DisplayCompression >= capToFoot + .036f;
        internal Vector3 SettledPocket(float capToFoot) => Center + Axis * Mathf.Clamp(Depth * DisplayCompression - capToFoot - .018f, .018f, .24f);
        internal int RopeVertexCount => _rope != null ? _rope.Length : 0;
        internal float Compression => _compression;
        internal bool AuthoredBounds(Renderer renderer, out Bounds bounds)
        {
            bounds = default;
            if (_filter == null || _asset == null || renderer.transform != _filter.transform) return false;
            bounds = _asset.bounds;
            return true;
        }

        // The soft net may hang on either side of the hoop. Use the actual
        // dynamic mesh's conservative oriented bounds, not its authored rest pose.
        internal bool TryGetPresentationBounds(out Vector3 center, out Vector3 half, out Quaternion rotation)
        {
            center = half = Vector3.zero; rotation = Quaternion.identity;
            if (_mesh == null || _filter == null) return false;
            var t = _filter.transform;
            var b = _mesh.bounds;
            var scale = t.lossyScale;
            center = t.TransformPoint(b.center);
            half = Vector3.Max(Vector3.one * .004f, Vector3.Scale(b.extents,
                new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z))));
            rotation = t.rotation;
            return true;
        }

        internal static void Attach(Tool tool)
        {
            if (tool == null || tool.GetComponent<NetBagVisual>() != null) return;
            var art = tool.transform.Find("ApprovedToolArt");
            if (art == null || !art.TryGetComponent<MeshFilter>(out var filter) ||
                filter.sharedMesh == null || !filter.sharedMesh.isReadable) return;
            var bag = tool.gameObject.AddComponent<NetBagVisual>();
            if (!bag.Initialize(tool, filter)) Destroy(bag);
        }

        bool Initialize(Tool tool, MeshFilter filter)
        {
            _tool = tool; _filter = filter; _asset = filter.sharedMesh;
            _rest = _asset.vertices;
            var uv = _asset.uv;
            if (uv.Length != _rest.Length) return false;
            var list = new List<int>(_rest.Length / 2);
            _rowForVertex = new int[_rest.Length];
            for (int i = 0; i < _rest.Length; i++)
            {
                // Rope is atlas index 4 (u .010-.240, v .520-.980).
                // Check shape too, so another authored asset cannot be accidentally bent.
                var p = _rest[i];
                if (uv[i].x < .008f || uv[i].x > .242f ||
                    uv[i].y < .518f || uv[i].y > .982f ||
                    p.z < .32f || p.z > .61f || p.y < -.005f || p.y > .332f) continue;
                list.Add(i);
                _rowForVertex[i] = Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(p.y / Depth) * (Rows - 1)), 0, Rows - 1);
            }
            if (list.Count < 400 || list.Count >= _rest.Length)
            {
                Debug.LogWarning("[NetBag] approved rope atlas region not recognized");
                return false;
            }
            _rope = list.ToArray();
            _verts = (Vector3[])_rest.Clone();
            _normals0 = _asset.normals; _normals = (Vector3[])_normals0.Clone();
            _tangents0 = _asset.tangents; _tangents = (Vector4[])_tangents0.Clone();
            _mesh = Instantiate(_asset);
            _mesh.name = "Approved net - runtime woven sag";
            _mesh.MarkDynamic();
            _filter.sharedMesh = _mesh;
            _lastCenter = transform.TransformPoint(Center);
            return true;
        }

        internal void HoldCapture(float seconds)
        {
            _catchUntil = Mathf.Max(_catchUntil, Time.time + seconds);
        }

        internal void ReleaseCapture() => _catchUntil = Time.time;

        void LateUpdate()
        {
            if (_mesh == null) return;
            float dt = Mathf.Clamp(Time.deltaTime, 0f, .05f);
            if (dt <= .00001f) return;
            var centerW = transform.TransformPoint(Center);
            var delta = centerW - _lastCenter;
            _lastCenter = centerW;
            if (!_lastPose || delta.sqrMagnitude > .45f * .45f)
            {
                _velocity = Vector3.zero; _lastPose = true;
            }
            else
                _velocity = Vector3.Lerp(_velocity, Vector3.ClampMagnitude(delta / dt, 5f), 1f - Mathf.Exp(-15f * dt));
            // Air drag/reversal inertia: the free pocket trails a moving hoop,
            // gravity wins once the player's arm/body stops. No gameplay force.
            var gravity = Physics.gravity.sqrMagnitude > .001f ? Physics.gravity.normalized : Vector3.down;
            bool caught = Time.time < _catchUntil;
            // The loaded pocket hangs in world space even while the wrist rolls.
            // Limit horizontal drag so brisk movement cannot lift the catch above the hoop.
            var drag = caught ? Vector3.ClampMagnitude(Vector3.ProjectOnPlane(_velocity, gravity) * .30f, .42f) : _velocity * .85f;
            var effective = gravity - drag;
            if (effective.sqrMagnitude < .04f) effective = gravity;
            if (caught)
            {
                if (!_loadedLast) _loadedWorldAxis = transform.TransformDirection(SimAxis);
                _loadedWorldAxis = Vector3.Slerp(_loadedWorldAxis, effective.normalized, 1f - Mathf.Exp(-9f * dt)).normalized;
                effective = _loadedWorldAxis;
            }
            _loadedLast = caught;
            Vector3 local = transform.InverseTransformDirection(effective.normalized);
            // Stable inversion axis; the tiny forward bias is under a degree.
            if (local.y < -.995f) local.z += .012f;
            var target = Quaternion.FromToRotation(Vector3.up, local.normalized);
            _swing = caught ? target : Quaternion.Slerp(_swing, target, 1f - Mathf.Exp(-8f * dt));
            float available = 1f;
            // The woven bag cannot extend through the shaft when the hoop stands vertically.
            if (caught && SimAxis.z < -.01f)
                available = Mathf.Min(available, (.465f - .19f - .012f) / (-SimAxis.z * Depth));
            var world = FloorOneReach.World;
            if (world != null)
            {
                var direction = transform.TransformDirection(SimAxis);
                int n = Physics.RaycastNonAlloc(centerW, direction, GroundHits, Depth + .025f, ~0,
                    QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                    if (FloorOneReach.SolidWorld(GroundHits[i].collider, world, transform))
                        available = Mathf.Min(available, Mathf.Clamp((GroundHits[i].distance - .015f) / Depth, .10f, 1f));
            }
            _compression = Mathf.Lerp(_compression, available, 1f - Mathf.Exp(-22f * dt));
            var rig = PlayerRig.I;
            var left = rig != null && rig.Left != null ? transform.InverseTransformPoint(rig.Left.transform.position) : Vector3.one * 100f;
            var right = rig != null && rig.Right != null ? transform.InverseTransformPoint(rig.Right.transform.position) : Vector3.one * 100f;
            var leftEnd = rig != null && rig.Left != null ? left + transform.InverseTransformDirection(rig.Left.transform.forward) * .075f : left;
            var rightEnd = rig != null && rig.Right != null ? right + transform.InverseTransformDirection(rig.Right.transform.forward) * .075f : right;
            bool handsNear = (left - Center).sqrMagnitude < .40f * .40f || (right - Center).sqrMagnitude < .40f * .40f;
            if (Time.time < _nextMesh && _lastCompression >= 0f) return;
            if (_lastCompression >= 0f && Quaternion.Angle(_lastMeshSwing, _swing) < .35f &&
                Mathf.Abs(_lastCompression - _compression) < .003f && !handsNear && !_handsNearLast) return;
            _nextMesh = Time.time + 1f / 45f;
            _lastMeshSwing = _swing; _lastCompression = _compression; _handsNearLast = handsNear;
            for (int j = 0; j < Rows; j++)
            {
                float t = j / (Rows - 1f);
                _rowRotation[j] = Quaternion.Slerp(Quaternion.identity, _swing, Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, t * 2.8f)));
            }
            Vector3 axis = SimAxis;
            foreach (int i in _rope)
            {
                var old = _rest[i] - Center;
                // The first tied ring is anchored to the actual wood; all other
                // points follow a smooth rotating cage with length never extended.
                if (old.y <= .003f)
                {
                    _verts[i] = _rest[i];
                    continue;
                }
                var rotation = _rowRotation[_rowForVertex[i]];
                var radial = new Vector3(old.x, 0, old.z);
                float y = old.y;
                float attached = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(y / .024f));
                var p = Center + Vector3.Lerp(Vector3.up, axis * _compression, attached) * y + rotation * radial;
                // Net can fold inside the aperture on inversion, but deep rope
                // never moves through wood or the handle. Preserve actual lashings.
                if (handsNear && attached > .1f)
                {
                    var q = PushAway(p, left, leftEnd, .051f);
                    q = PushAway(q, right, rightEnd, .051f);
                    p = Vector3.Lerp(p, q, attached);
                }
                // Keep a clearance strip around the hoop plane wider than the
                // longest woven edge. A convex inner aperture also protects the
                // spans between rope vertices, not just the vertices themselves.
                if (attached > .25f)
                {
                    float rho = Ellipse(p);
                    float core = Mathf.Lerp(.98f, .87f, attached);
                    float limit = Mathf.Lerp(core, 4f, Mathf.SmoothStep(0f, 1f,
                        Mathf.InverseLerp(.050f, .100f, Mathf.Abs(p.y))));
                    if (rho > limit)
                    {
                        float f = limit / rho;
                        p.x *= f; p.z = CenterZ + (p.z - CenterZ) * f;
                    }
                }
                // Root grip stays over 18 cm away from the free bag even at extremes.
                p.z = Mathf.Max(.19f, p.z);
                _verts[i] = p;
                if (_normals.Length == _verts.Length) _normals[i] = rotation * _normals0[i];
                if (_tangents.Length == _verts.Length)
                {
                    var a = _tangents0[i];
                    var b = rotation * new Vector3(a.x, a.y, a.z);
                    _tangents[i] = new Vector4(b.x, b.y, b.z, a.w);
                }
            }
            _mesh.vertices = _verts;
            if (_normals.Length == _verts.Length) _mesh.normals = _normals;
            if (_tangents.Length == _verts.Length) _mesh.tangents = _tangents;
            _mesh.RecalculateBounds();
        }

        static float Ellipse(Vector3 p)
        {
            float x = p.x / .1485f, z = (p.z - CenterZ) / .135f;
            return Mathf.Sqrt(x*x + z*z);
        }

        static Vector3 PushAway(Vector3 p, Vector3 a, Vector3 b, float radius)
        {
            Vector3 ab = b-a;
            float t = Mathf.Clamp01(Vector3.Dot(p-a, ab) / Mathf.Max(.000001f, ab.sqrMagnitude));
            var closest = a + ab*t;
            var d = p-closest;
            if (d.sqrMagnitude >= radius*radius) return p;
            return closest + (d.sqrMagnitude > .0000001f ? d.normalized : Vector3.up) * radius;
        }

        void OnDestroy()
        {
            if (_filter != null && _filter.sharedMesh == _mesh) _filter.sharedMesh = _asset;
            if (_mesh != null) Destroy(_mesh);
        }
    }
}
