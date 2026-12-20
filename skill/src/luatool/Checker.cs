using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace LuaTool
{
    public static class Checker
    {
        public static int Run(string path, string apiDir, string against, string dataDir, bool strict, bool json, bool explain)
        {
            string source = SourceFile.Read(path).Text;
            var report = new CheckReport(path, dataDir, source, explain);
            Parser parser;
            Lexer lexer;
            Block root;
            try
            {
                root = Program.Parse(source, out parser, out lexer);
            }
            catch (LuaSyntaxException ex)
            {
                report.Error = ex;
                report.Skipped.Add("fix the syntax error before running the remaining checks");
                return report.Write(strict, json);
            }

            Api api = Api.Load(apiDir);
            Analysis a = new Analysis(api);
            a.Run(root);

            List<string> warn = report.Warnings;
            List<string> info = report.Info;
            HashSet<string> seen = new HashSet<string>();

            if (a.LocalizerStat == null)
            {
                warn.Add(a.CallsGlobalQLocalization
                    ? "localizer is not embedded, the script needs a separate !_qLocalizer.lua: review migrate --dry-run before converting"
                    : "localizer is not embedded: review migrate --dry-run before converting");
            }
            else if (a.DictCall == null && a.NewCalls.Count == 0) warn.Add("localizer is embedded but unused: add local localization = qLocalization.new({ en = {...}, ru = {...} })");
            else if (!a.HasWrapLibrary && a.NewCalls.Count <= 1) warn.Add("Menu is not wrapped: add local Menu = " + (a.LocVar ?? "localization") + ".WrapLibrary(Menu) under the dictionary");
            bool dictKnown = a.NewCalls.Count <= 1 && (a.NewCalls.Count == 0 || a.DictCall != null);
            if (a.NewCalls.Count > 1)
                warn.Add(a.NewCalls.Count + " separate qLocalization dictionaries (lines " + string.Join(", ", a.NewCalls.Select(c => c.Line.ToString()).ToArray())
                    + "): looks like several scripts in one file, so translation keys were not checked");
            else if (a.NewCalls.Count == 1 && a.DictCall == null)
                warn.Add("line " + a.NewCalls[0].Line + ": the dictionary is built by code, not written as a table, so translation keys were not checked");

            Dictionary<string, HashSet<string>> defined = new Dictionary<string, HashSet<string>>();
            bool nested = false;
            foreach (DictEntry e in a.Entries)
            {
                HashSet<string> langs;
                if (!defined.TryGetValue(e.Path, out langs)) { langs = new HashSet<string>(); defined[e.Path] = langs; }
                langs.Add(e.Lang);
                if (e.Path.IndexOf('.') >= 0) nested = true;
            }
            if (nested) warn.Add("line " + a.DictCall.Line + ": dictionary keys are nested or dotted, widget names with dots are not saved: preview migrate --dry-run before flattening");
            TranslationChecks.Validate(a, report);
            int langCount = Math.Max(1, a.Languages.Count);

            HashSet<string> usedKeys = new HashSet<string>();
            Dictionary<string, List<KeyValuePair<int, string>>> groups = new Dictionary<string, List<KeyValuePair<int, string>>>();
            foreach (Usage u in a.Usages)
            {
                if (a.InLocalizer(u.Arg)) continue;
                StringExpr lit = u.Arg as StringExpr;
                BinaryExpr cat = u.Arg as BinaryExpr;
                if (lit == null && cat != null && cat.Op == ".." && cat.Left is StringExpr)
                {
                    string prefix = ((StringExpr)cat.Left).Value;
                    if (u.Kind != "tooltip" && u.Kind != "get" && prefix.IndexOf('.') >= 0)
                        Put(groups, seen, "dot", cat.Line, "line " + cat.Line + ": menu name built as '" + prefix + "' .. value has a dot, settings will not be saved (use _)");
                    if (dictKnown && defined.Count > 0 && !defined.Keys.Any(k => k.StartsWith(prefix, StringComparison.Ordinal)))
                        Add(warn, seen, "line " + cat.Line + ": key built as '" + prefix + "' .. value, but no dictionary key starts with '" + prefix + "'");
                    continue;
                }
                if (lit == null) continue;
                string v = lit.Value;
                switch (u.Kind)
                {
                    case "tab":
                        if (v.IndexOf('.') >= 0) Put(groups, seen, "dot", lit.Line, "line " + lit.Line + ": menu path '" + v + "' has a dot, settings will not be saved");
                        continue;
                    case "create":
                        if (v.IndexOf('.') >= 0) Put(groups, seen, "dot", lit.Line, "line " + lit.Line + ": menu name '" + v + "' has a dot, settings will not be saved (use _)");
                        if (defined.ContainsKey(v)) usedKeys.Add(v);
                        continue;
                    case "bindname":
                        Add(warn, seen, "line " + lit.Line + ": bind name '" + v + "' is not translated, pass " + (a.LocVar ?? "localization") + ".Get(\"<key>\")");
                        continue;
                }
                if (u.Kind == "name" && v.IndexOf('.') >= 0)
                    Put(groups, seen, "dot", lit.Line, "line " + lit.Line + ": menu name '" + v + "' has a dot, settings will not be saved (use _)");
                if (defined.ContainsKey(v))
                {
                    usedKeys.Add(v);
                    LocalVar into;
                    bool registered = u.Call != null && a.CreatedInto.TryGetValue(u.Call, out into) && a.Registered.Contains(into);
                    if (u.WrappedKnown && !u.Wrapped && u.Kind != "get" && a.DictCall != null && !registered)
                        Add(warn, seen, "line " + lit.Line + ": '" + v + "' is created through the global Menu, it will not be translated: build it from the wrapped Menu");
                    continue;
                }
                if (!dictKnown) continue;
                if (u.Kind == "item" && !Util.KeyPattern.IsMatch(v) && a.DictCall == null) continue;
                if (Util.KeyPattern.IsMatch(v))
                {
                    string close = defined.Count > 0 ? Api.Suggest(v, defined.Keys) : null;
                    Put(groups, seen, "key", lit.Line, "line " + lit.Line + ": key '" + v + "' has no translation" + (close != null ? " (did you mean '" + close + "'?)" : ""));
                    continue;
                }
                if (u.Kind == "get") continue;
                if (v.IndexOf('.') >= 0 && Regex.IsMatch(v, @"^[a-z][a-z0-9_]*(\.[a-z0-9_]+)+$")) continue;
                if (v.Length == 0) continue;
                Put(groups, seen, "plain", lit.Line, "line " + lit.Line + ": '" + Util.Short(v) + "' is plain text, use a translation key");
            }
            Flush(warn, groups, "dot", "menu names have a dot, settings will not be saved: preview migrate --dry-run before flattening");
            Flush(warn, groups, "key", "keys have no translation");
            Flush(warn, groups, "plain", "menu texts are plain text instead of translation keys");
            List<string> partial = defined.Keys.Where(k => defined[k].Count < langCount).OrderBy(k => k, StringComparer.Ordinal).ToList();
            if (partial.Count <= 5)
            {
                foreach (string key in partial)
                    warn.Add("line " + a.Entries.First(e => e.Path == key).Value.Line + ": key '" + key + "' is translated in " + defined[key].Count + " of " + langCount + " languages (missing " + string.Join(", ", a.Languages.Where(l => !defined[key].Contains(l)).ToArray()) + ")");
            }
            else
            {
                foreach (string lang in a.Languages)
                {
                    List<string> keys = partial.Where(k => !defined[k].Contains(lang)).ToList();
                    if (keys.Count > 0) warn.Add(keys.Count + " keys are not translated to " + lang + ": " + string.Join(", ", keys.ToArray()));
                }
            }

            foreach (Finding f in a.ApiFindings.OrderBy(x => x.Line))
            {
                if (f.Key != null && a.Guarded.Contains(f.Key)) Add(info, seen, "line " + f.Line + ": " + f.Key + " is not documented, the script checks that it exists before using it");
                else Add(warn, seen, "line " + f.Line + ": " + f.Text);
            }

            if (a.DashLines.Count > 0) warn.Add("long dash on lines " + string.Join(", ", a.DashLines.OrderBy(x => x).Take(10).Select(x => x.ToString()).ToArray()) + ": use a hyphen, comma or period");
            if (a.AiBridgeUnguardedLine > 0) warn.Add("line " + a.AiBridgeUnguardedLine + ": ai_bridge exists only with qMCP, without it this line throws an error: use Log.Write behind a debug switch");
            else if (a.UsesAiBridge) warn.Add("line " + a.AiBridgeLine + ": logs go through ai_bridge (qMCP), they are silent without that MCP: use Log.Write behind a debug switch");
            if (api.Loaded)
            {
                foreach (KeyValuePair<string, int> use in a.GlobalReads.OrderBy(x => x.Value))
                {
                    string name = use.Key;
                    if (a.GlobalDefs.Contains(name) || a.Guarded.Contains(name) || LuaGlobals.Contains(name) || api.Globals.Contains(name)) continue;
                    int callLine;
                    bool called = a.GlobalCalls.TryGetValue(name, out callLine);
                    int line = called ? Math.Min(use.Value, callLine) : use.Value;
                    List<int> decls;
                    int later = a.LocalDecls.TryGetValue(name, out decls) ? decls.Where(d => d > line).DefaultIfEmpty(0).Min() : 0;
                    int pos;
                    bool selfInit = a.GlobalReadPos.TryGetValue(name, out pos) && a.SelfInits.Any(si => si.Key == name && si.Value.Start <= pos && pos < si.Value.End);
                    if (selfInit)
                        Add(warn, seen, "line " + line + ": " + name + " is used inside its own `local " + name + " = ...`, where it is still an empty global (nil): write `local function " + name + "(...)` or declare `local " + name + "` first");
                    else if (later > 0)
                        Add(warn, seen, "line " + line + ": " + name + " is used before `local " + name + "` on line " + later + ", so here it is still an empty global (nil): move the declaration up or add `local " + name + "` before its first use");
                    else if (called)
                        Add(warn, seen, "line " + line + ": " + name + "() is called, but nothing in this file defines it: the call throws an error");
                    else
                        Add(warn, seen, "line " + line + ": " + name + " is read, but nothing in this file defines it: it is nil, indexing or calling it throws an error");
                }
            }

            CheckGameNames(a, report, seen);
            if (against != null) CompareMenus(against, api, a, warn);

            int comments = 0;
            int skipEnd = a.LocalizerStat != null ? a.LocalizerStat.End : -1;
            foreach (Comment c in lexer.Comments)
            {
                if (c.Start < skipEnd) continue;
                if (source.Substring(c.Start, Math.Min(4, c.End - c.Start)) == "---@") continue;
                comments++;
            }
            if (comments > 0) info.Add(comments + " comments: house style keeps code without explanatory comments");

            string localsText = "top-level locals: " + parser.MainMaxLocals + " (Lua allows 200 per function, keep state in tables and wrap sections in do ... end)";
            if (parser.MainMaxLocals > 150) warn.Add(localsText); else info.Add(localsText);
            foreach (KeyValuePair<int, int> fl in parser.FunctionMaxLocals)
            {
                if (fl.Value > 150) warn.Add("function at line " + fl.Key + " has " + fl.Value + " locals, the limit is 200");
            }
            if (a.ExtendedCalls.Count > 0)
                info.Add("extended API: " + string.Join(", ", a.ExtendedCalls.OrderBy(x => x).Take(5).ToArray()) +
                    (a.ExtendedCalls.Count > 5 ? " and " + (a.ExtendedCalls.Count - 5) + " more" : "") + ". Verify availability in the target build.");
            if (a.UsesPolyLine) info.Add("Render.PolyLine closes the path: last point is joined to the first");
            if (!api.Loaded) report.Skipped.Add("API reference unavailable, API calls and global names were not checked");
            else
            {
                if (api.Callbacks.Count == 0) report.Skipped.Add("missing callback declarations");
                if (api.Enums.Count == 0) report.Skipped.Add("missing enum declarations");
                if (api.MenuMethods.Count == 0) report.Skipped.Add("missing menu declarations");
            }
            report.Used = usedKeys.Count;
            report.Languages = a.Languages;
            return report.Write(strict, json);
        }

        static readonly HashSet<string> LuaGlobals = new HashSet<string>
        {
            "assert", "collectgarbage", "dofile", "error", "getmetatable", "ipairs", "load", "loadfile", "next", "pairs",
            "pcall", "print", "rawequal", "rawget", "rawlen", "rawset", "require", "select", "setmetatable", "tonumber",
            "tostring", "type", "xpcall", "unpack", "qLocalization", "ai_bridge", "Enum", "Menu",
            "string", "table", "math", "os", "io", "coroutine", "utf8", "debug", "package", "_VERSION", "_ENV", "_G", "db"
        };

        static readonly Regex ItemLiteral = new Regex(@"^item_[a-z0-9_]+$");
        static readonly Regex UnitLiteral = new Regex(@"^npc_dota_[a-z0-9_]+$");

        static void CheckGameNames(Analysis a, CheckReport report, HashSet<string> seen)
        {
            List<KeyValuePair<string, StringExpr>> names = new List<KeyValuePair<string, StringExpr>>(a.GameNames);
            HashSet<StringExpr> named = new HashSet<StringExpr>(names.Select(x => x.Value));
            foreach (StringExpr s in a.Strings)
            {
                if (named.Contains(s) || a.InDictionary(s) || a.InLocalizer(s)) continue;
                if (ItemLiteral.IsMatch(s.Value)) names.Add(new KeyValuePair<string, StringExpr>("item", s));
                else if (UnitLiteral.IsMatch(s.Value)) names.Add(new KeyValuePair<string, StringExpr>("unit", s));
            }
            if (names.Count == 0) return;
            int custom = names.RemoveAll(x => x.Value.Value.EndsWith("_custom", StringComparison.Ordinal));
            if (custom > 0) report.Info.Add(custom + " custom names ending in _custom were not checked against standard game data");
            if (names.Count == 0) return;
            if (report.Data == null)
                report.Data = GameData.Resolve(Path.GetDirectoryName(Path.GetFullPath(report.File)), null, null);
            GameData.Index index = GameData.LoadIndex(report.Data);
            if (index == null)
            {
                report.Skipped.Add("game data unavailable, run doctor or pass --data DIR");
                return;
            }
            Dictionary<string, List<KeyValuePair<int, string>>> groups = new Dictionary<string, List<KeyValuePair<int, string>>>();
            foreach (KeyValuePair<string, StringExpr> n in names)
            {
                string v = n.Value.Value;
                int line = n.Value.Line;
                string required = n.Key == "unit" && v.StartsWith("npc_dota_hero_", StringComparison.Ordinal) ? "hero" : n.Key;
                if (required != "special" && !index.Loaded.Contains(required))
                {
                    Add(report.Skipped, seen, "missing " + required + " data, names of that type were not checked");
                    continue;
                }
                IEnumerable<string> pool;
                string what;
                bool ok;
                switch (n.Key)
                {
                    case "item":
                        ok = index.Items.Contains(v) || (!named.Contains(n.Value) && index.Items.Any(i => i.StartsWith(v, StringComparison.Ordinal)));
                        pool = index.Items; what = "item";
                        break;
                    case "unit":
                        ok = index.Units.Contains(v) || index.Units.Any(i => i.StartsWith(v, StringComparison.Ordinal));
                        pool = index.Units; what = "unit or hero";
                        break;
                    case "ability":
                        ok = index.Abilities.Contains(v) || index.Items.Contains(v);
                        pool = index.Abilities.Concat(index.Items); what = "ability";
                        break;
                    default:
                        string owner;
                        HashSet<string> owned;
                        if (a.SpecialOwners.TryGetValue(n.Value, out owner))
                        {
                            if (!index.ByOwner.TryGetValue(owner, out owned))
                            {
                                if (!owner.EndsWith("_custom", StringComparison.Ordinal))
                                    Add(report.Skipped, seen, "cannot verify special values for unknown ability or item '" + owner + "'");
                                continue;
                            }
                            HashSet<string> inherited;
                            bool fromBase = index.ByOwner.TryGetValue("ability_base", out inherited) && inherited.Contains(v);
                            ok = owned.Contains(v) || fromBase;
                            pool = owned;
                            what = "AbilityValues key for " + owner;
                        }
                        else
                        {
                            ok = index.Special.Contains(v);
                            if (!ok && !index.Loaded.Contains("item"))
                            {
                                Add(report.Skipped, seen, "missing item data, cannot verify all special values");
                                continue;
                            }
                            pool = index.Special;
                            what = "special value (AbilityValues key)";
                        }
                        break;
                }
                if (ok) continue;
                string close = Api.Suggest(v, pool);
                Put(groups, seen, "game", line, "line " + line + ": " + what + " '" + v + "' is not in the game data" + (close != null ? " (did you mean '" + close + "'?)" : "") + ": look it up with luatool data find");
            }
            Flush(report.Warnings, groups, "game", "ability, item or unit names are not in the game data: look them up with luatool data find");
        }

        static void CompareMenus(string oldPath, Api api, Analysis current, List<string> warn)
        {
            Block oldRoot;
            try
            {
                Parser p;
                Lexer l;
                oldRoot = Program.Parse(SourceFile.Read(oldPath).Text, out p, out l);
            }
            catch (LuaSyntaxException ex)
            {
                warn.Add("--against: the old file does not load (line " + ex.Line + "), menu names were not compared");
                return;
            }
            Analysis old = new Analysis(api);
            old.Run(oldRoot);
            var now = MenuNames(current).GroupBy(x => x).ToDictionary(g => g.Key, g => g.Count());
            var gone = new List<string>();
            foreach (string entry in MenuNames(old))
            {
                int count;
                if (now.TryGetValue(entry, out count) && count > 0) now[entry]--;
                else gone.Add(entry);
            }
            if (gone.Count > 0)
                warn.Add(gone.Count + " menu entries were removed, moved or changed type: " + string.Join(", ", gone.Take(20).Select(g => "'" + g + "'").ToArray()) + (gone.Count > 20 ? ", ..." : "") + ". Saved settings or binds may reset. Keep the original paths or warn players");
        }

        static IEnumerable<string> MenuNames(Analysis a)
        {
            foreach (Usage u in a.Usages)
            {
                if (u.Kind != "tab" && u.Kind != "create" && u.Kind != "name") continue;
                StringExpr lit = u.Arg as StringExpr;
                if (lit != null && lit.Value.Length > 0 && !a.InLocalizer(lit)) yield return u.MenuPath ?? lit.Value;
            }
        }

        static void Add(List<string> list, HashSet<string> seen, string text)
        {
            if (seen.Add(text)) list.Add(text);
        }

        static void Put(Dictionary<string, List<KeyValuePair<int, string>>> groups, HashSet<string> seen, string group, int line, string text)
        {
            if (!seen.Add(text)) return;
            List<KeyValuePair<int, string>> list;
            if (!groups.TryGetValue(group, out list)) { list = new List<KeyValuePair<int, string>>(); groups[group] = list; }
            list.Add(new KeyValuePair<int, string>(line, text));
        }

        static void Flush(List<string> warn, Dictionary<string, List<KeyValuePair<int, string>>> groups, string group, string summary)
        {
            List<KeyValuePair<int, string>> list;
            if (!groups.TryGetValue(group, out list)) return;
            if (list.Count <= 5)
            {
                foreach (KeyValuePair<int, string> item in list) warn.Add(item.Value);
                return;
            }
            int[] lines = list.Select(x => x.Key).Distinct().OrderBy(x => x).ToArray();
            string shown = string.Join(", ", lines.Take(12).Select(x => x.ToString()).ToArray()) + (lines.Length > 12 ? ", ..." : "");
            warn.Add(list.Count + " " + summary + " (lines " + shown + ")");
        }
    }
}
