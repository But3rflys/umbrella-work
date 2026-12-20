using System;
using System.Collections.Generic;
using System.Linq;

namespace LuaTool
{
    public enum Kind
    {
        None, MenuLib, MenuFn, Tab2, Tab3, Group, Gear, Widget, Attach, Found, UnknownMenu,
        QLoc, QLocNew, Loc, LocGet, LocWrap, LocWrapLib, LocRegister, EnumRoot, EnumAlias, ApiModule, ApiFn
    }

    public sealed class TypeInfo
    {
        public Kind Kind;
        public bool Wrapped;
        public bool WrapUnknown;
        public bool GlobalRef;
        public int RefPos;
        public string Name;
        public string Module;
        public string MenuPath;
        public string MenuClass;

        public static readonly TypeInfo None = new TypeInfo { Kind = Kind.None };

        public bool IsMenuObject
        {
            get
            {
                switch (Kind)
                {
                    case Kind.Tab2: case Kind.Tab3: case Kind.Group: case Kind.Gear: case Kind.Widget:
                    case Kind.Attach: case Kind.Found: case Kind.UnknownMenu:
                        return true;
                }
                return false;
            }
        }

        public TypeInfo With(Kind kind)
        {
            TypeInfo copy = (TypeInfo)MemberwiseClone();
            copy.Kind = kind;
            return copy;
        }
    }

    public sealed class Usage
    {
        public string Kind;
        public Expr Arg;
        public string Base;
        public bool Wrapped;
        public bool WrappedKnown;
        public int ArgIndex;
        public bool AtLoad;
        public TypeInfo Receiver;
        public Expr Call;
        public string MenuPath;
    }

    public sealed class DictEntry
    {
        public string Lang;
        public string Path;
        public Expr Value;
    }

    public sealed class Finding
    {
        public int Line;
        public string Text;
        public string Key;
    }

    public sealed class Analysis
    {
        static readonly HashSet<string> Constructors = new HashSet<string> {
            "Switch", "Bind", "Slider", "Combo", "MultiCombo", "MultiSelect", "Input", "Label", "ColorPicker", "Button" };

        readonly Api api;
        readonly Dictionary<Expr, TypeInfo> cache = new Dictionary<Expr, TypeInfo>();
        readonly Dictionary<LocalVar, TypeInfo> locals = new Dictionary<LocalVar, TypeInfo>();
        readonly Dictionary<string, TypeInfo> fields = new Dictionary<string, TypeInfo>();
        readonly Dictionary<LocalVar, int> ids = new Dictionary<LocalVar, int>();
        readonly Dictionary<CallExpr, string> abilityCalls = new Dictionary<CallExpr, string>();
        readonly Dictionary<LocalVar, CallExpr> initialCalls = new Dictionary<LocalVar, CallExpr>();
        readonly HashSet<LocalVar> reassigned = new HashSet<LocalVar>();
        readonly Dictionary<StringExpr, Expr> specialArgs = new Dictionary<StringExpr, Expr>();
        readonly HashSet<Expr> guardTests = new HashSet<Expr>();
        HashSet<string> activeGuards = new HashSet<string>();
        readonly Dictionary<string, Expr> sources = new Dictionary<string, Expr>();
        readonly List<MethodCallExpr> deferredMethods = new List<MethodCallExpr>();
        int functionDepth;
        Expr pendingExpr;
        string pendingBase;

        public Block Root;
        public LocalStat LocalizerStat;
        public bool CallsGlobalQLocalization;
        public LocalStat DictStat;
        public CallExpr DictCall;
        public string LocVar;
        public readonly List<string> Languages = new List<string>();
        public readonly List<DictEntry> Entries = new List<DictEntry>();
        public bool HasWrapLibrary;
        public readonly List<CallExpr> WrapCalls = new List<CallExpr>();
        public readonly Dictionary<CallExpr, TypeInfo> WrapInner = new Dictionary<CallExpr, TypeInfo>();
        public readonly Dictionary<Expr, LocalVar> CreatedInto = new Dictionary<Expr, LocalVar>();
        public readonly HashSet<LocalVar> Registered = new HashSet<LocalVar>();
        public readonly List<KeyValuePair<CallExpr, TypeInfo>> Registers = new List<KeyValuePair<CallExpr, TypeInfo>>();
        public readonly List<LocalStat> MenuAliases = new List<LocalStat>();
        Expr usageCall;
        public readonly List<Usage> Usages = new List<Usage>();
        public readonly HashSet<string> ExtendedCalls = new HashSet<string>();
        public readonly List<Finding> ApiFindings = new List<Finding>();
        public readonly List<int> DashLines = new List<int>();
        public readonly List<StringExpr> Strings = new List<StringExpr>();
        public readonly HashSet<StringExpr> FindArgs = new HashSet<StringExpr>();
        public readonly List<Expr> RawMenuCalls = new List<Expr>();
        public readonly HashSet<string> Guarded = new HashSet<string>();
        public readonly List<CallExpr> NewCalls = new List<CallExpr>();
        public readonly Dictionary<string, int> GlobalCalls = new Dictionary<string, int>();
        public readonly Dictionary<string, int> GlobalReads = new Dictionary<string, int>();
        public readonly Dictionary<string, List<int>> LocalDecls = new Dictionary<string, List<int>>();
        public readonly Dictionary<string, int> GlobalReadPos = new Dictionary<string, int>();
        public readonly List<KeyValuePair<string, StringExpr>> GameNames = new List<KeyValuePair<string, StringExpr>>();
        public readonly Dictionary<StringExpr, string> SpecialOwners = new Dictionary<StringExpr, string>();
        public readonly List<KeyValuePair<string, LocalStat>> SelfInits = new List<KeyValuePair<string, LocalStat>>();
        public readonly List<KeyValuePair<int, string>> MenuPlaces = new List<KeyValuePair<int, string>>();
        public readonly HashSet<string> GlobalDefs = new HashSet<string>();
        public int AiBridgeUnguardedLine;
        public bool UsesAiBridge;
        public int AiBridgeLine;
        public bool UsesPolyLine;

        public Analysis(Api api)
        {
            this.api = api;
        }

        public bool InLocalizer(Node n)
        {
            return LocalizerStat != null && n.Start >= LocalizerStat.Start && n.End <= LocalizerStat.End;
        }

        public bool InDictionary(Node n)
        {
            return DictCall != null && n.Start >= DictCall.Start && n.End <= DictCall.End;
        }

