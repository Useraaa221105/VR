using System.Collections.Generic;
using UnityEngine;

namespace Podz
{
    public class FloorLayout
    {
        public readonly List<Bounds> Rooms = new List<Bounds>();
        public readonly List<Vector2Int> Cells = new List<Vector2Int>();
        public readonly List<int> Depth = new List<int>();
        public int Start, Stairs;
        public Vector3 Origin, TransitionEntrance, TransitionForward;

        internal readonly List<PassageMouth> Mouths = new List<PassageMouth>(16);

        internal readonly struct PassageMouth
        {
            internal readonly Vector3 Center, Outward;
            internal PassageMouth(Vector3 center, Vector3 outward) { Center = center; Outward = outward; }
        }

        internal void RememberPassage(int a, int b)
        {
            var direction = Rooms[b].center - Rooms[a].center;
            direction.y = 0f;
            direction.Normalize();
            AddMouth(Rooms[a], direction);
            AddMouth(Rooms[b], -direction);
        }

        void AddMouth(Bounds room, Vector3 outward)
        {
            float reach = Mathf.Abs(outward.x) > .5f ? room.extents.x : room.extents.z;
            var center = room.center + outward * reach;
            center.y = Origin.y;
            Mouths.Add(new PassageMouth(center, outward));
        }
    }

    /// <summary>
    /// Постоянные планировки этажей. Крепость: восемь связанных подготовленных комнат,
    /// фиксированные проёмы и переходы. Стартовая комната — портал, последняя — лестница.
    /// </summary>
    public static class FloorGenerator
    {
        public const int Grid = 4;
        public const float Cell = 14f, RoomSize = 8f, WallH = 3.5f, Door = 2.4f, Thick = 0.3f;
        static readonly Vector2Int[] Dirs = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };

        // Old authored fortress rooms ship with a freestanding prop and a plinth.
        // Disable both entire objects, so an invisible collider cannot block the route.
        // Wall piers, doorway frames and the dragon arena's fire cover are independent.
        static void RemoveLegacyRoomPosts(Transform room)
        {
            var shaft = room.Find("Pillar");
            var plinth = room.Find("StonePillarBase");
            if (shaft != null) shaft.gameObject.SetActive(false);
            if (plinth != null) plinth.gameObject.SetActive(false);
        }

        public static FloorLayout Build(Transform root, Vector3 origin, Biome b)
        {
            if (b.Level == 1) return UpperCaves.Build(root, origin);
            if (b.Level == 2) return OvergrownRuins.Build(root, origin);
            // Validate the authored physical catalogue before instantiating the fixed floor.
            ValidateFixedFortressCatalogue(SavedDungeonAssets.Active);
            var L = PlanFortress(origin, b.Level, out var links);
            var cells = L.Cells; int best = L.Stairs;

            for (int i = 0; i < cells.Count; i++)
            {
                var c = cells[i];
                var size = L.Rooms[i].size;
                int openings = FixedFortressOpenings(i);

                var prefab = SavedDungeonAssets.Active.FindFortressRoom(new Vector2(size.x, size.z), openings);
                if(prefab==null)throw new System.InvalidOperationException($"Missing prepared fortress shell {size.x}x{size.z} mask {openings}");
                var instance = Object.Instantiate(prefab, CellCenter(origin, c), Quaternion.identity, root);
                instance.name = $"Room_{c.x}_{c.y}";
                RemoveLegacyRoomPosts(instance.transform);
            }
            // Fixed authored order, independent of HashSet enumeration or random state.
            foreach (var edge in FortressEdges)
            {
                int a = edge.x, z = edge.y;
                if (cells[a].x > cells[z].x || cells[a].y > cells[z].y) (a, z) = (z, a);
                L.RememberPassage(a, z);
                BuildCorridor(root, origin, cells[a], cells[z], b, L);
            }
            var tc=cells[best];
            foreach(var d in Dirs) if(links.Contains((tc,tc+d))) {
                L.TransitionForward=new Vector3(-d.x,0,-d.y);
                var rb=L.Rooms[best];float half=d.x!=0?rb.extents.x:rb.extents.z;
                L.TransitionEntrance=CellCenter(origin,tc)-L.TransitionForward*(half+Thick*.5f);break;
            }
            return L;
        }

