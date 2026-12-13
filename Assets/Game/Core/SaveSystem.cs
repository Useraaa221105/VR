using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Podz
{
    [Serializable] public class ItemCount { public ItemId id; public int n; }

    [Serializable]
    public class SaveData
    {
        public int coins = 0;
        public int day = 1;
        public bool hasCleaver, hasHammer, hasShield;
        public bool dragonDefeated, finished, dragonScaleCollected;
        public List<string> seenMonsters = new List<string>();
        public AdventureStats adventure = new AdventureStats();
        public List<ItemCount> backpack = new List<ItemCount>();
        public List<ItemCount> fridge = new List<ItemCount>();
        public bool kitchenTutorialDone;

        public int Stage => 1 + (hasCleaver ? 1 : 0) + (hasHammer ? 1 : 0);
    }

    public static class SaveSystem
    {
        static bool IsolatedEditorProfile
        {
            get
            {
#if UNITY_EDITOR
                return DebugOverlay.TestMode && UnityEditor.SessionState.GetBool("Podz.IsolatedEditorProfile", false);
#else
                return false;
#endif
            }
        }

        internal static string ProfileDirectory => IsolatedEditorProfile
            ? Application.temporaryCachePath : Application.persistentDataPath;

        static string PathFile => Path.Combine(ProfileDirectory,
            IsolatedEditorProfile ? "podz_editor_isolated_save.json"
            : DebugOverlay.TestMode ? "podz_test_save.json" : "podz_save.json");

        internal static string ProfilePreference(string key) => IsolatedEditorProfile ? key + "_editor_isolated"
            : DebugOverlay.TestMode ? key + "_test" : key;

        public static SaveData Load()
        {
            try
            {
                if (File.Exists(PathFile))
                {
                    var d = JsonUtility.FromJson<SaveData>(File.ReadAllText(PathFile));
                    if (d != null) return d;
                }
            }
            catch (Exception e) { Debug.LogWarning("[Save] не удалось прочитать: " + e.Message); }
            return new SaveData();
        }

        static void SnapshotBackpack(SaveData save)
        {
            if(save.backpack==null)save.backpack=new List<ItemCount>();
            save.backpack.Clear();
            foreach(var item in Inventory.Backpack.All)save.backpack.Add(new ItemCount { id=item.Key, n=item.Value });
        }
        public static void Save(SaveData d, ItemStore fridge)
        {
            SnapshotBackpack(d);
            d.fridge.Clear();
            foreach (var kv in fridge.All) d.fridge.Add(new ItemCount { id = kv.Key, n = kv.Value });
            try
            {
                File.WriteAllText(PathFile, JsonUtility.ToJson(d, true));
                Debug.Log("[Save] сохранено: " + PathFile);
            }
            catch (Exception e) { Debug.LogWarning("[Save] ошибка: " + e.Message); }
        }

        // A claimed trophy belongs to the saved profile, not to the per-expedition ingredient store.
        public static bool TryClaimDragonScale(SaveData save, ItemStore fridge)
        {
            if (save == null || !save.dragonDefeated || save.dragonScaleCollected) return false;
            string temporary = PathFile+".scale.tmp";
            save.dragonScaleCollected=true;
            try
            {
                SnapshotBackpack(save);
                save.fridge.Clear();
                foreach(var item in fridge.All)save.fridge.Add(new ItemCount { id=item.Key, n=item.Value });
                File.WriteAllText(temporary,JsonUtility.ToJson(save,true));
                if(File.Exists(PathFile))File.Replace(temporary,PathFile,null);
                else File.Move(temporary,PathFile);
                return true;
            }
            catch(Exception e)
            {
                save.dragonScaleCollected=false;
                Debug.LogWarning("[Save] Трофей остался на земле: "+e.Message);
                return false;
            }
        }

        public static void Delete()
        {
            if (File.Exists(PathFile)) File.Delete(PathFile);
        }
    }
}
