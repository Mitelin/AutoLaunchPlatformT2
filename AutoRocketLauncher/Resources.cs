using System;
using System.Collections.Generic;
using System.Linq;

namespace AutoRocketLauncher
{
    public interface IResourceProvider
    {
        int GetAvailable(string itemId);
        bool HasResources(IReadOnlyDictionary<string, int> requirements);
    }

    internal sealed class ResourceSnapshot : IResourceProvider
    {
        readonly Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.Ordinal);

        public int GetAvailable(string itemId)
        {
            int amount;
            return counts.TryGetValue(itemId, out amount) ? amount : 0;
        }

        public int CountContainer(string material, IEnumerable<string> contents)
        {
            int count = contents.Count(id => id == material);
            counts[material] = checked(GetAvailable(material) + count);
            return count;
        }

        public bool HasResources(IReadOnlyDictionary<string, int> requirements)
        {
            return requirements.Count > 0 && requirements.All(r => r.Value > 0 && GetAvailable(r.Key) >= r.Value);
        }
    }

    internal sealed class MaterialNames
    {
        const string Prefix = ".rocket";
        readonly Dictionary<string, string> ids = new Dictionary<string, string>(StringComparer.Ordinal);
        readonly Dictionary<string, string> aliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public void Add(string id, string display)
        {
            ids[id] = id;
            AddAlias(id, id);
            AddAlias(display, id);
        }

        static string Key(string value)
        {
            return new string(value.Where(c => !char.IsWhiteSpace(c)).ToArray());
        }

        void AddAlias(string name, string id)
        {
            if (string.IsNullOrWhiteSpace(name)) return;
            string key = Key(name), previous;
            aliases[key] = aliases.TryGetValue(key, out previous) && previous != id ? null : id;
        }

        // False: unrelated container. True with null material: malformed or ambiguous designation.
        public bool TryReadLabel(string label, out string material)
        {
            material = null;
            if (label == null || !label.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase)) return false;
            if (label.Length <= Prefix.Length || !char.IsWhiteSpace(label[Prefix.Length])) return true;
            string name = label.Substring(Prefix.Length).Trim();
            if (!ids.TryGetValue(name, out material)) aliases.TryGetValue(Key(name), out material);
            return true;
        }
    }
}