        // Validate only the modules the fixed eight-room floor actually uses.
        // During migration the legacy supersets may still exist; exact=true is
        // the additional post-prune assertion (run only after dependencies pass).
        internal static void ValidateFixedFortressCatalogue(SavedDungeonAssets assets, bool exact = false)
        {
            if (assets == null || assets.FortressRooms == null || assets.FortressPassages == null ||
                assets.FortressDecor == null || assets.FortressDecor.Length != 24)
                throw new System.InvalidOperationException("Missing fixed fortress catalogue or 24 indexed decor slots");
            var shells = new HashSet<(Vector2, int)>();
            var lengths = new HashSet<int>();
            for (int i = 0; i < FortressCells.Length; i++)
            {
                var size = FortressSizes[i]; int openings = FixedFortressOpenings(i);
                if (shells.Add((size, openings)))
                {
                    int matches = 0;
                    foreach (var block in assets.FortressRooms)
                        if (block != null && block.RoomSize == size && block.Openings == openings) matches++;
                    if (matches != 1)
                        throw new System.InvalidOperationException($"Fixed fortress shell {size.x}x{size.y} mask {openings}: expected one, found {matches}");
                }
                // Fixed room index is its old type ID. Preserve sparse size*8+type slots.
                if (assets.FindFortressDecor(i, new Vector3(size.x, 0, size.y)) == null)
                    throw new System.InvalidOperationException($"Missing fixed fortress decor room {i}, size {size.x}x{size.y}");
            }
            foreach (var edge in FortressEdges)
            {
                var a = FortressCells[edge.x]; var z = FortressCells[edge.y];
                var sa = FortressSizes[edge.x]; var sz = FortressSizes[edge.y];
                bool xAxis = a.x != z.x;
                float length = Cell - ((xAxis ? sa.x + sz.x : sa.y + sz.y) * .5f + Thick * 2f);
                int key = Mathf.RoundToInt(length * 10f);
                if (!lengths.Add(key)) continue;
                int matches = 0;
                foreach (var block in assets.FortressPassages)
                    if (block != null && Mathf.Abs(block.PassageLength - length) < .001f) matches++;
                if (matches != 1)
                    throw new System.InvalidOperationException($"Fixed fortress passage {length}: expected one, found {matches}");
            }
            if (shells.Count != 7 || lengths.Count != 3)
                throw new System.InvalidOperationException("Fixed fortress physical keys changed; review authored catalogue");
            if (exact)
            {
                int decor = 0;
                foreach (var block in assets.FortressDecor) if (block != null) decor++;
                if (assets.FortressRooms.Length != shells.Count || assets.FortressPassages.Length != lengths.Count || decor != FortressCells.Length)
                    throw new System.InvalidOperationException($"Unused fortress variants remain: shells={assets.FortressRooms.Length}, passages={assets.FortressPassages.Length}, decor={decor}");
            }
        }

        static int FixedFortressOpenings(int index)
        {
            int mask = 0;
            foreach (var edge in FortressEdges)
            {
                int other = edge.x == index ? edge.y : edge.y == index ? edge.x : -1;
                if (other < 0) continue;
                var direction = FortressCells[other] - FortressCells[index];
                for (int side = 0; side < Dirs.Length; side++)
                    if (direction == Dirs[side]) mask |= 1 << side;
            }
            return mask;
        }

#if UNITY_EDITOR
        // Historical full-catalogue authoring tools still call this entry point.
        // They are deliberately kept separate from normal Build and release validation.
        internal static void ValidateFortressCatalogue(SavedDungeonAssets assets) => ValidateLegacyFortressCatalogue(assets);
        internal static void ValidateLegacyFortressCatalogue(SavedDungeonAssets assets)
        {
            if(assets==null || assets.FortressRooms==null || assets.FortressRooms.Length!=45 ||
               assets.FortressPassages==null || assets.FortressPassages.Length!=5 ||
               assets.FortressDecor==null || assets.FortressDecor.Length!=24)
                throw new System.InvalidOperationException("Incomplete authored fortress catalogue (45 shells, 5 passages, 24 decor variants required)");
            foreach(var size in new[]{new Vector2(8,8),new Vector2(12,8),new Vector2(8,11)})
            {
                for(int mask=1;mask<16;mask++)
                    if(assets.FindFortressRoom(size,mask)==null)
                        throw new System.InvalidOperationException($"Missing fortress shell {size.x}x{size.y}, mask {mask}");
                for(int type=0;type<8;type++)
                    if(assets.FindFortressDecor(type,new Vector3(size.x,0,size.y))==null)
                        throw new System.InvalidOperationException($"Missing fortress decor {size.x}x{size.y}, type {type}");
            }
            foreach(float length in new[]{1.4f,2.4f,3.4f,3.9f,5.4f})
                if(assets.FindFortressPassage(length)==null)
                    throw new System.InvalidOperationException($"Missing fortress passage length {length}");
        }
#endif

