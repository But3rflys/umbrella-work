using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace LuaTool
{
    internal static class TranslationChecks
    {
        static readonly Regex Format = new Regex(@"%%|%[-+#0]*\d*(?:\.\d+)?([cdiouxXaAeEfgGpqsu])");

        static string Signature(string text)
        {
            return string.Join(" ", Format.Matches(text).Cast<Match>()
                .Where(m => m.Value != "%%").Select(m => "%" + m.Groups[1].Value).ToArray());
        }

        static void ValidateFields(TableExpr table, bool languages, CheckReport report)
        {
            var fields = new HashSet<string>();
            foreach (TableField f in table.Fields)
            {
                string key = f.Name ?? (f.Key is StringExpr ? ((StringExpr)f.Key).Value : null);
                string at = "line " + f.Value.Line + ": ";
                if (key == null)
                {
                    report.Skipped.Add(at + "computed dictionary key, verify its translations manually");
                    continue;
                }
                if (!fields.Add(key)) report.Warnings.Add(at + "duplicate dictionary field '" + key + "'");
                if (string.IsNullOrWhiteSpace(key)) report.Warnings.Add(at + "empty dictionary key");
                if (f.Value is TableExpr) ValidateFields((TableExpr)f.Value, false, report);
                else if (languages) report.Warnings.Add(at + "expected a language table for '" + key + "'");
                else if (f.Value is NilExpr || f.Value is NumberExpr || f.Value is BoolExpr || f.Value is FunctionExpr)
                    report.Warnings.Add(at + "translation for '" + key + "' must be a string");
            }
        }

        static void ValidateMenuTranslations(Analysis a, CheckReport report)
        {
            var translations = a.Usages.Where(u => u.Kind == "get" && u.Call != null && u.Arg is StringExpr)
                .ToLookup(u => u.Call, u => ((StringExpr)u.Arg).Value);
            var variants = new HashSet<string>(a.Entries.Where(e => e.Value is StringExpr)
                .GroupBy(e => e.Path).Where(g => g.Select(e => ((StringExpr)e.Value).Value).Distinct().Count() > 1)
                .Select(g => g.Key));
            var reported = new HashSet<Expr>();
            foreach (Usage u in a.Usages)
            {
                if (!u.AtLoad || !u.Wrapped || u.Call == null) continue;
                string key = translations[Analysis.Unparen(u.Arg)].FirstOrDefault();
                if (key == null) continue;
                string at = "line " + u.Arg.Line + ": ";
                if (u.Kind == "bindname")
                {
                    if (variants.Contains(key) &&
                        !a.Usages.Any(v => v.Kind == "bindname" && !v.AtLoad && v.Receiver == u.Receiver))
                        report.Warnings.Add(at + "bind name '" + key + "' is translated once. Refresh :Properties on language changes.");
                    continue;
                }
                if (u.Kind != "tooltip" && u.Kind != "item" && u.Kind != "name") continue;
                if (!reported.Add(u.Call)) continue;
                string what = u.Kind == "item" ? "Combo items" : u.Kind == "tooltip" ? "ToolTip" : "menu label";
                report.Warnings.Add(at + what + " received translated text. Pass the key " + Util.Quote(key) +
                    " directly so qLocalizer can update it on language changes.");
            }
        }

        public static void Validate(Analysis a, CheckReport report)
        {
            if (a.DictCall == null || a.NewCalls.Count != 1) return;
            ValidateFields((TableExpr)a.DictCall.Args[0], true, report);
            ValidateMenuTranslations(a, report);
            foreach (string lang in new[] { "en", "ru" })
                if (!a.Languages.Contains(lang)) report.Warnings.Add("line " + a.DictCall.Line + ": missing language table '" + lang + "'");
            foreach (var group in a.Entries.GroupBy(e => e.Path))
            {
                var en = group.FirstOrDefault(e => e.Lang == "en" && e.Value is StringExpr);
                if (en == null) continue;
                string expected = Signature(((StringExpr)en.Value).Value);
                foreach (var translation in group.Where(e => e.Lang != "en" && e.Value is StringExpr))
                {
                    string actual = Signature(((StringExpr)translation.Value).Value);
                    if (expected != actual)
                        report.Warnings.Add("line " + translation.Value.Line + ": format mismatch for '" + group.Key + "': en '" +
                            expected + "', " + translation.Lang + " '" + actual + "'. Match placeholders and order, use %% for a literal percent in string.format.");
                }
            }
        }
    }
}