        public void Run(Block root)
        {
            Root = root;
            foreach (Stat s in root.Stats)
            {
                LocalStat ls = s as LocalStat;
                if (ls != null && ls.Vars.Count == 1 && ls.Vars[0].Name == "qLocalization" && ls.Values.Count == 1)
                {
                    CallExpr c = ls.Values[0] as CallExpr;
                    if (c != null && c.Func is ParenExpr && ((ParenExpr)c.Func).Inner is FunctionExpr)
                    {
                        LocalizerStat = ls;
                        locals[ls.Vars[0]] = new TypeInfo { Kind = Kind.QLoc };
                    }
                }
                NameExpr alias = ls != null && ls.Vars.Count == 1 && ls.Values.Count == 1 ? ls.Values[0] as NameExpr : null;
                if (alias != null && alias.Name == "Menu" && alias.Local == null && ls.Vars[0].Name != "Menu") MenuAliases.Add(ls);
            }
            VisitBlock(root);
            foreach (var entry in specialArgs)
            {
                Expr source = Unparen(entry.Value);
                CallExpr call = source as CallExpr;
                NameExpr name = source as NameExpr;
                if (name != null && name.Local != null && !reassigned.Contains(name.Local))
                    initialCalls.TryGetValue(name.Local, out call);
                string owner;
                if (call != null && abilityCalls.TryGetValue(call, out owner)) SpecialOwners[entry.Key] = owner;
            }
            foreach (MethodCallExpr method in deferredMethods)
            {
                string module = ResolveModule(PathKey(method.Obj));
                if (module == null) continue;
                List<Signature> signatures = api.Signatures(module, method.Method);
                if (signatures != null && signatures[0].Source != null)
                    CheckCall(method, module, method.Method, method.Args, true);
            }
            CheckCallbacks(root);
        }

        int Id(LocalVar v)
        {
            int id;
            if (!ids.TryGetValue(v, out id))
            {
                id = ids.Count + 1;
                ids[v] = id;
            }
            return id;
        }

        string PathKey(Expr e)
        {
            NameExpr n = e as NameExpr;
            if (n != null) return n.Local != null ? "L" + Id(n.Local) : "G" + n.Name;
            IndexExpr ix = e as IndexExpr;
            if (ix != null)
            {
                StringExpr k = ix.Key as StringExpr;
                if (k == null) return null;
                string b = PathKey(ix.Obj);
                return b == null ? null : b + "." + k.Value;
            }
            ParenExpr p = e as ParenExpr;
            if (p != null) return PathKey(p.Inner);
            return null;
        }

        public static string LastName(Expr e)
        {
            NameExpr n = e as NameExpr;
            if (n != null) return n.Name;
            IndexExpr ix = e as IndexExpr;
            if (ix != null)
            {
                StringExpr k = ix.Key as StringExpr;
                if (k != null) return k.Value;
                return LastName(ix.Obj);
            }
            MethodCallExpr m = e as MethodCallExpr;
            if (m != null) return LastName(m.Obj);
            CallExpr c = e as CallExpr;
            if (c != null) return LastName(c.Func);
            ParenExpr p = e as ParenExpr;
            if (p != null) return LastName(p.Inner);
            return null;
        }

        void Assign(Expr target, TypeInfo t)
        {
            NameExpr n = target as NameExpr;
            if (n != null && n.Local != null)
            {
                if (LocalizerStat != null && n.Local == LocalizerStat.Vars[0]) return;
                locals[n.Local] = t;
                return;
            }
            string key = PathKey(target);
            if (key != null) fields[key] = t;
        }

        internal static Expr Unparen(Expr e)
        {
            while (e is ParenExpr) e = ((ParenExpr)e).Inner;
            return e;
        }

        void VisitFunction(FunctionExpr fn)
        {
            functionDepth++;
            VisitBlock(fn.Body);
            functionDepth--;
        }

        void VisitBlock(Block b, Expr condition = null, bool truth = true)
        {
            if (b == null) return;
            HashSet<string> saved = activeGuards;
            activeGuards = new HashSet<string>(saved);
            Assume(condition, truth);
            foreach (Stat s in b.Stats)
            {
                VisitStat(s);
                IfStat exit = s as IfStat;
                if (exit != null && exit.Conds.Count == 1 && exit.Else == null
                    && exit.Blocks[0].Stats.Count > 0 && exit.Blocks[0].Stats[exit.Blocks[0].Stats.Count - 1] is ReturnStat)
                    Assume(exit.Conds[0], false);
            }
            activeGuards = saved;
        }

        void Declare(string name, int line)
        {
            List<int> lines;
            if (!LocalDecls.TryGetValue(name, out lines)) { lines = new List<int>(); LocalDecls[name] = lines; }
            lines.Add(line);
        }

