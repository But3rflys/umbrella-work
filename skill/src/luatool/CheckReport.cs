using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace LuaTool
{
    internal sealed class CheckReport
    {
        public readonly List<string> Warnings = new List<string>();
        public readonly List<string> Info = new List<string>();
        public readonly List<string> Skipped = new List<string>();
        public readonly string File;
        public string Data;
        public LuaSyntaxException Error;
        public int Used;
        public List<string> Languages = new List<string>();
        readonly string[] lines;

        public CheckReport(string path, string data, string source, bool explain)
        {
            File = path;
            Data = data;
            if (explain) lines = source.Split('\n');
        }

        string Context(int? line)
        {
            if (lines == null || !line.HasValue || line < 1 || line > lines.Length) return null;
            string source = lines[line.Value - 1].Trim();
            return source.Length <= 200 ? source : source.Substring(0, 197) + "...";
        }

        public int Write(bool strict, bool json)
        {
            int code = Error != null || (strict && (Warnings.Count > 0 || Skipped.Count > 0)) ? 1 : 0;
            var warnings = Warnings.Select(message =>
            {
                Match prefix = Regex.Match(message, @"^line (\d+): ");
                int? line = prefix.Success ? int.Parse(prefix.Groups[1].Value) : (int?)null;
                return new { line, message = message.Substring(prefix.Length), source = Context(line) };
            }).ToArray();
            if (json)
            {
                Program.JsonOutput(new {
                    version = Program.Version, file = File, dataDirectory = Data, exitCode = code, syntaxOk = Error == null,
                    syntaxError = Error == null ? null : new { line = Error.Line, column = Error.Column, message = Error.Message, source = Context(Error.Line) },
                    keysUsed = Used, languages = Languages, warnings, info = Info, skipped = Skipped
                });
                return code;
            }
            if (Error != null)
            {
                Console.WriteLine("SYNTAX: FAIL: line " + Error.Line + ": " + Error.Message);
                if (Context(Error.Line) != null) Console.WriteLine("    " + Context(Error.Line));
            }
            else
            {
                Console.WriteLine("SYNTAX: OK (static Lua 5.4 parser)");
                Console.WriteLine("KEYS: " + Used + " used, languages: " + string.Join(", ", Languages.ToArray()));
            }
            foreach (var w in warnings)
            {
                Console.WriteLine("WARN: " + (w.line.HasValue ? "line " + w.line + ": " : "") + w.message);
                if (w.source != null) Console.WriteLine("    " + w.source);
            }
            foreach (string i in Info) Console.WriteLine("INFO: " + i);
            foreach (string s in Skipped) Console.WriteLine("SKIPPED: " + s);
            Console.WriteLine("RESULT: " + Warnings.Count + " warnings, " + Skipped.Count + " skipped" + (Error != null ? ", invalid syntax" : ""));
            return code;
        }
    }
}
