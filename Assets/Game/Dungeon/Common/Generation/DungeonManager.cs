using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Podz
{
    /// <summary>Визуальный стиль этажа: в greybox биомы различаются только светом, цветом и туманом.</summary>
    public struct Biome
    {
        public string Name;
        public Color Floor, Wall, Light, Accent;
        public float LightIntensity;
        public int Level;              // 1..3, 4 — логово
        public LightPreset Preset;
        public MonsterKind A, B;
    }

    /// <summary>
    /// Подземелье: строит этаж, спавнит монстров, ведёт свой список живых (чистится по событию MonsterDied),
    /// при выходе — DespawnAll, уничтожение этажа, Resources.UnloadUnusedAssets + GC.Collect и отчёт в Console.
    /// </summary>
    public class DungeonManager : MonoBehaviour
    {
        public static DungeonManager I;
        public static readonly Vector3 Origin = new Vector3(1000, 0, 0);

        public SavedMonsterPrefabs SavedMonsters { get; set; }
        public bool InDungeon { get; private set; }
        public int Level { get; private set; }
        public int LocalCount => _mine.Count;
        public event Action<bool> Returned;            // true — вернулся после смерти
        public Func<Vector3> TavernSpawn;              // задаёт GameFlow
        public float TavernYaw;

        Transform _root;
        FloorLayout _layout;
        Vector3 _arrival;
        MonsterSpawnPoint[] _authoredSpawns;
        readonly Dictionary<MonsterKind, SpawnFootprint> _footprints = new Dictionary<MonsterKind, SpawnFootprint>();
        readonly RaycastHit[] _placementRays = new RaycastHit[32];
        readonly Collider[] _placementOverlaps = new Collider[32];
        readonly List<SpawnAccess> _spawnAccess = new List<SpawnAccess>(3);

        // Shared spawn and approach keepouts; these do not add solid obstacles to the route.
        readonly struct SpawnAccess
        {
            readonly Vector3 _center;
            readonly Quaternion _toLocal;
            readonly Vector2 _half;

            public SpawnAccess(Vector3 center, Quaternion rotation, float halfWidth, float halfDepth)
            {
                _center = center;
                _toLocal = Quaternion.Inverse(rotation);
                _half = new Vector2(halfWidth, halfDepth);
            }

            public bool Contains(Vector3 point, float margin)
            {
                var p = _toLocal * (point - _center);
                return Mathf.Abs(p.x) < _half.x + margin && Mathf.Abs(p.z) < _half.y + margin;
            }
        }

        void RegisterStairAccess(TransitionDoor door, Transform landing)
        {
            // From 1.8 m outside the doorway, through the entire central approach,
            // beyond the top platform. The platform is 3.2 m wide and ends at local Z 1.9.
            var front = door.transform.position - door.transform.forward * 1.8f;
            var far = landing.TransformPoint(new Vector3(0f, 0f, 2.65f));
            var delta = far - front;
            delta.y = 0f;
            _spawnAccess.Add(new SpawnAccess((front + far) * .5f, door.transform.rotation,
                1.6f, delta.magnitude * .5f));
        }

        internal bool BlocksAccessSpawn(Vector3 point, float footprint)
        {
            foreach (var zone in _spawnAccess)
                if (zone.Contains(point, footprint)) return true;
            foreach (var portal in Portal.All)
            {
                if (portal == null || !portal.transform.IsChildOf(_root)) continue;
                float reach = portal.ActivationRadius + .45f + footprint;
                if (Horizontal(point - portal.transform.position).sqrMagnitude < reach * reach) return true;
            }
            // The authored boss exit exists as a marker before its portal is activated.
            if (Level == 4 && Arena != null && Arena.VictoryPortal != null)
            {
                float reach = 1.35f + footprint;
                if (Horizontal(point - Arena.VictoryPortal.position).sqrMagnitude < reach * reach) return true;
            }
            return false;
        }
        readonly List<Monster> _mine = new List<Monster>();
        // ---- пункт 4: в каждой комнате ≥ 3 монстров, недостающие появляются через 10–15 с из дальнего угла ----
        public const int PerRoom = 3;            // сколько монстров держим в каждой комнате (кроме стартовой)
        public const int FloorLimit = 45;        // всего созданных монстров за одну вылазку на этаж (21 сразу + до 24 новых)
        public const float RefillMin = 10f, RefillMax = 15f;
        readonly Dictionary<Monster, int> _roomOf = new Dictionary<Monster, int>();
        readonly Dictionary<int, float> _refillDue = new Dictionary<int, float>();
        float _nextRefillCheck;
        bool _refillOff;
        public int CreatedThisVisit { get; private set; }
        public int Refills { get; private set; }
        public Monster LastRefill { get; private set; }
        public int LastRefillRoom { get; private set; } = -1;
        /// <summary>Автотест: включить/выключить пополнение комнат (DebugClearMonsters выключает его до следующего входа).</summary>
        public bool RefillEnabled { get => !_refillOff; set { _refillOff = !value; _refillDue.Clear(); } }
        public int AliveInRoom(int ri) { int n = 0; foreach (var kv in _roomOf) if (kv.Value == ri && kv.Key != null && !kv.Key.Dead) n++; return n; }
        /// <summary>Через сколько секунд в комнате появится новый монстр (−1 — не ждём).</summary>
        public float RefillIn(int ri) => _refillDue.TryGetValue(ri, out var t) ? t - DTime.Now : -1f;
        public int RoomOf(Monster m) => m != null && _roomOf.TryGetValue(m, out var r) ? r : -1;
        public int TrackedCount => _roomOf.Count;
        /// <summary>Автотест: сделать вид, что за вылазку уже создано n монстров (проверка лимита этажа).</summary>
        public void DebugSetCreated(int n) => CreatedThisVisit = n;
        readonly List<string> _roomNames = new List<string>();
        readonly List<int> _roomTypes = new List<int>();
        public FloorLayout Layout => _layout;
        public Transform WorldRoot => _root;
        public Transform Root => _root;
        public IReadOnlyList<string> RoomNames => _roomNames;
        public IReadOnlyList<int> RoomTypeList => _roomTypes;

        /// <summary>Название комнаты, в которой точка (или «Коридор»).</summary>
        public string RoomNameAt(Vector3 p)
        {
            if (!InDungeon) return "Таверна";
            if (_layout == null) return FloorDisplayName(4);
            int i = RoomIndexAt(p);
            return i >= 0 && i < _roomNames.Count ? _roomNames[i] : "Коридор";
        }

        public int RoomIndexAt(Vector3 p)
        {
            if (_layout == null) return -1;
            for (int i = 0; i < _layout.Rooms.Count; i++)
            {
                var r = _layout.Rooms[i];
                if (p.x >= r.min.x && p.x <= r.max.x && p.z >= r.min.z && p.z <= r.max.z) return i;
            }
            return -1;
        }

        public Vector3 RoomCenter(int i) { var r = _layout.Rooms[i]; return new Vector3(r.center.x, Origin.y, r.center.z); }
        public int RoomOfType(int type) { for (int i = 0; i < _roomTypes.Count; i++) if (_roomTypes[i] == type) return i; return -1; }
        public Bounds RoomFlatBounds(int i) { var r = _layout.Rooms[i]; var b = new Bounds(new Vector3(r.center.x, Origin.y, r.center.z), new Vector3(r.size.x, 0.01f, r.size.z)); b.min = new Vector3(b.min.x, Origin.y, b.min.z); return b; }

        /// <summary>Автотест/отладка: создать монстра в точке.</summary>
        public Monster DebugSpawn(MonsterKind kind, Vector3 pos, float yaw, Bounds? room = null)
        {
            var rb = room ?? new Bounds(pos, new Vector3(7f, 0.01f, 7f));
            return Spawn(kind, pos, rb, yaw);
        }

        /// <summary>Автотест: убрать всех монстров (через Die → кеш чистится).</summary>
        public void DebugClearMonsters()
        {
            var tmp = new List<Monster>(_mine);
            foreach (var m in tmp) if (m != null) m.Die(DeathReason.Despawned);
            RefillEnabled = false; // автотест расставляет своих монстров — комнаты не пополняем до следующего входа
        }
        bool _subscribed;

        // Названия только для отображения. Номер этажа и сохранения не меняются.
        public static string FloorDisplayName(int level)
        {
            switch (level)
            {
                case 1: return "Верхние пещеры";
                case 2: return "Древние руины";
                case 3: return "Заброшенная крепость";
                case 4: return "Логово красного дракона";
                default: return "Таверна";
            }
        }

        public static Biome GetBiome(int level)
        {
            switch (level)
            {
                case 1: return new Biome { Name = "−1 Верхние пещеры", Floor = new Color(0.22f, 0.3f, 0.32f), Wall = new Color(0.25f, 0.38f, 0.4f), Light = new Color(0.3f, 0.9f, 1f), Accent = new Color(0.2f, 1f, 0.9f), LightIntensity = 1.6f, A = MonsterKind.Slime, B = MonsterKind.Mushroom,
                    Level = 1, // исправление 5: светлее, туман бирюзовый
                    Preset = new LightPreset { Ambient = new Color(0.33f, 0.39f, 0.39f), Fog = new Color(0.15f, 0.27f, 0.29f), Background = new Color(0.06f, 0.18f, 0.21f), FogStart = 9, FogEnd = 34 } };
                case 2: return new Biome { Name = "−2 Заросшие руины", Floor = new Color(.31f,.245f,.15f), Wall = new Color(.63f,.59f,.46f), Light = new Color(.92f,.78f,.41f), Accent = new Color(.76f,.62f,.29f), LightIntensity = 1.5f, A = MonsterKind.Mandrake, B = MonsterKind.Basilisk,
                    Level = 2, // туман травянисто-зелёный
                    Preset = new LightPreset { Ambient = new Color(.40f,.38f,.29f), Fog = new Color(.24f,.28f,.15f), Background = new Color(.14f,.16f,.09f), FogStart = 12, FogEnd = 45 } };
                case 3: return new Biome { Name = "−3 Крепость", Floor = new Color(0.28f, 0.26f, 0.25f), Wall = new Color(0.4f, 0.37f, 0.35f), Light = new Color(1f, 0.55f, 0.2f), Accent = new Color(1f, 0.45f, 0.1f), LightIntensity = 1.8f, A = MonsterKind.Armor, B = MonsterKind.Mimic,
                    Level = 3, // туман янтарный (факелы)
                    Preset = new LightPreset { Ambient = new Color(0.40f, 0.31f, 0.22f), Fog = new Color(0.28f, 0.17f, 0.08f), Background = new Color(0.16f, 0.09f, 0.04f), FogStart = 9, FogEnd = 32 } };
                default: return new Biome { Name = "Погребённое королевство", Floor = new Color(0.2f, 0.1f, 0.08f), Wall = new Color(0.3f, 0.14f, 0.1f), Light = new Color(1f, 0.25f, 0.1f), Accent = new Color(1f, 0.3f, 0f), LightIntensity = 2.2f, A = MonsterKind.Dragon, B = MonsterKind.Dragon,
                    Level = 4, // нейтральный дальний туман: силуэт дракона читается
                    Preset = new LightPreset { Ambient = new Color(.39f, .38f, .34f), Fog = new Color(.23f, .23f, .21f), Background = new Color(.12f, .12f, .105f), FogStart = 28, FogEnd = 65 } };
            }
        }

        /// <summary>Какой инструмент нужен, чтобы спуститься на уровень.</summary>
        public static ToolType? Requirement(int level)
        {
            switch (level) { case 2: return ToolType.Cleaver; case 3: return ToolType.Hammer; case 4: return ToolType.Shield; default: return null; }
        }

        public static bool CanEnter(int level, bool hint)
        {
            if (level < 1 || level > 4) return false;
            var req = Requirement(level);
            if (req == null || (PlayerRig.I != null && PlayerRig.I.Has(req.Value))) return true;
            if (hint) Hints.Show($"Нужен {Tools.Name(req.Value)}. Купи в лавке.", HintPri.Error);
            return false;
        }

        void Awake()
        {
            I = this;
            gameObject.AddComponent<DragonAdventure>();
            GameEvents.PlayerDied += OnPlayerDied;
        }

        void OnDestroy()
        {
            GameEvents.PlayerDied -= OnPlayerDied;
            Unsubscribe();
            if (I == this) I = null;
        }

        void Subscribe() { if (!_subscribed) { GameEvents.MonsterDied += OnMonsterDied; _subscribed = true; } }
        void Unsubscribe() { if (_subscribed) { GameEvents.MonsterDied -= OnMonsterDied; _subscribed = false; } }

        void OnMonsterDied(Monster m, DeathReason r)
        {
            _mine.Remove(m); _roomOf.Remove(m);
        }
        /// <summary>Пункт 5: сколько эликсиров разложено на этаже при входе; сколько выпало из монстров; автотест — выпадение всегда.</summary>
        public int ElixirsOnFloor { get; private set; }
        public int ElixirDrops { get; private set; }
        public bool ForceElixirDrop;

        // ======================= вход =======================
        public void Enter(int level)
        {
            if (PlayerRig.I.Health.IsDead || !CanEnter(level, true) || Fader.I.Busy) return;
            // The help panel is anchored in the old room; do not carry its
            // invisible pause across a successful floor transition.
            HuntIntro.ForceClose();
            Fader.I.Run(() =>
            {
                // Lethal damage during the fade wins over the pending move.
                // Keep the current floor and its death/retry panel intact.
                if (PlayerRig.I.Health.IsDead) return;
                if (InDungeon) Teardown();
                Build(level);
            });
        }

        void Build(int level)
        {
            Level = level;
            DragonAdventure.I?.Visit(level);
            _refillOff = false; _refillDue.Clear(); _roomOf.Clear(); _nextRefillCheck = 0f;
            _spawnAccess.Clear();
            _authoredSpawns = null;
            ElixirDrops = 0;
            ElixirsOnFloor = 0;
            InDungeon = true;
            var b = GetBiome(level);
            _root = new GameObject($"Dungeon_L{level}").transform;
            _root.position = Origin;
            WorldLighting.Apply(b.Preset);
            Subscribe();
            Vector3 startPos;
            if (level >= 4) startPos = BuildLair(b);
            else startPos = BuildFloor(level, b);
            if (level == 1 || level == 2) DungeonScenicVista.Install(_root, _layout, level);
            if (level == 3) FortressVista.Install(_root, _layout);
            DungeonAtmosphereOverlay.Install(_root, _layout, level, Arena);
            RHEnvironment.Install(_root, _layout, level, startPos);
            if(level==1) TryMountCaveFallingStone();
            BackpackView.ClosePanel();
            PlayerRig.I.Teleport(startPos, 0f);
            PlayerRig.I.Health.ClearVisuals();
            PlayerRig.I.Health.ProtectEntry(3f);
            CreatedThisVisit = _mine.Count; Refills = 0; LastRefill = null; LastRefillRoom = -1;
            Hints.Show(FloorDisplayName(level), HintPri.Window, 4f);
            GameFlow.I?.SaveNow();
            Debug.Log($"[Dungeon] вход на {b.Name}: монстров {_mine.Count}, в реестре {MonsterRegistry.AliveCount}");
        }

        // Только обычные порталы этажей. Предмет в руке ещё не зачислен в рюкзак.
        void UseFloorPortal(int next)
        {
            var rig = PlayerRig.I;
            if ((rig?.Left?.Held is DungeonLoot left && left != null && left.Amount > 0) ||
                (rig?.Right?.Held is DungeonLoot right && right != null && right.Amount > 0))
            {
                Hints.Show("Убери добычу в рюкзак или отпусти. Войди в портал снова.", HintPri.Danger, 5f);
                return;
            }
            if (next == 0) Exit(false);
            else Enter(next);
        }

        Vector3 BuildFloor(int level, Biome b)
        {
            if (level == 1) return BuildUpperCaves(b);
            if (level == 2) return BuildOvergrownRuins(b);
            _layout = FloorGenerator.Build(_root, Origin, b);
            var startRoom = _layout.Rooms[_layout.Start];
            var floorC = new Vector3(startRoom.center.x, Origin.y, startRoom.center.z);
            _arrival = floorC + Vector3.back;
            Portal.Create(_root, floorC + new Vector3(0, 0, -2.5f), "В таверну", new Color(1f, 0.8f, 0.4f), () => UseFloorPortal(0), readingRotation: Quaternion.Euler(0,180,0));
            var stairsRoom = _layout.Rooms[_layout.Stairs];
            var stairsC = new Vector3(stairsRoom.center.x, Origin.y, stairsRoom.center.z);
            int next = level + 1;
            var door=TransitionDoor.Create(_root,_layout.TransitionEntrance,next,b);
            door.transform.rotation=Quaternion.LookRotation(_layout.TransitionForward);
            // The farthest room of the generated tree is a leaf. Its wall opposite the
            // incoming corridor is closed; the platform ends at local z=1.9.
            float wallHalf = Mathf.Abs(_layout.TransitionForward.x) * stairsRoom.extents.x + Mathf.Abs(_layout.TransitionForward.z) * stairsRoom.extents.z;
            var landing = DungeonStairVisuals.CreateLanding(_root, stairsC + _layout.TransitionForward * (wallHalf - 1.9f), door.transform.rotation, 3);
            RegisterStairAccess(door, landing);
            Portal.Create(_root,landing.TransformPoint(new Vector3(0,.6f,.95f)),next==4?"В логово":"На −"+next,new Color(.48f,.6f,.85f),()=>UseFloorPortal(next),()=>CanEnter(next,true),readingRotation:landing.rotation);


            // типы комнат (8 на этаж), таблички, декор и ловушки по биому
            _roomNames.Clear(); _roomTypes.Clear();
            int order = 0;
            for (int i = 0; i < _layout.Rooms.Count; i++)
            {
                var r = _layout.Rooms[i];
                var c = new Vector3(r.center.x, Origin.y, r.center.z);
                int type = RoomTypes.Assign(i, _layout.Start, _layout.Stairs, order);
                if (i != _layout.Start && i != _layout.Stairs) order++;
                _roomTypes.Add(type);
                _roomNames.Add(RoomTypes.Names[level][type]);
                RoomDecor.Build(_root, level, type, c, b, r.size);
                Decorate(level, b, c, i == _layout.Start, i == _layout.Stairs, type, r);
            }


            // монстры (пункт 4): в каждой комнате, кроме стартовой, по 3; виды 60/40 между двумя монстрами этажа (+ «любимый» вид комнаты)
            for (int ri = 0; ri < _layout.Rooms.Count; ri++)
            {
                if (ri == _layout.Start) continue;
                for (int k = 0; k < PerRoom; k++) SpawnInRoom(b, ri, false);
            }
            DungeonArchitecture.SurfaceAll(_root,level);
            return _arrival;
        }

        // Только −2: отдельная городская архитектура. Механики портала/двери/монстров прежние.
        Vector3 BuildOvergrownRuins(Biome b)
        {
            _layout=FloorGenerator.Build(_root,Origin,b);
            _roomNames.Clear();_roomTypes.Clear();_roomNames.AddRange(OvergrownRuins.Names);_roomTypes.AddRange(OvergrownRuins.Types);
            var start=RoomCenter(0);_arrival=start+Vector3.back*.8f;var back=start+Vector3.back*2.8f;OvergrownRuins.Reserve(back);
            Portal.Create(_root,back,"В таверну",new Color(.65f,.53f,.32f),()=>UseFloorPortal(0),readingRotation:Quaternion.Euler(0,180,0));
            var door=TransitionDoor.Create(_root,_layout.TransitionEntrance,3,b);door.transform.rotation=Quaternion.LookRotation(_layout.TransitionForward);
            if (!door.UsesSavedAsset) foreach(var n in new[]{"ArchL","ArchR","ArchTop"}){var r=door.transform.Find(n).GetComponent<Renderer>();r.sharedMaterial=OvergrownRuins.Stone;r.SetPropertyBlock(null);}
            var landingPosition = RoomCenter(7) + _layout.TransitionForward * (_layout.Rooms[7].extents.z - 1.9f);
            var landing = DungeonStairVisuals.CreateLanding(_root, landingPosition, door.transform.rotation, 2);
            RegisterStairAccess(door, landing);
            var down=landing.TransformPoint(new Vector3(0,.6f,.95f));OvergrownRuins.Reserve(down);
            Portal.Create(_root,down,"На −3",new Color(.61f,.47f,.26f),()=>UseFloorPortal(3),()=>CanEnter(3,true),readingRotation:landing.rotation);
            var wellPos=RoomCenter(6)+new Vector3(0,0,-1.8f);OvergrownRuins.Reserve(wellPos);
            HealPickup.Create(_root,wellPos,25,HealKind.Well,2);
            var vines=Hazard.Create(_root,RoomCenter(1)+new Vector3(-2.7f,0,2.0f),"лозы",new Color(.38f,.47f,.19f),1,Dmg.TrapVines,Status.Slowed);vines.RuinsVisual(0);
            var collapsePos = RoomCenter(5) + new Vector3(2.3f,0,-1.9f);
            RuinsCollapseTrap.Create(_root, collapsePos, RoomCenter(5));
            var platePos=RoomCenter(2)+new Vector3(-6.4f,0,-1.8f);var darts=Hazard.Create(_root,platePos,"дротики",new Color(.62f,.51f,.30f),.8f,Dmg.TrapDarts);darts.RuinsVisual(0);
            if (!darts.UsesSavedVisual) OvergrownRuins.DartWallVisual(_root,RoomCenter(2)+new Vector3(-7.87f,0,-1.8f));
            Physics.SyncTransforms();for(int ri=1;ri<8;ri++)for(int k=0;k<PerRoom;k++)SpawnInRoom(b,ri,false);
            return _arrival;
        }

        // Только −1: штатные портал, дверь, лечение, ловушки и спавн; без старого greybox-декора.
        Vector3 BuildUpperCaves(Biome b)
        {
            _layout = FloorGenerator.Build(_root, Origin, b);
            _roomNames.Clear(); _roomTypes.Clear();
            _roomNames.AddRange(UpperCaves.Names); _roomTypes.AddRange(UpperCaves.Types);
            var start = RoomCenter(0);
            _arrival = start + Vector3.back * .8f;
            var back = start + new Vector3(0,0,-2.6f);
            UpperCaves.Reserve(back);
            Portal.Create(_root,back,"В таверну",new Color(.65f,.53f,.32f),()=>UseFloorPortal(0),readingRotation:Quaternion.Euler(0,180,0));
            var door = TransitionDoor.Create(_root,_layout.TransitionEntrance,2,b);
            door.transform.rotation = Quaternion.LookRotation(_layout.TransitionForward);
            if (!door.UsesSavedAsset) foreach(var n in new[]{"ArchL","ArchR","ArchTop"}){var r=door.transform.Find(n).GetComponent<Renderer>();r.sharedMaterial=CavePrototype.Rock;r.SetPropertyBlock(null);}
            var landingPosition = RoomCenter(7) + _layout.TransitionForward * (_layout.Rooms[7].extents.z - 1.9f);
            var landing = DungeonStairVisuals.CreateLanding(_root, landingPosition, door.transform.rotation, 1);
            RegisterStairAccess(door, landing);
            var down=landing.TransformPoint(new Vector3(0,.6f,.95f)); UpperCaves.Reserve(down);
            Portal.Create(_root,down,"На −2",new Color(.35f,.47f,.58f),()=>UseFloorPortal(2),()=>CanEnter(2,true),readingRotation:landing.rotation);
            // Колодец — прежнее лечение, мох исключительно декоративный.
            var wellPos=RoomCenter(3)+new Vector3(0,0,-2.8f);UpperCaves.Reserve(wellPos);
            HealPickup.Create(_root,wellPos,25,HealKind.Well,1);
            foreach(var spec in new[]{new Vector3(1,-2.9f,.3f),new Vector3(1,2.8f,-1.6f),new Vector3(4,0,0)}){
                var puddle=Puddle.Create(_root,RoomCenter((int)spec.x)+new Vector3(spec.y,0,spec.z),spec.x==4?2.8f:1.15f,new Color(.18f,.34f,.36f));foreach(var r in puddle.GetComponentsInChildren<Renderer>())r.enabled=false;
            }
            var hp=RoomCenter(5)+new Vector3(0,0,1.8f);
            var trap=Hazard.Create(_root,hp,"сталактит",new Color(.48f,.62f,.65f),.9f,Dmg.TrapStalactite);
            if(Physics.Raycast(hp+Vector3.up,Vector3.up,out var roofHit,8,~0,QueryTriggerInteraction.Ignore))trap.UpperCaveStoneVisual(roofHit.point.y-hp.y);
            Hazard.Create(_root,RoomCenter(2)+new Vector3(-1.5f,0,2.4f),"споры",new Color(.5f,.58f,.3f),1,Dmg.TrapSpores,Status.Spores);
            Physics.SyncTransforms();
            for(int ri=1;ri<8;ri++)for(int k=0;k<PerRoom;k++)SpawnInRoom(b,ri,false);
            UpperCaveWaterAudio.Install(_root);
            return _arrival;
        }

        void Decorate(int level, Biome b, Vector3 c, bool start, bool stairs, int type, Bounds room)
        {
            Vector3 Rnd() => c + new Vector3(UnityEngine.Random.Range(-3f, 3f), 0, UnityEngine.Random.Range(-3f, 3f));
            // светящиеся акценты по углам — главный «биомный» сигнал
            for (int k = 0; k < (level == 3 ? 0 : 2); k++)
            {
                var corner = c + new Vector3(k == 0 ? -3.6f : 3.6f, 0, UnityEngine.Random.Range(-3.4f, 3.4f));
                var deco = Prim.Cube(level == 3 ? "Torch" : level == 2 ? "Moss" : "Crystal", _root, Vector3.zero,
                    level == 3 ? new Vector3(0.12f, 0.5f, 0.12f) : level == 2 ? new Vector3(0.5f, 0.15f, 0.5f) : new Vector3(0.25f, 0.8f, 0.25f), b.Accent, false);
                deco.transform.position = corner + Vector3.up * (level == 3 ? 1.8f : level == 2 ? 0.08f : 0.4f);
                if (level == 1) deco.transform.rotation = Quaternion.Euler(0, 0, UnityEngine.Random.Range(-20f, 20f));
                Prim.SetEmission(deco.GetComponent<Renderer>(), b.Accent * 1.5f);
                if (level == 3) deco.AddComponent<Flicker>().Init(Prim.PointLight(deco.transform, Vector3.up * 0.4f, b.Light, 5f, 1.2f));
            }
            // исправление 5: светящиеся грибы и кристаллы у стен (только эмиссия, без лишних источников света)
            if (level <= 2)
            {
                var capA = level == 1 ? new Color(0.3f, 1f, 0.95f) : new Color(0.85f, 1f, 0.3f);
                var capB = level == 1 ? new Color(0.75f, 0.45f, 1f) : new Color(1f, 0.5f, 0.75f);
                for (int k = 0; k < 3; k++)
                {
                    float side = k == 1 ? 1f : -1f;
                    var p = c + new Vector3(UnityEngine.Random.Range(-3f, 3f), 0, side * 3.5f);
                    if (k == 2) p = c + new Vector3(UnityEngine.Random.value < 0.5f ? -3.5f : 3.5f, 0, UnityEngine.Random.Range(-2.5f, 2.5f));
                    if (level == 1 && k == 2) GlowDecor.Crystals(_root, p, new Color(0.45f, 0.75f, 1f), 4);
                    else GlowDecor.Mushrooms(_root, p, k == 0 ? capA : capB, UnityEngine.Random.Range(3, 6));
                }
            }
            if (start) return;
            switch (level)
            {
                case 1:
                    if (type == 1 || type == 5) Puddle.Create(_root, Rnd(), 0.8f, new Color(0.3f, 0.8f, 0.9f, 0.7f));
                    if (type == 4) Hazard.Create(_root, Rnd(), "сталактит", new Color(0.6f, 0.8f, 1f), 0.9f, Dmg.TrapStalactite);
                    else if (type == 3) Hazard.Create(_root, Rnd(), "споры", new Color(1f, 0.9f, 0.3f), 1.0f, Dmg.TrapSpores, Status.Spores);
                    else if (UnityEngine.Random.value < 0.4f) Hazard.Create(_root, Rnd(), "кислотная капля", new Color(0.4f, 1f, 0.6f), 0.9f, Dmg.TrapAcid);
                    if (type == 2) HealPickup.Create(_root, c + new Vector3(0, 0, 1.5f), 25f, HealKind.Well); // пункт 11: вместо мха — колодец
                    break;
                case 2:
                    if (type == 3) Hazard.Create(_root, Rnd(), "камнепад", new Color(0.8f, 0.7f, 0.5f), 1.1f, Dmg.TrapRockfall);
                    else if (type == 1 || type == 5) Hazard.Create(_root, Rnd(), "лозы", new Color(0.3f, 0.9f, 0.3f), 1.0f, Dmg.TrapVines, Status.Slowed);
                    else if (UnityEngine.Random.value < 0.5f) Hazard.Create(_root, Rnd(), "споровый гриб", new Color(1f, 0.9f, 0.3f), 1.0f, Dmg.TrapSpores, Status.Spores);
                    if (type == 4) HealPickup.Create(_root, c + new Vector3(0, 0, 1.5f), 25f, HealKind.Well);
                    break;
                case 3:
                    if (type == 1 || type == 2) FakeArmor.Create(_root, Vector3.zero, 0).transform.position = c + new Vector3(UnityEngine.Random.Range(-3f, 3f), 0, 3.4f);
                    if (type == 4 || type == 5) Chest.Create(_root, Vector3.zero, 180f).transform.position = c + new Vector3(UnityEngine.Random.Range(-3f, 3f), 0, -3.3f);
                    if (type == 3) PlaceFortressTrap(room, Rnd(), "маятник", new Color(0.9f, 0.9f, 1f), 1.0f, Dmg.TrapPendulum);
                    else if (type == 2) PlaceFortressTrap(room, Rnd(), "дротики", new Color(1f, 0.3f, 0.2f), 0.9f, Dmg.TrapDarts);
                    else if (type == 1 || UnityEngine.Random.value < 0.4f) PlaceFortressTrap(room, Rnd(), "огненная решётка", new Color(1f, 0.4f, 0.1f), 0.9f, Dmg.TrapFireGrate);
                    if (type == 6) HealPickup.Create(_root, c + new Vector3(0, 0, 2.5f), 30f, HealKind.Well); // пункт 11: вместо свечи — колодец
                    break;
            }
            // пункт 11: случайного сухпайка больше нет — лечат только колодец и эликсир
        }

        // The open F1 cave deliberately has no visible overhead vault.
        // Room 5 has an authored west gallery (RHEnvironment.F1Architecture,
        // side 3, height 3.80 m). Inspect its mounted visual triangle mesh,
        // not the hidden original collision shell.
        void TryMountCaveFallingStone()
        {
            if(_layout==null||_layout.Rooms.Count!=8)return;
            Hazard trap=null;
            foreach(var item in Hazard.All)
                if(item!=null&&item.Name=="сталактит"&&item.transform.IsChildOf(_root)){trap=item;break;}
            if(trap==null)return;
            var architecture=_root.GetComponentInChildren<F1PreparedRoomArchitecture>();
            if(architecture==null||architecture.transform.childCount!=8||
                !architecture.transform.GetChild(5).TryGetComponent<MeshFilter>(out var f)||
                f.sharedMesh==null||!f.sharedMesh.isReadable||
                !f.TryGetComponent<MeshRenderer>(out var visual)||!visual.enabled)
            {
                Debug.LogWarning("[Dungeon] не подтверждена видимая опора сталактита: нет доступной геометрии галереи Пещеры сталактитов.");
                return;
            }
            var vertices=f.sharedMesh.vertices;var triangles=f.sharedMesh.triangles;
            var room=_layout.Rooms[5];
            var center=new Vector3(room.center.x,Origin.y,room.center.z);
            var outward=Vector3.left;
            Physics.SyncTransforms();
            foreach(float inset in new[]{1.38f,1.6f,1.9f})
                foreach(float along in new[]{.82f,1.52f,.12f,2.12f,-.58f,2.72f,-1.18f,3.12f})
                {
                    var p=center+outward*(room.extents.x-inset)+Vector3.forward*along;
                    if(!TrapGround(p,room,Quaternion.identity,new Vector2(.79f,.79f),.9f,out var grounded))continue;
                    foreach(float height in new[]{3.18f,3.03f,2.88f})
                    {
                        var rayOrigin=grounded+Vector3.up*height;
                        if(!VisibleWallDistance(f.transform,vertices,triangles,rayOrigin,outward,2.4f,out float distance)||
                            distance<.65f||distance>2.25f)continue;
                        // Ensure the rock's root meets a real patch of masonry,
                        // not a single isolated tip, rail or window edge.
                        if(!VisibleWallDistance(f.transform,vertices,triangles,rayOrigin+Vector3.forward*.18f,outward,2.4f,out float sideA)||
                            !VisibleWallDistance(f.transform,vertices,triangles,rayOrigin-Vector3.forward*.18f,outward,2.4f,out float sideB)||
                            !VisibleWallDistance(f.transform,vertices,triangles,rayOrigin+Vector3.up*.16f,outward,2.4f,out float upper)||
                            Mathf.Abs(sideA-distance)>.28f||Mathf.Abs(sideB-distance)>.28f||Mathf.Abs(upper-distance)>.28f)continue;
                        if(trap.ConfigureCaveMount(grounded,outward,distance,height-.16f))
                        {
                            Debug.Log("[Dungeon] сталактит прикреплён к видимой западной галерее, расстояние "+distance.ToString("F2")+" м.");
                            return;
                        }
                    }
                }
            Debug.LogWarning("[Dungeon] не подтверждена безопасная видимая опора сталактита; исходная точка сохранена для диагностики.");
        }

        // CPU ray/triangle intersection against just the one prepared F1
        // architecture mesh, with one vertex/index copy per floor entry.
        // Does not create a collider, a mesh, or touch the rendering settings.
        static bool VisibleWallDistance(Transform meshTransform,Vector3[] vertices,int[] indices,
            Vector3 origin,Vector3 direction,float maxDistance,out float nearest)
        {
            nearest=maxDistance;
            var ro=meshTransform.InverseTransformPoint(origin);
            var rd=meshTransform.InverseTransformVector(direction);
            bool found=false;
            for(int i=0;i+2<indices.Length;i+=3)
            {
                var a=vertices[indices[i]];var e1=vertices[indices[i+1]]-a;var e2=vertices[indices[i+2]]-a;
                var normal=Vector3.Cross(e1,e2);
                if(normal.sqrMagnitude<.00000001f)continue;
                if(Vector3.Dot(meshTransform.TransformDirection(normal.normalized),-direction)<.35f)continue;
                var pv=Vector3.Cross(rd,e2);
                var det=Vector3.Dot(e1,pv);
                if(Mathf.Abs(det)<.000001f)continue;
                float inv=1f/det;
                var offset=ro-a;
                float u=Vector3.Dot(offset,pv)*inv;
                if(u<0f||u>1f)continue;
                var q=Vector3.Cross(offset,e1);
                float v=Vector3.Dot(rd,q)*inv;
                if(v<0f||u+v>1f)continue;
                float t=Vector3.Dot(e2,q)*inv;
                if(t<=.02f||t>=nearest)continue;
                nearest=t;found=true;
            }
            return found;
        }

        // The layout and room type rolls stay untouched. Only the decoration
        // site is checked; retries are deterministic and draw no random values.
        void PlaceFortressTrap(Bounds room, Vector3 preferred, string name, Color color, float radius, float damage)
        {
            Physics.SyncTransforms();
            bool pendulum=name=="маятник", dart=name=="дротики", wallMounted=pendulum||dart;
            Vector2 half=pendulum?new Vector2(2.25f,.48f):new Vector2(radius,.82f);
            float reach=pendulum?1.2f:radius;
            var candidates=new List<(Vector3 point,Quaternion yaw,Vector3 outward,float score)>();
            var center=new Vector3(room.center.x,Origin.y,room.center.z);
            if(wallMounted)
            {
                // Can use a masonry segment beside a door, but prefer an entire
                // solid wall. The ray below rejects the door opening itself.
                for(int side=0;side<4;side++)
                {
                    var outward=Quaternion.Euler(0,side*90f,0)*Vector3.forward;
                    var tangent=Vector3.Cross(Vector3.up,outward);
                    float normalHalf=Mathf.Abs(outward.x)*room.extents.x+Mathf.Abs(outward.z)*room.extents.z;
                    float tangentHalf=Mathf.Abs(tangent.x)*room.extents.x+Mathf.Abs(tangent.z)*room.extents.z;
                    float limit=tangentHalf-(pendulum?half.x+.14f:radius+.14f);
                    if(limit<0f) continue;
                    var wall=center+outward*normalHalf;
                    bool open=false;
                    foreach(var mouth in _layout.Mouths)
                        if((mouth.Center-wall).sqrMagnitude<.1f){open=true;break;}
                    var yaw=pendulum?Quaternion.LookRotation(outward):Quaternion.LookRotation(Vector3.Cross(outward,Vector3.up));
                    // Check multiple real inset distances and near corners; no
                    // retry can add a random draw or alter the chosen room.
                    foreach(float inset in pendulum?new[]{1.55f,1.95f,2.35f,2.65f}:new[]{1.47f,1.85f,2.2f})
                    {
                        for(int a=0;a<=10;a++)
                        {
                            float offset=Mathf.Lerp(-limit,limit,a/10f);
                            var p=wall-outward*inset+tangent*offset;
                            float score=(p-preferred).sqrMagnitude+(open?12f:0f)+inset*.05f;
                            candidates.Add((p,yaw,outward,score));
                        }
                    }
                }
            }
            else
            {
                candidates.Add((preferred,Quaternion.identity,Vector3.zero,-1f));
                for(float x=room.min.x+half.x+.14f;x<=room.max.x-half.x-.14f;x+=.65f)
                    for(float z=room.min.z+half.y+.14f;z<=room.max.z-half.y-.14f;z+=.65f)
                    {
                        var p=new Vector3(x,Origin.y,z);
                        candidates.Add((p,Quaternion.identity,Vector3.zero,(p-preferred).sqrMagnitude));
                    }
            }
            candidates.Sort((a,b)=>a.score.CompareTo(b.score));
            foreach(var site in candidates)
            {
                if(!TrapGround(site.point,room,site.yaw,half,reach,out var grounded))continue;
                float span=0f;
                if(wallMounted && !TrapWall(grounded,site.outward,pendulum?3.4f:1.2f,out span))continue;
                var trap=Hazard.Create(_root,grounded,name,color,radius,damage);
                if(wallMounted)trap.ConfigureFortressMount(site.yaw,span);
                return;
            }
            // A scene that genuinely has no legal site is reported, never
            // silently populated with an inaccessible trap inside a wall.
            Debug.LogWarning("[Dungeon] не найдено безопасное место для ловушки "+name+" в комнате "+room.center);
            // The original saved-prefab path drew three values: period, phase,
            // GlowRing phase. Preserve downstream monster RNG on rejection.
            float discardedPeriod=UnityEngine.Random.Range(4f,6f);
            _=UnityEngine.Random.Range(0f,discardedPeriod-1.2f);
            _=UnityEngine.Random.value;
        }

        bool TrapGround(Vector3 p,Bounds room,Quaternion rot,Vector2 half,float reach,out Vector3 grounded)
        {
            grounded=p;
            if(BlocksAccessSpawn(p,reach)||Horizontal(p-_arrival).sqrMagnitude<(reach+1.25f)*(reach+1.25f)||
                !TryPlacementGround(p,out float y))return false;
            grounded.y=y;
            var rx=rot*Vector3.right;var rz=rot*Vector3.forward;
            float ex=Mathf.Abs(rx.x)*half.x+Mathf.Abs(rz.x)*half.y;
            float ez=Mathf.Abs(rx.z)*half.x+Mathf.Abs(rz.z)*half.y;
            if(p.x-ex<room.min.x+.10f||p.x+ex>room.max.x-.10f||
                p.z-ez<room.min.z+.10f||p.z+ez>room.max.z-.10f)return false;
            foreach(var mouth in _layout.Mouths)
            {
                var d=p-mouth.Center;d.y=0;
                if(Mathf.Abs(Vector3.Dot(d,mouth.Outward))<reach+1.2f &&
                    Mathf.Abs(Vector3.Dot(d,Vector3.Cross(Vector3.up,mouth.Outward)))<reach+1.2f)return false;
            }
            foreach(var dir in new[]{rx,-rx,rz,-rz})
                if(!TryPlacementGround(grounded+dir*.4f,out float sy)||Mathf.Abs(sy-y)>.08f)return false;
            // Bottom stays .12 m above floor to avoid classifying the actual
            // playable surface as an obstruction. The complete pendulum sweep
            // envelope is checked, not just the centre point.
            var box=new Vector3(half.x,1.65f,half.y);
            int n=Physics.OverlapBoxNonAlloc(grounded+Vector3.up*1.77f,box,_placementOverlaps,rot,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(n>=_placementOverlaps.Length)return false;
            for(int i=0;i<n;i++)
                if(_placementOverlaps[i]!=null&&_placementOverlaps[i].transform.IsChildOf(_root))return false;
            return true;
        }

        bool TrapWall(Vector3 p,Vector3 outward,float height,out float distance)
        {
            // Select the nearest physical hit rather than first unordered
            // RaycastNonAlloc entry. It must be a masonry wall, not a prop.
            distance=0f;float nearest=float.PositiveInfinity;RaycastHit hit=default;
            int n=Physics.RaycastNonAlloc(p+Vector3.up*height,outward,_placementRays,2.95f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(n>=_placementRays.Length)return false;
            for(int i=0;i<n;i++)
                if(_placementRays[i].collider!=null && _placementRays[i].distance<nearest)
                {nearest=_placementRays[i].distance;hit=_placementRays[i];}
            if(hit.collider==null||!hit.collider.transform.IsChildOf(_root)||
                !hit.collider.name.StartsWith("Wall",StringComparison.Ordinal)||
                Vector3.Dot(hit.normal,-outward)<.65f||nearest<.95f||nearest>2.9f)return false;
            distance=nearest;return true;
        }

        public DragonArenaLayout Arena { get; private set; }

        Vector3 BuildLair(Biome b)
        {
            _layout = null;
            var c = Origin;
            if (!SavedDungeonAssets.TryBuildLair(_root)) DragonLair.Build(_root);
            Arena = _root.GetComponentInChildren<DragonArenaLayout>();
            HealPickup.Create(_root, c + new Vector3(-13, 0, -13), 30f, HealKind.Well);
            _arrival = Arena != null && Arena.Entrance != null ? Arena.Entrance.position : c + new Vector3(0, 0, -14);
            SpawnExpeditionElixir(0, c + new Vector3(-13, 0, -7));
            SpawnExpeditionElixir(1, c + new Vector3(13, 0, -7));
            SpawnExpeditionElixir(2, c + new Vector3(0, 0, 7));
            // Return portal is created by OnDragonDefeated, not available before victory.
            var room = Arena != null ? Arena.Room : new Bounds(c + Vector3.up * 6, new Vector3(DragonLair.InteriorSize, 12, DragonLair.InteriorSize));
            Spawn(MonsterKind.Dragon, Arena != null ? Arena.GroundAt(0) : c + DragonLair.GroundPoints[0], room, 180);
            Physics.SyncTransforms();
            return _arrival;
        }

        // ======================= спавн =======================
        Monster CreateMonster(MonsterKind kind, Vector3 pos, float yaw)
        {
            var rotation = Quaternion.Euler(0, yaw, 0);
            var prefab = SavedMonsters?.Get(kind);
            if (prefab != null)
                return Instantiate(prefab, pos, rotation, _root);

            var go = new GameObject(kind.ToString());
            go.transform.SetParent(_root, false);
            go.transform.SetPositionAndRotation(pos, rotation);
            switch (kind)
            {
                case MonsterKind.Slime: return go.AddComponent<Slime>();
                case MonsterKind.Mushroom: return go.AddComponent<Mushroom>();
                case MonsterKind.Mandrake: return go.AddComponent<Mandrake>();
                case MonsterKind.Basilisk: return go.AddComponent<Basilisk>();
                case MonsterKind.Armor: return go.AddComponent<LivingArmor>();
                case MonsterKind.Mimic: return go.AddComponent<Mimic>();
                default: return go.AddComponent<Dragon>();
            }
        }

        Monster Spawn(MonsterKind kind, Vector3 pos, Bounds room, float yaw)
        {
            var m = CreateMonster(kind, pos, yaw);
            m.Init(kind, this, room);
            _mine.Add(m);
            if (_layout != null) _roomOf[m] = RoomIndexAt(pos);
            CreatedThisVisit++;
            return m;
        }

        /// <summary>Отладка (F6): монстр этажа в 3 м перед игроком — проверить «убил → кеш очищен».</summary>
        public void DebugSpawnInFront()
        {
            if (!InDungeon || PlayerRig.I == null) { Hints.Show("F6 работает только в подземелье", HintPri.Error); return; }
            var b = GetBiome(Level);
            var f = PlayerRig.I.HeadForward; f.y = 0; f.Normalize();
            var pos = PlayerRig.I.Feet + f * 3f;
            var room = new Bounds(pos, new Vector3(6f, 0.01f, 6f));
            room.min = new Vector3(room.min.x, Origin.y, room.min.z);
            var kind = Level >= 4 ? MonsterKind.Dragon : (UnityEngine.Random.value < 0.5f ? b.A : b.B);
            if (kind == MonsterKind.Dragon) { Hints.Show("В логове дракон уже есть", HintPri.Error); return; }
            pos.y = Origin.y;
            if (!TryPlaceMonster(pos, kind, out pos))
            {
                Hints.Show("Отладка: перед игроком нет свободного места", HintPri.Error);
                return;
            }
            room.min = new Vector3(room.min.x, pos.y, room.min.z);
            var m = Spawn(kind, pos, room, Quaternion.LookRotation(-f).eulerAngles.y);
            Hints.Show($"Отладка: создан {m.name}. Реестр: {MonsterRegistry.AliveCount}", HintPri.Action);
        }

        MonsterKind PickKind(Biome b, int ri)
        {
            var kind = UnityEngine.Random.value < 0.6f ? b.A : b.B;
            var fav = ri < _roomTypes.Count ? RoomTypes.Favorite(Level, _roomTypes[ri]) : null;
            if (fav.HasValue && UnityEngine.Random.value < 0.75f) kind = fav.Value;
            return kind;
        }

        struct SpawnFootprint
        {
            public float Radius, Top;
        }

        SpawnFootprint Footprint(MonsterKind kind)
        {
            if (_footprints.TryGetValue(kind, out var cached)) return cached;
            var f = kind switch
            {
                MonsterKind.Slime => new SpawnFootprint { Radius = .33f, Top = .50f },
                MonsterKind.Mushroom => new SpawnFootprint { Radius = .43f, Top = .72f },
                MonsterKind.Mandrake => new SpawnFootprint { Radius = .40f, Top = .72f },
                MonsterKind.Basilisk => new SpawnFootprint { Radius = .66f, Top = 1.9f },
                MonsterKind.Armor => new SpawnFootprint { Radius = .66f, Top = 2.0f },
                _ => new SpawnFootprint { Radius = .52f, Top = .88f },
            };
            var prefab = SavedMonsters?.Get(kind);
            if (prefab != null)
            {
                foreach (var col in prefab.GetComponentsInChildren<Collider>(true))
                {
                    Bounds bounds;
                    if (col is BoxCollider box) bounds = new Bounds(box.center, box.size);
                    else if (col is SphereCollider sphere) bounds = new Bounds(sphere.center, Vector3.one * (sphere.radius * 2f));
                    else if (col is CapsuleCollider cap)
                    {
                        var dimensions = Vector3.one * (cap.radius * 2f);
                        dimensions[cap.direction] = Mathf.Max(cap.height, cap.radius * 2f);
                        bounds = new Bounds(cap.center, dimensions);
                    }
                    else if (col is MeshCollider mesh && mesh.sharedMesh != null) bounds = mesh.sharedMesh.bounds;
                    else continue;

                    var matrix = prefab.transform.worldToLocalMatrix * col.transform.localToWorldMatrix;
                    for (int i = 0; i < 8; i++)
                    {
                        var v = matrix.MultiplyPoint3x4(new Vector3(
                            (i & 1) == 0 ? bounds.min.x : bounds.max.x,
                            (i & 2) == 0 ? bounds.min.y : bounds.max.y,
                            (i & 4) == 0 ? bounds.min.z : bounds.max.z));
                        f.Radius = Mathf.Max(f.Radius, new Vector2(v.x, v.z).magnitude);
                        f.Top = Mathf.Max(f.Top, v.y);
                    }
                }
            }
            f.Radius += .025f;
            _footprints.Add(kind, f);
            return f;
        }

        static Vector2 Horizontal(Vector3 v) => new Vector2(v.x, v.z);

        // Only a queued enemy in an ordinary room mouth yields. An attacking or
        // unopposed enemy can still pass through the corridor under its usual AI.
        internal bool TryDoorwayYield(Vector3 from, Vector3 playerFeet, int id, out Vector3 direction)
        {
            direction = default;
            if (!InDungeon || _layout == null || Level >= 4) return false;
            float nearest = float.PositiveInfinity;
            foreach (var mouth in _layout.Mouths)
            {
                var toPlayer = playerFeet - mouth.Center;
                toPlayer.y = 0f;
                if (toPlayer.sqrMagnitude > 3.2f * 3.2f) continue;

                var at = from - mouth.Center;
                float along = Vector3.Dot(at, mouth.Outward);
                var right = Vector3.Cross(Vector3.up, mouth.Outward);
                float side = Vector3.Dot(at, right);
                if (along < -1.2f || along > .55f || Mathf.Abs(side) > 1.1f) continue;
                if (at.sqrMagnitude >= nearest) continue;

                // Move back into the actual room, off the centre line. Keep the
                // same side when already offset, so enemies don't sway between sides.
                float playerSide = Vector3.Dot(toPlayer, right);
                float sign = Mathf.Abs(side) > .25f ? Mathf.Sign(side) :
                    Mathf.Abs(playerSide) > .25f ? -Mathf.Sign(playerSide) : (id % 2 == 0 ? 1f : -1f);
                var recess = mouth.Center - mouth.Outward * 1.75f + right * (sign * 1.35f);
                direction = recess - from;
                nearest = at.sqrMagnitude;
            }
            return nearest < float.PositiveInfinity;
        }

        internal bool BlocksPortalStep(MonsterKind kind, Vector3 from, Vector3 to)
        {
            if (!InDungeon || Level < 1 || Level > 3 || _root == null || kind == MonsterKind.Dragon) return false;
            float radius = Footprint(kind).Radius;
            // Keep the complete transition approach clear after spawn, including
            // the door and stair landing outside the circular portal trigger.
            foreach (var zone in _spawnAccess)
                if (zone.Contains(to, radius) && !zone.Contains(from, radius)) return true;
            foreach (var portal in Portal.All)
            {
                if (portal == null || !portal.transform.IsChildOf(_root)) continue;
                float reach = portal.ActivationRadius + .45f + radius;
                var origin = Horizontal(from - portal.transform.position);
                var end = Horizontal(to - portal.transform.position);
                float limit = reach * reach;
                if (origin.sqrMagnitude < limit)
                {
                    // A monster placed here by another interaction can leave the protected area.
                    if (end.sqrMagnitude <= origin.sqrMagnitude) return true;
                    continue;
                }
                var delta = end - origin;
                float t = Mathf.Clamp01(-Vector2.Dot(origin, delta) / Mathf.Max(delta.sqrMagnitude, .000001f));
                if ((origin + delta * t).sqrMagnitude < limit) return true;
            }
            return false;
        }

        bool TryPlacementGround(Vector3 point, out float y)
        {
            int n = Physics.RaycastNonAlloc(point + Vector3.up * .22f, Vector3.down, _placementRays,
                .45f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            y = float.NegativeInfinity;
            for (int i = 0; i < n; i++)
            {
                var hit = _placementRays[i];
                var t = hit.collider.transform;
                if (!t.IsChildOf(_root) || MonsterCache.TryGetMonster(hit.collider, out _) ||
                    hit.normal.y < .65f || Mathf.Abs(hit.point.y - point.y) > .14f) continue;
                y = Mathf.Max(y, hit.point.y);
            }
            return !float.IsNegativeInfinity(y);
        }

        bool TryPlaceMonster(Vector3 point, MonsterKind kind, out Vector3 grounded)
        {
            grounded = point;
            var f = Footprint(kind);
            if (BlocksAccessSpawn(point, f.Radius) ||
                Horizontal(point - _arrival).sqrMagnitude < (.85f + f.Radius) * (.85f + f.Radius) ||
                !TryPlacementGround(point, out float y)) return false;

            float support = f.Radius * .70f;
            if (!TryPlacementGround(point + Vector3.right * support, out _) ||
                !TryPlacementGround(point - Vector3.right * support, out _) ||
                !TryPlacementGround(point + Vector3.forward * support, out _) ||
                !TryPlacementGround(point - Vector3.forward * support, out _)) return false;

            foreach (var other in _mine)
            {
                if (other == null || other.Dead) continue;
                float spacing = f.Radius + Footprint(other.Kind).Radius;
                if (Level == 2) spacing = Mathf.Max(spacing, 1.2f);
                if (Horizontal(point - other.transform.position).sqrMagnitude < spacing * spacing) return false;
            }

            grounded.y = y;
            var half = new Vector3(f.Radius, (f.Top - .04f) * .5f, f.Radius);
            var center = grounded + Vector3.up * (half.y + .04f);
            int n = Physics.OverlapBoxNonAlloc(center, half, _placementOverlaps, Quaternion.identity,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = _placementOverlaps[i];
                if (c.transform.IsChildOf(_root) && !MonsterCache.TryGetMonster(c, out _)) return false;
            }
            return n < _placementOverlaps.Length;
        }

        const float ElixirFootprint = .42f;

        bool IsElixirSite(Vector3 point)
        {
            if (BlocksAccessSpawn(point, ElixirFootprint) ||
                Horizontal(point - _arrival).sqrMagnitude < 1.5f * 1.5f ||
                !TryPlacementGround(point, out _)) return false;
            foreach (var hazard in Hazard.All)
            {
                if (hazard == null || !hazard.transform.IsChildOf(_root)) continue;
                float reach = hazard.Radius + .4f;
                if (Horizontal(point - hazard.transform.position).sqrMagnitude < reach * reach) return false;
            }
            foreach (var other in ElixirPickup.All)
            {
                if (other == null || !other.transform.IsChildOf(_root)) continue;
                if (Horizontal(point - other.transform.position).sqrMagnitude < .90f * .90f) return false;
            }
            int n = Physics.OverlapSphereNonAlloc(point + Vector3.up * .58f, ElixirFootprint,
                _placementOverlaps, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (n == _placementOverlaps.Length) return false;
            for (int i = 0; i < n; i++)
                if (_placementOverlaps[i].transform.IsChildOf(_root) &&
                    !MonsterCache.TryGetMonster(_placementOverlaps[i], out _)) return false;
            return true;
        }

        bool ElixirInRoom(Vector3 at, Bounds bounds)
        {
            const float pad = .42f;
            return at.x >= bounds.min.x + pad && at.x <= bounds.max.x - pad &&
                at.z >= bounds.min.z + pad && at.z <= bounds.max.z - pad;
        }

        internal bool TryFindElixirSite(Vector3 preferred, out Vector3 placed)
        {
            // ElixirPickup.Create fixes its Y to the parent. Test that same floor height.
            preferred.y = _root.position.y;
            placed = preferred;
            if (IsElixirSite(preferred)) return true;
            var room = RoomIndexAt(preferred);
            if (_layout == null)
            {
                var arena = Arena != null ? Arena.Room :
                    new Bounds(_root.position, new Vector3(DragonLair.InteriorSize, 4f, DragonLair.InteriorSize));
                return RelocateElixir(preferred, arena, out placed);
            }
            if (room >= 0) return RelocateElixir(preferred, _layout.Rooms[room], out placed);

            // A capture in a corridor can relocate along the same connected strip.
            // The direct swept path rejects a move across a wall or an unsupported gap.
            return RelocateElixir(preferred, null, out placed);
        }

        bool RelocateElixir(Vector3 preferred, Bounds? bounds, out Vector3 placed)
        {
            const int directions = 16;
            for (int ring = 1; ring <= 12; ring++)
            for (int n = 0; n < directions; n++)
            {
                float angle = (n + (ring % 2) * .5f) * (2f * Mathf.PI / directions);
                var candidate = preferred + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (ring * .45f);
                if (bounds.HasValue && !ElixirInRoom(candidate, bounds.Value)) continue;
                if (!IsElixirSite(candidate) || !RoomRouteClear(preferred, candidate)) continue;
                placed = candidate;
                return true;
            }
            placed = preferred;
            return false;
        }

        const int ExpeditionElixirLimit = 3;

        internal bool CanClaimExpeditionElixir(int slot)
        {
            var save = GameFlow.I?.Save;
            return InDungeon && Level == 4 && save != null && (uint)slot < ExpeditionElixirLimit &&
                (save.expeditionElixirMask & (1 << slot)) == 0;
        }

        internal void ClaimExpeditionElixir(int slot)
        {
            if (!CanClaimExpeditionElixir(slot)) return;
            var game = GameFlow.I;
            game.Save.expeditionElixirMask |= 1 << slot;
            game.SaveNow();
        }

        void SpawnExpeditionElixir(int slot, Vector3 preferred)
        {
            if (!CanClaimExpeditionElixir(slot)) return;
            Physics.SyncTransforms();
            if (!TryFindElixirSite(preferred, out var placed)) return;
            ElixirPickup.Create(_root, placed).ExpeditionSlot = slot;
            ElixirsOnFloor++;
        }


        bool RoomRouteClear(Vector3 from, Vector3 to)
        {
            var delta = to - from;
            delta.y = 0;
            float length = delta.magnitude;
            if (length < .05f) return true;
            int hits = Physics.SphereCastNonAlloc(from + Vector3.up * .40f, .29f, delta / length,
                _placementRays, length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits; i++)
            {
                var c = _placementRays[i].collider;
                if (c != null && c.transform.IsChildOf(_root) && !MonsterCache.TryGetMonster(c, out _)) return false;
            }
            if (hits == _placementRays.Length) return false;
            int samples = Mathf.CeilToInt(length / .75f);
            for (int i = 1; i <= samples; i++)
                if (!TryPlacementGround(from + delta * (i / (float)samples), out _)) return false;
            return true;
        }

        static readonly Vector3[] RouteAnchors =
        {
            Vector3.zero, Vector3.right, Vector3.left, Vector3.forward, Vector3.back
        };

        bool CanReachRoom(Vector3 pos, Bounds room)
        {
            var center = new Vector3(room.center.x, pos.y, room.center.z);
            foreach (var offset in RouteAnchors)
                if (CanReachAnchor(pos, center + offset * 1.25f) ||
                    CanReachAnchor(pos, center + offset * 2.5f)) return true;
            return false;
        }

        bool CanReachAnchor(Vector3 pos, Vector3 center)
        {
            if (RoomRouteClear(pos, center)) return true;
            // Keep pockets behind walls out of the candidate set, even when the room center is decorated.
            var xFirst = new Vector3(center.x, pos.y, pos.z);
            var zFirst = new Vector3(pos.x, pos.y, center.z);
            return (RoomRouteClear(pos, xFirst) && RoomRouteClear(xFirst, center)) ||
                (RoomRouteClear(pos, zFirst) && RoomRouteClear(zFirst, center));
        }

        // Prefer valid points from the instantiated room, but don't consume new random numbers
        // or change the standard list if the prefab has no usable markers.
        void PreferAuthoredSpawns(List<Vector3> candidates, Bounds room, MonsterKind kind, bool refill)
        {
            _authoredSpawns ??= _root.GetComponentsInChildren<MonsterSpawnPoint>(true);
            if (_authoredSpawns.Length == 0) return;

            const float inset = 1.2f; // Same minimum clearance as a normal room candidate.
            var min = room.min;
            var max = room.max;
            int preferred = 0;
            foreach (var marker in _authoredSpawns)
            {
                if (marker == null || !marker.AppliesTo(refill)) continue;
                var at = marker.transform.position;
                if (at.x < min.x + inset || at.x > max.x - inset ||
                    at.z < min.z + inset || at.z > max.z - inset ||
                    Mathf.Abs(at.y - Origin.y) > .14f) continue;
                at.y = Origin.y;
                // SpawnAccess also checks the door/stairs in TryPlaceMonster.
                // The stationary portal step test rejects a point inside any portal buffer.
                if (BlocksPortalStep(kind, at, at) || !AuthoredSpawnClearOfHazards(at, kind)) continue;
                candidates.Insert(preferred++, at);
            }

            if (refill && preferred > 1)
            {
                var feet = PlayerRig.I != null ? PlayerRig.I.Feet : room.center;
                candidates.Sort(0, preferred, Comparer<Vector3>.Create(
                    (p, q) => (q - feet).sqrMagnitude.CompareTo((p - feet).sqrMagnitude)));
            }
            else if (!refill && preferred > PerRoom && preferred < candidates.Count)
            {
                // Use the existing random sample, never a new RNG draw. With <= PerRoom
                // markers the author's explicit hierarchy order still takes precedence.
                var sample = candidates[preferred];
                candidates.Sort(0, preferred, Comparer<Vector3>.Create(
                    (p, q) => (p - sample).sqrMagnitude.CompareTo((q - sample).sqrMagnitude)));
            }
        }

        bool AuthoredSpawnClearOfHazards(Vector3 at, MonsterKind kind)
        {
            float bodyRadius = Footprint(kind).Radius;
            foreach (var hazard in Hazard.All)
            {
                if (hazard == null || !hazard.transform.IsChildOf(_root)) continue;
                float reach = hazard.Radius + bodyRadius + .15f;
                if (Horizontal(at - hazard.transform.position).sqrMagnitude < reach * reach) return false;
            }
            return true;
        }


        /// <summary>Монстр в комнате ri. refill = пополнение: в дальнем от игрока углу, с эффектом «выполз из тени».</summary>
        Monster SpawnInRoom(Biome b, int ri, bool refill)
        {
            if (_layout == null || ri < 0 || ri >= _layout.Rooms.Count) return null;
            var r = _layout.Rooms[ri];
            var room = new Bounds(new Vector3(r.center.x, Origin.y, r.center.z), new Vector3(r.size.x, 0.01f, r.size.z));
            room.min = new Vector3(room.min.x, Origin.y, room.min.z);
            var cands = new List<Vector3>();
            if (refill)
            {   // 4 угла комнаты, самый дальний от игрока — первым
                const float inset = 1.3f;
                foreach (var sx in new[] { -1f, 1f }) foreach (var sz in new[] { -1f, 1f })
                    cands.Add(new Vector3(r.center.x + sx * (r.extents.x - inset), Origin.y, r.center.z + sz * (r.extents.z - inset)));
                var feet = PlayerRig.I != null ? PlayerRig.I.Feet : r.center;
                cands.Sort((p, q) => (q - feet).sqrMagnitude.CompareTo((p - feet).sqrMagnitude));
                for (int k = 0; k < 6; k++) cands.Add(new Vector3(UnityEngine.Random.Range(r.min.x + 1.2f, r.max.x - 1.2f), Origin.y, UnityEngine.Random.Range(r.min.z + 1.2f, r.max.z - 1.2f))); // углы заняты — любое свободное место подальше
            }
            else for (int k = 0; k < (Level == 1 ? 40 : Level == 2 ? 40 : 12); k++) cands.Add(new Vector3(UnityEngine.Random.Range(r.min.x + 1.2f, r.max.x - 1.2f), Origin.y, UnityEngine.Random.Range(r.min.z + 1.2f, r.max.z - 1.2f)));
            // Deterministic backup sites keep a crowded room from losing its initial population.
            if (!refill)
                for (float x = r.min.x + 1.35f; x < r.max.x - 1.25f; x += .8f)
                    for (float z = r.min.z + 1.35f; z < r.max.z - 1.25f; z += .8f)
                        cands.Add(new Vector3(x, Origin.y, z));

            Physics.SyncTransforms();
            var kind = PickKind(b, ri);
            bool hiddenPlant = Level == 2 && kind == MonsterKind.Mandrake;
            if (hiddenPlant)
            {
                MandrakeHabitat.AddCandidates(room, Origin.y, cands);
                if (refill && PlayerRig.I != null)
                {
                    var targetFeet = PlayerRig.I.Feet;
                    cands.Sort((p, q) => (q - targetFeet).sqrMagnitude.CompareTo((p - targetFeet).sqrMagnitude));
                }
            }
            PreferAuthoredSpawns(cands, r, kind, refill);
            foreach (var candidate in cands)
            {
                if (Level == 1 && !UpperCaves.Free(candidate, ri)) continue;
                if (Level == 2 && !OvergrownRuins.Free(candidate, ri)) continue;
                if (hiddenPlant && !MandrakeHabitat.Contains(room, candidate)) continue;
                if (refill && PlayerRig.I != null && (PlayerRig.I.Feet - candidate).magnitude < 4f) continue;
                if (!TryPlaceMonster(candidate, kind, out var pos) || !CanReachRoom(pos, r)) continue;
                var direction = new Vector3(r.center.x - pos.x, 0f, r.center.z - pos.z);
                float yaw = refill && direction.sqrMagnitude > .0001f ? Quaternion.LookRotation(direction).eulerAngles.y : UnityEngine.Random.Range(0f, 360f);
                room.min = new Vector3(room.min.x, pos.y, room.min.z);
                var m = Spawn(kind, pos, room, yaw);
                _roomOf[m] = ri;
                if (refill && !hiddenPlant)
                {
                    SpawnFx(pos);
                    if (PlayerRig.I != null && RoomIndexAt(PlayerRig.I.Feet) == ri) Hints.Show($"Из тёмного угла выполз {Bestiary.Get(m.Kind).Name}!", HintPri.Action, 2.5f);
                }
                return m;
            }
            return null;
        }

        /// <summary>Эффект появления: тёмно-фиолетовое облако + кольцо на полу + звук. Всё само удаляется.</summary>
        static void SpawnFx(Vector3 pos)
        {
            var purple = new Color(0.55f, 0.25f, 0.85f);
            FX.Vanish(pos + Vector3.up * 0.4f, 1.6f, purple);
            var ring = FX.Disc(null, pos + Vector3.up * 0.02f, 0.9f, purple * 0.6f);
            Prim.SetEmission(ring.GetComponent<Renderer>(), purple * 1.5f);
            UnityEngine.Object.Destroy(ring, 1.5f);
            Sfx.Play(SfxId.Whoosh, pos);
        }

        void Update()
        {
            if (!InDungeon || Level >= 4 || _layout == null || DTime.Delta <= 0 || _refillOff) return;
            if (DTime.Now < _nextRefillCheck) return;
            _nextRefillCheck = DTime.Now + 0.5f;
            for (int ri = 0; ri < _layout.Rooms.Count; ri++)
            {
                if (ri == _layout.Start) continue;
                if (AliveInRoom(ri) >= PerRoom) { _refillDue.Remove(ri); continue; }
                if (CreatedThisVisit >= FloorLimit) continue; // лимит этажа — больше не создаём
                if (!_refillDue.TryGetValue(ri, out var due)) { _refillDue[ri] = DTime.Now + UnityEngine.Random.Range(RefillMin, RefillMax); continue; }
                if (DTime.Now < due) continue;
                var m = SpawnInRoom(GetBiome(Level), ri, true);
                if (m != null)
                {
                    Refills++; LastRefill = m; LastRefillRoom = ri;
                    _refillDue.Remove(ri);
                    Debug.Log($"[Dungeon] пополнение: комната {ri} «{(ri < _roomNames.Count ? _roomNames[ri] : "?")}» — {m.Kind}; живых {_mine.Count}, создано за вылазку {CreatedThisVisit}/{FloorLimit}");
                }
                else _refillDue[ri] = DTime.Now + 3f; // все углы заняты или игрок рядом — попробуем позже
            }
        }

        // ======================= выход =======================
        public static string LastHomeLoot = "";
        public void Exit(bool died)
        {
            if (!InDungeon || Fader.I.Busy) return;
            Fader.I.Run(() =>
            {
                if (!died && PlayerRig.I.Health.IsDead) return;
                Teardown();
                if (GameFlow.I?.Save is SaveData save) save.expeditionElixirMask = 0;
                // Единая атомарная операция переноса: из рюкзака убирается только принятое ледником.
                int moved = 0;
                var got = new List<ItemId>(); var parts = new List<string>();
                foreach(var row in Inventory.TransferToFridge())
                {
                    moved+=row.n;got.Add(row.id);parts.Add($"{Items.Name(row.id)} ({row.n} шт.)");
                }
                int lost = Inventory.Backpack.Total; // не потеряно: это неперенесённый остаток
                if (Fridge.I != null) Fridge.I.MarkNew(got);
                // Удаляем только реально перенесённое; остаток не уничтожается.
                BackpackView.ClosePanel();
                var spawn = TavernSpawn != null ? TavernSpawn() : Vector3.zero;
                PlayerRig.I.Teleport(spawn, TavernYaw);
                PlayerRig.I.Health.ClearVisuals();
                if (died) PlayerRig.I.Health.Revive(); // пункт 11: таверна НЕ лечит; после обморока Тоби ставит на ноги (это не лечение, а «новая попытка»)
                WorldLighting.Apply(WorldLighting.Tavern);
                string msg = moved > 0 ? $"В ледник на кухне: {moved} шт.: {string.Join(", ", parts)}" : "Без добычи";
                if (lost > 0) msg += $" (осталось в рюкзаке: {lost})";
                LastHomeLoot = msg;
                Hints.Show(died ? "Тоби вытащил тебя в таверну. " + msg : msg, HintPri.Window, 5f);
                if (moved > 0) Banner.Show(true, "Добыча в леднике!", string.Join(", ", parts), ControlHints.ForMode("Ледник у правой стены кухни. Подойди и нажми E", "Ледник у правой стены кухни. Нажми кнопку указательным курком"));
                Returned?.Invoke(died);
            });
        }

        /// <summary>Полная очистка этажа: монстры, их кеш, объекты, неиспользуемые ассеты.</summary>
        void Teardown()
        {
            DragonAdventure.I?.EndVisit();
            int before = MonsterRegistry.AliveCount;
            BestiaryCard.ForceClose();
            Hints.Clear(); // пункт 6: подсказки этажа («Не смотри ему в глаза!») не переезжают в таверну
            PlayerRig.I.Left.ForceRelease();
            PlayerRig.I.Right.ForceRelease();
            MonsterRegistry.DespawnAll();   // каждый монстр: Die(Despawned) → отписки, удаление из реестра, Destroy
            _mine.Clear();
            _roomOf.Clear(); _refillDue.Clear(); // кеш комнат чистится вместе с этажом
            Unsubscribe();
            if (_root != null)
            {
                RedesignView.ReleaseBeforeExit(_root);
                Destroy(_root.gameObject);
            }
            _root = null;
            Arena = null;
            _layout = null;
            _roomNames.Clear(); _roomTypes.Clear();
            InDungeon = false;
            StartCoroutine(UnloadAndReport(before));
        }

        IEnumerator UnloadAndReport(int before)
        {
            yield return null; // Destroy срабатывает в конце кадра
            long memBefore = GC.GetTotalMemory(false);
            yield return Resources.UnloadUnusedAssets();
            GC.Collect();
            long memAfter = GC.GetTotalMemory(false);
            Debug.Log($"[Cleanup] этаж выгружен: было монстров {before}, в реестре {MonsterRegistry.AliveCount}, в кеше {MonsterRegistry.CacheCount}, " +
                      $"подписчиков MonsterDied {GameEvents.MonsterDiedSubscribers}, PlayerDied {GameEvents.PlayerDiedSubscribers}, " +
                      $"память {memBefore / 1048576f:0.0} → {memAfter / 1048576f:0.0} МБ. {MonsterRegistry.Audit()}");
        }

        void OnPlayerDied()
        {
            if (!InDungeon) { PlayerRig.I.Health.Revive(); return; }
            int lost = Inventory.Backpack.LoseHalf();
            DragonAdventure.I?.RecordDeath();
            if (DragonAdventure.I != null) DragonAdventure.I.ShowDeath(lost);
            else Exit(true);
        }

        public void OnDragonDefeated()
        {
            Hints.Show("Дракон повержен! Собери добычу и выбери, куда идти дальше.", HintPri.Window, 6f);
            if (GameFlow.I != null) GameFlow.I.OnDragonDefeated();
            if (_root != null && PlayerRig.I != null)
            {
                var pos = Arena != null && Arena.VictoryPortal != null ? Arena.VictoryPortal.position : PlayerRig.I.Feet - PlayerRig.I.transform.forward * 1.5f;
                var approach = Horizontal(pos - (Arena != null && Arena.Entrance != null ? Arena.Entrance.position : PlayerRig.I.Feet));
                if (approach.sqrMagnitude < .01f) approach = Vector3.forward;
                Portal.Create(_root, pos, "Дальше", new Color(1f, 0.85f, 0.3f), () => DragonAdventure.I?.ShowResults(), readingRotation: Quaternion.LookRotation(approach));
            }
        }
    }

    /// <summary>Мерцание факела (крепость).</summary>

}
