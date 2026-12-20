using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace LuaTool
{
    internal static class ScriptLog
    {
        const string ImageMiss = "Failed to load image from DOTA dir:";
        static readonly Regex Tag = new Regex(@"^\[[^\]\r\n]+\]");

        public static int Read(string path, string explicitRoot)
        {
            string full = Path.GetFullPath(path);
            string start = Path.GetDirectoryName(full);
            string name = Path.GetFileName(full);
            var fileMatch = new Regex(@"(?<![\p{L}\p{N}_.\-])" + Regex.Escape(name) + @"(?![\p{L}\p{N}_.\-])",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            var literals = new Lexer(SourceFile.Read(full).Text).Run()
                .Where(t => t.Type == TokenType.String).Select(t => t.Value).Distinct().ToList();
            var tags = literals.Select(s => Tag.Match(s)).Where(m => m.Success && m.Value != "[qLocalization]")
                .Select(m => m.Value).Distinct().ToList();
            var prefixes = literals.Where(s => s.StartsWith("panorama/", StringComparison.OrdinalIgnoreCase)).ToList();

            string parent = Path.GetDirectoryName(start);
            string root = explicitRoot == null && parent != null && File.Exists(Path.Combine(parent, "debug.log"))
                ? parent : Installation.Resolve(start, explicitRoot, true);
            string file = Path.Combine(root, "debug.log");
            var messages = new Queue<string>();
            var images = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var errors = new Dictionary<string, int>();
            int count = 0, other = 0;
            bool reloaded = false;
            StringBuilder block = null;
            Action finish = () =>
            {
                if (block == null) return;
                string error = block.ToString();
                block = null;
                if (!fileMatch.IsMatch(error)) { other++; return; }
                int repeats;
                if (errors.TryGetValue(error, out repeats) || errors.Count < 15) errors[error] = repeats + 1;
            };
            using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(stream, Encoding.UTF8))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (line.Contains("Reload ScriptSystem"))
                    {
                        block = null;
                        messages.Clear();
                        images.Clear();
                        errors.Clear();
                        reloaded = true;
                        count = other = 0;
                        continue;
                    }
                    if (line.Contains("[Lua Error]") && !(block != null && line.Contains("dofile")))
                    {
                        finish();
                        block = new StringBuilder(line);
                        continue;
                    }
                    if (block != null && (line.StartsWith("\t") || line.StartsWith(" ") ||
                        line.StartsWith("stack traceback") || line.Contains("[Lua Error]")))
                    {
                        block.Append('\n').Append(line);
                        continue;
                    }
                    finish();
                    string text = line.Trim();
                    if (tags.Any(t => text.StartsWith(t, StringComparison.Ordinal)))
                    {
                        count++;
                        if (messages.Count == 40) messages.Dequeue();
                        messages.Enqueue(text);
                    }
                    int at = text.IndexOf(ImageMiss, StringComparison.Ordinal);
                    if (at < 0) continue;
                    string image = text.Substring(at + ImageMiss.Length).Trim().Replace('\\', '/');
                    if (prefixes.Any(p => image.StartsWith(p, StringComparison.OrdinalIgnoreCase))) images.Add(image);
                }
                finish();
            }
            Console.WriteLine("LOG " + file + (reloaded ? " (since latest reload)" : " (no reload marker, entire log)"));
            Console.WriteLine(errors.Count == 0 ? "ERRORS: none for " + name : "ERRORS (first 15 distinct):");
            foreach (var e in errors) Console.WriteLine((e.Value > 1 ? "[x" + e.Value + "] " : "") + e.Key);
            if (other > 0) Console.WriteLine("(" + other + " errors from other scripts skipped)");
            Console.WriteLine("SCRIPT LINES " + string.Join(" ", tags.ToArray()) + ": " + count + (count > 40 ? ", last 40 below" : ""));
            foreach (string message in messages) Console.WriteLine(message);
            Console.WriteLine("IMAGES NOT FOUND: " + images.Count + (images.Count > 15 ? ", first 15 below" : ""));
            foreach (string image in images.Take(15)) Console.WriteLine(image);
            return errors.Count == 0 ? 0 : 1;
        }
    }
}
