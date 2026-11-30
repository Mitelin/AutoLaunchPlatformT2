using System;
using System.Collections.Generic;
using System.Linq;
using SpaceCraft;

namespace AutoRocketLauncher
{
    internal sealed class Ingredient
    {
        internal readonly WorldObject Item;
        internal readonly Inventory Source;
        internal Ingredient(WorldObject item, Inventory source) { Item = item; Source = source; }
    }

    internal interface ILaunchStock : IResourceProvider
    {
        List<Ingredient> Select(IReadOnlyDictionary<string, int> needs);
    }

    internal sealed class RecipePayment
    {
        internal readonly List<Ingredient> Detached = new List<Ingredient>();

        internal bool Take(IEnumerable<Ingredient> plan)
        {
            foreach (var i in plan)
            {
                if (i.Item.GetIsLockedInInventory() || !i.Source.RemoveItem(i.Item)) return false;
                Detached.Add(i);
            }
            return true;
        }

        internal void Restore(Action<string> error)
        {
            foreach (var i in Detached)
                if (!i.Source.AddItem(i.Item, false))
                    error("Cannot restore item #" + i.Item.GetId() + " to inventory #" + i.Source.GetId() + "; restore the test backup.");
        }
    }

    internal sealed class NamedStock : ILaunchStock
    {
        readonly ResourceSnapshot counts = new ResourceSnapshot();
        readonly List<Ingredient> items = new List<Ingredient>();
        readonly HashSet<int> seen = new HashSet<int>();

        internal int Record(Inventory inventory, string material)
        {
            var matching = inventory.GetInsideWorldObjects().Where(w => !w.GetIsLockedInInventory()
                && w.GetGroup().GetId() == material && seen.Add(w.GetId())).ToList();
            items.AddRange(matching.Select(w => new Ingredient(w, inventory)));
            return counts.CountContainer(material, matching.Select(w => w.GetGroup().GetId()));
        }

        public int GetAvailable(string id) { return counts.GetAvailable(id); }
        public bool HasResources(IReadOnlyDictionary<string, int> needs) { return counts.HasResources(needs); }
        public List<Ingredient> Select(IReadOnlyDictionary<string, int> needs)
        {
            if (!HasResources(needs)) return null;
            return needs.SelectMany(r => items.Where(i => i.Item.GetGroup().GetId() == r.Key).Take(r.Value)).ToList();
        }
    }
}
