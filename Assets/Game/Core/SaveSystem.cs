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
        // Missing in older saves: all three lair slots start unclaimed.
        public int expeditionElixirMask;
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
        // Separate intent from validation. A broken or lost payload is not a request
        // to use the normal profile. Keep the intent across domain reload and Play teardown.
        public const string VrLabSessionKey = "Podz.VrLab.IsolatedGuid";
        public const string VrLabCheatKey = "Podz.VrLab.Cheats";
        const string VrLabIntentKey = "Podz.VrLab.SaveIsolationIntent";
        const string VrLabRunLockKey = "Podz.VrLab.SaveIsolationRunLock";
        const string VrLabPendingKey = "Podz.VrLab.Pending";
        const string VrLabStartedKey = "Podz.VrLab.Started";
        static bool _vrLabRuntimeLocked;
        static bool _reportedVrLabRejection;

        public static bool VrLabProfileExpected => _vrLabRuntimeLocked ||
            UnityEditor.SessionState.GetBool(VrLabRunLockKey, false) ||
            UnityEditor.SessionState.GetString(VrLabIntentKey, "").Length != 0 ||
            UnityEditor.SessionState.GetString(VrLabSessionKey, "").Length != 0 ||
            UnityEditor.SessionState.GetBool(VrLabCheatKey, false) ||
            UnityEditor.SessionState.GetString(VrLabPendingKey, "").Length != 0 ||
            UnityEditor.SessionState.GetBool(VrLabStartedKey, false);

        static string VrLabSessionId
        {
            get
            {
                var value = UnityEditor.SessionState.GetString(VrLabSessionKey, "");
                if (!Guid.TryParseExact(value, "N", out var id) || id == Guid.Empty) return null;
                var canonical = id.ToString("N");
                var cheats = UnityEditor.SessionState.GetBool(VrLabCheatKey, false);
                return UnityEditor.SessionState.GetString(VrLabIntentKey, "") == ProfileToken(canonical, cheats)
                    ? canonical : null;
            }
        }

        static string ProfileToken(string id, bool cheats) => id + (cheats ? ":cheats" : ":ordinary");

        // Explicit entry point for both VR and Desktop QA. Validate before requesting Play.
        public static void ArmEditorVrLabProfile(string profileId, bool cheats)
        {
            if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Arm the isolated test before Play.");
            if (UnityEditor.SessionState.GetBool(VrLabRunLockKey, false) || _vrLabRuntimeLocked)
                throw new InvalidOperationException("An isolated test has not fully exited.");
            UnityEditor.SessionState.SetString(VrLabIntentKey, "pending");
            if (!Guid.TryParseExact(profileId, "N", out var id) || id == Guid.Empty)
                throw new ArgumentException("The isolated test requires a valid non-empty GUID.", nameof(profileId));
            var canonical = id.ToString("N");
            UnityEditor.SessionState.SetString(VrLabSessionKey, canonical);
            UnityEditor.SessionState.SetBool(VrLabCheatKey, cheats);
            UnityEditor.SessionState.SetString(VrLabIntentKey, ProfileToken(canonical, cheats));
        }

        public static void ClearEditorVrLabProfileInEditMode()
        {
            if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Do not clear save isolation until Edit Mode.");
            UnityEditor.SessionState.EraseString(VrLabIntentKey);
            UnityEditor.SessionState.EraseBool(VrLabRunLockKey);
            UnityEditor.SessionState.EraseString(VrLabSessionKey);
            UnityEditor.SessionState.EraseBool(VrLabCheatKey);
            _vrLabRuntimeLocked = false;
            _reportedVrLabRejection = false;
        }

        public static bool AllowEditorVrLabPlay()
        {
            if (!VrLabProfileExpected) return true;
            _vrLabRuntimeLocked = true;
            UnityEditor.SessionState.SetBool(VrLabRunLockKey, true);
            try { if (VrLabIsolatedSavePath != null) return true; }
            catch (IOException) { /* Refuse redirects and invalid storage. */ }
            catch (UnauthorizedAccessException) { }
            if (!_reportedVrLabRejection)
            {
                _reportedVrLabRejection = true;
                Debug.LogWarning("[Save] Isolated QA stopped before save or preference access: test profile or isolated storage invalid.");
            }
            UnityEditor.EditorApplication.isPlaying = false;
            return false;
        }

        static void RequireSafeEditorProfile()
        {
            if (!AllowEditorVrLabPlay())
                throw new InvalidOperationException("Unsafe isolated QA profile; no personal storage fallback.");
        }

        public static bool VrLabProfileActive => VrLabSessionId != null;
        public static bool VrLabProfileCheats => VrLabProfileActive && UnityEditor.SessionState.GetBool(VrLabCheatKey, false);
        static string CheckedNoRedirect(string path)
        {
            try
            {
                if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("An isolated save path cannot be a redirect.");
            }
            catch (FileNotFoundException) { } // Fresh file or profile directory.
            catch (DirectoryNotFoundException) { }
            return path;
        }

        static string VrLabDirectory => CheckedNoRedirect(Path.Combine(
            CheckedNoRedirect(Path.Combine(Application.temporaryCachePath, "podz-vr-lab")),
            VrLabSessionId ?? throw new InvalidOperationException("No valid VR lab session ID.")));
        public static string VrLabIsolatedSavePath
        {
            get
            {
                if (!VrLabProfileActive) return null;
                var path = CheckedNoRedirect(Path.Combine(VrLabDirectory, GameMenu.AllTools ? "all-tools.json" : VrLabProfileCheats ? "cheats.json" : "ordinary.json"));
                CheckedNoRedirect(path + ".before-kitchen-stock.bak");
                CheckedNoRedirect(path + ".kitchen-stock.tmp");
                return path;
            }
        }
