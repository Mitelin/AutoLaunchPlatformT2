using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace AutoRocketLauncher
{
    internal sealed class RoundRobin
    {
        readonly List<string> order = new List<string>();
        readonly Dictionary<string, long> limits = new Dictionary<string, long>();
        readonly Dictionary<string, long> counts = new Dictionary<string, long>();
        readonly string file;
        string last = "", pending = "";

        static bool ValidId(string id) { return Regex.IsMatch(id, @"\A[A-Za-z0-9_-]+\z"); }
        static bool Number(string s, out long n)
        {
            return long.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out n);
        }

        internal RoundRobin(string plan, string file, Func<string, bool> knownRocket)
        {
            this.file = file;
            foreach (var entry in plan.Split(','))
            {
                var pair = entry.Split(':').Select(s => s.Trim()).ToArray();
                long limit = -1;
                if (pair.Length != 2 || !ValidId(pair[0]) || !knownRocket(pair[0]) || limits.ContainsKey(pair[0]) ||
                    (pair[1] != "*" && !Number(pair[1], out limit)))
                    throw new FormatException("Invalid or duplicate rocket entry: " + entry);
                order.Add(pair[0]);
                limits.Add(pair[0], limit);
            }
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            string[] lines;
            try { lines = File.ReadAllLines(file); }
            catch (FileNotFoundException) { return; } // First run for this save slot.
            if (lines.Length < 3 || lines[0] != "ARL1" || (lines[1] != "" && !ValidId(lines[1])) ||
                (lines[2] != "" && !ValidId(lines[2]))) throw new InvalidDataException("Invalid schedule state: " + file);
            last = lines[1];
            pending = lines[2];
            foreach (var line in lines.Skip(3))
            {
                var pair = line.Split(':');
                long n;
                if (pair.Length != 2 || !ValidId(pair[0]) || counts.ContainsKey(pair[0]) || !Number(pair[1], out n))
                    throw new InvalidDataException("Invalid schedule counters: " + file);
                counts.Add(pair[0], n);
            }
            if (pending.Length != 0) throw new InvalidDataException("Unresolved launch of " + pending + "; inspect world and journal: " + file);
        }

        long Count(string id) { long n; return counts.TryGetValue(id, out n) ? n : 0; }
        bool Remaining(string id) { return limits[id] < 0 || Count(id) < limits[id]; }
        internal bool Finished { get { return !order.Any(Remaining); } }
        internal string Progress { get { return string.Join(", ", order.Select(id => id + " " + Count(id) + "/" +
            (limits[id] < 0 ? "*" : limits[id].ToString(CultureInfo.InvariantCulture))).ToArray()); } }

        internal string Next(Func<string, bool> eligible)
        {
            if (pending.Length != 0) throw new InvalidOperationException("Launch already pending.");
            int start = order.IndexOf(last) + 1;
            for (int i = 0; i < order.Count; i++)
            {
                string id = order[(start + i) % order.Count];
                if (Remaining(id) && eligible(id)) return id;
            }
            return null;
        }

        internal void Begin(string id)
        {
            if (pending.Length != 0 || !Remaining(id)) throw new InvalidOperationException("Invalid launch reservation.");
            pending = id;
            Save();
        }

        internal void End(bool confirmed)
        {
            if (pending.Length == 0) throw new InvalidOperationException("No launch reservation.");
            if (confirmed) { counts[pending] = checked(Count(pending) + 1); last = pending; }
            pending = "";
            Save();
        }

        void Save()
        {
            var lines = new List<string> { "ARL1", last, pending };
            lines.AddRange(counts.Select(c => c.Key + ":" + c.Value.ToString(CultureInfo.InvariantCulture)));
            var tmp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var stream = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
                {
                    foreach (var line in lines) writer.WriteLine(line);
                    writer.Flush();
                    stream.Flush(true);
                }
                if (File.Exists(file)) File.Replace(tmp, file, null);
                else File.Move(tmp, file);
            }
            finally { File.Delete(tmp); }
        }
    }
}
