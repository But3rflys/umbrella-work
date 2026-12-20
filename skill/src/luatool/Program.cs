using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace LuaTool
{
    public static class Program
    {
        const string Usage =
            "luatool: Umbrella Lua helper\n" +
            "  locate [--root DIR]                                print the installation root\n" +
            "  doctor [--root DIR] [--api DIR]                    check folders, game files and API references\n" +
            "  new FILE [--title NAME] [--prefix ID] [--storage ID]\n" +
            "  migrate FILE [--prefix ID] [--dry-run] [--backup]  preview or apply localization changes\n" +
            "  check FILE [--strict] [--json] [--explain] [--against OLD] [--api DIR] [--root DIR | --data DIR]\n" +
            "  log FILE [--root DIR]                              read debug.log since the latest reload\n" +
            "  check FILE --log [--root DIR]                      same as log FILE\n" +
            "  data ability|item|unit NAME, data find TEXT [--root DIR | --data DIR]\n" +
            "  api search TEXT [--source base|extended] [--limit N] [--api DIR]\n" +
            "  syntax FILE, syntax-batch LIST                     syntax only, one file per line in LIST\n" +
            "  version                                            show version and check for updates";

        public static string Version
        {
            get { return Assembly.GetExecutingAssembly().GetName().Version.ToString(3); }
        }

        public static Block Parse(string source, out Parser parser, out Lexer lexer)
        {
            lexer = new Lexer(source);
            parser = new Parser(lexer.Run());
            return parser.ParseChunk();
        }

        static string ApiDir(string explicitDir)
        {
            if (explicitDir != null)
            {
                if (!Directory.Exists(explicitDir)) throw new DirectoryNotFoundException("API directory not found: " + explicitDir);
                return Path.GetFullPath(explicitDir);
            }
            string bin = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? ".";
            string[] candidates = {
                Path.Combine(bin, "..", "references", "api"),
                Path.Combine(bin, "references", "api"),
                Path.Combine(bin, "..", "umbrella-lua", "references", "api")
            };
            string dir = candidates.FirstOrDefault(Directory.Exists);
            return dir == null ? null : Path.GetFullPath(dir);
        }

        static int Syntax(string path, bool batch)
        {
            bool failed = false;
            IEnumerable<string> files = batch ? File.ReadLines(path, Encoding.UTF8) : new[] { path };
            foreach (string file in files)
            {
                if (string.IsNullOrWhiteSpace(file)) continue;
                string prefix = batch ? file + "\t" : "";
                try
                {
                    Parser parser;
                    Lexer lexer;
                    Parse(SourceFile.Read(file).Text, out parser, out lexer);
                    Console.WriteLine(prefix + "OK");
                }
                catch (LuaSyntaxException ex)
                {
                    failed = true;
                    Console.WriteLine(prefix + "ERR\t" + ex.Line + "\t" + ex.Message);
                }
            }
            return failed ? 1 : 0;
        }

        internal static void JsonOutput(object report)
        {
            Console.WriteLine(new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(report));
        }

        public static int Main(string[] args)
        {
            Console.OutputEncoding = new UTF8Encoding(false);
            try
            {
                return Dispatch(args);
            }
            catch (Exception ex)
            {
                if (!(ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException ||
                      ex is FormatException || ex is LuaSyntaxException || ex is InvalidDataException)) throw;
                if (args.Length > 0 && args[0] == "check" && args.Contains("--json"))
                    JsonOutput(new { error = ex.Message, exitCode = 2 });
                else Console.WriteLine("ERROR: " + ex.Message);
                return 2;
            }
        }

        static Dictionary<string, string> Options(string[] args, int start, params string[] allowed)
        {
            Dictionary<string, string> result = new Dictionary<string, string>();
            for (int i = start; i < args.Length; i++)
            {
                string key = args[i];
                if (!allowed.Contains(key)) throw new ArgumentException("Unexpected option: " + key);
                if (result.ContainsKey(key)) throw new ArgumentException("Duplicate option: " + key);
                if (key == "--strict" || key == "--json" || key == "--log" || key == "--dry-run" || key == "--backup" || key == "--explain")
                    result.Add(key, "1");
                else
                {
                    if (++i >= args.Length || string.IsNullOrWhiteSpace(args[i]) || args[i].StartsWith("--"))
                        throw new ArgumentException("Missing value for " + key);
                    result.Add(key, args[i]);
                }
            }
            if (result.ContainsKey("--root") && result.ContainsKey("--data"))
                throw new ArgumentException("Choose only one of --root and --data.");
            return result;
        }

        static string Value(this Dictionary<string, string> options, string key)
        {
            string value;
            return options.TryGetValue(key, out value) ? value : null;
        }

        static int Dispatch(string[] args)
        {
            if (args.Length == 0 || (args.Length == 1 && new[] { "help", "--help", "-h" }.Contains(args[0])))
            {
                Console.WriteLine(Usage);
                return 0;
            }
            string mode = args[0];
            if (args.Length == 1 && (mode == "version" || mode == "--version"))
            {
                Console.WriteLine("umbrella-lua " + Version);
                Update.Notify(true);
                return 0;
            }
            Dictionary<string, string> options;
            if (mode == "locate" || mode == "doctor")
            {
                options = mode == "locate" ? Options(args, 1, "--root") : Options(args, 1, "--root", "--api");
                return Installation.Inspect(options.Value("--root"), ApiDir(options.Value("--api")), mode == "doctor");
            }
            if (mode == "data") return GameData.Run(args);
            if (mode == "api" && args.Length >= 3 && args[1] == "search")
            {
                options = Options(args, 3, "--api", "--source", "--limit");
                return Search(ApiDir(options.Value("--api")), args[2], options.Value("--source"), options.Value("--limit"));
            }
            if (args.Length < 2 || string.IsNullOrWhiteSpace(args[1]) || args[1].StartsWith("--"))
                throw new ArgumentException("Missing argument for " + mode + ". See luatool help.");
            string file = args[1];
            switch (mode)
            {
                case "new":
                    options = Options(args, 2, "--title", "--prefix", "--storage");
                    return Done(Create(file, options.Value("--title"), options.Value("--prefix"), options.Value("--storage")));
                case "migrate":
                    options = Options(args, 2, "--api", "--prefix", "--dry-run", "--backup");
                    return Done(Migrator.Run(file, options.Value("--prefix"), ApiDir(options.Value("--api")),
                        options.ContainsKey("--dry-run"), options.ContainsKey("--backup")));
                case "log":
                case "check":
                    if (mode == "log" || args.Contains("--log"))
                    {
                        options = Options(args, 2, "--log", "--root");
                        return ScriptLog.Read(file, options.Value("--root"));
                    }
                    options = Options(args, 2, "--api", "--against", "--root", "--data", "--strict", "--json", "--explain");
                    bool json = options.ContainsKey("--json");
                    string root = options.Value("--root");
                    string data = options.Value("--data");
                    string directory = root == null && data == null ? null :
                        GameData.Resolve(Path.GetDirectoryName(Path.GetFullPath(file)), root, data);
                    int code = Checker.Run(file, ApiDir(options.Value("--api")), options.Value("--against"),
                        directory, options.ContainsKey("--strict"), json, options.ContainsKey("--explain"));
                    return json ? code : Done(code);
                case "syntax":
                case "syntax-batch":
                    Options(args, 2);
                    return Syntax(file, mode == "syntax-batch");
                default:
                    throw new ArgumentException("Unknown command. See luatool help.");
            }
        }

        static int Done(int code)
        {
            Update.Notify(false);
            return code;
        }

        static int Search(string dir, string query, string source, string requestedLimit)
        {
            if (dir == null) throw new DirectoryNotFoundException("API reference not found");
            if (string.IsNullOrWhiteSpace(query)) throw new ArgumentException("Empty API query");
            if (source != null && source != "base" && source != "extended")
                throw new ArgumentException("--source expects base or extended");
            string term = query.Trim().TrimEnd('(').Replace(':', '.');
            if (term.Length == 0) throw new ArgumentException("Expected an API name");
            int limit = 12;
            if (requestedLimit != null && (!int.TryParse(requestedLimit, out limit) || limit < 1))
                throw new ArgumentException("--limit expects a positive integer");
            var hits = new List<KeyValuePair<string, string>>();
            if (source != "extended")
            {
                foreach (string file in Directory.GetFiles(dir, "*.md").OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                {
                    bool fenced = false;
                    int number = 0;
                    foreach (string line in File.ReadLines(file, Encoding.UTF8))
                    {
                        number++;
                        if (line.StartsWith("~~~") || line.StartsWith("```")) { fenced = !fenced; continue; }
                        if (fenced || !Regex.IsMatch(line, @"^(?:## Enum\.|[\w.:]+\()")) continue;
                        string name = line.Split('(')[0].Replace("## ", "").TrimEnd().Replace(':', '.');
                        if (name.IndexOf(term, StringComparison.OrdinalIgnoreCase) < 0) continue;
                        hits.Add(new KeyValuePair<string, string>(name, "[base] " + Path.GetFileName(file) + ":" + number + " " + line));
                    }
                }
            }
            if (source != "base")
            {
                ExtendedApi catalog = ExtendedApi.Read(dir);
                if (source == "extended" && catalog.Revision == null)
                    throw new FileNotFoundException("Extended API directory not found");
                foreach (var item in catalog.Entries)
                {
                    string name = item.Text.Split('(', ' ')[0].TrimEnd(':', '?').Replace(':', '.');
                    if (name.IndexOf(term, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    hits.Add(new KeyValuePair<string, string>(name, "[extended] " + item.Location + " " + item.Kind + " " +
                        item.Text + (item.Replacement == null ? "" : " (use " + item.Replacement + ")")));
                }
            }
            if (hits.Any(x => x.Key == term && x.Value.Contains("(")))
                hits.RemoveAll(x => x.Key != term);
            foreach (var hit in hits.OrderBy(x => x.Key == term ? 0 : x.Key.Equals(term, StringComparison.OrdinalIgnoreCase) ? 1 :
                x.Key.EndsWith("." + term, StringComparison.OrdinalIgnoreCase) ? 2 : 3).ThenBy(x => x.Key.Length).Take(limit))
                Console.WriteLine(hit.Value);
            if (hits.Count > limit) Console.WriteLine("Showing " + limit + " of " + hits.Count + ". Refine the name or use --limit N.");
            if (hits.Count == 0) Console.WriteLine("NOT FOUND: " + query);
            return hits.Count == 0 ? 1 : 0;
        }

        static int Create(string path, string title, string prefix, string storage)
        {
            if (File.Exists(path)) throw new IOException("File already exists: " + path);
            string name = Path.GetFileNameWithoutExtension(path);
            title = title ?? Util.DefaultTitle(name);
            if (title.IndexOfAny(new[] { '.', '\r', '\n' }) >= 0 || string.IsNullOrWhiteSpace(title))
                throw new ArgumentException("Menu title must be a non-empty single line without dots.");
            prefix = prefix != null ? Util.CleanPrefix(prefix) : Util.DefaultPrefix(name);
            string body = Util.Resource("template.lua");
            if (storage != null)
            {
                if (!Regex.IsMatch(storage, @"\A[a-z][a-z0-9_]*\z"))
                    throw new ArgumentException("--storage expects a stable script ID such as my_overlay.");
                string block = Util.Resource("storage.lua").Replace("__STORAGE__", storage).TrimEnd();
                body = block + "\n\n" + body;
            }
            string quoted = Util.Quote(title);
            body = body.Replace("__P__", prefix).Replace("__TITLE__", quoted.Substring(1, quoted.Length - 2));
            string text = Util.Resource("qlocalizer.lua").TrimEnd() + "\n\n" + body;
            Parser parser;
            Lexer lexer;
            Parse(text, out parser, out lexer);
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write))
            using (var writer = new StreamWriter(stream, new UTF8Encoding(false))) writer.Write(text);
            Console.WriteLine("CREATED " + path + " (menu title '" + title + "', key prefix '" + prefix + "_')");
            Console.WriteLine("BODY starts at line " + Util.BodyLine(text) + ", read from there");
            return 0;
        }
    }
}
