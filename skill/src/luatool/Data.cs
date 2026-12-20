using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace LuaTool
{
    public sealed class JsonObject : List<KeyValuePair<string, object>>
    {
        public object Get(string key)
        {
            foreach (KeyValuePair<string, object> kv in this) if (kv.Key == key) return kv.Value;
            return null;
        }
    }

    static class GameJson
    {
        public static JsonObject Read(string path)
        {
            var parser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            try
            {
                object raw = parser.DeserializeObject(File.ReadAllText(path, Encoding.UTF8));
                JsonObject result = ConvertValue(raw) as JsonObject;
                if (result == null) throw new FormatException("Expected an object");
                return result;
            }
            catch (Exception ex)
            {
                if (!(ex is ArgumentException || ex is InvalidOperationException || ex is FormatException)) throw;
                throw new FormatException(path + ": " + ex.Message, ex);
            }
        }

        static object ConvertValue(object value)
        {
            var map = value as IDictionary<string, object>;
            if (map == null)
                return value == null || value is Array ? null : Convert.ToString(value, CultureInfo.InvariantCulture);
            JsonObject result = new JsonObject();
            foreach (var item in map)
                result.Add(new KeyValuePair<string, object>(item.Key, ConvertValue(item.Value)));
            return result;
        }
    }

    public static class GameData
    {
        const string Usage =
            "luatool data ability <name>   ability or item: behavior, cast point, cooldown, AbilityValues\n" +
            "luatool data item <name>      item\n" +
            "luatool data unit <name>      unit or hero: abilities and stats\n" +
            "luatool data find <text>      names that contain the text\n" +
            "  --root <dir> or --data <dir>   Umbrella root or game JSON directory";

        static readonly Regex Noise = new Regex(
            "^(Model|ModelScale|VersusScale|LoadoutScale|SpectatorLoadoutScale|SoundSet|IdleExpression|PickSound|BanSound|" +
            "HeroSelectSoundEffect|GibType|workshop_guide_name|LastHitChallengeRival|Adjectives|NameAliases|SimilarHeroes|" +
            "HeroOrderID|HeroUnlockOrder|new_player_enable|CMEnabled|AbilityDraftAbilities|AbilitySound|RenderablePortrait|" +
            "ItemSlots|Bot|GameSoundsFile|VoiceFile|IdleSoundLoop|particle_folder|precache|Portrait.*|.*Sound.*|.*Particle.*|" +
            "MinimapIcon.*|HealthBarOffset.*|ConsideredHero|DisableWearables|Creature|ImmuneToOmnislash|" +
            "RingRadius|HasInventory|SelectionGroup|SelectOnSpawn|IgnoreAddSummonedToSelection|Role|Rolelevels|Complexity|" +
            "party_hat_effects|showcase_attachments|FightRecapLevel|ItemDeclarations|ItemShopTags|Suggest.*)$");

        sealed class Source
        {
            public string File;
            public string Kind;
            public JsonObject Entries;
        }

        public static int Run(string[] args)
        {
            string dirArg = null, root = null;
            List<string> rest = new List<string>();
            for (int i = 1; i < args.Length; i++)
            {
                if (args[i] == "--data" || args[i] == "--root")
                {
                    if (dirArg != null || root != null) throw new ArgumentException("Choose one data location.");
                    if (i + 1 >= args.Length || string.IsNullOrWhiteSpace(args[i + 1]) || args[i + 1].StartsWith("--"))
                        throw new ArgumentException("Missing directory for " + args[i]);
                    if (args[i] == "--root") root = args[++i]; else dirArg = args[++i];
                    continue;
                }
                if (args[i].StartsWith("--")) throw new ArgumentException("Unexpected option: " + args[i]);
                rest.Add(args[i]);
            }
            if (rest.Count < 2)
            {
                Console.WriteLine(Usage);
                return rest.Count == 0 ? 0 : 2;
            }
            string kind = rest[0].ToLowerInvariant();
            string name = string.Join(" ", rest.Skip(1).ToArray()).Trim();
            if (kind == "hero") kind = "unit";
            if (name.Length == 0 || !new[] { "ability", "item", "unit", "find" }.Contains(kind))
                throw new ArgumentException(Usage);
            string dir = Resolve(Directory.GetCurrentDirectory(), root, dirArg);
            if (dir == null)
            {
                Console.WriteLine("DATA not found. Use locate or --data DIR.");
                return 2;
            }

            List<Source> sources = new List<Source>();
            if (kind == "ability" || kind == "find") { Load(sources, dir, "npc_abilities.json", "DOTAAbilities", "ability"); }
            if (kind == "ability" || kind == "item" || kind == "find") { Load(sources, dir, "items.json", "DOTAAbilities", "item"); }
            if (kind == "unit" || kind == "find")
            {
                Load(sources, dir, "npc_heroes.json", "DOTAHeroes", "hero");
                Load(sources, dir, "npc_units.json", "DOTAUnits", "unit");
            }
            if (sources.Count == 0)
                throw new FileNotFoundException("Missing " + kind + " data in " + dir + ". Run doctor to check game data.");

            if (kind == "find")
            {
                string needle = name.ToLowerInvariant();
                List<string> hits = new List<string>();
                foreach (Source src in sources)
                    foreach (KeyValuePair<string, object> e in src.Entries)
                        if (e.Value is JsonObject && e.Key.ToLowerInvariant().Contains(needle)) hits.Add(src.Kind + " " + e.Key);
                Console.WriteLine("FOUND " + hits.Count + " names with '" + name + "'" + (hits.Count > 60 ? ", first 60" : ""));
                foreach (string h in hits.Take(60)) Console.WriteLine(h);
                return hits.Count == 0 ? 1 : 0;
            }

            foreach (Source src in sources)
            {
                JsonObject entry = src.Entries.Get(name) as JsonObject;
                if (entry == null) continue;
                Console.WriteLine("DATA " + src.Kind + " " + name + " (" + src.File + ")");
                List<string> lines = new List<string>();
                Print(entry, "", lines, src.Kind);
                if (src.Kind == "item") NeutralTier(dir, name, lines);
                foreach (string l in lines.Take(90)) Console.WriteLine(l);
                if (lines.Count > 90) Console.WriteLine("... " + (lines.Count - 90) + " more lines");
                string baseName = src.Kind == "hero" ? "npc_dota_hero_base" : src.Kind == "unit" ? "npc_dota_units_base" : "ability_base";
                Console.WriteLine("-- fields that are missing here come from " + baseName);
                return 0;
            }

            List<string> names = sources.SelectMany(s => s.Entries.Where(e => e.Value is JsonObject).Select(e => e.Key)).ToList();
            string lower = name.ToLowerInvariant();
            List<string> close = names.Where(n => n.ToLowerInvariant().Contains(lower)).Take(15).ToList();
            string suggest = Api.Suggest(name, names);
            if (suggest != null && !close.Contains(suggest)) close.Insert(0, suggest);
            Console.WriteLine("NOT FOUND: " + name + (close.Count > 0 ? ". Close names: " + string.Join(", ", close.ToArray()) : ". Try: luatool data find <part of the name>"));
            return 1;
        }

        public sealed class Index
        {
            public readonly HashSet<string> Abilities = new HashSet<string>();
            public readonly HashSet<string> Items = new HashSet<string>();
            public readonly HashSet<string> Units = new HashSet<string>();
            public readonly HashSet<string> Special = new HashSet<string>();
            public readonly Dictionary<string, HashSet<string>> ByOwner = new Dictionary<string, HashSet<string>>();
            public readonly HashSet<string> Loaded = new HashSet<string>();
        }

        public static Index LoadIndex(string dir)
        {
            if (dir == null) return null;
            Index index = new Index();
            List<Source> sources = new List<Source>();
            Load(sources, dir, "npc_abilities.json", "DOTAAbilities", "ability");
            Load(sources, dir, "items.json", "DOTAAbilities", "item");
            Load(sources, dir, "npc_heroes.json", "DOTAHeroes", "hero");
            Load(sources, dir, "npc_units.json", "DOTAUnits", "unit");
            foreach (Source src in sources)
            {
                index.Loaded.Add(src.Kind);
                foreach (KeyValuePair<string, object> e in src.Entries)
                {
                    JsonObject entry = e.Value as JsonObject;
                    if (entry == null) continue;
                    if (src.Kind == "ability") index.Abilities.Add(e.Key);
                    else if (src.Kind == "item") index.Items.Add(e.Key);
                    else index.Units.Add(e.Key);
                    JsonObject values = entry.Get("AbilityValues") as JsonObject;
                    if (src.Kind != "item" && src.Kind != "ability") continue;
                    HashSet<string> keys = new HashSet<string>();
                    if (values != null) foreach (var v in values) keys.Add(v.Key);
                    index.ByOwner[e.Key] = keys;
                    index.Special.UnionWith(keys);
                }
            }
            return index;
        }

        internal static string Resolve(string start, string root, string explicitData)
        {
            if (root != null) return Installation.Data(Installation.Resolve(start, root, true));
            if (explicitData != null)
            {
                string abs = Path.GetFullPath(explicitData);
                foreach (string dir in new[] { abs, Installation.Data(abs) })
                    if (File.Exists(Path.Combine(dir, "npc_abilities.json"))) return dir;
                throw new DirectoryNotFoundException("No npc_abilities.json at " + abs + " or its assets/data.");
            }
            foreach (string parent in Installation.Parents(start))
            {
                if (File.Exists(Path.Combine(parent, "npc_abilities.json"))) return parent;
                string nested = Installation.Data(parent);
                if (File.Exists(Path.Combine(nested, "npc_abilities.json"))) return nested;
            }
            string found = Installation.Resolve(start, null, false);
            return found == null ? null : Installation.Data(found);
        }

        static void Load(List<Source> sources, string dir, string file, string root, string kind)
        {
            string path = Path.Combine(dir, file);
            if (!File.Exists(path)) return;
            JsonObject top = GameJson.Read(path);
            JsonObject entries = top != null ? top.Get(root) as JsonObject : null;
            if (entries == null) throw new FormatException(path + ": missing object " + root);
            sources.Add(new Source { File = file, Kind = kind, Entries = entries });
        }

        static void Print(JsonObject obj, string indent, List<string> lines, string kind)
        {
            foreach (KeyValuePair<string, object> kv in obj)
            {
                if (indent.Length == 0 && Noise.IsMatch(kv.Key)) continue;
                string text = kv.Value as string;
                if (text != null)
                {
                    if (text.Length == 0) continue;
                    lines.Add(indent + kv.Key + ": " + text);
                    continue;
                }
                JsonObject child = kv.Value as JsonObject;
                if (child == null) continue;
                if (kv.Key == "Facets")
                {
                    lines.Add(indent + "Facets: " + string.Join(", ", child.Select(c => c.Key).ToArray()));
                    continue;
                }
                if (kv.Key == "AbilityValues")
                {
                    lines.Add(indent + "AbilityValues:");
                    foreach (KeyValuePair<string, object> v in child)
                    {
                        string plain = v.Value as string;
                        JsonObject rich = v.Value as JsonObject;
                        if (plain != null) { lines.Add(indent + "  " + v.Key + ": " + plain); continue; }
                        if (rich == null) continue;
                        string value = rich.Get("value") as string;
                        List<string> extra = rich.Where(r => r.Key != "value" && r.Value is string).Select(r => r.Key + " " + r.Value).ToList();
                        lines.Add(indent + "  " + v.Key + ": " + (value ?? "") + (extra.Count > 0 ? " (" + string.Join(", ", extra.ToArray()) + ")" : ""));
                    }
                    continue;
                }
                if (indent.Length >= 4) { lines.Add(indent + kv.Key + ": {...}"); continue; }
                lines.Add(indent + kv.Key + ":");
                Print(child, indent + "  ", lines, kind);
            }
        }

        static void NeutralTier(string dir, string name, List<string> lines)
        {
            string path = Path.Combine(dir, "neutral_items.json");
            if (!File.Exists(path)) return;
            JsonObject top = GameJson.Read(path);
            JsonObject neutral = top != null ? top.Get("neutral_items") as JsonObject : null;
            JsonObject tiers = neutral != null ? neutral.Get("neutral_tiers") as JsonObject : null;
            if (tiers == null) return;
            foreach (KeyValuePair<string, object> tier in tiers)
            {
                JsonObject t = tier.Value as JsonObject;
                JsonObject items = t != null ? t.Get("items") as JsonObject : null;
                if (items != null && items.Get(name) != null)
                {
                    lines.Add("NeutralTier: " + tier.Key + (t.Get("start_time") is string ? " (from " + t.Get("start_time") + ")" : ""));
                    return;
                }
            }
        }
    }
}
