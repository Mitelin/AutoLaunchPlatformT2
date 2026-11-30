using System;
using System.Collections.Generic;
using System.IO;
using AutoRocketLauncher;

internal static class ResourcesTest
{
    static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    static void Main()
    {
        TestSchedule();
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

    static void TestSchedule()
    {
        string dir = Path.Combine(Path.GetTempPath(), "ARL-" + Guid.NewGuid().ToString("N"));
        string file = Path.Combine(dir, "slot.state");
        const string plan = "Heat:10,Pressure:50,Map:*,Off:0";
        Func<RoundRobin> load = () => new RoundRobin(plan, file, id => true);
        try
        {
            var s = load();
            Check(s.Next(id => false) == null && !s.Finished, "Shortages must not finish the schedule");
            Check(s.Next(id => id != "Heat") == "Pressure", "Skip unavailable rocket");
            s.Begin("Pressure"); s.End(false);
            Check(load().Next(id => true) == "Heat", "Failed launch must not move cursor");
            s.Begin("Heat"); s.End(true);
            s = load();
            Check(s.Next(id => true) == "Pressure", "Resume after confirmed rocket");
            s.Begin("Pressure"); s.End(true);
            Check(s.Next(id => true) == "Map", "Rotate to unlimited rocket");
            s.Begin("Map"); s.End(true);
            Check(s.Next(id => true) == "Heat", "Skip disabled rocket on wrap");
            for (int i = 1; i < 10; i++) { s.Begin("Heat"); s.End(true); }
            for (int i = 1; i < 50; i++) { s.Begin("Pressure"); s.End(true); }
            Check(load().Next(id => true) == "Map", "Never exceed finite limits");
            Check(new RoundRobin("Heat:10,Pressure:50", file, id => true).Finished, "Finite queue is exhausted");
            Check(new RoundRobin("Heat:10", Path.Combine(dir, "other.state"), id => true).Next(id => true) == "Heat", "World isolation");
            s.Begin("Map");
            bool blocked = false;
            try { load(); } catch (InvalidDataException) { blocked = true; }
            Check(blocked, "Uncertain launch after interruption must block automatic retry");
            Console.WriteLine("Round Robin limits, skip, resume and interrupted launch: PASS");
        }
        finally { if (File.Exists(file)) File.Delete(file); if (Directory.Exists(dir)) Directory.Delete(dir); }
    }
}
