using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Podz
{
    // The saved layer owns visual geometry only. The original scene still owns collision,
    // traversal, water volume effects, enemy placement rules and all gameplay.
    public sealed class AuthoredFloorSurfaces : MonoBehaviour
    {
        [SerializeField] string layoutKey;
        [SerializeField] Material atmosphere;
        [SerializeField] bool starterFloorMossPilot;
        [SerializeField] Vector4[] lanterns;
        [SerializeField] string[] replacedRenderers;
        public string LayoutKey => layoutKey;
        public Material Atmosphere => atmosphere;
        public Vector4[] Lanterns => lanterns;
        public string[] ReplacedRenderers => replacedRenderers;
        internal Transform StarterFloorMossTarget => starterFloorMossPilot
            ? transform.Find("Room_00/Rock and masonry") : null;

        public void Configure(string key, Material material, Vector4[] lights, string[] hidden)
        {
            layoutKey = key;
            atmosphere = material;
            lanterns = lights;
            replacedRenderers = hidden;
        }

        internal void ApplyShaderState(MeshRenderer renderer, Vector4 starterFloorMossBounds = default)
        {
            if (renderer.sharedMaterial != atmosphere || lanterns == null || lanterns.Length == 0) return;
            var block = new MaterialPropertyBlock();
            block.SetVectorArray("_WholeCaveLanterns", lanterns);
            if (starterFloorMossBounds.w > 0f) block.SetVector("_StarterFloorMossBounds", starterFloorMossBounds);
            renderer.SetPropertyBlock(block);
        }

#if UNITY_EDITOR
        void OnDestroy()
        {
            if (!name.StartsWith("Floor surfaces bake source ", StringComparison.Ordinal)) return;
            foreach (var filter in GetComponentsInChildren<MeshFilter>(true))
                if (filter.sharedMesh != null && !UnityEditor.EditorUtility.IsPersistent(filter.sharedMesh))
                    Destroy(filter.sharedMesh);
        }
#endif
    }

    internal static partial class RHEnvironment
    {
        internal sealed partial class Backdrop
        {
            const string SurfaceCaptureState = "Podz.CaptureFloorSurfaces";
            AuthoredFloorSurfaces _mountedSurface;

            internal bool TryMountSurface(RedesignView view)
            {
                if (_level == 3 || _captureProps || _authoredProps == null) return false;
#if UNITY_EDITOR
                if (UnityEditor.SessionState.GetBool(SurfaceCaptureState, false)) return false;
#endif
                var id = $"Floor_{_level:00}";
                var source = Resources.Load<AuthoredFloorSurfaces>($"Locations/FloorSurfaces/{id}/{id}");
                if (source == null)
                {
                    var prefab = Resources.Load<GameObject>($"Locations/FloorSurfaces/{id}/{id}");
                    if (prefab != null) prefab.TryGetComponent(out source);
                }
                if (source == null || source.LayoutKey != _propsKey || source.Atmosphere == null ||
                    source.ReplacedRenderers == null || source.ReplacedRenderers.Length == 0) return false;

                // Do not hide anything until the full mask has resolved. On a changed layout,
                // the old renderer and its corresponding replacement must never coexist.
                var hidden = new List<Renderer>(source.ReplacedRenderers.Length);
                foreach (var path in source.ReplacedRenderers)
                {
                    var t = FindSurfacePath(_world, path);
                    if (t == null || !t.TryGetComponent<Renderer>(out var render))
                    {
                        Debug.LogWarning($"[Authored surfaces] {id} mask no longer matches: {path}; using legacy scenery.");
                        return false;
                    }
                    if (render.enabled) hidden.Add(render);
                }
                _mountedSurface = Object.Instantiate(source, _host, false);
                _mountedSurface.name = "Authored surfaces " + id;
                view.AuthoredSurfaceRoot = _mountedSurface.gameObject;
                view.Hidden.AddRange(hidden);
                var mossTarget = _level == 1 ? _mountedSurface.StarterFloorMossTarget : null;
                var mossBounds = Vector4.zero;
                if (mossTarget != null && Rooms.Length > 0)
                {
                    var room = Rooms[0];
                    var center = _world.TransformPoint(room.center);
                    mossBounds = new Vector4(center.x, center.z, room.extents.x, room.extents.z);
                }
                foreach (var filter in _mountedSurface.GetComponentsInChildren<MeshFilter>(false))
                {
                    if (filter.sharedMesh == null || !filter.TryGetComponent<MeshRenderer>(out var r) || !r.enabled) continue;
                    _mountedSurface.ApplyShaderState(r, filter.transform == mossTarget ? mossBounds : Vector4.zero);
                    if (filter.name != "Atlas - anchored light shafts") view.Triangles += (int)filter.sharedMesh.GetIndexCount(0) / 3;
                }
                Debug.Log($"[Authored surfaces] {id}: {hidden.Count} legacy renderers masked; no procedural surface emitted.");
                return true;
            }

            static Transform FindSurfacePath(Transform root, string path)
            {
                foreach (var part in path.Split('/'))
                {
                    int separator = part.LastIndexOf(':');
                    if (separator <= 0 || !int.TryParse(part.Substring(separator + 1), out var ordinal)) return null;
                    var name = Uri.UnescapeDataString(part.Substring(0, separator));
                    Transform child = null;
                    for (var i = 0; i < root.childCount; i++)
                    {
                        var candidate = root.GetChild(i);
                        if (candidate.name == name && ordinal-- == 0) { child = candidate; break; }
                    }
                    if (child == null) return null;
                    root = child;
                }
                return root;
            }

#if UNITY_EDITOR
            static string SurfacePath(Transform root, Transform node)
            {
                var parts = new Stack<string>();
                for (var t = node; t != null && t != root; t = t.parent)
                {
                    int ordinal = 0;
                    for (int i = 0; i < t.GetSiblingIndex(); i++)
                        if (t.parent.GetChild(i).name == t.name) ordinal++;
                    parts.Push(Uri.EscapeDataString(t.name) + ":" + ordinal);
                }
                return string.Join("/", parts);
            }
#endif

            internal void CaptureSurface(RedesignView view)
            {
#if UNITY_EDITOR
                if (_level == 3 || _captureProps || _authoredProps == null ||
                    !UnityEditor.SessionState.GetBool(SurfaceCaptureState, false)) return;
                var sourceParts = new List<Transform>();
                foreach (Transform node in _host)
                    if (node.name == "Atlas - anchored light shafts" || node.GetComponent<ParticleSystem>() != null ||
                        node.GetComponent<AudioSource>() != null) sourceParts.Add(node);
                var stage = new GameObject($"Floor surfaces bake source {_level:00}");
                stage.transform.SetParent(_host, false);
                stage.SetActive(false);

                var hidden = new HashSet<string>();
                foreach (var r in view.Hidden)
                    if (r != null && r.enabled) hidden.Add(SurfacePath(_world, r.transform));
                var paths = new List<string>(hidden); paths.Sort(StringComparer.Ordinal);
                stage.AddComponent<AuthoredFloorSurfaces>().Configure(_propsKey, _material,
                    OpenFirstFloor ? (Vector4[])_wholeCaveLanterns.Clone() : Array.Empty<Vector4>(), paths.ToArray());

                var meshGroups = new SortedDictionary<string, Chunk>(StringComparer.Ordinal);
                var anchors = new Dictionary<string, Vector3>();
                foreach (var kv in _chunks)
                {
                    var ch = kv.Value;
                    for (int i = 0; i < ch.V.Count; i += 3)
                    {
                        var c = (ch.V[i] + ch.V[i + 1] + ch.V[i + 2]) / 3f;
                        var alpha = ch.C[i].a;
                        var normal = ch.N[i];
                        string kind = Mathf.Abs(alpha - .78f) < .001f || (Mathf.Abs(alpha - .66f) < .001f && Mathf.Abs(normal.y) < .68f)
                            ? "Waterfalls" : (alpha >= .729f && alpha <= .746f) || Mathf.Abs(alpha - .66f) < .001f
                            ? "Water" : "Rock and masonry";
                        int owner = Rooms.Length;
                        float best = 2.25f;
                        for (int j = 0; j < Rooms.Length; j++)
                        {
                            var q = new Vector3(c.x, Rooms[j].center.y, c.z);
                            float dist = Rooms[j].SqrDistance(q);
                            if (dist < best && c.y < 7f) { best = dist; owner = j; }
                        }
                        var near = owner < Rooms.Length;
                        // Keep large lake/foam and cascades separate from the rock chunks in the inspector.
                        var cell = kind == "Waterfalls" ? new Vector2Int(Mathf.FloorToInt(c.x / 12f), Mathf.FloorToInt(c.z / 12f)) : kv.Key;
                        var group = (near ? $"Room_{owner:00}" : "Background") + "/" + kind;
                        if (!near) group += $"_{cell.x}_{cell.y}";
                        if (!meshGroups.TryGetValue(group, out var dest))
                        {
                            meshGroups.Add(group, dest = new Chunk());
                            anchors.Add(group, near ? Rooms[owner].center : new Vector3(cell.x * 25f, 0, cell.y * 25f));
                        }
                        for (int n = 0; n < 3; n++)
                        {
                            dest.V.Add(ch.V[i + n] - anchors[group]);
                            dest.N.Add(ch.N[i + n]);
                            dest.C.Add(ch.C[i + n]);
                        }
                    }
                }
                foreach (var kv in meshGroups)
                {
                    var slash = kv.Key.IndexOf('/');
                    var group = kv.Key.Substring(0, slash);
                    var shell = stage.transform.Find(group);
                    if (shell == null)
                    {
                        shell = new GameObject(group).transform;
                        shell.SetParent(stage.transform, false);
                    }
                    var node = new GameObject(kv.Key.Substring(slash + 1));
                    node.transform.SetParent(shell, false);
                    node.transform.localPosition = anchors[kv.Key];
                    node.AddComponent<MeshFilter>().sharedMesh = CreateVisualMesh(kv.Value, node.name);
                    var renderer = node.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = _material;
                    renderer.receiveShadows = false;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    BindAtlas(renderer);
                    BindReferenceGrotto(renderer);
                }
                foreach (var part in sourceParts)
                {
                    var clone = Object.Instantiate(part.gameObject, stage.transform, false);
                    clone.name = part.name;
                    if (clone.TryGetComponent<ParticleSystem>(out var ps)) { var main = ps.main; main.playOnAwake = true; }
                    if (clone.TryGetComponent<AudioSource>(out var audio)) audio.playOnAwake = true;
                }
                // The staged and live shaft shared one transient mesh. Copy the staged copy
                // so either root can be destroyed first on exiting Play Mode.
                var shaft = stage.transform.Find("Atlas - anchored light shafts");
                if (shaft != null && shaft.TryGetComponent<MeshFilter>(out var shaftMesh))
                    shaftMesh.sharedMesh = Object.Instantiate(shaftMesh.sharedMesh);
#endif
            }
        }
    }
}