        void VisitStat(Stat s)
        {
            if (s == LocalizerStat) return;
            LocalStat ls = s as LocalStat;
            if (ls != null)
            {
                foreach (LocalVar v in ls.Vars)
                {
                    Declare(v.Name, ls.Line);
                    if (ls.Values.Count > 0) SelfInits.Add(new KeyValuePair<string, LocalStat>(v.Name, ls));
                }
                for (int i = 0; i < ls.Values.Count; i++)
                {
                    TypeInfo t = EvalWithTarget(ls.Values[i], i < ls.Vars.Count ? ls.Vars[i].Name : null);
                    if (i < ls.Vars.Count)
                    {
                        locals[ls.Vars[i]] = t;
                        RecordSource("L" + Id(ls.Vars[i]), ls.Values[i]);
                        CallExpr initial = Unparen(ls.Values[i]) as CallExpr;
                        if (initial != null && abilityCalls.ContainsKey(initial)) initialCalls[ls.Vars[i]] = initial;
                        if (ls.Values[i] is CallExpr || ls.Values[i] is MethodCallExpr) CreatedInto[ls.Values[i]] = ls.Vars[i];
                    }
                    CallExpr c = ls.Values[i] as CallExpr;
                    if (t.Kind == Kind.Loc && c != null && c == DictCall && DictStat == null && ls.Vars.Count == 1)
                    {
                        DictStat = ls;
                        LocVar = ls.Vars[i].Name;
                    }
                }
                for (int i = ls.Values.Count; i < ls.Vars.Count; i++) locals[ls.Vars[i]] = TypeInfo.None;
                return;
            }
            AssignStat a = s as AssignStat;
            if (a != null)
            {
                CheckStorage(a);
                foreach (Expr target in a.Targets)
                {
                    NameExpr global = target as NameExpr;
                    if (global != null && global.Local == null) GlobalDefs.Add(global.Name);
                    if (global != null && global.Local != null) reassigned.Add(global.Local);
                    IndexExpr ix = target as IndexExpr;
                    if (ix != null)
                    {
                        Eval(ix.Obj);
                        if (!(ix.Key is StringExpr)) Eval(ix.Key);
                    }
                }
                TypeInfo[] values = new TypeInfo[a.Values.Count];
                for (int i = 0; i < a.Values.Count; i++)
                    values[i] = EvalWithTarget(a.Values[i], i < a.Targets.Count ? LastName(a.Targets[i]) : null);
                for (int i = 0; i < a.Targets.Count; i++)
                {
                    RecordSource(PathKey(a.Targets[i]), i < values.Length ? a.Values[i] : null);
                    Assign(a.Targets[i], i < values.Length ? values[i] : TypeInfo.None);
                }
                return;
            }
            CallStat cs = s as CallStat;
            if (cs != null) { Eval(cs.Call); return; }
            DoStat d = s as DoStat;
            if (d != null) { VisitBlock(d.Body); return; }
            WhileStat w = s as WhileStat;
            if (w != null) { GuardCondition(w.Cond); Eval(w.Cond); VisitBlock(w.Body, w.Cond); return; }
            RepeatStat r = s as RepeatStat;
            if (r != null) { VisitBlock(r.Body); GuardCondition(r.Cond); Eval(r.Cond); return; }
            IfStat i2 = s as IfStat;
            if (i2 != null)
            {
                HashSet<string> saved = activeGuards;
                activeGuards = new HashSet<string>(saved);
                for (int k = 0; k < i2.Conds.Count; k++)
                {
                    GuardCondition(i2.Conds[k]);
                    Eval(i2.Conds[k]);
                    VisitBlock(i2.Blocks[k], i2.Conds[k]);
                    Assume(i2.Conds[k], false);
                }
                VisitBlock(i2.Else);
                activeGuards = saved;
                return;
            }
            NumForStat nf = s as NumForStat;
            if (nf != null)
            {
                Eval(nf.From); Eval(nf.To);
                if (nf.Step != null) Eval(nf.Step);
                VisitBlock(nf.Body);
                return;
            }
            GenForStat gf = s as GenForStat;
            if (gf != null)
            {
                foreach (Expr e in gf.Iter) Eval(e);
                VisitBlock(gf.Body);
                return;
            }
            FunctionStat fs = s as FunctionStat;
            if (fs != null)
            {
                NameExpr global = fs.Target as NameExpr;
                if (global != null && global.Local == null) GlobalDefs.Add(global.Name);
                if (global != null && global.Local != null) reassigned.Add(global.Local);
                IndexExpr ix = fs.Target as IndexExpr;
                if (ix != null) Eval(ix.Obj);
                Assign(fs.Target, IsGetWrapper(fs.Func) ? new TypeInfo { Kind = Kind.LocGet } : TypeInfo.None);
                VisitFunction(fs.Func);
                return;
            }
            LocalFunctionStat lf = s as LocalFunctionStat;
            if (lf != null)
            {
                Declare(lf.Var.Name, lf.Line);
                if (IsGetWrapper(lf.Func)) locals[lf.Var] = new TypeInfo { Kind = Kind.LocGet };
                VisitFunction(lf.Func);
                return;
            }
            ReturnStat ret = s as ReturnStat;
            if (ret != null) { foreach (Expr e in ret.Values) Eval(e); return; }
        }

        TypeInfo EvalWithTarget(Expr e, string baseName)
        {
            Expr savedExpr = pendingExpr;
            string savedBase = pendingBase;
            pendingExpr = e;
            pendingBase = baseName;
            TypeInfo t = Eval(e);
            pendingExpr = savedExpr;
            pendingBase = savedBase;
            return t;
        }

        void RecordSource(string path, Expr value)
        {
            if (path == null || path[0] != 'L' || value is NilExpr) return;
            if (sources.ContainsKey(path)) { sources[path] = null; return; }
            sources[path] = value;
            TableExpr table = value as TableExpr;
            if (table == null) return;
            foreach (var field in table.Fields)
                if (field.Name != null) RecordSource(path + "." + field.Name, field.Value);
        }

        string ResolveModule(string path)
        {
            var visited = new HashSet<string>();
            while (path != null && path[0] == 'L')
            {
                string key = path;
                Expr source;
                while (!sources.TryGetValue(key, out source))
                {
                    int dot = key.LastIndexOf('.');
                    if (dot < 0) return null;
                    key = key.Substring(0, dot);
                }
                if (source == null || !visited.Add(key)) return null;
                string suffix = path.Substring(key.Length);
                TypeInfo type;
                if (cache.TryGetValue(source, out type) && type.Kind == Kind.ApiModule)
                    return type.Module + suffix;
                var condition = Unparen(source) as BinaryExpr;
                if (condition != null && condition.Op == "and") source = condition.Right;
                string origin = PathKey(source);
                if (origin == null) return null;
                path = origin + suffix;
            }
            return null;
        }

        static bool InDatabase(Expr expr)
        {
            Expr current = Unparen(expr);
            while (current is IndexExpr) current = Unparen(((IndexExpr)current).Obj);
            var name = current as NameExpr;
            return name != null && name.Local == null && name.Name == "db";
        }

        void CheckStorage(AssignStat assignment)
        {
            for (int i = 0; i < assignment.Targets.Count; i++)
            {
                Expr target = assignment.Targets[i];
                if (!InDatabase(target)) continue;
                if (target is NameExpr)
                {
                    AddApi(target, "do not replace the global db store, assign a script-specific key instead", null);
                    continue;
                }
                var key = Unparen(((IndexExpr)target).Key);
                if (key is BoolExpr || key is TableExpr || key is FunctionExpr || key is NilExpr)
                    AddApi(key, "db keys must be strings or numbers", null);
                if (i < assignment.Values.Count && Unparen(assignment.Values[i]) is FunctionExpr)
                    AddApi(assignment.Values[i], "db cannot persist functions, store only the data they need", null);
            }
        }

        void AddApi(Node n, string text, string key)
        {
            if (InLocalizer(n)) return;
            if (key != null)
            {
                if (guardTests.Contains(n as Expr) || activeGuards.Contains(key)) Guarded.Add(key);
                else key = null;
            }
            ApiFindings.Add(new Finding { Line = n.Line, Text = text, Key = key });
        }

