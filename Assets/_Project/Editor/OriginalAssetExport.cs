using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Podz.EditorTools
{
    // Uses the original builders in Edit Mode. The generated catalog is for review
    // until the live DungeonManager explicitly binds placements and interactions.
    public static class OriginalAssetExport
    {
        const string Configs = "Assets/_Project/Configs/Original";

        [MenuItem("Podz/Перенос/Сохранить оригинальные модели и блоки")]
        public static void Export()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Выйдите из Play Mode перед экспортом.");
            if (!AssetDatabase.IsValidFolder("Assets/_Project"))
                throw new InvalidOperationException("Команда предназначена для проекта переноса.");
            DungeonPrefabCatalogEditor.Folder(Configs);
            var failures = new List<Exception>();
            Try(() =>
            {
                var slime = GetConfig<SlimeModelRecipe>("Slime");
                if (slime.LastPrefab == null) SlimeModelRecipeEditor.Generate(slime);
            }, failures);
            foreach (MonsterModelRecipe.Species species in Enum.GetValues(typeof(MonsterModelRecipe.Species)))
                Try(() =>
                {
                    var recipe = GetConfig<MonsterModelRecipe>(species.ToString());
                    recipe.Monster = species;
                    if (recipe.LastPrefab == null) MonsterModelRecipeEditor.Generate(recipe);
                }, failures);
            // Fortress uses its live RuntimeAssets catalog; do not regenerate the retired review blocks.
            foreach (int number in new[] { 1, 2, 4 })
                Try(() => ExportFloor(number, failures), failures);
            foreach (var (kind, floor) in Variants)
                Try(() =>
                {
                    var recipe = GetConfig<DungeonObjectRecipe>($"{kind}_F{floor}");
                    recipe.Kind = kind;
                    recipe.Floor = floor;
                    if (recipe.LastPrefab == null) DungeonObjectRecipeEditor.Generate(recipe);
                }, failures);
            foreach (var drop in new[] { ItemId.SlimeJelly, ItemId.MushroomLegs, ItemId.MandrakeRoot,
                ItemId.BasiliskMeat, ItemId.ShellfishMeat, ItemId.MimicMeat, ItemId.DragonMeat })
                Try(() =>
                {
                    var recipe = GetConfig<DungeonObjectRecipe>($"Loot_{drop}");
                    recipe.Kind = DungeonObjectRecipe.ObjectKind.PhysicalLoot;
                    recipe.Loot = drop;
                    if (recipe.LastPrefab == null) DungeonObjectRecipeEditor.Generate(recipe);
                }, failures);

            AssetDatabase.SaveAssets();
            if (failures.Count > 0) throw new AggregateException("Часть исходных ресурсов не удалось сохранить.", failures);
        }

        static void ExportFloor(int floor, List<Exception> failures)
        {
            var config = GetConfig<DungeonPrefabCatalog>($"Floor_{floor}");
            config.Floor = floor;
            var plan = DungeonSourcePlan.Read(floor, config.Seed, config.FortressRooms);
            ExportBlocks(config, plan, false, plan.Rooms.Count, failures);
            ExportBlocks(config, plan, true, plan.Edges.Count, failures);
            EditorUtility.SetDirty(config);
        }

        static void ExportBlocks(DungeonPrefabCatalog config, DungeonSourcePlan plan, bool corridor,
            int count, List<Exception> failures)
        {
            for (int i = 0; i < count; i++)
            {
                if (Find(config, plan.Key(corridor, i)) != null) continue;
                config.SourceIndex = i;
                config.Corridor = corridor;
                Try(() => DungeonPrefabCatalogEditor.Generate(config), failures);
            }
        }

        static GameObject Find(DungeonPrefabCatalog config, string key) =>
            (config.Blocks ?? Array.Empty<GameObject>()).FirstOrDefault(prefab =>
                prefab != null && prefab.TryGetComponent<DungeonBlock>(out var block) && block.SourceKey == key);

        static T GetConfig<T>(string name) where T : ScriptableObject
        {
            string path = $"{Configs}/{name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null) return existing;
            if (File.Exists(path)) throw new IOException($"Файл уже существует: {path}");
            var result = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(result, path);
            return result;
        }

        static void Try(Action operation, List<Exception> failures)
        {
            try { operation(); }
            catch (Exception error) { failures.Add(error); Debug.LogException(error); }
        }

        static readonly (DungeonObjectRecipe.ObjectKind kind, int floor)[] Variants =
            {
            (DungeonObjectRecipe.ObjectKind.Stalactite, 1), (DungeonObjectRecipe.ObjectKind.Spores, 1),
            (DungeonObjectRecipe.ObjectKind.Spores, 2), (DungeonObjectRecipe.ObjectKind.AcidDrop, 1),
            (DungeonObjectRecipe.ObjectKind.Puddle, 1), (DungeonObjectRecipe.ObjectKind.Rockfall, 2),
            (DungeonObjectRecipe.ObjectKind.Vines, 2), (DungeonObjectRecipe.ObjectKind.DartPlate, 2),
            (DungeonObjectRecipe.ObjectKind.DartPlate, 3), (DungeonObjectRecipe.ObjectKind.Pendulum, 3),
            (DungeonObjectRecipe.ObjectKind.FireGrate, 3), (DungeonObjectRecipe.ObjectKind.Well, 1),
            (DungeonObjectRecipe.ObjectKind.Well, 2), (DungeonObjectRecipe.ObjectKind.Elixir, 1),
            (DungeonObjectRecipe.ObjectKind.Elixir, 2), (DungeonObjectRecipe.ObjectKind.Elixir, 3),
            (DungeonObjectRecipe.ObjectKind.DoorWithHandles, 1), (DungeonObjectRecipe.ObjectKind.DoorWithHandles, 2),
            (DungeonObjectRecipe.ObjectKind.DoorWithHandles, 3), (DungeonObjectRecipe.ObjectKind.StepsAndPlatform, 1),
            (DungeonObjectRecipe.ObjectKind.PortalVisual, 1), (DungeonObjectRecipe.ObjectKind.ReturnPortalVisual, 1),
            (DungeonObjectRecipe.ObjectKind.FireCover, 4), (DungeonObjectRecipe.ObjectKind.FakeArmor, 3),
            (DungeonObjectRecipe.ObjectKind.Chest, 3)
        };
    }
}
