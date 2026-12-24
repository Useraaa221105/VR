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
        // Exact canonical F1 visual bake. Hashes refer only to the 37 previously
        // retired decorative boulders; the corresponding physical obstacles are
        // removed only when every expected source mesh still matches.
        [SerializeField] string[] f1CompactedPaths;
        [SerializeField] int[] f1CompactedMasks;
        [SerializeField] string[] f1RemovedRockSignatures;
        internal bool HasCompactF1Marker => (f1CompactedPaths?.Length ?? 0) > 0 ||
            (f1CompactedMasks?.Length ?? 0) > 0 || (f1RemovedRockSignatures?.Length ?? 0) > 0;
        internal bool IsCompactF1 => f1CompactedPaths != null && f1CompactedMasks != null &&
            f1CompactedPaths.Length == 13 && f1CompactedMasks.Length == 13 &&
            f1RemovedRockSignatures != null && f1RemovedRockSignatures.Length == 37;
        internal string[] F1RemovedRockSignatures => f1RemovedRockSignatures;
        internal bool ValidateCompactF1MeshReferences()
        {
            if (!IsCompactF1 || GetComponentsInChildren<MeshFilter>(true).Length != 13) return false;
            var paths = new HashSet<string>(StringComparer.Ordinal);
            var hashes = new HashSet<string>(f1RemovedRockSignatures, StringComparer.Ordinal);
            if (hashes.Count != 37 || hashes.Contains(null) || hashes.Contains("")) return false;
            for (int i = 0; i < f1CompactedPaths.Length; i++)
            {
                var path = f1CompactedPaths[i];
                if (string.IsNullOrEmpty(path) || !paths.Add(path) || f1CompactedMasks[i] < 0 || f1CompactedMasks[i] > 127)
                    return false;
                var t = transform.Find(path);
                if (t == null || !t.TryGetComponent<MeshFilter>(out var f) || f.sharedMesh == null ||
                    !f.sharedMesh.isReadable || f.sharedMesh.subMeshCount != 1 || f.sharedMesh.GetTopology(0) != MeshTopology.Triangles ||
                    !t.TryGetComponent<MeshRenderer>(out var r) || !r.enabled)
                    return false;
            }
            return true;
        }
        internal int F1BakedConnectorMask(Transform filter, int fallback)
        {
            if (!IsCompactF1) return fallback;
            string path = filter.parent.name + "/" + filter.name;
            int index = Array.IndexOf(f1CompactedPaths, path);
            return index < 0 ? fallback : f1CompactedMasks[index];
        }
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

        internal void ApplyShaderState(MeshRenderer renderer, Vector4 starterFloorMossBounds = default,
            Vector4 interiorBounds = default, Vector4[] corridorBounds = null, int corridorCount = 0, float interiorMood = -1f,
            Vector4[] pavingRoomBounds = null, Vector4[] pavingCorridorBounds = null)
        {
            if (renderer.sharedMaterial != atmosphere || lanterns == null || lanterns.Length == 0) return;
            var block = new MaterialPropertyBlock();
            block.SetVectorArray("_WholeCaveLanterns", lanterns);
            if (starterFloorMossBounds.w > 0f) block.SetVector("_StarterFloorMossBounds", starterFloorMossBounds);
            if (interiorBounds.w > 0f || corridorCount > 0)
            {
                block.SetFloat("_F1InteriorRemaster", 1f);
                block.SetVector("_F1RemasterBounds", interiorBounds);
                block.SetFloat("_F1RemasterCorridorCount", corridorCount);
                block.SetFloat("_F1InteriorMood", interiorMood);
                if (corridorBounds != null) block.SetVectorArray("_F1RemasterCorridors", corridorBounds);
            }
            // Shared world-space metadata, only for the existing F1 paving role.
            if (pavingRoomBounds != null && pavingRoomBounds.Length == 8 &&
                pavingCorridorBounds != null && pavingCorridorBounds.Length == 7)
            {
                block.SetFloat("_F1PavingContextEnabled", 1f);
                block.SetVectorArray("_F1PavingRooms", pavingRoomBounds);
                block.SetVectorArray("_F1PavingPassages", pavingCorridorBounds);
            }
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
                // The authored F1 terrain stores the walkable rooms and the short connectors in
                // spatial cells. Only their original, bounded footprints receive the new shader art.
                Vector4[] passages = _level == 1 && Rooms.Length == 8 ? F1InteriorPassages() : null;
                Vector4[] pavingRooms = null;
                if (passages != null)
                {
                    pavingRooms = new Vector4[Rooms.Length];
                    for (int i = 0; i < Rooms.Length; i++)
                    {
                        var room = Rooms[i];
                        var c = _world.TransformPoint(room.center);
                        pavingRooms[i] = new Vector4(c.x, c.z, room.extents.x + .32f, room.extents.z + .32f);
                    }
                }
                int remasterRooms = 0, remasterConnectors = 0;
                foreach (var filter in _mountedSurface.GetComponentsInChildren<MeshFilter>(false))
                {
                    if (filter.sharedMesh == null || !filter.TryGetComponent<MeshRenderer>(out var r) || !r.enabled) continue;
                    Vector4 roomBox = Vector4.zero;
                    Vector4[] corridorBoxes = null;
                    int corridorCount = 0;
                    float interiorMood = -1f;
                    if (passages != null && filter.transform.parent != null &&
                        filter.transform.parent.parent == _mountedSurface.transform)
                    {
                        string group = filter.transform.parent.name;
                        bool room = group.StartsWith("Room_", StringComparison.Ordinal) && (filter.name == "Rock and masonry" || filter.name == "Water") &&
                            int.TryParse(group.Substring(5), out int roomIndex) && roomIndex >= 0 && roomIndex < Rooms.Length;
                        bool connector = group == "Background" && filter.name.StartsWith("Rock and masonry_", StringComparison.Ordinal);
                        if (room || connector)
                        {
                            // A small wall allowance includes the thickness of the existing irregular room shell.
                            if (room)
                            {
                                int localRoomIndex = int.Parse(group.Substring(5));
                                interiorMood = localRoomIndex;
                                var original = Rooms[localRoomIndex];
                                var c = _world.TransformPoint(original.center);
                                roomBox = new Vector4(c.x, c.z, original.extents.x + .32f, original.extents.z + .32f);
                                if (filter.name == "Rock and masonry") remasterRooms++;
                            }
                            corridorBoxes = new Vector4[4];
                            int connectorMask=filter.name == "Water" ? 0 :
                                _mountedSurface.F1BakedConnectorMask(filter.transform, _mountedSurface.IsCompactF1 ? 0 : F1ConnectorMask(filter,passages,connector));
                            for (int i = 0; i < passages.Length; i++)
                            {
                                var p = passages[i];
                                if ((connectorMask & (1<<i)) == 0) continue;
                                if (corridorCount >= corridorBoxes.Length)
                                {
                                    Debug.LogWarning("[F1 interior] More than four connectors in " + filter.name + "; retaining original extra connector surfaces.");
                                    break;
                                }
                                corridorBoxes[corridorCount++] = p;
                            }
                            if (connector && corridorCount > 0) remasterConnectors++;
                        }
                    }
                    _mountedSurface.ApplyShaderState(r, filter.transform == mossTarget ? mossBounds : Vector4.zero,
                        roomBox, corridorBoxes, corridorCount, interiorMood, pavingRooms, passages);
                    if (filter.name != "Atlas - anchored light shafts") view.Triangles += (int)filter.sharedMesh.GetIndexCount(0) / 3;
                }
                if (passages != null) Debug.Log($"[F1 interior] {remasterRooms} room rock surfaces and {remasterConnectors} connector-containing cells; original geometry, distant material regions and collisions unchanged.");
                Debug.Log($"[Authored surfaces] {id}: {hidden.Count} legacy renderers masked; no procedural surface emitted.");
                return true;
            }

            internal bool HasCompactF1Surface => _level == 1 && _mountedSurface != null && _mountedSurface.HasCompactF1Marker;

            // The compact assets do not contain the obsolete panorama. If they
            // cannot be mounted, use the existing complete procedural branch,
            // not a partially mounted, empty background.
            internal void DiscardF1CompactMount(RedesignView view)
            {
                if (_level != 1) return;
#if UNITY_EDITOR
                if (_mountedSurface == null && UnityEditor.SessionState.GetBool(SurfaceCaptureState, false))
                    return; // Explicit editor capture must retain its authored prop source.
#endif
                _authoredProps = null;
                if (_mountedSurface == null) return;
                _mountedSurface.gameObject.SetActive(false);
                Object.Destroy(_mountedSurface.gameObject);
                _mountedSurface = null;
                view.AuthoredSurfaceRoot = null;
                view.Hidden.Clear(); // Nothing has been hidden until view.Switch(true).
                view.Triangles = 0;
            }

            // Fixed UpperCaves graph, also used by existing RepairCaveContinuity. Coordinates
            // come from the actual layout; each box ends at the original door openings.
            Vector4[] F1InteriorPassages()
            {
                int[,] edges = {{0,1},{1,2},{2,3},{1,4},{4,5},{5,6},{6,7}};
                var result = new Vector4[edges.GetLength(0)];
                for (int i = 0; i < result.Length; i++)
                {
                    var a = Rooms[edges[i,0]]; var b = Rooms[edges[i,1]];
                    var f = (b.center-a.center).normalized;
                    bool x = Mathf.Abs(f.x) > .5f;
                    var start = a.center + f*(x ? a.extents.x : a.extents.z);
                    var end = b.center - f*(x ? b.extents.x : b.extents.z);
                    var at = _world.TransformPoint((start+end)*.5f);
                    float length = Vector3.Distance(start,end)*.5f + .30f;
                    // Existing PassageFloor is 2.86m wide, tunnel has 1.4m half width.
                    result[i] = new Vector4(at.x, at.z, x ? length : 1.57f, x ? 1.57f : length);
                }
                return result;
            }

            // Fetch each baked geometry buffer once, not once per candidate connector.
            // The bounds, role and height criteria are identical to the former per-box scan.
            int F1ConnectorMask(MeshFilter f, Vector4[] boxes, bool mixedBackground)
            {
                var bounds=f.GetComponent<MeshRenderer>().bounds;
                int candidates=0;
                for(int k=0;k<boxes.Length;k++)
                {
                    var b=boxes[k];
                    if(bounds.max.x>=b.x-b.z && bounds.min.x<=b.x+b.z &&
                       bounds.max.z>=b.y-b.w && bounds.min.z<=b.y+b.w) candidates|=1<<k;
                }
                if(!mixedBackground || candidates==0) return candidates;
                var mesh=f.sharedMesh;
                if(!mesh.isReadable) return 0;
                var v=mesh.vertices;var color=mesh.colors;
                if(v.Length!=color.Length) return 0;
                var matrix=f.transform.localToWorldMatrix;
                int found=0;
                for(int i=0;i+2<v.Length && found!=candidates;i+=3)
                {
                    float role=color[i].a;
                    if(!(Mathf.Abs(role-.105f)<.002f || role>=.116f && role<=.131f))continue;
                    var p=matrix.MultiplyPoint3x4((v[i]+v[i+1]+v[i+2])/3f);
                    if(p.y<_world.position.y-.25f || p.y>_world.position.y+4.75f) continue;
                    for(int k=0;k<boxes.Length;k++)
                    {
                        int bit=1<<k;if((candidates&bit)==0||(found&bit)!=0)continue;
                        var b=boxes[k];
                        if(Mathf.Abs(p.x-b.x)<=b.z&&Mathf.Abs(p.z-b.y)<=b.w)found|=bit;
                    }
                }
                return found;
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
