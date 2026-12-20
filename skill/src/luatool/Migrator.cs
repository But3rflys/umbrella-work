using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace LuaTool
{
    public static class Migrator
    {
        sealed class Edit
        {
            public int Start;
            public int End;
            public string Text;
        }

        public static int Run(string path, string prefixArg, string apiDir, bool dryRun, bool backup)
        {
            try
            {
                return Migrate(path, prefixArg, apiDir, dryRun, backup);
            }
            catch (InvalidDataException ex)
            {
                Console.WriteLine("STOPPED: " + ex.Message);
                Console.WriteLine("Nothing was changed.");
                return 1;
            }
        }

        static int Migrate(string path, string prefixArg, string apiDir, bool dryRun, bool backup)
        {
            SourceFile file = SourceFile.Read(path);
            string original = file.Text;
            string prefix = prefixArg != null ? Util.CleanPrefix(prefixArg) : Util.DefaultPrefix(Path.GetFileNameWithoutExtension(path));
            List<string> changes = new List<string>();
            Parser parser;
            Lexer lexer;
            Block root;
            try
            {
                Program.Parse(original, out parser, out lexer);
            }
            catch (LuaSyntaxException ex)
            {
                Console.WriteLine("ERROR: the script does not load, fix it first: line " + ex.Line + ": " + ex.Message);
                Console.WriteLine("Nothing was changed.");
                return 1;
            }

            string text = original;
            bool embedded = false;
            if (!Util.HasEmbeddedLocalizer(text))
            {
                text = Util.EmbedLocalizer(text);
                embedded = true;
            }
            try
            {
                root = Program.Parse(text, out parser, out lexer);
            }
            catch (LuaSyntaxException ex)
            {
                Console.WriteLine("ERROR: the script stops loading once the localizer is added: " + ex.Message);
                Console.WriteLine("Nothing was changed.");
                return 1;
            }

            Api api = Api.Load(apiDir);
            Analysis a = new Analysis(api);
            a.Run(root);
            int shift = Util.CountLines(text) - Util.CountLines(original);
            MigrationGuard.ValidateInput(a, shift);
            string locVar = a.LocVar ?? "localization";
            if (a.DictStat == null)
            {
                int suffix = 2;
                while (lexer.Tokens.Any(t => t.Type == TokenType.Name && t.Value == locVar))
                    locVar = "localization" + suffix++;
            }
            if (!a.HasWrapLibrary && a.GlobalDefs.Contains("Menu"))
                throw new InvalidDataException("the script reassigns Menu, insert the wrapper manually");
            if (a.LocalDecls.ContainsKey("qLocalization"))
                throw new InvalidDataException("a second local qLocalization declaration hides the embedded library");

            List<string> ordered = new List<string>();
            foreach (string l in new[] { "en", "ru" }.Concat(a.Languages)) if (!ordered.Contains(l)) ordered.Add(l);

            string rootSeg = null;
            if (a.Entries.Count > 0 && a.Entries.All(e => e.Path.IndexOf('.') > 0))
            {
                string first = a.Entries[0].Path.Split('.')[0];
                if (a.Entries.All(e => e.Path.Split('.')[0] == first)) rootSeg = first + ".";
            }

            Dictionary<string, string> pathMap = new Dictionary<string, string>();
            List<string> keyOrder = new List<string>();
            Dictionary<string, Dictionary<string, string>> dict = new Dictionary<string, Dictionary<string, string>>();
            bool renamed = false;
            var sources = new Dictionary<string, string>();
            foreach (DictEntry e in a.Entries)
            {
                string newKey = Flat(e.Path, prefix, rootSeg);
                string prior;
                if (sources.TryGetValue(newKey, out prior) && prior != e.Path)
                    throw new InvalidDataException("key collision: " + prior + " and " + e.Path + " both become " + newKey);
                sources[newKey] = e.Path;
                if (newKey != e.Path) renamed = true;
                pathMap[e.Path] = newKey;
                if (!dict.ContainsKey(newKey))
                {
                    dict[newKey] = new Dictionary<string, string>();
                    keyOrder.Add(newKey);
                }
                if (dict[newKey].ContainsKey(e.Lang))
                    throw new InvalidDataException("duplicate translation: " + e.Lang + " / " + e.Path);
                dict[newKey][e.Lang] = text.Substring(e.Value.Start, e.Value.End - e.Value.Start);
            }
            int fromDictionary = a.Entries.Count;
            if (renamed) MigrationGuard.ValidateRename(a, pathMap, shift);

            List<Edit> edits = new List<Edit>();
            HashSet<Node> covered = new HashSet<Node>();
            List<string> manual = new List<string>();
            List<string> notes = new List<string>();
            List<string> tabs = new List<string>();
            var changedMenuNames = new HashSet<string>();
            int fromText = 0;
            int insertPos = a.DictStat != null ? a.DictStat.End : a.LocalizerStat.End;
            bool willWrap = !a.HasWrapLibrary;
            LocalStat rawAlias = willWrap ? a.MenuAliases.Where(x => x.Start >= insertPos).OrderBy(x => x.End).LastOrDefault() : null;
            if (rawAlias != null) insertPos = rawAlias.End;
            foreach (Usage u in a.Usages)
            {
                if (a.InLocalizer(u.Arg) || a.InDictionary(u.Arg)) continue;
                StringExpr lit = u.Arg as StringExpr;
                if (lit == null || covered.Contains(lit)) continue;
                if (u.Kind != "get" && !u.WrappedKnown) continue;
                string v = lit.Value;
                string mapped;
                bool known = pathMap.TryGetValue(v, out mapped);
                if (u.Kind == "tab")
                {
                    if (known)
                    {
                        string plain = TabText(dict, mapped);
                        if (plain == null) throw new InvalidDataException("tab needs English text at line " + (lit.Line - shift));
                        if (plain != lit.Raw)
                        {
                            edits.Add(new Edit { Start = lit.Start, End = lit.End, Text = plain });
                            tabs.Add(lit.Raw + " -> " + plain);
                            changedMenuNames.Add(v);
                        }
                    }
                    else if (Util.IsCyrillic(v)) manual.Add("tab name " + lit.Raw + " is not translatable, rename it to English by hand (this resets its saved settings)");
                    covered.Add(lit);
                    continue;
                }
                if (known)
                {
                    if (mapped != v && u.Kind != "get" && u.Kind != "bindname" && !Effective(u.Receiver, willWrap, insertPos))
                        throw new InvalidDataException("renamed key would remain unwrapped at line " + (lit.Line - shift));
                    if (mapped != v || u.Kind == "bindname")
                    {
                        string expr = Util.Quote(mapped);
                        if (u.Kind == "bindname") expr = locVar + ".Get(" + expr + ")";
                        edits.Add(new Edit { Start = lit.Start, End = lit.End, Text = expr });
                        if (u.Kind == "name") changedMenuNames.Add(v);
                    }
                    covered.Add(lit);
                    continue;
                }
                if (v.Length == 0) continue;
                if (u.Kind == "get") continue;
                if (Util.KeyPattern.IsMatch(v))
                {
                    string close = Api.Suggest(v, dict.Keys);
                    if (close != null)
                    {
                        throw new InvalidDataException("unknown key '" + v + "' at line " + (lit.Line - shift) + ", did you mean '" + close + "'?");
                    }
                }
                if (u.Kind == "create")
                {
                    if (Util.IsCyrillic(v)) manual.Add("cannot tell if :Create(" + lit.Raw + ") makes a tab or a group, check it by hand");
                    covered.Add(lit);
                    continue;
                }
                if (u.WrappedKnown && !Effective(u.Receiver, willWrap, insertPos))
                {
                    throw new InvalidDataException("menu item at line " + (lit.Line - shift) + " would remain unwrapped");
                }
                string baseName = u.Base;
                if (u.Kind == "item") baseName = (u.Base ?? "items") + "_" + Util.Slug(v, 3);
                else if (baseName == null) baseName = (u.Receiver != null && u.Receiver.Kind == Kind.Tab3 ? "group_" : "") + Util.Slug(v, 3);
                string key = NewKey(prefix, baseName, dict, keyOrder);
                string lang = Util.IsCyrillic(v) ? "ru" : "en";
                dict[key][lang] = lit.Raw;
                fromText++;
                if (u.Kind == "name") changedMenuNames.Add(v);
                string replacement = u.Kind == "bindname" ? locVar + ".Get(" + Util.Quote(key) + ")" : Util.Quote(key);
                edits.Add(new Edit { Start = lit.Start, End = lit.End, Text = replacement });
                covered.Add(lit);
            }

            foreach (StringExpr find in a.FindArgs)
            {
                string mapped;
                if (changedMenuNames.Contains(find.Value) || pathMap.TryGetValue(find.Value, out mapped) && mapped != find.Value)
                    throw new InvalidDataException("Menu.Find may refer to a renamed menu item at line " + (find.Line - shift));
            }

            int wrapCount = 0;
            foreach (CallExpr w in a.WrapCalls)
            {
                if (w.Args.Count != 2 || !(w.Args[1] is BoolExpr) || !((BoolExpr)w.Args[1]).Value) continue;
                TypeInfo innerType;
                if (!a.WrapInner.TryGetValue(w, out innerType) || innerType.Kind == Kind.None || !Effective(innerType, willWrap, insertPos)) continue;
                Expr inner = w.Args[0];
                edits.Add(new Edit { Start = w.Start, End = inner.Start, Text = "" });
                edits.Add(new Edit { Start = inner.End, End = w.End, Text = "" });
                wrapCount++;
            }

            List<StringExpr> outside = new List<StringExpr>();
            foreach (StringExpr s in a.Strings)
            {
                if (covered.Contains(s) || a.InDictionary(s) || a.FindArgs.Contains(s)) continue;
                if (Util.IsCyrillic(s.Value)) outside.Add(s);
            }
            if (outside.Count <= 5)
            {
                foreach (StringExpr s in outside)
                    manual.Add("text outside the menu " + Util.Quote(Util.Short(s.Value)) + " (line " + LineOf(text, s.Start, a) + "): if players see it, move it to the dictionary and use " + locVar + ".Get");
            }
            else
            {
                List<StringExpr> firstOnLine = outside.GroupBy(s => s.Line).Select(g => g.First()).ToList();
                string lines = string.Join(", ", firstOnLine.Take(15).Select(s => LineOf(text, s.Start, a)).ToArray()) + (firstOnLine.Count > 15 ? ", ..." : "");
                string samples = string.Join(", ", outside.Take(3).Select(s => Util.Quote(Util.Short(s.Value))).ToArray());
                manual.Add(outside.Count + " texts outside the menu are in Russian, for example " + samples + " (lines " + lines + "): if players see them, move them to the dictionary and use " + locVar + ".Get");
            }

            string indent = DetectIndent(text, a);
            bool needWrapLib = !a.HasWrapLibrary;
            bool addedWrap = false;
            bool dictNeedsWrite = renamed || fromText > 0;

            Dictionary<string, List<string>> need = new Dictionary<string, List<string>>();
            string dictText = BuildDictionary(ordered, keyOrder, dict, indent, need);
            string wrapLine = "local Menu = " + locVar + ".WrapLibrary(Menu)";

            if (rawAlias != null && needWrapLib)
            {
                edits.Add(new Edit { Start = rawAlias.End, End = rawAlias.End, Text = "\n\n" + wrapLine });
                addedWrap = true;
                needWrapLib = false;
                notes.Add(rawAlias.Vars[0].Name + " (line " + LineOf(text, rawAlias.Start, a) + ") keeps the raw Menu on purpose, so WrapLibrary goes below it and the manual Wrap calls on it stay");
            }
            foreach (KeyValuePair<CallExpr, TypeInfo> reg in a.Registers)
            {
                TypeInfo rt = reg.Value;
                if (rt == null || rt.Kind == Kind.None || rt.Wrapped || !Effective(rt, willWrap, insertPos)) continue;
                throw new InvalidDataException("Register would overlap with the new wrapper at line " + (reg.Key.Line - shift));
            }

            if (a.DictStat != null)
            {
                if (dictNeedsWrite)
                {
                    Expr table = a.DictCall.Args[0];
                    edits.Add(new Edit { Start = table.Start, End = table.End, Text = dictText });
                }
                if (needWrapLib) edits.Add(new Edit { Start = a.DictStat.End, End = a.DictStat.End, Text = "\n\n" + wrapLine });
                addedWrap = addedWrap || needWrapLib;
            }
            else
            {
                int at = a.LocalizerStat.End;
                string declaration = "local " + locVar + " = qLocalization.new(" + dictText + ")";
                edits.Add(new Edit { Start = at, End = at, Text = "\n\n" + declaration + (needWrapLib ? "\n\n" + wrapLine : "") + "\n" });
                addedWrap = addedWrap || needWrapLib;
            }

            int dictAnchor = a.DictStat != null ? a.DictStat.Start : a.LocalizerStat.End;
            foreach (Expr raw in a.RawMenuCalls)
            {
                if (raw.Start < dictAnchor && !a.InLocalizer(raw))
                {
                    throw new InvalidDataException("menu created above the dictionary at line " + (raw.Line - shift));
                }
            }
            if (a.AiBridgeUnguardedLine > 0) manual.Add("ai_bridge exists only with qMCP, without it line " + LineOf(text, LineStart(text, a.AiBridgeUnguardedLine), a) + " throws an error: switch to Log.Write behind a debug switch");
            else if (a.UsesAiBridge) manual.Add("logs go through ai_bridge (qMCP), they are silent without that MCP: switch to Log.Write behind a debug switch");

            List<Edit> applied;
            foreach (Edit edit in edits)
            {
                if (edit.Start == edit.End) continue;
                Comment comment = lexer.Comments.FirstOrDefault(c => c.Start >= edit.Start && c.Start < edit.End);
                if (comment != null)
                    throw new InvalidDataException("a comment would be removed at line " + (comment.Line - shift));
                if (!dryRun || a.DictCall != null && edit.Start == a.DictCall.Args[0].Start) continue;
                string before = text.Substring(edit.Start, edit.End - edit.Start);
                changes.Add(Util.Quote(Util.Short(before)) + " -> " + Util.Quote(Util.Short(edit.Text)));
            }
            string result = Apply(text, edits, out applied);
            manual = manual.Select(m => ResolveLines(m, applied, result)).ToList();
            notes = notes.Select(m => ResolveLines(m, applied, result)).ToList();
            bool changed = result != original;
            if (changed)
            {
                MigrationGuard.ValidateResult(result, api, dict.Values.Sum(d => d.Count));
                file.Replace(result, dryRun, backup);
            }

            if (dryRun) Console.WriteLine("DRY-RUN: preview only, no files written");
            if (embedded) Console.WriteLine("LOCALIZER: embed qLocalization at the top of " + path);
            if (changed && backup) Console.WriteLine("BACKUP: " + path + ".bak");
            if (!changed)
            {
                Console.WriteLine("NOTHING TO CHANGE: " + path);
            }
            else
            {
                Console.WriteLine((dryRun ? "WOULD MIGRATE " : "MIGRATED ") + path + " (key prefix '" + prefix + "_')");
                Console.WriteLine("KEYS: " + keyOrder.Count + " total, " + fromDictionary + " entries from the old dictionary" + (renamed ? " (renamed to flat keys)" : "") + ", " + fromText + " strings taken from the code");
            }
            if (dryRun)
            {
                foreach (var pair in pathMap.Where(kv => kv.Key != kv.Value))
                    Console.WriteLine("CHANGE: dictionary " + pair.Key + " -> " + pair.Value);
                foreach (string change in changes) Console.WriteLine("CHANGE: " + change);
            }
            if (wrapCount > 0) Console.WriteLine("WRAP: removed " + wrapCount + " manual " + locVar + ".Wrap(...), the menu goes through WrapLibrary now");
            if (addedWrap) Console.WriteLine("WRAP: added " + wrapLine);
            foreach (string t in tabs) Console.WriteLine("TAB: " + t + " (tab names are not translated, so they stay plain English text)");
            if (changed && tabs.Count == 0 && a.MenuPlaces.Count > 0)
                Console.WriteLine("PLACE: the menu location is kept as it was: " + a.MenuPlaces[0].Value + (a.MenuPlaces.Count > 1 ? " (and " + (a.MenuPlaces.Count - 1) + " more Menu.Create calls, also untouched)" : ""));
            foreach (string lang in ordered)
            {
                List<string> list;
                if (need.TryGetValue(lang, out list) && list.Count > 0)
                    Console.WriteLine("NEED " + lang + (lang == "en" || lang == "ru" ? "" : " (optional)") + ": " + string.Join(", ", list.ToArray()));
            }
            foreach (string m in manual.Distinct()) Console.WriteLine("MANUAL: " + m);
            foreach (string n in notes) Console.WriteLine("NOTE: " + n);
            if (changedMenuNames.Count > 0) Console.WriteLine("NOTE: renaming menu items, groups or tabs may reset their saved values and key binds");
            Console.WriteLine("BODY starts at line " + Util.BodyLine(result) + ". Add the NEED translations, fix MANUAL items, then run check");
            return 0;
        }

        static bool Effective(TypeInfo t, bool willWrap, int insertPos)
        {
            if (t == null) return true;
            if (t.Wrapped) return true;
            return willWrap && t.GlobalRef && t.RefPos > insertPos;
        }

        static string Flat(string path, string prefix, string rootSeg)
        {
            if (path.IndexOf('.') < 0) return path;
            string p = path;
            if (rootSeg != null && p.StartsWith(rootSeg, StringComparison.Ordinal)) p = p.Substring(rootSeg.Length);
            string flat = Util.Snake(p);
            if (flat.Length == 0) throw new InvalidDataException("cannot derive a flat key for " + Util.Quote(path));
            return prefix + "_" + flat;
        }

        static string NewKey(string prefix, string baseName, Dictionary<string, Dictionary<string, string>> dict, List<string> order)
        {
            string b = Util.KeyPart(baseName);
            string key = prefix + "_" + b;
            key = Regex.Replace(key, "_+", "_");
            int n = 2;
            string candidate = key;
            while (dict.ContainsKey(candidate)) candidate = key + "_" + n++;
            dict[candidate] = new Dictionary<string, string>();
            order.Add(candidate);
            return candidate;
        }

        static string Field(string name)
        {
            var tokens = new Lexer(name).Run();
            return tokens.Count == 2 && tokens[0].Type == TokenType.Name && tokens[0].Text == name
                ? name : "[" + Util.Quote(name) + "]";
        }

        static string BuildDictionary(List<string> langs, List<string> keys, Dictionary<string, Dictionary<string, string>> dict, string indent, Dictionary<string, List<string>> need)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("{\n");
            foreach (string lang in langs)
            {
                sb.Append(indent).Append(Field(lang)).Append(" = {\n");
                foreach (string k in keys)
                {
                    string raw;
                    if (dict[k].TryGetValue(lang, out raw))
                    {
                        sb.Append(indent).Append(indent).Append(Field(k)).Append(" = ").Append(raw).Append(",\n");
                    }
                    else
                    {
                        List<string> list;
                        if (!need.TryGetValue(lang, out list)) { list = new List<string>(); need[lang] = list; }
                        list.Add(k);
                    }
                }
                sb.Append(indent).Append("},\n");
            }
            sb.Append("}");
            return sb.ToString();
        }

        static string DetectIndent(string text, Analysis a)
        {
            int start = a.LocalizerStat != null ? a.LocalizerStat.End : 0;
            int tabs = 0;
            int spaces = 0;
            int width = 4;
            foreach (Match m in Regex.Matches(text.Substring(start), @"(?m)^([ \t]+)\S"))
            {
                string ws = m.Groups[1].Value;
                if (ws[0] == '\t') tabs++;
                else
                {
                    spaces++;
                    if (spaces == 1) width = Math.Max(2, Math.Min(8, ws.Length));
                }
            }
            if (tabs == 0 && spaces == 0) return "\t";
            return tabs >= spaces ? "\t" : new string(' ', width);
        }

        static int LineStart(string text, int line)
        {
            int pos = 0;
            for (int l = 1; l < line; l++)
            {
                pos = text.IndexOf('\n', pos);
                if (pos < 0) return text.Length;
                pos++;
            }
            return pos;
        }

        static string TabText(Dictionary<string, Dictionary<string, string>> dict, string key)
        {
            Dictionary<string, string> langs;
            string raw;
            if (dict.TryGetValue(key, out langs) && langs.TryGetValue("en", out raw) && !Util.IsCyrillic(raw)) return raw;
            return null;
        }

        static string LineOf(string text, int offset, Analysis a)
        {
            return "\u0001" + offset + "\u0002";
        }

        static string ResolveLines(string message, List<Edit> applied, string result)
        {
            return Regex.Replace(message, "\u0001(\\d+)\u0002", m =>
            {
                int offset = int.Parse(m.Groups[1].Value);
                int pos = offset;
                foreach (Edit e in applied)
                {
                    int delta = e.Text.Length - (e.End - e.Start);
                    if (e.End <= offset) pos += delta;
                    else if (e.Start < offset) pos += e.Start - offset;
                }
                int line = 1;
                for (int i = 0; i < pos && i < result.Length; i++) if (result[i] == '\n') line++;
                return line.ToString();
            });
        }

        static string Apply(string text, List<Edit> edits, out List<Edit> applied)
        {
            List<Edit> sorted = edits.OrderByDescending(e => e.Start).ThenByDescending(e => e.End).ToList();
            StringBuilder sb = new StringBuilder(text);
            applied = new List<Edit>();
            int limit = int.MaxValue;
            foreach (Edit e in sorted)
            {
                if (e.End > limit)
                {
                    throw new InvalidDataException("overlapping migration edits, migrate the affected code by hand");
                }
                sb.Remove(e.Start, e.End - e.Start);
                sb.Insert(e.Start, e.Text);
                applied.Add(e);
                limit = e.Start;
            }
            return sb.ToString();
        }
    }
}
