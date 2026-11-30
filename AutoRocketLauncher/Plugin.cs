using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using System;
using System.IO;
using System.Linq;
using SpaceCraft;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AutoRocketLauncher
{
    [BepInPlugin("mitelin.planetcrafter.autorocketlauncher", "Auto Rocket Launcher", "0.4.0")]
    public sealed class Plugin : BaseUnityPlugin
    {
        ConfigEntry<bool> enabledScan;
        ConfigEntry<int> interval;
        float nextScan;
        string previous;
        ConfigEntry<string> rocketId;
        enum ControlMode { OneShot, RoundRobin }
        ConfigEntry<ControlMode> mode;
        ConfigEntry<string> plan;
        RoundRobin schedule;
        WorldObjectsHandler armedWorld;
        PlanetData armedPlanet;

        void Awake()
        {
            PlatformT2.Log = Logger;
            new Harmony(Info.Metadata.GUID).PatchAll(typeof(PlatformT2));
            enabledScan = Config.Bind("Diagnostics", "Enabled", true, "Enable the T2 controller. Scans are read-only unless a launch is armed.");
            interval = Config.Bind("Diagnostics", "IntervalSeconds", 10, new ConfigDescription(
                "Seconds between world snapshots.", new AcceptableValueRange<int>(2, 300)));
            rocketId = Config.Bind("Automation", "RocketId", "RocketHeat1", "Internal ID for the one-shot launch.");
            mode = Config.Bind("Automation", "Mode", ControlMode.OneShot, "OneShot or RoundRobin. Both start disarmed.");
            plan = Config.Bind("Automation", "Plan", "RocketHeat1:10,RocketPressure1:10",
                "Ordered ID:lifetime target pairs per save. 0 disables, * is unlimited.");
            Logger.LogInfo("Auto Rocket Launcher ready. Disarmed; Ctrl+Shift+F10 starts or stops " + mode.Value + ".");
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            bool toggle = keyboard != null && keyboard.ctrlKey.isPressed && keyboard.shiftKey.isPressed &&
                keyboard.f10Key.wasPressedThisFrame;
            if (!toggle && Time.unscaledTime < nextScan) return;
            nextScan = Time.unscaledTime + interval.Value;
            if (!enabledScan.Value) { Disarm(); Report("Diagnostics disabled."); return; }
            var world = WorldObjectsHandler.Instance;
            var inventories = InventoriesHandler.Instance;
            if (world == null || inventories == null || !world.GetHasLoadedData() || !world.GetHasInitiatedAllObjects())
            { Disarm(); Report("Waiting for a loaded world."); return; }
            if (!world.IsServer) { Disarm(); Report("Client scan disabled; run diagnostics on the host."); return; }
            var loader = Managers.GetManager<PlanetLoader>();
            var settings = Managers.GetManager<GameSettingsHandler>();
            var planet = loader == null ? null : loader.GetCurrentPlanetData();
            if (armedWorld != world || armedPlanet != planet) Disarm();
            var groups = GroupsHandler.GetGroupsItem();
            if (planet == null || settings == null || settings.GetCurrentGameSettings() == null ||
                UnlockedGroupsHandler.Instance == null || groups == null || groups.Count == 0)
            { Report("Waiting for planet and recipe data."); return; }
            var pads = PlatformT2.PlacedIds(world, planet).ToArray();
            if (pads.Length != 1 || !LaunchOnce.Solo()) Disarm();
            if (pads.Length == 0) { Report("Waiting for a constructed Launch Platform T2 on this planet."); return; }
            if (toggle && !Managers.GetManager<WindowsHandler>().GetHasUiOpen())
            {
                if (armedWorld != null) { Disarm(); Logger.LogInfo("Launch cancelled."); }
                else if (LaunchOnce.Solo() && pads.Length == 1)
                {
                    if (mode.Value == ControlMode.RoundRobin)
                    {
                        var saved = Managers.GetManager<SavedDataHandler>();
                        var slot = saved == null ? null : saved.GetCurrentSaveFileName();
                        if (string.IsNullOrWhiteSpace(slot)) { Report("Cannot arm without an active save slot."); return; }
                        var file = Path.Combine(Paths.ConfigPath, Info.Metadata.GUID, "slot-" + Uri.EscapeDataString(slot) + ".state");
                        if (!WithStateAccess(() => schedule = new RoundRobin(plan.Value, file, id =>
                            groups.Any(g => g.GetId() == id && g.CanBeCraftedIn(DataConfig.CraftableIn.CraftRocket) && g.GetCraftedInWorld())))) return;
                        if (schedule.Finished) { Report("All launch targets met: " + schedule.Progress); Disarm(); return; }
                    }
                    armedWorld = world;
                    armedPlanet = planet;
                    Logger.LogInfo("Armed " + mode.Value + ": " + (schedule == null ? rocketId.Value : schedule.Progress));
                }
                else Logger.LogWarning("Arming requires exactly one T2 and no remote clients.");
            }
            var stock = new NamedStock();
            bool unlocked = settings.GetCurrentGameSettings().GetEverythingUnlocked();
            string scan = Diagnostics.Scan(world, inventories, planet, groups, unlocked, stock);
            string status = "Disarmed";
            if (armedWorld != null && schedule == null)
                status = LaunchOnce.Attempt(world, planet, pads, groups.FirstOrDefault(g => g.GetId() == rocketId.Value),
                    unlocked, stock, Disarm, () => { });
            else if (armedWorld != null)
            {
                var active = schedule;
                string id = active.Next(candidate => {
                    var needs = LaunchOnce.Requirements(groups.FirstOrDefault(item => item.GetId() == candidate), unlocked);
                    return needs != null && stock.HasResources(needs);
                });
                status = "Waiting for eligible recipes.";
                if (id != null)
                {
                    bool attempted = false, confirmed = false;
                    if (!WithStateAccess(() => {
                        status = LaunchOnce.Attempt(world, planet, pads, groups.First(g => g.GetId() == id), unlocked, stock,
                            () => { Disarm(); active.Begin(id); attempted = true; },
                            () => { active.End(true); confirmed = true; });
                        if (attempted && !confirmed) active.End(false);
                    })) return;
                    if (confirmed && !active.Finished)
                    { schedule = active; armedWorld = world; armedPlanet = planet; }
                    if (confirmed && active.Finished) status = "All launch targets met; disarmed.";
                }
                status += " Round Robin: " + active.Progress;
            }
            Report("Launch Platform T2 [" + string.Join(", ", pads.Select(id => "#" + id).ToArray()) + "]\n" +
                scan + "\nAutomation: " + status);
        }

        bool WithStateAccess(Action action)
        {
            try { action(); return true; }
            catch (FormatException e) { Logger.LogError(e.Message); }
            catch (InvalidDataException e) { Logger.LogError(e.Message); }
            catch (IOException e) { Logger.LogError(e); }
            catch (UnauthorizedAccessException e) { Logger.LogError(e); }
            Disarm();
            return false;
        }

        void Disarm() { armedWorld = null; armedPlanet = null; schedule = null; }

        void Report(string message)
        {
            if (message == previous) return;
            Logger.LogInfo(message);
            previous = message;
        }
    }
}
