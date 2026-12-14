using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Podz.EditorTools
{
    /// <summary>Единоразовая миграция действующих значений. Уже созданные ассеты не перезаписываются.</summary>
    public static class DungeonLightingAuthor
    {
        const string Folder = "Assets/Game/Dungeon/Locations/Resources/Locations/Lighting";
        const string Menu = "Podz/Редактирование игры/Освещение/";
        static string PathFor(int level) => $"Assets/Game/Dungeon/Locations/Resources/{DungeonLightingProfile.Key(level)}.asset";

        [MenuItem(Menu + "01 Верхние пещеры")] static void Caves() => Select(1);
        [MenuItem(Menu + "02 Заросшие руины")] static void Ruins() => Select(2);
        [MenuItem(Menu + "03 Крепость")] static void Fortress() => Select(3);
        [MenuItem(Menu + "04 Логово дракона")] static void Lair() => Select(4);
        [MenuItem(Menu + "Создать только отсутствующие профили")] static void Create() => Debug.Log(Build());

        static void Select(int level)
        {
            var profile = AssetDatabase.LoadAssetAtPath<DungeonLightingProfile>(PathFor(level));
            if (profile == null) throw new InvalidOperationException("Сначала создай недостающие профили освещения.");
            Selection.activeObject = profile;
            EditorGUIUtility.PingObject(profile);
        }

        public static string Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Выйди из Play Mode перед созданием профилей.");
            DungeonPrefabCatalogEditor.Folder(Folder);
            int created = 0;
            for (int level = 1; level <= 4; level++)
            {
                string path = PathFor(level);
                if (AssetDatabase.LoadAssetAtPath<DungeonLightingProfile>(path) != null) continue;
                RequireFree(path);
                var lights = MakeAccents(level, false);
                var second = level == 2 ? MakeAccents(level, true) : null;
                var profile = ScriptableObject.CreateInstance<DungeonLightingProfile>();
                profile.Environment = DefaultAtmosphere(level);
                profile.AccentLights = lights;
                profile.RuinsColumnLights = second;
                string[] names = level == 1 ? UpperCaves.Names : level == 2 ? OvergrownRuins.Names :
                    level == 3 ? RoomTypes.Names[3] : Array.Empty<string>();
                profile.Rooms = new DungeonLightingProfile.Room[names.Length];
                for (int i = 0; i < names.Length; i++)
                    profile.Rooms[i] = new DungeonLightingProfile.Room
                    {
                        Label = names[i],
                        Type = level == 1 ? UpperCaves.Types[i] : level == 2 ? OvergrownRuins.Types[i] : i,
                        Environment = profile.Environment
                    };
                AssetDatabase.CreateAsset(profile, path);
                if (AssetDatabase.LoadAssetAtPath<DungeonLightingProfile>(path) == null)
                    throw new IOException("Не удалось сохранить " + path);
                created++;
            }
            return $"Добавлено профилей: {created}. " + Validate();
        }

        static void RequireFree(string path)
        {
            if (File.Exists(path) || AssetDatabase.LoadMainAssetAtPath(path) != null)
                throw new IOException("Путь занят, файл не изменён: " + path);
        }

        static LightPreset DefaultAtmosphere(int floor)
        {
            // The last layer is RedesignView.Switch, not the entrance biome.
            var p = DungeonManager.GetBiome(floor).Preset;
            p.FogStart = floor == 4 ? 28 : 20;
            p.FogEnd = floor == 4 ? 188 : 175;
            switch (floor)
            {
                case 1:
                    p.Fog = new Color(.10f,.167f,.142f);
                    p.Background = new Color(.055f,.16f,.215f);
                    break;
                case 2:
                    p.Ambient = new Color(.32f,.34f,.255f);
                    p.Fog = new Color(.198f,.224f,.192f);
                    p.Background = new Color(.072f,.111f,.081f);
                    break;
                case 3:
                    p.Ambient = new Color(.275f,.315f,.385f);
                    p.Background = new Color(.053f,.082f,.145f);
                    break;
                default:
                    p.Ambient = new Color(.33f,.284f,.258f);
                    p.Background = new Color(.109f,.065f,.050f);
                    break;
            }
            return p;
        }

        static GameObject MakeAccents(int floor, bool secondary)
        {
            if (floor == 1) return null; // Room prefabs already contain the cave lights.
            string name = $"Lamps_{floor:00}_" + (secondary ? "Columns" : floor == 4 ? "Arena" : "Hall");
            string path = Folder + "/" + name + ".prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null) return existing;
            RequireFree(path);
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = new GameObject(name);
                SceneManager.MoveGameObjectToScene(root, scene);
                void Lamp(string label, Vector3 offset, Color color, float range, float intensity)
                {
                    Prim.PointLight(root.transform, offset, color, range, intensity).name = label;
                }
                if (floor == 2 && !secondary)
                    Lamp("Ruin opening – warm daylight", new Vector3(-2,4.35f,1.4f),new Color(1f,.77f,.43f),9.2f,2.1f);
                else if (floor == 2)
                    Lamp("Well opening – filtered light", new Vector3(3.1f,4.8f,1.6f),new Color(.83f,.92f,.65f),9.1f,1.35f);
                else if (floor == 3)
                {
                    Lamp("Knight hall – cold opening", new Vector3(-1.3f,4.46f,3.8f),new Color(.60f,.76f,1f),9.5f,1.38f);
                    Lamp("Knight hall – lanterns", new Vector3(3.1f,2.28f,-1.7f),new Color(1f,.53f,.195f),7f,1.26f);
                }
                else
                {
                    Lamp("Ash city – west embers", new Vector3(-8.2f,1.11f,7.8f),new Color(1f,.43f,.19f),12f,1.65f);
                    Lamp("Ash city – east embers", new Vector3(9.4f,1.33f,13.2f),new Color(1f,.51f,.28f),11f,1.55f);
                    Lamp("Ash city – cool roof opening", new Vector3(.3f,9f,-3.9f),new Color(.71f,.79f,.96f),20f,1.12f);
                }
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, path, out bool ok);
                if (!ok || prefab == null) throw new IOException("Не удалось сохранить " + path);
                return prefab;
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        public static string Validate()
        {
            int rooms = 0, lights = 0;
            for (int floor = 1; floor <= 4; floor++)
            {
                var p = AssetDatabase.LoadAssetAtPath<DungeonLightingProfile>(PathFor(floor));
                if (p == null || Resources.Load<DungeonLightingProfile>(DungeonLightingProfile.Key(floor)) != p)
                    throw new InvalidOperationException("Профиль не загружается игрой: " + PathFor(floor));
                int seen = 0;
                foreach (var room in p.Rooms)
                {
                    if (room == null || room.Type < 0 || room.Type > 7 || (seen & (1 << room.Type)) != 0)
                        throw new InvalidOperationException("Проверь номера комнат: " + PathFor(floor));
                    seen |= 1 << room.Type;
                    rooms++;
                }
                if (floor < 4 && seen != 255) throw new InvalidOperationException("Неполный набор комнат: " + PathFor(floor));
                if (p.AccentLights != null) lights += p.AccentLights.GetComponentsInChildren<Light>(true).Length;
                if (p.RuinsColumnLights != null) lights += p.RuinsColumnLights.GetComponentsInChildren<Light>(true).Length;
            }
            return $"Доступны профили 4 этажей, записей комнат: {rooms}, светильников в группах акцентов: {lights}.";
        }
    }
}