        void Guard(Expr e, bool? truth)
        {
            e = Unparen(e);
            if (!truth.HasValue) { guardTests.Add(e); return; }
            if (!truth.Value) return;
            NameExpr name = e as NameExpr;
            if (name != null && name.Local == null) { activeGuards.Add(name.Name); return; }
            IndexExpr ix = e as IndexExpr;
            if (ix == null) return;
            NameExpr root = Unparen(ix.Obj) as NameExpr;
            StringExpr key = ix.Key as StringExpr;
            if (root == null || key == null) return;
            if (root.Local == null) activeGuards.Add(root.Name + "." + key.Value);
            else
            {
                TypeInfo module;
                if (locals.TryGetValue(root.Local, out module) && module.Kind == Kind.ApiModule)
                    activeGuards.Add(module.Module + "." + key.Value);
            }
        }

        void GuardCondition(Expr cond)
        {
            Assume(cond, null);
        }

        void Assume(Expr cond, bool? truth)
        {
            if (cond == null) return;
            cond = Unparen(cond);
            UnaryExpr u = cond as UnaryExpr;
            if (u != null && u.Op == "not") { Assume(u.Operand, !truth); return; }
            BinaryExpr b = cond as BinaryExpr;
            if (b == null) { Guard(cond, truth); return; }
            if (b.Op == "and" || b.Op == "or")
            {
                if (!truth.HasValue || truth.Value == (b.Op == "and"))
                {
                    Assume(b.Left, truth);
                    Assume(b.Right, truth);
                }
                return;
            }
            if (b.Op != "==" && b.Op != "~=") return;
            Expr left = Unparen(b.Left);
            Expr right = Unparen(b.Right);
            if (left is NilExpr || right is NilExpr)
            {
                Guard(left is NilExpr ? right : left, b.Op == "~=" ? truth : !truth);
                return;
            }
            CallExpr tc = left as CallExpr ?? right as CallExpr;
            StringExpr tag = left as StringExpr ?? right as StringExpr;
            NameExpr tf = tc != null ? tc.Func as NameExpr : null;
            if (tf != null && tf.Local == null && tf.Name == "type" && tc.Args.Count == 1 && tag != null)
                Guard(tc.Args[0], (b.Op == "==") != (tag.Value == "nil") ? truth : !truth);
        }

        public TypeInfo Eval(Expr e)
        {
            if (e == null) return TypeInfo.None;
            TypeInfo cached;
            if (cache.TryGetValue(e, out cached)) return cached;
            TypeInfo t = EvalCore(e);
            cache[e] = t;
            return t;
        }

        TypeInfo EvalCore(Expr e)
        {
            StringExpr str = e as StringExpr;
            if (str != null)
            {
                if (!InLocalizer(str))
                {
                    Strings.Add(str);
                    if ((str.Value.IndexOf('\u2014') >= 0 || str.Value.IndexOf('\u2013') >= 0) && !DashLines.Contains(str.Line)) DashLines.Add(str.Line);
                }
                return TypeInfo.None;
            }
            NameExpr n = e as NameExpr;
            if (n != null)
            {
                if (n.Local != null)
                {
                    TypeInfo lt;
                    return locals.TryGetValue(n.Local, out lt) ? lt : TypeInfo.None;
                }
                if (!InLocalizer(n) && !GlobalReads.ContainsKey(n.Name) && !guardTests.Contains(n) && !activeGuards.Contains(n.Name))
                {
                    GlobalReads[n.Name] = n.Line;
                    GlobalReadPos[n.Name] = n.Start;
                }
                switch (n.Name)
                {
                    case "Menu": return new TypeInfo { Kind = Kind.MenuLib, Wrapped = false, GlobalRef = true, RefPos = n.Start };
                    case "Enum": return new TypeInfo { Kind = Kind.EnumRoot };
                    case "qLocalization": CallsGlobalQLocalization = true; return new TypeInfo { Kind = Kind.QLoc };
                    case "ai_bridge":
                        if (!InLocalizer(n) && !UsesAiBridge) { UsesAiBridge = true; AiBridgeLine = n.Line; }
                        return TypeInfo.None;
                }
                if (n.Name == "Config" || api.Extended.Roots.Contains(n.Name) ||
                    (n.Name != "db" && n.Name != "table" && api.Globals.Contains(n.Name) && api.Modules.ContainsKey(n.Name)))
                    return new TypeInfo { Kind = Kind.ApiModule, Module = n.Name };
                TypeInfo gt;
                return fields.TryGetValue("G" + n.Name, out gt) ? gt : TypeInfo.None;
            }
            IndexExpr ix = e as IndexExpr;
            if (ix != null) return EvalIndex(ix);
            CallExpr call = e as CallExpr;
            if (call != null) return EvalCall(call);
            MethodCallExpr mc = e as MethodCallExpr;
            if (mc != null) return EvalMethod(mc);
            ParenExpr p = e as ParenExpr;
            if (p != null) return Eval(p.Inner);
            BinaryExpr b = e as BinaryExpr;
            if (b != null)
            {
                if (b.Op == "and" || b.Op == "or" || b.Op == "==" || b.Op == "~=") GuardCondition(b);
                TypeInfo lt = Eval(b.Left);
                HashSet<string> saved = activeGuards;
                if (b.Op == "and" || b.Op == "or")
                {
                    activeGuards = new HashSet<string>(saved);
                    Assume(b.Left, b.Op == "and");
                }
                TypeInfo rt = Eval(b.Right);
                activeGuards = saved;
                if (b.Op == "and") return rt;
                if (b.Op == "or") return rt.Kind != Kind.None ? rt : lt;
                return TypeInfo.None;
            }
            UnaryExpr u = e as UnaryExpr;
            if (u != null)
            {
                if (u.Op == "not") GuardCondition(u.Operand);
                Eval(u.Operand);
                return TypeInfo.None;
            }
            TableExpr t = e as TableExpr;
            if (t != null)
            {
                foreach (TableField f in t.Fields)
                {
                    if (f.Key != null) Eval(f.Key);
                    Eval(f.Value);
                }
                return TypeInfo.None;
            }
            FunctionExpr fn = e as FunctionExpr;
            if (fn != null)
            {
                bool wrapper = IsGetWrapper(fn);
                Expr savedExpr = pendingExpr;
                string savedBase = pendingBase;
                pendingExpr = null;
                pendingBase = null;
                VisitFunction(fn);
                pendingExpr = savedExpr;
                pendingBase = savedBase;
                return wrapper ? new TypeInfo { Kind = Kind.LocGet } : TypeInfo.None;
            }
            return TypeInfo.None;
        }

