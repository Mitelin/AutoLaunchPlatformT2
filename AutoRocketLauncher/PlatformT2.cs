using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Logging;
using HarmonyLib;
using SpaceCraft;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AutoRocketLauncher
{
    internal static class PlatformT2
    {
        internal const string Id = "MitelinAutoLaunchPlatformT2";
        const string Original = "LaunchPlatform";
        internal static ManualLogSource Log;
        static GroupDataConstructible definition;
        static GameObject templateRoot;

        [HarmonyPrefix, HarmonyPatch(typeof(StaticDataHandler), "LoadStaticData")]
        static void Register(List<GroupData> ___groupsData)
        {
            var source = ___groupsData.OfType<GroupDataConstructible>().FirstOrDefault(d => d != null && d.id == Original);
            if (source == null || source.associatedGameObject == null || source.recipeIngredients == null || source.recipeIngredients.Count == 0)
            {
                Log.LogError("T2 registration skipped: LaunchPlatform prefab or recipe unavailable.");
                return;
            }
            var existing = ___groupsData.FirstOrDefault(d => d != null && d.id == Id);
            if (existing != null)
            {
                if (existing != definition) Log.LogError("T2 registration skipped: group ID collision: " + Id);
                return;
            }
            if (definition == null)
            {
                // A shared prefab would overwrite the game's reverse prefab -> group mapping for T1.
                templateRoot = new GameObject(Id + "-templates");
                templateRoot.SetActive(false);
                Object.DontDestroyOnLoad(templateRoot);
                var prefab = Object.Instantiate(source.associatedGameObject, templateRoot.transform, false);
                prefab.name = Id;
                prefab.SetActive(true);
                definition = Object.Instantiate(source);
                definition.name = definition.id = Id;
                definition.associatedGameObject = prefab;
                definition.recipeIngredients = new List<GroupDataItem>(source.recipeIngredients);
            }
            ___groupsData.Add(definition);
        }

        [HarmonyPostfix, HarmonyPatch(typeof(StaticDataHandler), "LoadStaticData")]
        static void VerifyRegistration()
        {
            if (definition == null) return;
            var group = GroupsHandler.GetGroupsConstructible().FirstOrDefault(g => g.GetGroupData() == definition);
            if (group == null || GroupsHandler.GetGroupsViaGameObject(definition.associatedGameObject) != group ||
                group.GetRecipe() == null || group.GetRecipe().GetIngredientsGroupInRecipe().Count != definition.recipeIngredients.Count)
            {
                Log.LogError("T2 build catalogue, prefab or recipe registration failed.");
                return;
            }
            Log.LogInfo("T2 registered in construction catalogue: " + group.GetId() + ", recipe slots=" + definition.recipeIngredients.Count);
        }

        [HarmonyPostfix, HarmonyPatch(typeof(Localization), "LoadLocalization")]
        static void Localize(Dictionary<string, Dictionary<string, string>> ___localizationDictionary)
        {
            foreach (var language in ___localizationDictionary.Values)
            {
                string text;
                language["GROUP_NAME_" + Id] = (language.TryGetValue("GROUP_NAME_" + Original, out text) && !string.IsNullOrEmpty(text)
                    ? text : "Launch Platform") + " T2";
                if (language.TryGetValue("GROUP_DESC_" + Original, out text)) language["GROUP_DESC_" + Id] = text;
            }
        }

        internal static IEnumerable<int> PlacedIds(WorldObjectsHandler world, PlanetData planet)
        {
            return world.GetConstructedWorldObjects().Where(w => definition != null && w.GetGroup().GetGroupData() == definition
                && w.GetIsPlaced() && w.GetPlanetHash() == planet.GetPlanetHash()).Select(w => w.GetId()).OrderBy(id => id);
        }
    }
}