#endif

        internal static string ProfileDirectory
        {
            get
            {
#if UNITY_EDITOR
                RequireSafeEditorProfile();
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
                RequireSafeEditorProfile();
                if (VrLabProfileActive)
                {
                    var path = VrLabIsolatedSavePath;
                    Directory.CreateDirectory(VrLabDirectory);
                    return path;
                }
#endif
                return DebugOverlay.AutomaticQa
                    ? Path.Combine(Application.temporaryCachePath, "podz_cheat_qa_" + QaId + (GameMenu.AllTools ? "_all_tools" : "") + ".json")
                    : Path.Combine(ProfileDirectory, IsolatedEditorProfile ? (GameMenu.AllTools ? "podz_editor_isolated_all_tools_save.json" : "podz_editor_isolated_save.json")
                        : DebugOverlay.TestMode ? (GameMenu.AllTools ? "podz_test_all_tools_save.json" : "podz_test_save.json") : GameMenu.AllTools ? "podz_all_tools_save.json" : "podz_save.json");
            }
        }

        internal static string ProfilePreference(string key)
        {
#if UNITY_EDITOR
            RequireSafeEditorProfile();
            if (VrLabProfileActive) return key + "_vr_lab_" + VrLabSessionId + (GameMenu.MenuOnly ? "_menu" : GameMenu.TrainingMode ? "_training" : GameMenu.AllTools ? "_all_tools" : VrLabProfileCheats ? "_cheats" : "_ordinary");
#endif
            string scope=DebugOverlay.AutomaticQa ? "_cheat_qa_" + QaId : IsolatedEditorProfile ? "_editor_isolated" : DebugOverlay.TestMode ? "_test" : "";
            return key+scope+(GameMenu.MenuOnly ? "_menu" : GameMenu.TrainingMode ? "_training" : GameMenu.AllTools ? "_all_tools" : "");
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

        static SaveData FreshData()
        {
            var data = new SaveData();
            FillKitchenStock(data);
            if (GameMenu.AllTools) data.hasCleaver = data.hasHammer = data.hasShield = true;
            return data;
        }

        internal static bool HasNormalSave()
        {
            if(!GameMenu.MenuOnly||GameMenu.AllTools)return false;
            try{return File.Exists(PathFile);}catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
        }

        public static SaveData Load()
        {
#if UNITY_EDITOR
            RequireSafeEditorProfile();
#endif
            try
            {
                if (GameMenu.MenuOnly || GameMenu.TrainingMode || GameMenu.Fresh) return FreshData();
                var path = PathFile;
                if (!File.Exists(path)) return FreshData();

                var data = JsonUtility.FromJson<SaveData>(File.ReadAllText(path));
                if (data != null)
                {
                    if (GameMenu.AllTools) data.hasCleaver = data.hasHammer = data.hasShield = true;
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
            return FreshData();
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
            if (GameMenu.MenuOnly || GameMenu.TrainingMode) return;
#if UNITY_EDITOR
            if (!AllowEditorVrLabPlay()) return;
#endif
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
            if (GameMenu.MenuOnly || GameMenu.TrainingMode) return false;
#if UNITY_EDITOR
            if (!AllowEditorVrLabPlay()) return false;
#endif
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
            if (GameMenu.MenuOnly || GameMenu.TrainingMode) return;
#if UNITY_EDITOR
            if (!AllowEditorVrLabPlay()) return;
#endif
            var path = PathFile;
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
