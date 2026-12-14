using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace Podz
{
    internal static partial class RHEnvironment
    {
        internal sealed partial class Backdrop
        {
            const int PropsRevision = 1;
            string _propsKey;
            AuthoredFloorProps _authoredProps;
            bool _captureProps;
            Transform _propsStage;
            Transform[] _propsRooms;
            Chunk _oneProp;
            readonly Dictionary<Material, Dictionary<Vector2Int, Chunk>> _materialChunks = new();
            Dictionary<Vector2Int, Chunk> _activeChunks;
            int _authoredCount;

            internal void PrepareAuthoredProps()
            {
                // Floor 3 can change topology each visit. A whole-floor prefab cannot be reused there.
                if (_level == 3) return;
                _propsKey = GetPropsKey();
#if UNITY_EDITOR
                _captureProps = UnityEditor.SessionState.GetBool("Podz.CaptureAtlasProps", false);
                if (_captureProps)
                {
                    var stage = new GameObject($"Atlas props authoring capture {_level:00}");
                    stage.transform.SetParent(_host, false);
                    stage.SetActive(false);
                    stage.AddComponent<AuthoredFloorProps>().Configure(_propsKey, _material);
                    _propsStage = stage.transform;
                    _propsRooms = new Transform[Rooms.Length + 1];
                    return;
                }
#endif
                var file = "Floor_" + _level.ToString("00");
                var prefab = Resources.Load<GameObject>("Locations/AtlasProps/" + file + "/" + file);
                if (prefab != null && prefab.TryGetComponent<AuthoredFloorProps>(out var authored)
                    && authored.LayoutKey == _propsKey)
                    _authoredProps = authored;
            }

            string GetPropsKey()
            {
                var key = new StringBuilder().Append(PropsRevision).Append('/').Append(_level);
                void Add(Vector3 v)
                {
                    key.Append('/').Append(Mathf.RoundToInt(v.x * 1000).ToString(CultureInfo.InvariantCulture));
                    key.Append('/').Append(Mathf.RoundToInt(v.y * 1000).ToString(CultureInfo.InvariantCulture));
                    key.Append('/').Append(Mathf.RoundToInt(v.z * 1000).ToString(CultureInfo.InvariantCulture));
                }
                foreach (var room in Rooms) { Add(room.center); Add(room.size); }
                Add(Eye);
                if (_descentDoor.HasValue) { Add(_descentDoor.Value); Add(_descentDirection); }
                if (_level == 1) key.Append('/').Append(_referencePilot).Append('/').Append(_compositionStudy);
                return key.ToString();
            }

            void BeginProp()
            {
                if (_captureProps) _oneProp = new Chunk();
            }

            void EndProp(string label, Vector3 anchor)
            {
                var source = _oneProp;
                _oneProp = null;
                if (source == null || source.V.Count == 0) return;
                int index = Rooms.Length;
                float nearest = 9f;
                for (int i = 0; i < Rooms.Length; i++)
                {
                    var floor = new Vector3(anchor.x, Rooms[i].center.y, anchor.z);
                    float d = Rooms[i].SqrDistance(floor);
                    if (d < nearest) { index = i; nearest = d; }
                }
                var room = _propsRooms[index];
                if (room == null)
                {
                    room = new GameObject(index == Rooms.Length ? "Background" : $"Room_{index:00}").transform;
                    room.SetParent(_propsStage, false);
                    if (index < Rooms.Length) room.localPosition = Rooms[index].center;
                    _propsRooms[index] = room;
                }
                var obj = new GameObject(label);
                obj.transform.SetParent(room, false);
                obj.transform.localPosition = anchor - room.localPosition;
                for (int i = 0; i < source.V.Count; i++) source.V[i] -= anchor;
                var mesh = CreateVisualMesh(source, label);
                obj.AddComponent<MeshFilter>().sharedMesh = mesh;
                var render = obj.AddComponent<MeshRenderer>();
                render.sharedMaterial = _material;
                render.shadowCastingMode = ShadowCastingMode.Off;
                render.receiveShadows = false;
                BindAtlas(render);
                BindReferenceGrotto(render);
            }

            Mesh CreateVisualMesh(Chunk ch, string label)
            {
                var mesh = new Mesh { name = label, indexFormat = ch.V.Count >= 65536 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                var ids = new int[ch.V.Count];
                for (int i = 0; i < ids.Length; i++) ids[i] = i;
                mesh.SetVertices(ch.V);
                mesh.SetColors(ch.C);
                mesh.SetNormals(ch.N);
                if (ch.U != null) mesh.SetUVs(0, ch.U);
                mesh.SetIndices(ids, MeshTopology.Triangles, 0, true);
                if (ch.U != null) mesh.RecalculateTangents();
                return mesh;
            }

            internal void AppendAuthoredProps()
            {
                if (_authoredProps == null) return;
                _authoredCount=AppendPrefabMeshes(_authoredProps.transform,_authoredProps.PreviewMaterial,Vector3.zero);
                Debug.Log($"[Atlas authored props] Floor {_level}: {_authoredCount} editable objects loaded");
            }

            int AppendPrefabMeshes(Transform root, Material previewMaterial, Vector3 translation,
                System.Func<Transform,bool> include = null, System.Func<Transform,Vector3> offset = null)
            {
                int count=0;
                var inverse = root.worldToLocalMatrix;
                // Reuse buffers throughout the append pass. Mesh.* array properties otherwise
                // copy native data for every prefab instance, including repeated fortress modules.
                var refs = new List<Material>(4);
                var vertices = new List<Vector3>();
                var normals = new List<Vector3>();
                var colors = new List<Color>();
                var tris = new List<int>();
                var uv = new List<Vector2>();
                foreach (var filter in root.GetComponentsInChildren<MeshFilter>(include != null))
                {
                    if (include != null && !include(filter.transform)) continue;
                    var mesh = filter.sharedMesh;
                    if (mesh == null || !mesh.isReadable || !filter.TryGetComponent<MeshRenderer>(out var render) || !render.enabled)
                        continue;
                    render.GetSharedMaterials(refs);
                    var shift = offset == null ? translation : translation + offset(filter.transform);
                    var matrix = Matrix4x4.Translate(shift) * inverse * filter.transform.localToWorldMatrix;
                    var normalMatrix = matrix.inverse.transpose;
                    var flip = matrix.determinant < 0f;
                    mesh.GetVertices(vertices);
                    mesh.GetNormals(normals);
                    mesh.GetColors(colors);
                    bool uvRead = false;
                    Matrix4x4 toLocal = default;
                    for (int i = 0; i < vertices.Count; i++) vertices[i] = matrix.MultiplyPoint3x4(vertices[i]);
                    for (int i = 0; i < normals.Count; i++) normals[i] = normalMatrix.MultiplyVector(normals[i]).normalized;
                    for (int m = 0; m < mesh.subMeshCount; m++)
                    {
                        var material = m < refs.Count ? refs[m] : null;
                        if (material != null && material != _material && material != previewMaterial)
                        {
                            if (!_materialChunks.TryGetValue(material, out _activeChunks))
                                _materialChunks[material] = _activeChunks = new Dictionary<Vector2Int, Chunk>();
                        }
                        else _activeChunks = null;
                        bool isTextured = _activeChunks != null;
                        if (isTextured && !uvRead)
                        {
                            mesh.GetUVs(0, uv);
                            uvRead = true;
                            if (uv.Count != vertices.Count) toLocal = matrix.inverse;
                        }
                        mesh.GetTriangles(tris, m);
                        Vector3 Normal(int i) => i < normals.Count ? normals[i] : Vector3.zero;
                        Color ColorAt(int i) => i < colors.Count ? colors[i] : Color.white;
                        for (int i = 0; i + 2 < tris.Count; i += 3)
                        {
                            int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                            if (flip) (b, c) = (c, b);
                            var chunk = CaveTriangle(vertices[a], vertices[b], vertices[c], Normal(a), Normal(b), Normal(c),
                                ColorAt(a), ColorAt(b), ColorAt(c));
                            if (!isTextured || chunk == null) continue;

                            chunk.U ??= new List<Vector2>();
                            if (uv.Count == vertices.Count)
                            {
                                // Follow the very same A/B/C order as positions when the transform is mirrored.
                                chunk.U.Add(uv[a]); chunk.U.Add(uv[b]); chunk.U.Add(uv[c]);
                            }
                            else
                            {
                                // Old baked assets have no UV0: a local, metre-scaled projection gives
                                // editable tiling instead of sampling a single texel across the whole mesh.
                                Vector3 x = toLocal.MultiplyPoint3x4(vertices[a]);
                                Vector3 y = toLocal.MultiplyPoint3x4(vertices[b]);
                                Vector3 z = toLocal.MultiplyPoint3x4(vertices[c]);
                                Vector3 n = Vector3.Cross(y - x, z - x);
                                n = new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z));
                                int axis = n.y > n.x && n.y >= n.z ? 1 : n.x >= n.z ? 0 : 2;
                                Vector2 Project(Vector3 p) => axis == 0 ? new(p.z, p.y)
                                    : axis == 1 ? new(p.x, p.z) : new(p.x, p.y);
                                chunk.U.Add(Project(x)); chunk.U.Add(Project(y)); chunk.U.Add(Project(z));
                            }
                        }
                    }
                    count++;
                }
                _activeChunks = null;
                return count;
            }
        }
    }
}