        bool IsGetWrapper(FunctionExpr f)
        {
            if (f.Params.Count == 0 || f.Body == null || f.Body.Stats.Count != 1) return false;
            ReturnStat r = f.Body.Stats[0] as ReturnStat;
            if (r == null || r.Values.Count != 1) return false;
            CallExpr c = r.Values[0] as CallExpr;
            if (c == null || c.Args.Count == 0) return false;
            NameExpr arg = c.Args[0] as NameExpr;
            if (arg == null || arg.Local == null || !f.Params.Contains(arg.Local)) return false;
            IndexExpr fx = c.Func as IndexExpr;
            if (fx == null) return false;
            TypeInfo owner = Eval(fx.Obj);
            StringExpr k = fx.Key as StringExpr;
            return owner.Kind == Kind.Loc && k != null && (k.Value == "Get" || k.Value == "Localize");
        }

        TypeInfo EvalIndex(IndexExpr ix)
        {
            NameExpr bridge = ix.Obj as NameExpr;
            if (bridge != null && bridge.Local == null && bridge.Name == "ai_bridge" && !activeGuards.Contains("ai_bridge") && AiBridgeUnguardedLine == 0 && !InLocalizer(ix))
                AiBridgeUnguardedLine = ix.Line;
            TypeInfo obj = Eval(ix.Obj);
            StringExpr key = ix.Key as StringExpr;
            if (key == null)
            {
                Eval(ix.Key);
                return TypeInfo.None;
            }
            string k = key.Value;
            switch (obj.Kind)
            {
                case Kind.EnumRoot:
                    if (api.Loaded && !api.Enums.ContainsKey(k))
                    {
                        string s = Api.Suggest(k, api.Enums.Keys);
                        AddApi(ix, "Enum." + k + " is not in the Umbrella API" + (s != null ? " (did you mean Enum." + s + "?)" : ""), "Enum." + k);
                    }
                    return new TypeInfo { Kind = Kind.EnumAlias, Name = k };
                case Kind.EnumAlias:
                    {
                        HashSet<string> values;
                        if (api.Loaded && api.Enums.TryGetValue(obj.Name, out values) && !values.Contains(k))
                        {
                            string s = Api.Suggest(k, values);
                            AddApi(ix, "Enum." + obj.Name + "." + k + " does not exist" + (s != null ? " (did you mean " + s + "?)" : ""), null);
                        }
                        return TypeInfo.None;
                    }
                case Kind.QLoc:
                    return k == "new" ? new TypeInfo { Kind = Kind.QLocNew } : TypeInfo.None;
                case Kind.Loc:
                    if (k == "Get" || k == "Localize") return new TypeInfo { Kind = Kind.LocGet };
                    if (k == "WrapLibrary") return new TypeInfo { Kind = Kind.LocWrapLib };
                    if (k == "Wrap") return new TypeInfo { Kind = Kind.LocWrap };
                    if (k == "Register") return new TypeInfo { Kind = Kind.LocRegister };
                    return TypeInfo.None;
                case Kind.MenuLib:
                    {
                        CheckModuleFunction(ix, "Menu", k);
                        TypeInfo fn = obj.With(Kind.MenuFn);
                        fn.Name = k;
                        return fn;
                    }
            }
            if (obj.Kind == Kind.ApiModule)
            {
                if (obj.Module == "Config" && (k.StartsWith("Read", StringComparison.Ordinal) || k.StartsWith("Write", StringComparison.Ordinal)))
                {
                    AddApi(ix, "Config." + k + " is legacy, use the global db store for script data (references/api/db.md)", null);
                    return TypeInfo.None;
                }
                if (obj.Module == "Render" && k == "PolyLine" && !InLocalizer(ix)) UsesPolyLine = true;
                string member = obj.Module + "." + k;
                if (api.Extended.Types.Contains(member)) return new TypeInfo { Kind = Kind.ApiModule, Module = member };
                if (api.Signatures(obj.Module, k) != null)
                    return new TypeInfo { Kind = Kind.ApiFn, Module = obj.Module, Name = k };
                if (!api.Extended.Types.Contains(obj.Module) && !ExtendedApi.IsLibrary(obj.Module))
                    CheckModuleFunction(ix, obj.Module, k);
                return TypeInfo.None;
            }
            string path = PathKey(ix);
            TypeInfo ft;
            if (path != null && fields.TryGetValue(path, out ft)) return ft;
            return TypeInfo.None;
        }

        void CheckModuleFunction(Node n, string module, string fn)
        {
            if (!api.Loaded) return;
            Dictionary<string, List<Signature>> funcs;
            if (!api.Modules.TryGetValue(module, out funcs) || funcs.ContainsKey(fn)) return;
            string close = Api.Suggest(fn, funcs.Keys);
            string hint = "";
            if (!string.IsNullOrEmpty(close))
            {
                string separator = funcs[close][0].Receiver ? ":" : ".";
                hint = " (did you mean " + module + separator + close + "?)";
            }
            AddApi(n, module + "." + fn + " is not in the local API reference" + hint, module + "." + fn);
        }

        static bool OpenEnded(List<Expr> args)
        {
            if (args.Count == 0) return false;
            Expr last = args[args.Count - 1];
            return last is CallExpr || last is MethodCallExpr || last is VarargExpr;
        }

        static string MenuChild(string path, Expr arg)
        {
            StringExpr name = Unparen(arg) as StringExpr;
            if (path == null || name == null) return null;
            return path.Length == 0 ? name.Value : path + " > " + name.Value;
        }

        static TypeInfo MenuResult(TypeInfo parent, Kind kind, string path, string menuClass)
        {
            TypeInfo child = parent.With(kind);
            if (parent.Kind == Kind.None) child.WrapUnknown = true;
            child.MenuPath = path;
            child.MenuClass = menuClass;
            return child;
        }

        void AddUsage(string kind, Expr arg, string baseName, TypeInfo receiver, int index, string path = null, string widget = null)
        {
            if (arg == null) return;
            Usages.Add(new Usage
            {
                Kind = kind,
                Arg = arg,
                Base = baseName,
                Receiver = receiver,
                Wrapped = receiver != null && receiver.Wrapped,
                WrappedKnown = receiver != null && receiver.Kind != Kind.None && !receiver.WrapUnknown,
                ArgIndex = index,
                AtLoad = functionDepth == 0,
                Call = usageCall,
                MenuPath = path == null ? null : path + " [" + widget + "]"
            });
        }