        // Fixed room indices are also the existing room/decor type IDs. No Unity RNG is
        // consumed by the architecture; gameplay remains free to choose monsters and loot.
        // North is +Z. The central ring has two routes and the eastern gallery branches
        // towards the chapel and the leaf room with the descent to the dragon.
        static readonly Vector2Int[] FortressCells = {
            new Vector2Int(1, 0), new Vector2Int(1, 1), new Vector2Int(0, 1), new Vector2Int(0, 2),
            new Vector2Int(1, 2), new Vector2Int(2, 2), new Vector2Int(2, 1), new Vector2Int(2, 3)
        };
        static readonly Vector2Int[] FortressEdges = {
            new Vector2Int(0, 1), new Vector2Int(1, 2), new Vector2Int(2, 3), new Vector2Int(3, 4),
            new Vector2Int(1, 4), new Vector2Int(4, 5), new Vector2Int(5, 6), new Vector2Int(5, 7)
        };
        static readonly Vector2[] FortressSizes = {
            new Vector2(8, 8), new Vector2(12, 8), new Vector2(8, 11), new Vector2(8, 8),
            new Vector2(12, 8), new Vector2(8, 11), new Vector2(8, 8), new Vector2(12, 8)
        };

        static FloorLayout PlanFortress(Vector3 origin, int level, out HashSet<(Vector2Int, Vector2Int)> links)
        {
            var layout = new FloorLayout { Origin = origin, Start = 0, Stairs = 7 };
            links = new HashSet<(Vector2Int, Vector2Int)>();
            foreach (var edge in FortressEdges)
            {
                var a = FortressCells[edge.x]; var b = FortressCells[edge.y];
                links.Add((a, b)); links.Add((b, a));
            }
            // Preserve the depth metadata used by scenery selection, using shortest
            // distances on the fixed graph rather than the old random tree order.
            var depth = new Dictionary<Vector2Int, int> { [FortressCells[layout.Start]] = 0 };
            var q = new Queue<Vector2Int>(); q.Enqueue(FortressCells[layout.Start]);
            while (q.Count > 0)
            {
                var c = q.Dequeue();
                foreach (var d in Dirs)
                {
                    var n = c + d;
                    if (links.Contains((c, n)) && !depth.ContainsKey(n))
                    { depth[n] = depth[c] + 1; q.Enqueue(n); }
                }
            }
            float height = FortressReference.HeightFor(level);
            for (int i = 0; i < FortressCells.Length; i++)
            {
                var cell = FortressCells[i]; var size = FortressSizes[i];
                layout.Cells.Add(cell);
                layout.Depth.Add(depth[cell]);
                layout.Rooms.Add(new Bounds(CellCenter(origin, cell) + Vector3.up * height * .5f,
                    new Vector3(size.x, height, size.y)));
            }
            return layout;
        }
#if UNITY_EDITOR
        public static void DescribeFortressForEditor(DungeonSourcePlan plan, int requestedRooms)
        {
            if (requestedRooms != 0 && requestedRooms != FortressCells.Length)
                throw new System.InvalidOperationException("Крепость: фиксированные восемь комнат (0 или 8).");
            var layout = PlanFortress(Vector3.zero, 3, out _);
            plan.Rooms.AddRange(layout.Rooms);
            int order=0;
            for(int i=0;i<layout.Rooms.Count;i++) {
                plan.RoomTypes.Add(RoomTypes.Assign(i,layout.Start,layout.Stairs,order));
                if(i!=layout.Start && i!=layout.Stairs)order++;
            }
            foreach (var edge in FortressEdges)
            {
                int a = edge.x, z = edge.y;
                if (layout.Cells[a].x > layout.Cells[z].x || layout.Cells[a].y > layout.Cells[z].y) (a, z) = (z, a);
                plan.Edges.Add(new Vector2Int(a, z));
            }
        }
        public static void BuildFortressRoomForEditor(Transform root, DungeonSourcePlan plan, int index)
        {
            var links=new HashSet<(Vector2Int,Vector2Int)>();var cell=Vector2Int.zero;
            foreach(var exit in plan.Exits(index)) {var d=new Vector2Int(Mathf.RoundToInt(exit.x),Mathf.RoundToInt(exit.z));links.Add((cell,d));}
            var size=plan.Rooms[index].size; var b=DungeonManager.GetBiome(3);
            BuildRoom(root,b,links,cell,size.x,size.z);
            RoomDecor.Build(root,3,plan.RoomTypes[index],root.position,b,size);
            DungeonArchitecture.SurfaceAll(root,3);
        }
        public static void BuildFortressShellForEditor(Transform root, Vector2 size, int openings)
        {
            var links = new HashSet<(Vector2Int, Vector2Int)>();
            for (int side = 0; side < Dirs.Length; side++)
                if ((openings & (1 << side)) != 0) links.Add((Vector2Int.zero, Dirs[side]));
            BuildRoom(root, DungeonManager.GetBiome(3), links, Vector2Int.zero, size.x, size.y);
            DungeonArchitecture.SurfaceAll(root, 3);
        }

