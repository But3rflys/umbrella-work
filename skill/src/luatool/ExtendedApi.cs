using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace LuaTool
{
    public sealed class ExtendedApi
    {
        public sealed class Entry
        {
            public string Kind;
            public string Text;
            public string Location;
            public string Replacement;
        }

        static readonly Regex Function = new Regex(@"^([\w.]+)([.:])(\w+)\((.*)\)(?: -> (.+))?$");
        static readonly HashSet<string> Libraries = new HashSet<string> { "math", "string", "table", "utf8" };
        public readonly HashSet<string> Types = new HashSet<string>();
        public readonly HashSet<string> Roots = new HashSet<string>();
        public readonly HashSet<string> Fields = new HashSet<string>();
        public readonly List<Entry> Entries = new List<Entry>();
        public string Revision;
        public int Functions;
        static readonly string[] Sections = { "framework", "helpers", "integrations", "runtime", "types" };

        public static bool IsLibrary(string name)
        {
            return Libraries.Contains(name);
        }

        public static ExtendedApi Read(string dir)
        {
            var catalog = new ExtendedApi();
            string folder = Path.GetFullPath(Path.Combine(dir, "..", "extended"));
            if (!Directory.Exists(folder)) return catalog;
            foreach (string section in Sections) catalog.ReadSection(Path.Combine(folder, section + ".tsv"), section);
            return catalog;
        }

        void ReadSection(string path, string section)
        {
            int start = Entries.Count;
            using (var file = new StreamReader(path, new UTF8Encoding(false, true)))
            {
                string[] header = (file.ReadLine() ?? "").Split('\t');
                int expected;
                if (header.Length != 3 || header[0] != "kq7v/Umbrella-API" || !Regex.IsMatch(header[1], "^[a-f0-9]{40}$") ||
                    !int.TryParse(header[2], out expected) || expected < 1)
                    throw new InvalidDataException("Invalid extended API header: " + path);
                if (Revision != null && Revision != header[1])
                    throw new InvalidDataException("Mixed extended API revisions: " + path);
                Revision = header[1];
                string line;
                while ((line = file.ReadLine()) != null)
                {
                    string[] parts = line.Split('\t');
                    if (parts.Length != (parts[0] == "deprecated" ? 4 : 3) || parts[1].Length == 0 || !parts[2].StartsWith(section + "/", StringComparison.Ordinal))
                        throw new InvalidDataException("Invalid API entry: " + path + ":" + (Entries.Count - start + 2));
                    Entries.Add(new Entry
                    {
                        Kind = parts[0], Text = parts[1], Location = parts[2],
                        Replacement = parts.Length == 4 ? parts[3] : null
                    });
                }
                if (Entries.Count - start != expected) throw new InvalidDataException("Incomplete extended API: " + path);
            }
        }

        public void Register(Api api)
        {
            foreach (Entry entry in Entries)
            {
                string name = entry.Text.Split(':')[0].TrimEnd('?');
                switch (entry.Kind)
                {
                    case "module":
                        if (!name.Contains(".")) Roots.Add(name);
                        Types.Add(name);
                        break;
                    case "type": Types.Add(name); break;
                    case "global": api.Globals.Add(name); break;
                    case "field": Fields.Add(name); break;
                    case "constructor":
                        name = entry.Text.Split('(')[0];
                        Roots.Add(name);
                        Types.Add(name);
                        int end = entry.Text.IndexOf(')');
                        if (end < name.Length + 1) throw new InvalidDataException("Invalid constructor at " + entry.Location);
                        Signature constructor = Api.ParseSignature(entry.Text.Substring(name.Length + 1, end - name.Length - 1), entry.Text);
                        constructor.ResultType = name;
                        constructor.Results = 1;
                        constructor.Source = entry.Location;
                        api.AddSignature(name, "", constructor);
                        break;
                    case "instance-call":
                    case "deprecated":
                    case "function":
                    case "overload":
                        AddFunction(api, entry);
                        break;
                    default: throw new InvalidDataException("Unknown extended API entry at " + entry.Location);
                }
            }
            if (Revision != null && Functions == 0) throw new InvalidDataException("Empty extended API");
            api.Globals.UnionWith(Roots);
        }

        void AddFunction(Api api, Entry entry)
        {
            Match match = Function.Match(entry.Text);
            if (!match.Success) throw new InvalidDataException("Invalid API declaration at " + entry.Location);
            string owner = match.Groups[1].Value;
            string name = match.Groups[3].Value;
            if (IsLibrary(owner)) Roots.Add(owner);
            List<Signature> existing = api.Signatures(owner, name);
            if (existing != null && existing[0].Source == null) return;
            if (entry.Kind != "overload") Functions++;
            Signature sig = Api.ParseSignature(match.Groups[4].Value, entry.Text);
            sig.Source = entry.Location;
            sig.Replacement = entry.Replacement;
            sig.Receiver = match.Groups[2].Value == ":";
            string results = match.Groups[5].Value;
            if (results.Length > 0)
            {
                string[] values = results.Split(',');
                sig.Results = values.Length;
                sig.ResultType = values[0].Replace("|nil", "");
            }
            api.AddSignature(owner, name, sig);
        }
    }
}