        TypeInfo EvalCall(CallExpr call)
        {
            var member = call.Func as IndexExpr;
            if (member != null && member.Key is StringExpr && ((StringExpr)member.Key).Value == "to_table" &&
                InDatabase(member.Obj) && call.Args.Count == 0)
                AddApi(call, "use :to_table() to pass the db branch as self", null);
            NameExpr callee = call.Func as NameExpr;
            if (callee != null && callee.Local == null && !InLocalizer(callee) && !activeGuards.Contains(callee.Name) && !GlobalCalls.ContainsKey(callee.Name))
                GlobalCalls[callee.Name] = callee.Line;
            TypeInfo f = Eval(call.Func);
            if (f.Kind == Kind.None && member != null && member.Key is StringExpr)
            {
                TypeInfo owner = Eval(member.Obj);
                string name = ((StringExpr)member.Key).Value;
                if (owner.Kind == Kind.ApiModule && api.Extended.Types.Contains(owner.Module) &&
                    !api.Extended.Fields.Contains(owner.Module + "." + name))
                    CheckModuleFunction(member, owner.Module, name);
            }
            foreach (Expr a in call.Args) Eval(a);
            string target = call == pendingExpr ? pendingBase : null;
            usageCall = call;
            switch (f.Kind)
            {
                case Kind.QLocNew:
                    if (!InLocalizer(call) && !NewCalls.Contains(call)) NewCalls.Add(call);
                    if (DictCall == null && call.Args.Count > 0 && call.Args[0] is TableExpr && !InLocalizer(call))
                    {
                        DictCall = call;
                        ExtractDictionary((TableExpr)call.Args[0]);
                    }
                    return new TypeInfo { Kind = Kind.Loc };
                case Kind.LocWrapLib:
                    {
                        if (call.Args.Count > 0 && Eval(call.Args[0]).Kind == Kind.MenuLib)
                        {
                            HasWrapLibrary = true;
                            return new TypeInfo { Kind = Kind.MenuLib, Wrapped = true };
                        }
                        return TypeInfo.None;
                    }
                case Kind.LocWrap:
                    {
                        WrapCalls.Add(call);
                        TypeInfo inner = call.Args.Count > 0 ? Eval(call.Args[0]) : TypeInfo.None;
                        WrapInner[call] = inner;
                        if (inner.Kind == Kind.None) return TypeInfo.None;
                        TypeInfo w = inner.With(inner.Kind);
                        w.Wrapped = true;
                        return w;
                    }
                case Kind.LocGet:
                    if (call.Args.Count > 0) AddUsage("get", call.Args[0], null, null, 0);
                    return TypeInfo.None;
                case Kind.LocRegister:
                    {
                        NameExpr arg = call.Args.Count > 0 ? call.Args[0] as NameExpr : null;
                        if (arg != null && arg.Local != null) Registered.Add(arg.Local);
                        if (call.Args.Count > 0) Registers.Add(new KeyValuePair<CallExpr, TypeInfo>(call, Eval(call.Args[0])));
                        return TypeInfo.None;
                    }
                case Kind.MenuFn:
                    if (f.Name == "Create")
                    {
                        if (!f.Wrapped && !InLocalizer(call)) RawMenuCalls.Add(call);
                        int count = call.Args.Count;
                        if (!InLocalizer(call) && count > 0 && call.Args.Take(Math.Min(count, 4)).All(x => x is StringExpr))
                            MenuPlaces.Add(new KeyValuePair<int, string>(call.Line, string.Join(" > ", call.Args.Take(Math.Min(count, 4)).Select(x => ((StringExpr)x).Value).ToArray())));
                        string path = "";
                        for (int i = 0; i < count; i++)
                        {
                            path = MenuChild(path, call.Args[i]);
                            if (i == 4) AddUsage("name", call.Args[i], target != null ? GroupBase(target) : null, f.With(Kind.Tab3), i, path, "Group");
                            else AddUsage("tab", call.Args[i], null, f.With(Kind.MenuLib), i, path, "Tab");
                        }
                        if (OpenEnded(call.Args)) return f.With(Kind.UnknownMenu);
                        if (count == 3) return MenuResult(f, Kind.Tab2, path, "CSecondTab");
                        if (count == 4) return MenuResult(f, Kind.Tab3, path, "CThirdTab");
                        if (count == 5) return MenuResult(f, Kind.Group, path, "CMenuGroup");
                        return f.With(Kind.UnknownMenu);
                    }
                    if (f.Name == "Find")
                    {
                        if (!f.Wrapped && !InLocalizer(call)) RawMenuCalls.Add(call);
                        string path = "";
                        foreach (Expr a in call.Args)
                        {
                            path = MenuChild(path, a);
                            StringExpr s = a as StringExpr;
                            if (s != null) FindArgs.Add(s);
                        }
                        return MenuResult(f, Kind.Found, path, null);
                    }
                    return TypeInfo.None;
                case Kind.ApiModule:
                    if (api.Signatures(f.Module, "") != null) return CheckCall(call, f.Module, "", call.Args, false);
                    if (api.Signatures(f.Module, "__call") != null) return CheckCall(call, f.Module, "__call", call.Args, true);
                    return TypeInfo.None;
                case Kind.ApiFn:
                    if (call.Args.Count >= 2 && call.Args[1] is StringExpr && !InLocalizer(call))
                    {
                        string gameKind = null;
                        if (f.Module == "NPC" && (f.Name == "GetItem" || f.Name == "HasItem")) gameKind = "item";
                        else if (f.Module == "NPC" && (f.Name == "GetAbility" || f.Name == "HasAbility")) gameKind = "ability";
                        else if (f.Module == "Ability" && f.Name == "GetLevelSpecialValueFor") gameKind = "special";
                        StringExpr literal = (StringExpr)call.Args[1];
                        if (gameKind != null) GameNames.Add(new KeyValuePair<string, StringExpr>(gameKind, literal));
                        if (f.Module == "NPC" && (f.Name == "GetAbility" || f.Name == "GetItem")) abilityCalls[call] = literal.Value;
                        if (gameKind == "special") specialArgs[literal] = call.Args[0];
                    }
                    return CheckCall(call, f.Module, f.Name, call.Args, false);
            }
            return TypeInfo.None;
        }

