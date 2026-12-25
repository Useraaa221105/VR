using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Podz
{
    // Visual data only. FloorGenerator owns the shell, the door mask and all collisions.
    // The variant containers are previews; children can be disabled, moved or replaced.
    public sealed class FortressRoomVisual : MonoBehaviour
    {
        [SerializeField] string key;
        [SerializeField] Material preview;
        [SerializeField, HideInInspector] Transform[] exits = new Transform[4];
        [SerializeField, HideInInspector] Transform[] outlooks = new Transform[4];
        [SerializeField, HideInInspector] Transform[] displays = new Transform[4];
        [SerializeField, HideInInspector] Transform[] foundations = new Transform[3];
        public string Key => key;
        public Material Preview => preview;
        public static string Id(int width, int depth, int type) => $"Fort_{width:00}x{depth:00}_{type:00}";

        public static int Showcase(int openings) =>
            (openings & 1) == 0 ? 0 : (openings & 4) == 0 ? 2 :
            (openings & 2) == 0 ? 1 : (openings & 8) == 0 ? 3 : -1;

        bool IsVariant(Transform t, int openings, int index, out bool chosen)
        {
            for (int face = 0; face < 4; face++)
            {
                bool pass = (openings & (1 << face)) != 0;
                if (t == exits[face]) { chosen = pass; return true; }
                bool show = Showcase(openings) == face && displays[face] != null;
                if (t == outlooks[face]) { chosen = !pass && !show; return true; }
                if (t == displays[face]) { chosen = !pass && show; return true; }
            }
            for (int i = 0; i < foundations.Length; i++)
                if (t == foundations[i]) { chosen = i == index / 3; return true; }
            chosen = false;
            return false;
        }

        // In the runtime batch, the closed load-bearing-looking apron supersedes
        // the baked floating rock silhouette. This only filters MeshFilters,
        // never instantiates, deactivates or deletes any source Transform.
        internal bool IsLegacyFoundation(Transform part)
        {
            for (var p=part;p!=null && p!=transform;p=p.parent)
                for(int i=0;i<foundations.Length;i++)
                    if(p==foundations[i])return true;
            return false;
        }

        public bool Includes(Transform part, int openings, int index)
        {
            for (var p = part; p != null && p != transform; p = p.parent)
                if (IsVariant(p, openings, index, out bool chosen) ? !chosen : !p.gameObject.activeSelf)
                    return false;
            return true;
        }

#if UNITY_EDITOR
        public void ApplyPreview(int openings, int index)
        {
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
                if (IsVariant(t, openings, index, out bool chosen) && t.gameObject.activeSelf != chosen)
                {
                    if (UnityEditor.SceneManagement.PrefabStageUtility.GetCurrentPrefabStage() != null)
                        UnityEditor.Undo.RecordObject(t.gameObject, "Предпросмотр проёмов");
                    t.gameObject.SetActive(chosen);
                }
        }

        public void GenerateSource(int width, int depth, int type, Material material)
        {
            key = Id(width, depth, type);
            preview = material;
            RHEnvironment.Backdrop.CreateFortressRoom(this, width, depth, type, exits, outlooks, displays, foundations);
            ApplyPreview(4, 0);
        }

        // Legacy broad template audit remains opt-in for editing; normal fixed
        // authoring checks only the room's actual doorway mask and foundation slot.
        public static int CheckTemplate(FortressRoomVisual module, int width, int depth, int type)
            => RHEnvironment.Backdrop.CheckFortressRoom(module, width, depth, type);
        public static int CheckFixedTemplate(FortressRoomVisual module, int width, int depth, int type, int openings, int index)
            => RHEnvironment.Backdrop.CheckFortressRoom(module, width, depth, type, openings, index);
#endif
    }

    internal static partial class RHEnvironment
    {
        internal sealed partial class Backdrop
        {
            FortressRoomVisual[] _fortSources;
            int[] _fortTypes, _fortOpenings;
            bool _hasKnightHall;
            enum FortScope { Whole, Frame, Outlet }

            void ResolveFortressRooms()
            {
                if (_fortSources != null || _level != 3) return;
                _fortSources = new FortressRoomVisual[Rooms.Length];
                _fortTypes = new int[Rooms.Length];
                _fortOpenings = new int[Rooms.Length];
                for (int i = 0; i < Rooms.Length; i++)
                {
                    var r = Rooms[i];
                    int type = -1, ports = 0, shellMask = -1;
                    foreach (Transform child in _world)
                    {
                        var d = _world.InverseTransformPoint(child.position) - r.center;
                        d.y = 0;
                        if (d.sqrMagnitude < 1.1f)
                        {
                            if (child.name.StartsWith("Decor_", StringComparison.Ordinal))
                                type = Array.IndexOf(RoomTypes.Names[3], child.name.Substring(6));
                            if (child.TryGetComponent<FortressGeometryBlock>(out var shell) && shell.RoomSize != Vector2.zero)
                                shellMask = shell.Openings;
                            continue;
                        }
                        if (!child.name.StartsWith("Corridor_", StringComparison.Ordinal) &&
                            !child.name.StartsWith("FortressPassage_", StringComparison.Ordinal)) continue;
                        float x = Mathf.Abs(d.x), z = Mathf.Abs(d.z);
                        if (x < .24f && z > 3.5f && z < 10) ports |= d.z > 0 ? 1 : 4;
                        if (z < .24f && x > 3.5f && x < 10) ports |= d.x > 0 ? 2 : 8;
                    }
                    _fortTypes[i] = type;
                    _fortOpenings[i] = shellMask >= 0 ? shellMask : ports;
                    if (type < 0 || i > 8) continue;
                    if (type == 3 && (r.center - _atlasHall).sqrMagnitude >= 1.25f) continue;
#if UNITY_EDITOR
                    if (UnityEditor.SessionState.GetBool("Podz.SkipAuthoredFortressRooms", false)) continue;
#endif
                    string key = FortressRoomVisual.Id(Mathf.RoundToInt(r.size.x), Mathf.RoundToInt(r.size.z), type);
                    var source = Resources.Load<GameObject>($"Locations/FortressRooms/{key}/{key}");
                    if (source == null || !source.TryGetComponent<FortressRoomVisual>(out var module) ||
                        module.Key != key || module.Preview == null) continue;
                    _fortSources[i] = module;
                    if (type == 3) _hasKnightHall = true;
                }
            }

            bool HasAuthoredKnightHall()
            {
                ResolveFortressRooms();
                return _hasKnightHall;
            }

            [System.Diagnostics.Conditional("UNITY_EDITOR")]
            void CaptureFortPiece(string name, Vector3 anchor)
            {
#if UNITY_EDITOR
                if (_fortParent == null || _chunks.Count == 0) return;
                var collected = new Chunk();
                foreach (var cell in _chunks.Values)
                {
                    foreach (var point in cell.V) collected.V.Add(point - anchor);
                    collected.N.AddRange(cell.N);
                    collected.C.AddRange(cell.C);
                }
                _chunks.Clear();
                if (collected.V.Count == 0) return;
                var go = new GameObject(name);
                go.transform.SetParent(_fortParent, false);
                go.transform.localPosition = _fortParent.InverseTransformPoint(anchor);
                go.AddComponent<MeshFilter>().sharedMesh = CreateVisualMesh(collected, name);
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = _fortMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
#endif
            }

#if UNITY_EDITOR
            Transform _fortParent;
            Material _fortMaterial;

            static Backdrop MakeRoomBuilder(Transform root, int w, int d, Material material)
            {
                var layout = new FloorLayout();
                layout.Rooms.Add(new Bounds(Vector3.zero, new Vector3(w, 0, d)));
                var builder = new Backdrop(root, root, layout, 3, Vector3.zero);
                builder.SetAtlas(3);
                if (builder._atlas == null || !builder.Ready || material == null)
                    throw new InvalidOperationException("Нет материала или текстур крепости.");
                builder._fortMaterial = material;
                return builder;
            }

            internal static void CreateFortressRoom(FortressRoomVisual module, int w, int d, int type,
                Transform[] exits, Transform[] outlooks, Transform[] displays, Transform[] foundations)
            {
                var root = module.transform;
                var b = MakeRoomBuilder(root, w, d, module.Preview);
                var room = b.Rooms[0];
                Transform Group(string label, Transform parent, Vector3 anchor)
                {
                    var node = new GameObject(label).transform;
                    node.SetParent(parent, false);
                    node.localPosition = parent.InverseTransformPoint(anchor);
                    return b._fortParent = node;
                }
                string[] walls = { "Север", "Восток", "Юг", "Запад" };
                Vector3[] axes = { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };
                for (int face = 0; face < 4; face++)
                {
                    var pivot = axes[face] * ((face & 1) == 0 ? d * .5f : w * .5f);
                    var wall = Group(walls[face], root, pivot);
                    b.FortBay(room, type, face, false, false, FortScope.Frame);
                    b.CaptureFortPiece("Обрамление", pivot);
                    if ((face & 1) == 0)
                    {
                        exits[face] = Group("Открытый проход", wall, pivot);
                        b.FortBay(room, type, face, true, false, FortScope.Outlet);
                        b.CaptureFortPiece("Герб", pivot + Vector3.up * 4.12f);
                    }
                    outlooks[face] = Group("Закрытый пролёт", wall, pivot);
                    b.FortBay(room, type, face, false, false, FortScope.Outlet);
                    b.CaptureFortPiece("Заполнение", pivot);
                    // Only store an extra variant where the outlet actually changes.
                    if (type == 1 || type == 4 || type == 6 || type == 7 ||
                        type == 3 && face != 2 || type == 5 && (face & 1) != 0)
                    {
                        displays[face] = Group("Главная ниша", wall, pivot);
                        b.FortBay(room, type, face, false, true, FortScope.Outlet);
                        b.CaptureFortPiece("Оформление ниши", pivot);
                    }
                }
                b._fortParent = root;
                if (type == 0 || type == 4)
                {
                    var center = Vector3.forward * (type == 0 ? .70f : -.70f);
                    b.FortInlay(center, type == 0 ? 1.35f : .96f);
                    b.CaptureFortPiece("Напольная инкрустация", center);
                }
                if (type == 3)
                {
                    b.AtlasInteriors(3);
                    b.CaptureFortPiece("Каменный потолок с просветом", Vector3.up * 4.76f);
                    b.KnightHallCarpet(room);
                    b.CaptureFortPiece("Ковёр с золотой каймой", Vector3.zero);
                }
                b._surfaceStyle = 1;
                int offset = w == 12 ? 1 : d == 11 ? 2 : 0;
                for (int i = 0; i < 3; i++)
                {
                    var center = Vector3.down * 3.25f;
                    foundations[i] = Group($"Основание {i + 1}", root, center);
                    b.FortressFoundation(room, offset + i * 3);
                    b.CaptureFortPiece("Скала под помещением", center);
                }
            }

            // Compare all valid door masks with the original builder. This is a geometric
            // regression check for pristine templates, not a repair or reset of edits.
            internal static int CheckFortressRoom(FortressRoomVisual module, int w, int d, int type, int openingOnly = 0, int indexOnly = -1)
            {
                if (openingOnly < 0 || openingOnly > 15 || (openingOnly == 0 && indexOnly != -1) ||
                    (openingOnly != 0 && (indexOnly < 0 || indexOnly >= 9)))
                    throw new ArgumentOutOfRangeException(nameof(openingOnly));
                var b = MakeRoomBuilder(module.transform, w, d, module.Preview);
                var room = b.Rooms[0];
                int Take()
                {
                    int n = 0;
                    foreach (var value in b._chunks.Values) n += value.V.Count / 3;
                    b._chunks.Clear();
                    return n;
                }
                b.FortVault(room, type == 3);
                if (type == 3) { b.AtlasInteriors(3); b.KnightHallCarpet(room); }
                if (type == 0 || type == 4) b.FortInlay(Vector3.forward * (type == 0 ? .70f : -.70f), type == 0 ? 1.35f : .96f);
                int core = Take();
                int[,] faces = new int[4, 3];
                for (int face = 0; face < 4; face++)
                    for (int mode = 0; mode < 3; mode++)
                    {
                        b.FortBay(room, type, face, mode == 1, mode == 2);
                        faces[face, mode] = Take();
                    }
                int checkedStates = 0;
                var filters = module.GetComponentsInChildren<MeshFilter>(true);
                for (int variant = 0; variant < 3; variant++)
                {
                    int index = variant * 3 + (w == 12 ? 1 : d == 11 ? 2 : 0);
                    if (indexOnly >= 0 && index != indexOnly) continue;
                    b.FortressFoundation(room, index);
                    int lower = Take();
                    for (int mask = 1; mask < 16; mask++)
                    {
                        if (openingOnly != 0 && mask != openingOnly) continue;
                        int result = 0, expected = core + lower;
                        int feature = FortressRoomVisual.Showcase(mask);
                        for (int face = 0; face < 4; face++)
                            expected += faces[face, (mask & (1 << face)) != 0 ? 1 : face == feature ? 2 : 0];
                        foreach (var mf in filters)
                            if (module.Includes(mf.transform, mask, index) && mf.GetComponent<MeshRenderer>().enabled)
                                result += (int)mf.sharedMesh.GetIndexCount(0) / 3;
                        if (result != expected)
                            throw new InvalidOperationException($"{module.Key}, openings={mask}, slot={index}: {result} != {expected}");
                        checkedStates++;
                    }
                }
                if (openingOnly != 0 && checkedStates != 1)
                    throw new InvalidOperationException("No matching fixed foundation size/index: " + module.Key + "/" + indexOnly);
                return checkedStates;
            }
#endif
        }
    }
}
