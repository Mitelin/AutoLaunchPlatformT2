using System;
using System.Collections.Generic;
using System.Linq;
using SpaceCraft;

namespace AutoRocketLauncher
{
    internal static class Diagnostics
    {
        public static string Scan(WorldObjectsHandler world, InventoriesHandler inventories, PlanetData planet,
                                  List<GroupItem> groups, bool everythingUnlocked, NamedStock stock)
        {
            var names = new MaterialNames();
            foreach (var group in groups) names.Add(group.GetId(), Readable.GetGroupName(group));
            var report = new List<string>();
            var usedInventories = new HashSet<int>();
            var materials = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var obj in world.GetConstructedWorldObjects())
            {
                if (!obj.GetIsPlaced() || obj.GetPlanetHash() != planet.GetPlanetHash() ||
                    !obj.GetGroup().GetId().StartsWith("Container", StringComparison.Ordinal)) continue;
                string material;
                var label = obj.GetText();
                if (!names.TryReadLabel(label, out material)) continue;
                string tag = "container #" + obj.GetId() + " [" + label + "]: ";
                if (material == null)
                {
                    report.Add(tag + "invalid or ambiguous material; ignored");
                    continue;
                }
                int iid = obj.GetLinkedInventoryId();
                var inventory = iid == 0 ? null : inventories.GetInventoryById(iid);
                if (inventory == null || !usedInventories.Add(iid))
                {
                    report.Add(tag + "unavailable or duplicate inventory #" + iid + "; skipped");
                    continue;
                }
                var contents = inventory.GetInsideWorldObjects();
                int count = stock.Record(inventory, material);
                report.Add(tag + count + " " + material + " (" + (contents.Count - count) + " other/locked)");
                materials.Add(material);
            }
            foreach (var material in materials) report.Add("available " + material + ": " + stock.GetAvailable(material));
            int recipes = 0;
            foreach (var group in groups)
            {
                if (!group.CanBeCraftedIn(DataConfig.CraftableIn.CraftRocket) || !group.GetCraftedInWorld()) continue;
                recipes++;
                report.Add(DescribeRecipe(group, IsVisible(group, everythingUnlocked), stock));
            }

            report.Sort(StringComparer.Ordinal);
            return "Read-only scan: " + planet.GetPlanetId() + ", inventories=" + usedInventories.Count
                + ", rocket-station world recipes=" + recipes + "\n" + string.Join("\n", report.ToArray());
        }

        internal static bool IsVisible(GroupItem group, bool everythingUnlocked)
        {
            var unlock = group.GetUnlockingInfos();
            return (unlock.GetIsUnlocked(true) || everythingUnlocked || group.GetIsGloballyUnlocked())
                && (!everythingUnlocked || unlock.GetIsAvailableOnCurrentPlanet())
                && (!group.GetHideInCrafter() || everythingUnlocked);
        }

        static string DescribeRecipe(GroupItem group, bool visible, IResourceProvider stock)
        {
            var recipe = group.GetRecipe();
            var parts = recipe == null ? null : recipe.GetIngredientsGroupInRecipe();
            string prefix = "recipe " + group.GetId() + ": ";
            if (parts == null || parts.Count == 0 || parts.Any(p => p == null))
                return prefix + "missing/incomplete recipe; skipped";
            var needs = parts.GroupBy(p => p.GetId()).ToDictionary(g => g.Key, g => g.Count());
            string status = !visible ? "locked/hidden" : stock.HasResources(needs) ? "materials ready" : "missing materials";
            return prefix + status + "; " + string.Join(", ", needs.OrderBy(r => r.Key, StringComparer.Ordinal)
                .Select(r => r.Key + " " + stock.GetAvailable(r.Key) + "/" + r.Value).ToArray());
        }
    }
}
