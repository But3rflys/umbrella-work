using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace LuaTool
{
    internal static class Installation
    {
        public static readonly string[] DataFiles = {
            "npc_abilities.json", "npc_heroes.json", "npc_units.json", "items.json", "neutral_items.json"
        };

        public static string Data(string root)
        {
            return Path.Combine(root, "assets", "data");
        }

        static bool Matches(string root)
        {
            if (!Directory.Exists(Path.Combine(root, "scripts"))) return false;
            string data = Data(root);
            return File.Exists(Path.Combine(data, "npc_abilities.json")) &&
                (File.Exists(Path.Combine(data, "npc_heroes.json")) || File.Exists(Path.Combine(data, "items.json")));
        }

        static string Normalize(string path)
        {
            DirectoryInfo dir = new DirectoryInfo(path);
            if (dir.Name.Equals("scripts", StringComparison.OrdinalIgnoreCase) && dir.Parent != null)
                dir = dir.Parent;
            else if (dir.Name.Equals("data", StringComparison.OrdinalIgnoreCase) && dir.Parent != null &&
                     dir.Parent.Name.Equals("assets", StringComparison.OrdinalIgnoreCase) && dir.Parent.Parent != null)
                dir = dir.Parent.Parent;
            if (!Matches(dir.FullName))
                throw new DirectoryNotFoundException("Invalid Umbrella root: " + path + ". Expected scripts and assets/data with game JSON files.");
            return dir.FullName;
        }

        public static IEnumerable<string> Parents(string start)
        {
            for (DirectoryInfo d = new DirectoryInfo(start); d != null; d = d.Parent) yield return d.FullName;
        }

        static List<string> Candidates()
        {
            string roaming = Environment.GetEnvironmentVariable("APPDATA");
            if (string.IsNullOrWhiteSpace(roaming)) roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            List<string> result = new List<string>();
            if (!Directory.Exists(roaming)) return result;
            foreach (string dir in Directory.GetDirectories(roaming))
            {
                try
                {
                    if ((File.GetAttributes(dir) & FileAttributes.ReparsePoint) == 0 && Matches(dir)) result.Add(dir);
                }
                catch (UnauthorizedAccessException) { }
                catch (IOException) { }
            }
            result.Sort(StringComparer.OrdinalIgnoreCase);
            return result;
        }

        public static string Resolve(string start, string explicitRoot, bool required)
        {
            if (explicitRoot != null) return Normalize(explicitRoot);
            string near = Parents(start).FirstOrDefault(Matches);
            if (near != null) return near;
            List<string> roots = Candidates();
            if (roots.Count == 1) return roots[0];
            if (roots.Count > 1)
                throw new IOException("Multiple Umbrella installations. Select one with --root:" + Environment.NewLine +
                    string.Join(Environment.NewLine, roots.ToArray()));
            if (required) throw new DirectoryNotFoundException("Umbrella not found. Pass --root with the Umbrella or scripts folder.");
            return null;
        }

        public static int Inspect(string explicitRoot, string apiDir, bool doctor)
        {
            string root = Resolve(Directory.GetCurrentDirectory(), explicitRoot, true);
            if (!doctor)
            {
                Console.WriteLine(root);
                return 0;
            }
            Console.WriteLine("ROOT: " + root);
            Console.WriteLine("SCRIPTS: " + Path.Combine(root, "scripts"));
            Console.WriteLine("DATA: " + Data(root));
            bool ok = true;
            foreach (string file in DataFiles)
            {
                bool found = File.Exists(Path.Combine(Data(root), file));
                Console.WriteLine((found ? "OK: " : "MISSING: ") + file);
                ok &= found;
            }
            foreach (string file in new[] { "db.json", "gui.json", "debug.log" })
                Console.WriteLine((File.Exists(Path.Combine(root, file)) ? "PRESENT: " : "OPTIONAL: ") + file);
            Api api = Api.Load(apiDir);
            bool complete = api.Loaded && api.Callbacks.Count > 0 && api.Enums.Count > 0 && api.MenuMethods.Count > 0 &&
                api.Modules.ContainsKey("NPC") && api.Globals.Contains("db");
            Console.WriteLine((complete ? "API: " : "INCOMPLETE API: ") + apiDir);
            Console.WriteLine(api.Extended.Revision == null ? "OPTIONAL: extended directory missing, base API only" :
                "EXTENDED: kq7v/Umbrella-API " + api.Extended.Revision.Substring(0, 8) + ", " + api.Extended.Functions +
                " additional functions");
            return ok && complete ? 0 : 1;
        }
    }
}
