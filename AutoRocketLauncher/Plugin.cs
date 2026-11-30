using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using System.Linq;
using SpaceCraft;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AutoRocketLauncher
{
    [BepInPlugin("mitelin.planetcrafter.autorocketlauncher", "Auto Rocket Launcher", "0.3.1")]
    public sealed class Plugin : BaseUnityPlugin
    {
        ConfigEntry<bool> enabledScan;
        ConfigEntry<int> interval;
        float nextScan;
        string previous;
        ConfigEntry<string> rocketId;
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
            Logger.LogInfo("Auto Rocket Launcher ready. Disarmed; Ctrl+Shift+F10 requests or cancels one automatic launch.");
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
            if (!world.IsServer) { Report("Client scan disabled; run diagnostics on the host."); return; }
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
                { armedWorld = world; armedPlanet = planet; Logger.LogInfo("Armed one launch: " + rocketId.Value); }
                else Logger.LogWarning("Arming requires exactly one T2 and no remote clients.");
            }
            var stock = new NamedStock();
            bool unlocked = settings.GetCurrentGameSettings().GetEverythingUnlocked();
            string scan = Diagnostics.Scan(world, inventories, planet, groups, unlocked, stock);
            string status = armedWorld == null ? "Disarmed" : LaunchOnce.Attempt(world, planet, pads,
                groups.FirstOrDefault(g => g.GetId() == rocketId.Value), unlocked, stock, Disarm);
            Report("Launch Platform T2 [" + string.Join(", ", pads.Select(id => "#" + id).ToArray()) + "]\n" +
                scan + "\nAutomation: " + status);
        }

        void Disarm() { armedWorld = null; armedPlanet = null; }

        void Report(string message)
        {
            if (message == previous) return;
            Logger.LogInfo(message);
            previous = message;
        }
    }
}