        TypeInfo CheckCall(Node n, string module, string fn, List<Expr> args, bool colon)
        {
            List<Signature> sigs = api.Signatures(module, fn);
            if (sigs == null) return TypeInfo.None;
            Signature first = sigs[0];
            string name = fn.Length == 0 ? module : module + (first.Receiver ? ":" : ".") + fn;
            if (first.Source != null && !InLocalizer(n))
            {
                ExtendedCalls.Add(name);
                if (first.Replacement != null)
                    AddApi(n, name + " is deprecated, use " + first.Replacement + " (" + first.Source + ")", null);
            }
            if (colon && !first.Receiver)
                AddApi(n, module + ":" + fn + " passes the module as an extra argument, use " + name + "(...)", null);
            else if (!colon && first.Receiver && MissingReceiver(module, first, args))
                AddApi(n, module + "." + fn + " needs self, use " + name + "(...) or pass the receiver explicitly", null);
            else
                CheckArgCount(n, name, sigs, args, first.Receiver && !colon ? 1 : 0);
            if (first.ResultType != null && api.Extended.Types.Contains(first.ResultType))
                return new TypeInfo { Kind = Kind.ApiModule, Module = first.ResultType };
            return TypeInfo.None;
        }

        bool MissingReceiver(string module, Signature sig, List<Expr> args)
        {
            if (args.Count == 0) return true;
            Expr receiver = Unparen(args[0]);
            TypeInfo type = Eval(receiver);
            if (type.Kind == Kind.ApiModule) return type.Module != module;
            return receiver is NilExpr || receiver is BoolExpr || receiver is NumberExpr || receiver is StringExpr ||
                receiver is FunctionExpr || (!OpenEnded(args) && args.Count <= sig.Min);
        }

        int ResultCount(Expr expr)
        {
            List<Signature> signatures = null;
            var call = expr as CallExpr;
            var method = expr as MethodCallExpr;
            if (call != null)
            {
                TypeInfo fn = Eval(call.Func);
                if (fn.Kind == Kind.ApiFn) signatures = api.Signatures(fn.Module, fn.Name);
            }
            if (method != null)
            {
                TypeInfo owner = Eval(method.Obj);
                if (owner.Kind == Kind.ApiModule) signatures = api.Signatures(owner.Module, method.Method);
            }
            if (signatures == null || signatures.Any(s => s.Results != signatures[0].Results)) return -1;
            return signatures[0].Results;
        }

        void CheckArgCount(Node n, string name, List<Signature> sigs, List<Expr> args, int offset)
        {
            int count = args.Count;
            bool open = OpenEnded(args);
            if (open)
            {
                int results = ResultCount(args[count - 1]);
                if (results >= 0)
                {
                    count += results - 1;
                    open = false;
                }
            }
            count -= offset;
            foreach (Signature s in sigs)
            {
                if (open ? count - 1 <= s.Max : (count >= s.Min && count <= s.Max)) return;
            }
            Signature first = sigs[0];
            string range = first.Min == first.Max ? first.Min.ToString() : first.Max == int.MaxValue ? first.Min + " or more" : first.Min + " to " + first.Max;
            AddApi(n, name + " takes " + range + " arguments, got " + count + ": " + first.Text +
                (first.Source == null ? "" : " (" + first.Source + ")"), null);
        }

        static string GroupBase(string target)
        {
            return target.ToLowerInvariant().Contains("group") ? target : "group_" + target;
        }

        static string WidgetClass(string constructor)
        {
            switch (constructor)
            {
                case "Input": case "Combo": case "MultiCombo": return "CMenu" + constructor + "Box";
                case "Slider": return "CMenuSliderInt";
                default: return "CMenu" + constructor;
            }
        }

        void ComboItems(MethodCallExpr mc, int index, string baseName, TypeInfo obj)
        {
            if (mc.Args.Count <= index) return;
            TableExpr items = Unparen(mc.Args[index]) as TableExpr;
            if (items == null) return;
            foreach (TableField f in items.Fields)
                if (f.Key == null && f.Name == null) AddUsage("item", f.Value, baseName + "s", obj, index);
        }

        void CheckMenuMethod(MethodCallExpr mc, TypeInfo obj)
        {
            if (!obj.IsMenuObject || !api.Loaded || api.MenuMethods.Count == 0) return;
            HashSet<string> methods = api.MenuMethods;
            HashSet<string> typed;
            if (obj.MenuClass != null && api.MethodsByType.TryGetValue(obj.MenuClass, out typed)) methods = typed;
            if (methods.Contains(mc.Method)) return;
            string s = Api.Suggest(mc.Method, methods);
            string msg = methods == api.MenuMethods ? " is not a menu method" : " is not a method of " + obj.MenuClass;
            AddApi(mc, ":" + mc.Method + msg + (s != null ? " (did you mean :" + s + "?)" : ""), null);
        }

