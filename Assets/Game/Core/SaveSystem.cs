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
        public int elixirs;
        public bool hasCleaver, hasHammer, hasShield;
        public bool dragonDefeated, finished, dragonScaleCollected;
        public List<string> seenMonsters = new List<string>();
        public AdventureStats adventure = new AdventureStats();
        public List<ItemCount> backpack = new List<ItemCount>();
        public List<ItemCount> fridge = new List<ItemCount>();
        public bool finiteVegetables; // Старые профили без этого поля сохраняют неограниченную кладовую.
        public bool kitchenTutorialDone;

        public int Stage => 1 + (hasCleaver ? 1 : 0) + (hasHammer ? 1 : 0);
    }

    public static class SaveSystem
    {
        static string QaId => System.Diagnostics.Process.GetCurrentProcess().Id.ToString();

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

#if UNITY_EDITOR
        public const string VrLabSessionKey = "Podz.VrLab.IsolatedGuid";
        public const string VrLabCheatKey = "Podz.VrLab.Cheats";
        static string VrLabSessionId
        {
            get
            {
                var value = UnityEditor.SessionState.GetString(VrLabSessionKey, "");
                return Guid.TryParseExact(value, "N", out var id) && id != Guid.Empty ? id.ToString("N") : null;
            }
        }
        public static bool VrLabProfileActive => VrLabSessionId != null;
        public static bool VrLabProfileCheats => VrLabProfileActive && UnityEditor.SessionState.GetBool(VrLabCheatKey, false);
        static string VrLabDirectory => Path.Combine(Application.temporaryCachePath, "podz-vr-lab", VrLabSessionId ?? throw new InvalidOperationException("No valid VR lab session ID."));
        public static string VrLabIsolatedSavePath => VrLabProfileActive
            ? Path.Combine(VrLabDirectory, VrLabProfileCheats ? "cheats.json" : "ordinary.json") : null;
#endif

        internal static string ProfileDirectory
        {
            get
            {
#if UNITY_EDITOR
                if (VrLabProfileActive) return Directory.CreateDirectory(VrLabDirectory).FullName;
#endif
                return IsolatedEditorProfile ? Application.temporaryCachePath : Application.persistentDataPath;
            }
        }

        static string PathFile
        {
            get
            {
#if UNITY_EDITOR
                if (VrLabProfileActive)
                    return Path.Combine(ProfileDirectory, VrLabProfileCheats ? "cheats.json" : "ordinary.json");
#endif
                return DebugOverlay.AutomaticQa
                    ? Path.Combine(Application.temporaryCachePath, "podz_cheat_qa_" + QaId + ".json")
                    : Path.Combine(ProfileDirectory, IsolatedEditorProfile ? "podz_editor_isolated_save.json"
                        : DebugOverlay.TestMode ? "podz_test_save.json" : "podz_save.json");
            }
        }

        internal static string ProfilePreference(string key)
        {
#if UNITY_EDITOR
            if (VrLabProfileActive) return key + "_vr_lab_" + VrLabSessionId + (VrLabProfileCheats ? "_cheats" : "_ordinary");
#endif
            return DebugOverlay.AutomaticQa ? key + "_cheat_qa_" + QaId : IsolatedEditorProfile ? key + "_editor_isolated"
                : DebugOverlay.TestMode ? key + "_test" : key;
        }

        static void FillKitchenStock(SaveData data)
        {
            if (data.fridge == null) data.fridge = new List<ItemCount>();
            foreach (var group in new[] { Items.MonsterItems, Items.Vegetables })
                foreach (var id in group)
                {
                    var item = data.fridge.Find(entry => entry != null && entry.id == id);
                    if (item == null) data.fridge.Add(new ItemCount { id = id, n = 100 });
                    else item.n = Math.Max(item.n, 100);
                }
            data.finiteVegetables = true;
        }

        public static SaveData Load()
        {
            try
            {
                var path = PathFile;
                if (!File.Exists(path))
                {
                    var fresh = new SaveData();
                    FillKitchenStock(fresh);
                    return fresh;
                }

                var data = JsonUtility.FromJson<SaveData>(File.ReadAllText(path));
                if (data != null)
                {
                    if (!data.finiteVegetables)
                    {
                        // Existing profiles receive the same kitchen stock once, without resetting progress.
                        var backup = path + ".before-kitchen-stock.bak";
                        var pending = path + ".kitchen-stock.tmp";
                        FillKitchenStock(data);
                        try
                        {
                            if (!File.Exists(backup)) File.Copy(path, backup);
                            File.WriteAllText(pending, JsonUtility.ToJson(data, true));
                            File.Replace(pending, path, null);
                        }
                        catch (Exception e) { Debug.LogWarning("[Save] не удалось записать запасы ледника: " + e.Message); }
                    }
                    return data;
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
        static void SnapshotInventory(SaveData save, ItemStore fridge)
        {
            SnapshotBackpack(save);
            save.elixirs = Mathf.Clamp(Elixirs.Count, 0, Elixirs.Max);
            if (save.fridge == null) save.fridge = new List<ItemCount>();
            save.fridge.Clear();
            foreach (var item in fridge.All)
                save.fridge.Add(new ItemCount { id = item.Key, n = item.Value });
        }

        // The temporary file lives beside the target so replacement stays on the same volume.
        static void WriteAtomically(string path, SaveData save)
        {
            var json = JsonUtility.ToJson(save, true);
            var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, json);
                if (File.Exists(path)) File.Replace(temporary, path, null);
                else File.Move(temporary, path);
            }
            finally
            {
                // Do not turn a failed cleanup into a successful save being reported as failed.
                try { if (File.Exists(temporary)) File.Delete(temporary); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        public static void Save(SaveData d, ItemStore fridge)
        {
            try
            {
                SnapshotInventory(d, fridge);
                var path = PathFile;
                WriteAtomically(path, d);
                Debug.Log("[Save] сохранено: " + path);
            }
            catch (Exception e) { Debug.LogWarning("[Save] ошибка: " + e.Message); }
        }

        // A claimed trophy belongs to the saved profile, not to the per-expedition ingredient store.
        public static bool TryClaimDragonScale(SaveData save, ItemStore fridge)
        {
            if (save == null || !save.dragonDefeated || save.dragonScaleCollected) return false;
            save.dragonScaleCollected = true;
            try
            {
                SnapshotInventory(save, fridge);
                WriteAtomically(PathFile, save);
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
