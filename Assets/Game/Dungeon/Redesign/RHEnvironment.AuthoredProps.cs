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
                mesh.SetIndices(ids, MeshTopology.Triangles, 0, true);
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
                foreach (var filter in root.GetComponentsInChildren<MeshFilter>(include != null))
                {
                    if (include != null && !include(filter.transform)) continue;
                    var mesh = filter.sharedMesh;
                    if (mesh == null || !mesh.isReadable || !filter.TryGetComponent<MeshRenderer>(out var render) || !render.enabled)
                        continue;
                    var refs = render.sharedMaterials;
                    var shift = offset == null ? translation : translation + offset(filter.transform);
                    var matrix = Matrix4x4.Translate(shift) * inverse * filter.transform.localToWorldMatrix;
                    var normalMatrix = matrix.inverse.transpose;
                    var flip = matrix.determinant < 0f;
                    var vertices = mesh.vertices;
                    var normals = mesh.normals;
                    var colors = mesh.colors;
                    for (int i = 0; i < vertices.Length; i++) vertices[i] = matrix.MultiplyPoint3x4(vertices[i]);
                    for (int i = 0; i < normals.Length; i++) normals[i] = normalMatrix.MultiplyVector(normals[i]).normalized;
                    for (int m = 0; m < mesh.subMeshCount; m++)
                    {
                        var material = m < refs.Length ? refs[m] : null;
                        if (material != null && material != _material && material != previewMaterial)
                        {
                            if (!_materialChunks.TryGetValue(material, out _activeChunks))
                                _materialChunks[material] = _activeChunks = new Dictionary<Vector2Int, Chunk>();
                        }
                        else _activeChunks = null;
                        var tris = mesh.GetTriangles(m);
                        Vector3 Normal(int i) => i < normals.Length ? normals[i] : Vector3.zero;
                        Color ColorAt(int i) => i < colors.Length ? colors[i] : Color.white;
                        for (int i = 0; i + 2 < tris.Length; i += 3)
                        {
                            int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                            if (flip) (b, c) = (c, b);
                            CaveTriangle(vertices[a], vertices[b], vertices[c], Normal(a), Normal(b), Normal(c),
                                ColorAt(a), ColorAt(b), ColorAt(c));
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
