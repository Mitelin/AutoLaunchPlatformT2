using System;
using System.Collections.Generic;
using AutoRocketLauncher;

internal static class ResourcesTest
{
    static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    static void Main()
    {
        var names = new MaterialNames();
        names.Add("SuperAlloy", "Super slitina");
        names.Add("Other", "Shared");
        names.Add("Another", "Shared");
        string id;
        foreach (var label in new[] { ".rocket Super Alloy", ".rocket SuperAlloy", ".ROCKET super slitina " })
            Check(names.TryReadLabel(label, out id) && id == "SuperAlloy", label);
        foreach (var label in new[] { ".rocket", ".rocketSteel", ".rocket Shared", ".rocket Unknown" })
            Check(names.TryReadLabel(label, out id) && id == null, label);
        Check(!names.TryReadLabel("normal chest", out id), "Unrelated chest");

        var inventory = new ResourceSnapshot();
        var recipe = new Dictionary<string, int> { { "Iron", 3 }, { "Cobalt", 1 } };
        inventory.CountContainer("Iron", new[] { "Iron", "Cobalt", "Iron" });
        inventory.CountContainer("Iron", new[] { "Iron" });
        Check(inventory.GetAvailable("Iron") == 3 && inventory.GetAvailable("Cobalt") == 0,
            "Aggregate same material, exclude misfiled cobalt");
        Check(!inventory.HasResources(recipe), "Short one ingredient");
        inventory.CountContainer("Cobalt", new[] { "Cobalt" });
        Check(inventory.HasResources(recipe), "Exactly enough for repeated ingredient");
        Check(!inventory.HasResources(new Dictionary<string, int>()), "No free empty recipe");
        var afterRename = new ResourceSnapshot();
        afterRename.CountContainer("Cobalt", new[] { "Iron", "Cobalt", "Iron" });
        Check(!afterRename.HasResources(recipe) && afterRename.GetAvailable("Iron") == 0,
            "Rebuilt snapshot must not retain old label or destroyed containers");
        Console.WriteLine("Material resolution, aggregation and recipe eligibility: PASS");
    }
}