        TypeInfo EvalMethod(MethodCallExpr mc)
        {
            TypeInfo obj = Eval(mc.Obj);
            foreach (Expr a in mc.Args) Eval(a);
            string target = mc == pendingExpr ? pendingBase : null;
            string recv = LastName(mc.Obj);
            string m = mc.Method;
            usageCall = mc;
            if (obj.Kind == Kind.ApiModule || obj.Kind == Kind.MenuLib)
            {
                string module = obj.Kind == Kind.MenuLib ? "Menu" : obj.Module;
                if (api.Signatures(module, m) != null) return CheckCall(mc, module, m, mc.Args, true);
                if (ExtendedApi.IsLibrary(module)) return TypeInfo.None;
                if (api.Extended.Types.Contains(module))
                {
                    if (!api.Extended.Fields.Contains(module + "." + m)) CheckModuleFunction(mc, module, m);
                    return TypeInfo.None;
                }
                AddApi(mc, module + ":" + m + " passes the module as an extra argument, use " + module + "." + m + "(...)", null);
                return TypeInfo.None;
            }
            string objPath = PathKey(mc.Obj);
            TypeInfo methodType;
            if (objPath != null && fields.TryGetValue(objPath + "." + m, out methodType) && methodType.Kind == Kind.LocGet)
            {
                if (mc.Args.Count > 0) AddUsage("get", mc.Args[0], null, null, 0);
                return TypeInfo.None;
            }
            bool menuish = obj.IsMenuObject || (obj.Kind == Kind.None && (Constructors.Contains(m) || m == "Gear" || m == "ToolTip"));
            if (!menuish)
            {
                if (functionDepth > 0 && obj.Kind == Kind.None && objPath != null) deferredMethods.Add(mc);
                return TypeInfo.None;
            }
            Expr arg0 = mc.Args.Count > 0 ? mc.Args[0] : null;
            CheckMenuMethod(mc, obj);
            string path = MenuChild(obj.MenuPath, arg0);
            if (m == "Find") return MenuResult(obj, Kind.Found, path, null);
            if (m == "Create")
            {
                if (obj.Kind == Kind.Tab2)
                {
                    AddUsage("tab", arg0, null, obj, 0, path, "Tab");
                    return MenuResult(obj, Kind.Tab3, path, "CThirdTab");
                }
                if (obj.Kind == Kind.Tab3)
                {
                    AddUsage("name", arg0, target != null ? GroupBase(target) : null, obj, 0, path, "Group");
                    return MenuResult(obj, Kind.Group, path, "CMenuGroup");
                }
                AddUsage("create", arg0, target, obj, 0, path, "Create");
                return MenuResult(obj, Kind.UnknownMenu, path, null);
            }
            if (Constructors.Contains(m))
            {
                AddUsage("name", arg0, target, obj, 0, path, m);
                if (m == "Combo") ComboItems(mc, 1, target ?? recv ?? "combo", obj);
                if (m == "ColorPicker" && obj.Kind == Kind.Widget) return MenuResult(obj, Kind.Attach, path, "CMenuColorPickerAttachment");
                return MenuResult(obj, Kind.Widget, path, WidgetClass(m));
            }
            if (m == "Update" && obj.MenuClass == "CMenuComboBox") ComboItems(mc, 0, recv ?? "combo", obj);
            if (m == "Gear")
            {
                AddUsage("name", arg0, "gear_" + (recv ?? "item"), obj, 0, path, "Gear");
                return MenuResult(obj, Kind.Gear, path, "CMenuGearAttachment");
            }
            if (m == "ToolTip")
            {
                AddUsage("tooltip", arg0, (recv ?? "item") + "_tip", obj, 0);
                return TypeInfo.None;
            }
            if (m == "Properties")
            {
                AddUsage("bindname", arg0, (recv ?? "key") + "_bind_name", obj, 0);
                return TypeInfo.None;
            }
            return TypeInfo.None;
        }

        void ExtractDictionary(TableExpr table)
        {
            foreach (TableField f in table.Fields)
            {
                string lang = f.Name ?? (f.Key is StringExpr ? ((StringExpr)f.Key).Value : null);
                if (lang == null) continue;
                if (!Languages.Contains(lang)) Languages.Add(lang);
                Flatten(lang, "", f.Value);
            }
        }

        void Flatten(string lang, string prefix, Expr value)
        {
            TableExpr sub = value as TableExpr;
            if (sub == null)
            {
                if (prefix.Length > 0) Entries.Add(new DictEntry { Lang = lang, Path = prefix, Value = value });
                return;
            }
            foreach (TableField f in sub.Fields)
            {
                string key = f.Name ?? (f.Key is StringExpr ? ((StringExpr)f.Key).Value : null);
                if (key == null) continue;
                Flatten(lang, prefix.Length == 0 ? key : prefix + "." + key, f.Value);
            }
        }

        void CheckCallbacks(Block root)
        {
            if (!api.Loaded || api.Callbacks.Count == 0 || root.Stats.Count == 0) return;
            ReturnStat ret = root.Stats[root.Stats.Count - 1] as ReturnStat;
            if (ret == null || ret.Values.Count == 0) return;
            List<KeyValuePair<string, Node>> names = new List<KeyValuePair<string, Node>>();
            NameExpr rn = Unparen(ret.Values[0]) as NameExpr;
            TableExpr rt = Unparen(ret.Values[0]) as TableExpr;
            if (rt != null)
            {
                CollectCallbackFields(rt, names);
            }
            else if (rn != null && rn.Local != null)
            {
                CollectCallbackNames(root, rn.Local, names);
            }
            foreach (KeyValuePair<string, Node> kv in names)
            {
                if (!kv.Key.StartsWith("On") || kv.Key.Length < 3 || !char.IsUpper(kv.Key[2])) continue;
                if (api.Callbacks.Contains(kv.Key)) continue;
                string s = Api.Suggest(kv.Key, api.Callbacks);
                AddApi(kv.Value, kv.Key + " is not a known callback, Umbrella will never call it" + (s != null ? " (did you mean " + s + "?)" : ""), null);
            }
        }

        static void CollectCallbackFields(Expr value, List<KeyValuePair<string, Node>> names)
        {
            TableExpr table = Unparen(value) as TableExpr;
            if (table == null) return;
            foreach (TableField f in table.Fields)
            {
                StringExpr key = f.Key as StringExpr;
                string name = f.Name ?? (key != null ? key.Value : null);
                if (name != null) names.Add(new KeyValuePair<string, Node>(name, f.Key ?? f.Value));
            }
        }

        void CollectCallbackNames(Block b, LocalVar table, List<KeyValuePair<string, Node>> names)
        {
            if (b == null) return;
            foreach (Stat s in b.Stats)
            {
                LocalStat local = s as LocalStat;
                if (local != null)
                {
                    int slot = local.Vars.IndexOf(table);
                    if (slot >= 0 && slot < local.Values.Count) CollectCallbackFields(local.Values[slot], names);
                    continue;
                }
                FunctionStat fs = s as FunctionStat;
                if (fs != null)
                {
                    IndexExpr ix = fs.Target as IndexExpr;
                    if (ix != null && ix.Obj is NameExpr && ((NameExpr)ix.Obj).Local == table && ix.Key is StringExpr)
                        names.Add(new KeyValuePair<string, Node>(((StringExpr)ix.Key).Value, fs));
                    continue;
                }
                AssignStat a = s as AssignStat;
                if (a != null)
                {
                    for (int i = 0; i < a.Targets.Count; i++)
                    {
                        Expr t = a.Targets[i];
                        if (t is NameExpr && ((NameExpr)t).Local == table && i < a.Values.Count) CollectCallbackFields(a.Values[i], names);
                        IndexExpr ix = t as IndexExpr;
                        if (ix != null && ix.Obj is NameExpr && ((NameExpr)ix.Obj).Local == table && ix.Key is StringExpr)
                            names.Add(new KeyValuePair<string, Node>(((StringExpr)ix.Key).Value, a));
                    }
                    continue;
                }
                DoStat d = s as DoStat;
                if (d != null) CollectCallbackNames(d.Body, table, names);
                IfStat branch = s as IfStat;
                if (branch != null)
                {
                    foreach (Block body in branch.Blocks) CollectCallbackNames(body, table, names);
                    CollectCallbackNames(branch.Else, table, names);
                }
            }
        }
    }
}
