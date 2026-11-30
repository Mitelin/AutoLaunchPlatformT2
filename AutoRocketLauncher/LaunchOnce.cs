using System;
using System.Collections.Generic;
using System.Linq;
using SpaceCraft;
using Unity.Netcode;
using UnityEngine;

namespace AutoRocketLauncher
{
    internal static class LaunchOnce
    {
        static UnityEngine.GameObject inFlight;
        internal static bool Solo()
        {
            var net = NetworkManager.Singleton;
            return net != null && net.IsListening && net.IsHost && net.ConnectedClientsIds.Count == 1;
        }

        internal static Dictionary<string, int> Requirements(GroupItem group, bool unlocked)
        {
            if (group == null || !group.CanBeCraftedIn(DataConfig.CraftableIn.CraftRocket) ||
                !group.GetCraftedInWorld() || !Diagnostics.IsVisible(group, unlocked)) return null;
            var recipe = group.GetRecipe();
            var parts = recipe == null ? null : recipe.GetIngredientsGroupInRecipe();
            if (parts == null || parts.Count == 0 || parts.Any(p => p == null)) return null;
            return parts.GroupBy(p => p.GetId()).ToDictionary(g => g.Key, g => g.Count());
        }

        internal static string Attempt(WorldObjectsHandler world, PlanetData planet, int[] pads,
                                       GroupItem group, bool unlocked, ILaunchStock stock, Action beforeAttempt, Action confirmed)
        {
            if (!Solo() || pads.Length != 1) return "Waiting for a local host alone with exactly one T2 on this planet.";
            var needs = Requirements(group, unlocked);
            if (needs == null) return "Selected rocket unavailable or invalid recipe.";
            var plan = stock.Select(needs);
            if (plan == null) return "Waiting for the complete recipe: " + group.GetId();
            var pad = world.GetWorldObjectViaId(pads[0]);
            var go = pad == null ? null : pad.GetGameObject();
            if (go == null) return "Waiting for the loaded T2 prefab.";
            var crafter = go.GetComponentsInChildren<ActionCrafter>().FirstOrDefault(c => c.GetCrafterIdentifier() == DataConfig.CraftableIn.CraftRocket);
            var button = go.GetComponentInChildren<ActionSendInSpace>();
            if (crafter == null || crafter.cantCraft || button == null || button.locationGameObject == null)
                return "T2 controls unavailable.";
            var pos = crafter.GetSpawnPosition();
            if (pos == Vector3.zero || (pos - button.locationGameObject.transform.position).sqrMagnitude >= 1e-7f)
                return "T2 construction and launch locations do not match.";
            if ((inFlight != null && inFlight.activeInHierarchy) || world.GetWorldObjectAtPosition(pos) != null ||
                Physics.OverlapSphere(pos, 20f).Any(c => c.GetComponentInParent<MachineRocket>() != null || c.GetComponent<GhostFx>() != null))
                return "Waiting for an empty launchpad.";
            if (Managers.GetManager<WindowsHandler>().GetHasUiOpen() || PlayerBuilder.IsDuringConstruction)
                return "Waiting for construction and menus to close.";

            // All following steps run synchronously on the host main thread. No callback, save or drone tick between them.
            beforeAttempt();
            var payment = new RecipePayment();
            WorldObject rocket = null;
            bool accepted = false, sending = false;
            try
            {
                rocket = world.CreateNewWorldObject(group, WorldObjectsIdHandler.GetNewWorldObjectIdForDb(), null, true);
                rocket.SetPositionAndRotation(pos, crafter.GetSpawnRotation(), planet.GetPlanetHash());
                var spawned = world.InstantiateWorldObject(rocket, false, NetworkManager.ServerClientId);
                Physics.SyncTransforms();
                if (spawned == null || spawned.GetComponentInChildren<MachineRocket>() == null ||
                    world.GetWorldObjectAtPosition(pos) != rocket) return "Spawn failed identity check; aborting.";
                if (!payment.Take(plan)) return "Ingredient changed; rolling back.";
                sending = true;
                accepted = button.SendRocket();
                sending = false;
                if (!accepted) return "Vanilla SendRocket rejected the launch; rolling back.";
                inFlight = spawned;
            }
            finally
            {
                // Vanilla resets the rocket's placement before awarding its effect. Never refund a partially applied launch.
                if (accepted || (sending && rocket != null && !rocket.GetIsPlaced()))
                {
                    foreach (var i in payment.Detached) world.DestroyWorldObject(i.Item, false);
                    foreach (var i in payment.Detached) i.Source.PropagateModification(i.Item, false);
                    foreach (var inv in payment.Detached.Select(i => i.Source).Distinct()) inv.RefreshDisplayerContent();
                    if (!accepted) PlatformT2.Log.LogError("Vanilla launch threw after moving the rocket; payment retained, no automatic retry.");
                }
                else
                {
                    try { if (rocket != null) world.DestroyWorldObject(rocket, true); }
                    finally { payment.Restore(PlatformT2.Log.LogError); }
                }
            }
            PlatformT2.Log.LogInfo("Launch confirmed by SendRocket: " + group.GetId() + " #" + rocket.GetId()
                + ", T2 #" + pads[0] + ", charged " + payment.Detached.Count + " items.");
            // Solo equivalent of the successful vanilla SendInSpaceClientRpc.
            try
            {
                button.IgniteRocket();
                world.AddOneToTotalCraft();
            }
            finally { confirmed(); }
            return "One launch completed.";
        }
    }
}