        public static void BuildFortressPassageForEditor(Transform root,float length)
        {
            // Reuse the old corridor builder with two virtual adjacent rooms: their half extents determine EXACT length.
            var layout=new FloorLayout();layout.Cells.Add(Vector2Int.zero);layout.Cells.Add(Vector2Int.up);
            float half=(Cell-length)*.5f-Thick;
            layout.Rooms.Add(new Bounds(Vector3.zero,new Vector3(8,4,half*2)));
            layout.Rooms.Add(new Bounds(Vector3.forward*Cell,new Vector3(8,4,half*2)));
            BuildCorridor(root,Vector3.back*(Cell*.5f),Vector2Int.zero,Vector2Int.up,DungeonManager.GetBiome(3),layout, false);
            DungeonArchitecture.SurfaceAll(root,3);
        }
#endif

        public static Vector3 CellCenter(Vector3 origin, Vector2Int c) => origin + new Vector3(c.x * Cell, 0, c.y * Cell);

#if UNITY_EDITOR
        static void BuildRoom(Transform room, Biome b, HashSet<(Vector2Int, Vector2Int)> links, Vector2Int c, float width, float depthSize)
        {
            float height = FortressReference.HeightFor(b.Level);
            Prim.Cube("Floor", room, new Vector3(0, -0.1f, 0), new Vector3(width + Thick * 2, 0.2f, depthSize + Thick * 2), b.Floor);
            DungeonArchitecture.Vault(room,width+Thick*2,depthSize+Thick*2,height,b.Level);
            for (int s = 0; s < 4; s++)
            {
                var d = Dirs[s];
                bool open = links.Contains((c, c + d));
                var normal = new Vector3(d.x, 0, d.y);
                var along = new Vector3(Mathf.Abs(d.y), 0, Mathf.Abs(d.x));
                float sideHalf=d.x!=0?width*.5f:depthSize*.5f;
                var center = normal * (sideHalf + Thick * 0.5f) + Vector3.up * height * 0.5f;
                float len = (d.x!=0?depthSize:width) + Thick * 2;
                if (!open) Wall(room, center, along, len, b.Wall, height);
                else
                {
                    float seg = (len - Door) * 0.5f;
                    Wall(room, center + along * (Door * 0.5f + seg * 0.5f), along, seg, b.Wall, height);
                    Wall(room, center - along * (Door * 0.5f + seg * 0.5f), along, seg, b.Wall, height);
                    Prim.Cube("Lintel", room, center + Vector3.up * (height * 0.5f - 0.3f), Size(along, Door, 0.6f), b.Wall * 0.9f);
                }
            }
            DungeonArchitecture.RoomEdges(room,width,depthSize,b.Level);
            // освещение биома: главный цветной свет + акценты
            // исправление 5: главный свет ярче, дальше и теплее (смесь цвета биома с тёплым)
            Prim.PointLight(room, new Vector3(0, height - 0.4f, 0), Color.Lerp(b.Light, new Color(1f, 0.82f, 0.6f), 0.35f), 14f, b.Level == 3 ? .85f : b.LightIntensity * 1.6f);
            // + два тёплых мерцающих факела на боковых стенах (на −3 факелы уже есть в декоре крепости)
            if (b.Level <= 2)
                for (int s = 1; s <= 3; s += 2)
                {
                    var n = new Vector3(Dirs[s].x, 0, Dirs[s].y);
                    var along = new Vector3(Mathf.Abs(Dirs[s].y), 0, Mathf.Abs(Dirs[s].x));
                    GlowDecor.Torch(room, n * (width*.5f - 0.12f) + along * (s == 1 ? 2.8f : -2.8f) + Vector3.up * 2.0f, n);
                }
        }

