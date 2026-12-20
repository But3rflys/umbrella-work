using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace LuaTool
{
    static class MigrationGuard
    {
        public static void ValidateInput(Analysis a, int shift)
        {
            if (a.LocalizerStat == null)
                throw new InvalidDataException("cannot locate the embedded qLocalization block");
            if (a.NewCalls.Count > 1)
                throw new InvalidDataException("multiple qLocalization dictionaries, split the scripts or migrate them by hand");
            if (a.NewCalls.Count == 0) return;
            if (a.DictCall == null || a.DictCall.Args.Count != 1)
                throw new InvalidDataException("the dictionary must be a single literal table");
            if (a.DictStat == null || a.DictStat.Values.Count != 1 || !a.Root.Stats.Contains(a.DictStat))
                throw new InvalidDataException("the dictionary must be assigned directly to one top-level local");
            ValidateFields((TableExpr)a.DictCall.Args[0], 0, shift);
        }

        static void ValidateFields(TableExpr table, int depth, int shift)
        {
            if (depth > 1 && table.Fields.Count == 0)
                throw new InvalidDataException("empty nested dictionary at line " + (table.Line - shift));
            var names = new HashSet<string>();
            foreach (TableField field in table.Fields)
            {
                StringExpr key = field.Key as StringExpr;
                string name = field.Name ?? (key != null ? key.Value : null);
                if (string.IsNullOrEmpty(name))
                    throw new InvalidDataException("computed or empty dictionary key at line " + (field.Value.Line - shift));
                if (!names.Add(name))
                    throw new InvalidDataException("duplicate dictionary field " + Util.Quote(name) + " at line " + (field.Value.Line - shift));
                TableExpr sub = field.Value as TableExpr;
                if (sub != null) ValidateFields(sub, depth + 1, shift);
                else if (depth == 0 || !(field.Value is StringExpr))
                    throw new InvalidDataException("expected literal language tables and translation strings at line " + (field.Value.Line - shift));
            }
        }

        public static void ValidateRename(Analysis a, Dictionary<string, string> paths, int shift)
        {
            if (a.Registers.Count > 0)
                throw new InvalidDataException("manual Register calls need to be updated alongside the dictionary");
            foreach (Usage u in a.Usages)
            {
                StringExpr lit = u.Arg as StringExpr;
                if (lit == null)
                {
                    if (u.Kind == "bindname" && a.Usages.Any(get => get.Kind == "get" && get.Call == u.Arg)) continue;
                    throw new InvalidDataException("dynamic key at line " + (u.Arg.Line - shift) + " cannot be renamed safely");
                }
                string replacement;
                if ((!u.WrappedKnown && u.Kind != "get" || u.Kind == "create") &&
                    paths.TryGetValue(lit.Value, out replacement) && replacement != lit.Value)
                    throw new InvalidDataException("ambiguous menu key at line " + (lit.Line - shift));
            }
        }

        public static void ValidateResult(string result, Api api, int entries)
        {
            Parser parser;
            Lexer lexer;
            Block root;
            try
            {
                root = Program.Parse(result, out parser, out lexer);
            }
            catch (LuaSyntaxException ex)
            {
                throw new InvalidDataException("migration would produce invalid Lua on line " + ex.Line + ": " + ex.Message);
            }
            var analysis = new Analysis(api);
            analysis.Run(root);
            ValidateInput(analysis, 0);
            if (analysis.DictStat == null || !analysis.HasWrapLibrary || analysis.Entries.Count != entries)
                throw new InvalidDataException("cannot verify the generated dictionary or menu wrapper");
        }
    }
}
