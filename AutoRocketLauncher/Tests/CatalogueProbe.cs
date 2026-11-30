using System;
using System.Linq;
using System.Collections.Generic;
using BepInEx;
using SpaceCraft;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AutoRocketLauncher.Tests
{
    // Test DLL only. Exercise the real catalogue in the intro scene without opening a save.
    [BepInPlugin("mitelin.test.launchcatalogue", "Launch Catalogue Probe", "0.1.0")]
    public sealed class CatalogueProbe : BaseUnityPlugin
    {
        void Update()
        {
            if (SceneManager.GetActiveScene().name != "Intro") return;
            var data = UnityEngine.Object.FindFirstObjectByType<StaticDataHandler>();
            if (data == null) return;
            enabled = false;
            GroupsHandler.Init();
            data.LoadStaticData();
            var first = GroupsHandler.GetGroupViaId("LaunchPlatform");
            var second = GroupsHandler.GetGroupViaId("MitelinAutoLaunchPlatformT2");
            if (first == null || second == null || first == second) throw new InvalidOperationException("Missing distinct T2 group");
            var prefab = second.GetAssociatedGameObject();
            if (GroupsHandler.GetGroupsViaGameObject(first.GetAssociatedGameObject()) != first ||
                GroupsHandler.GetGroupsViaGameObject(prefab) != second ||
                !first.GetRecipe().GetIngredientsGroupInRecipe().SequenceEqual(second.GetRecipe().GetIngredientsGroupInRecipe()) ||
                !GroupsHandler.GetGroupsConstructible().Contains(second as GroupConstructible))
                throw new InvalidOperationException("T2 catalogue, prefab identities or recipe mismatch");
            var root = new GameObject("Inactive placement test");
            root.SetActive(false);
            var copy = UnityEngine.Object.Instantiate(prefab, root.transform, false);
            string title = Readable.GetGroupName(second);
            if (!copy.activeSelf || copy.GetComponentInChildren<ActionSendInSpace>(true) == null ||
                !copy.GetComponentsInChildren<ActionCrafter>(true).Any(c => c.GetCrafterIdentifier() == DataConfig.CraftableIn.CraftRocket) ||
                title != Readable.GetGroupName(first) + " T2")
                throw new InvalidOperationException("T2 copied prefab, controls or localized name mismatch: " + title);
            UnityEngine.Object.Destroy(root);
            var crafter = copy.GetComponentsInChildren<ActionCrafter>(true).Single(c => c.GetCrafterIdentifier() == DataConfig.CraftableIn.CraftRocket);
            if ((crafter.GetSpawnPosition() - copy.GetComponentInChildren<ActionSendInSpace>(true).locationGameObject.transform.position).sqrMagnitude >= 1e-7f)
                throw new InvalidOperationException("T2 craft and launch coordinates differ");
            TestRollback();
            Logger.LogInfo("Catalogue probe PASS: " + title + ", construction recipe, distinct T1/T2 prefabs and rocket controls.");
        }

        static void TestRollback()
        {
            var group = GroupsHandler.GetGroupViaId("Cobalt");
            var a = new WorldObject(1, group);
            var b = new WorldObject(2, group);
            var foreign = new WorldObject(3, GroupsHandler.GetGroupViaId("Iron"));
            var box = new Inventory(7, 5, new List<WorldObject> { a, b, foreign }, new HashSet<Group>(), new HashSet<Group>(), 0);
            var stock = new NamedStock();
            stock.Record(box, "Cobalt");
            var plan = stock.Select(new Dictionary<string, int> { { "Cobalt", 2 } });
            box.RemoveItem(b);
            var payment = new RecipePayment();
            if (payment.Take(plan) || payment.Detached.Count != 1) throw new InvalidOperationException("Partial debit not detected");
            payment.Restore(s => { throw new InvalidOperationException(s); });
            if (!box.GetInsideWorldObjects().Contains(a) || !box.GetInsideWorldObjects().Contains(foreign) ||
                box.GetInsideWorldObjects().Count != 2) throw new InvalidOperationException("Rollback lost or duplicated inventory objects");
        }
    }
}