        static Vector3 Size(Vector3 along, float len, float height)
        {
            return new Vector3(along.x > 0.5f ? len : Thick, height, along.z > 0.5f ? len : Thick);
        }

        static void Wall(Transform parent, Vector3 localCenter, Vector3 along, float len, Color c, float height)
        {
            Prim.Cube("Wall", parent, localCenter, Size(along, len, height), c);
        }

#endif

        static void BuildCorridor(Transform root, Vector3 origin, Vector2Int a, Vector2Int b2, Biome b, FloorLayout layout, bool useSaved = true)
        {
            float height = FortressReference.HeightFor(b.Level);
            var pa = CellCenter(origin, a); var pb = CellCenter(origin, b2);
            int ai=layout.Cells.IndexOf(a), bi=layout.Cells.IndexOf(b2);
            bool xAxis=a.x!=b2.x;
            float ah=(xAxis?layout.Rooms[ai].size.x:layout.Rooms[ai].size.z)*.5f+Thick;
            float bh=(xAxis?layout.Rooms[bi].size.x:layout.Rooms[bi].size.z)*.5f+Thick;
            var axis=(pb-pa).normalized;
            var mid = (pa+axis*ah+pb-axis*bh) * .5f;
            var dir = (pb - pa).normalized;
            float len = Cell - ah - bh;
            string name = $"Corridor_{a.x}{a.y}_{b2.x}{b2.y}";
            if(useSaved)
            {
                var prefab=SavedDungeonAssets.Active?.FindFortressPassage(len);
                if(prefab==null)throw new System.InvalidOperationException($"Missing prepared fortress passage length {len}");
                Object.Instantiate(prefab, mid, Quaternion.LookRotation(dir, Vector3.up), root).name = name;
                return;
            }
#if UNITY_EDITOR
            if(Application.isPlaying)throw new System.InvalidOperationException("Fortress passage source generation is editor-only");
            var t = new GameObject(name).transform;
            t.SetParent(root, false);
            t.position = mid;
            t.rotation = Quaternion.LookRotation(dir, Vector3.up);
            float hw = Door * 0.5f + Thick * 0.5f;
            Prim.Cube("Floor", t, new Vector3(0, -0.1f, 0), new Vector3(Door + Thick * 2, 0.2f, len + 0.1f), b.Floor * 0.9f);
            DungeonArchitecture.Vault(t,Door+Thick*2,len+.1f,height,b.Level);
            DungeonArchitecture.Arch(t,Vector3.zero,Door,b.Level);
            Prim.Cube("WallL", t, new Vector3(-hw, height * 0.5f, 0), new Vector3(Thick, height, len + 0.1f), b.Wall);
            Prim.Cube("WallR", t, new Vector3(hw, height * 0.5f, 0), new Vector3(Thick, height, len + 0.1f), b.Wall);
#else
            throw new System.InvalidOperationException("Fortress passage source generation is editor-only");
#endif
        }
    }

#if UNITY_EDITOR
    internal sealed class FortressPhysicalCatalogueBuildCheck : UnityEditor.Build.IPreprocessBuildWithReport
    {
        public int callbackOrder => -80;
        const string RuntimePath="Assets/_Project/Configs/Original/RuntimeAssets.asset";
        public void OnPreprocessBuild(UnityEditor.Build.Reporting.BuildReport report) => Validate();
        [UnityEditor.MenuItem("Tools/Podz/Fortress/Validate physical catalogue")]
        internal static void Validate()
        {
            FloorGenerator.ValidateFixedFortressCatalogue(UnityEditor.AssetDatabase.LoadAssetAtPath<SavedDungeonAssets>(RuntimePath));
            Debug.Log("[Fortress physical] fixed catalogue complete: 7 shell keys, 3 passage lengths, 8 decor slots; no runtime generation fallback");
        }
    }
#endif
}
