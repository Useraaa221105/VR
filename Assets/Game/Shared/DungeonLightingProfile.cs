using UnityEngine;

namespace Podz
{
    /// <summary>Данные игрового этажа. Вход в таверну не загружает этот профиль.</summary>
    public sealed class DungeonLightingProfile : ScriptableObject
    {
        public static string Key(int floor) => $"Locations/Lighting/Floor_{floor:00}";

        [Header("Общий свет и дальний план")]
        public LightPreset Environment;
        [Tooltip("Снято — прозрачный воздух; цвет и дистанции тумана остаются сохранены.")]
        public bool FogEnabled;
        [Min(1f), Tooltip("Минимальная дальность камеры на этаже, м.")]
        public float FarClip = 255f;

        [Header("Отдельные префабы со светильниками")]
        [Tooltip("На −2 и −3 относительно главного зала. На −4 относительно центра арены. На −1 относительно начала этажа.")]
        public GameObject AccentLights;
        [Tooltip("Только −2: вторая группа относительно комнаты с колоннами.")]
        public GameObject RuinsColumnLights;

        [System.Serializable]
        public sealed class Room
        {
            [Tooltip("Название для навигации в Inspector. Не влияет на выбор комнаты.")]
            public string Label;
            [Range(0, 7), Tooltip("Тип комнаты, не порядковый номер. У крепости он сохраняется при новой планировке.")]
            public int Type;
            [Tooltip("Включить индивидуальный свет, фон и туман. Иначе действуют общие настройки.")]
            public bool OverrideEnvironment;
            public LightPreset Environment;
            public bool FogEnabled;
            [Tooltip("Необязательно: префаб только с источниками света. Его начало ставится в центр комнаты.")]
            public GameObject ExtraLights;
        }

        [Header("Комнаты. Коридоры наследуют общий свет")]
        public Room[] Rooms = new Room[0];

        internal Room FindRoom(int type)
        {
            if (Rooms != null)
                foreach (var r in Rooms)
                    if (r != null && r.Type == type) return r;
            return null;
        }

#if UNITY_EDITOR
        // The editor can validate on a loading thread. Only flag a pending refresh here.
        [System.NonSerialized] internal int Revision;
        void OnValidate() { Revision++; }
#endif
    }
}
