// SPDX-License-Identifier: MIT

using System.Text;
using System.Xml;

namespace S1kdTools.Tools;

/// <summary><c>s1kd-ls</c>: list CSDB objects in a directory.</summary>
public sealed class LsTool : Tool
{
    public override string Name => "ls";
    public override string Description => "List CSDB objects in a directory.";
    public override string VersionLine => "s1kd-ls (s1kd-tools) 1.16.0";

    private const string Usage = """
        Usage: s1kd-ls [-0CDGIiLlMNnoPRrSUwX7] [<object>|<dir> ...]

        Options:
          -0, --null        Output null-delimited list.
          -C, --com         List comments.
          -D, --dm          List data modules.
          -e, --exec <cmd>  Execute <cmd> for each CSDB object.
          -G, --icn         List ICN files.
          -I, --inwork      Show only inwork issues.
          -i, --official    Show only official issues.
          -L, --dml         List DMLs.
          -l, --latest      Show only latest official/inwork issue.
          -M, --imf         List ICN metadata files.
          -N, --omit-issue  Assume issue/inwork numbers are omitted.
          -n, --other       List non-S1000D files.
          -o, --old         Show only old official/inwork issues.
          -P, --pm          List publication modules.
          -R, --read-only   Show only non-writable object files.
          -r, --recursive   Recursively search directories.
          -S, --smc         List SCORM content packages.
          -U, --upf         List data update files.
          -w, --writable    Show only writable object files.
          -X, --ddn         List DDNs.
          -7, --list        Treat input as list of CSDB objects.
              --version     Show version information.

        """;

    /// <summary>The object types, in printing order.</summary>
    private enum Kind { Com, Ddn, Dm, Dml, Icn, Imf, Pm, Smc, Upf, Other, None }

    private static readonly OptionSpec Spec = new OptionSpec()
        .Flag('0', "--null").Flag('C', "--com").Flag('D', "--dm").Arg('e', "--exec").Flag('G', "--icn")
        .Flag('I', "--inwork").Flag('i', "--official").Flag('L', "--dml").Flag('l', "--latest")
        .Flag('M', "--imf").Flag('N', "--omit-issue").Flag('n', "--other").Flag('o', "--old")
        .Flag('P', "--pm").Flag('R', "--read-only").Flag('r', "--recursive").Flag('S', "--smc")
        .Flag('U', "--upf").Flag('w', "--writable").Flag('X', "--ddn").Flag('7', "--list")
        .Flag('h', "-?", "--help").Long("--version", false, "--version");

    private sealed class State
    {
        public readonly HashSet<Kind> Selected = [];
        public readonly List<string>[] Groups = Enumerable.Range(0, (int)Kind.None).Select(_ => new List<string>()).ToArray();
        public bool Recursive, OnlyWritable, OnlyReadOnly, OmitIssue;
    }

    protected override int Execute(IReadOnlyList<string> args, ToolIO io)
    {
        var st = new State();
        bool nul = false, inwork = false, official = false, latest = false, old = false, list = false;
        string? exec = null;
        var operands = new List<string>();

        foreach (var p in Spec.ParseLiteral(args))
        {
            switch (p.Kind)
            {
                case ParsedKind.Unknown:
                    Error(io, $"Unknown option: {p.Name}");
                    return 2;
                case ParsedKind.MissingArgument:
                    Error(io, $"{p.Name} requires an argument");
                    return 2;
                case ParsedKind.Operand:
                    operands.Add(p.Name);
                    continue;
            }
            switch (p.Name)
            {
                case "-0": nul = true; break;
                case "-C": st.Selected.Add(Kind.Com); break;
                case "-D": st.Selected.Add(Kind.Dm); break;
                case "-e": exec = p.Value; break;
                case "-G": st.Selected.Add(Kind.Icn); break;
                case "-I": inwork = true; break;
                case "-i": official = true; break;
                case "-L": st.Selected.Add(Kind.Dml); break;
                case "-l": latest = true; break;
                case "-M": st.Selected.Add(Kind.Imf); break;
                case "-N": st.OmitIssue = true; break;
                case "-n": st.Selected.Add(Kind.Other); break;
                case "-o": old = true; break;
                case "-P": st.Selected.Add(Kind.Pm); break;
                case "-R": st.OnlyReadOnly = true; break;
                case "-r": st.Recursive = true; break;
                case "-S": st.Selected.Add(Kind.Smc); break;
                case "-U": st.Selected.Add(Kind.Upf); break;
                case "-w": st.OnlyWritable = true; break;
                case "-X": st.Selected.Add(Kind.Ddn); break;
                case "-7": list = true; break;
                case "-h": io.Out.Write(Usage); return 0;
                case "--version": io.Out.WriteLine(VersionLine); return 0;
            }
        }

        if (!st.Selected.Any(k => k != Kind.Other))
        {
            bool other = st.Selected.Contains(Kind.Other);
            if (!other)
                for (var k = Kind.Com; k < Kind.Other; k++) st.Selected.Add(k);
        }

        if (list)
        {
            var lists = operands.Count == 0 ? ["-"] : operands;
            foreach (var l in lists)
            {
                var entries = CliCommon.ReadListFile(l, io);
                if (entries is null)
                {
                    Error(io, $"Could not read list file '{l}'.");
                    return 1;
                }
                foreach (var e in entries) AddOperand(st, e);
            }
        }
        else if (operands.Count == 0)
        {
            ListDir(st, ".", "");
        }
        else
        {
            foreach (var o in operands) AddOperand(st, o);
        }

        var output = new List<string>();
        for (var k = Kind.Com; k < Kind.None; k++)
        {
            var g = st.Groups[(int)k];
            if (g.Count == 0) continue;
            if (k == Kind.Icn) g.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(IcnSortKey(a), IcnSortKey(b)));
            else g.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(Path.GetFileName(a), Path.GetFileName(b)));
            output.AddRange(Filter(st, k, g, official, inwork, latest, old));
        }

        if (exec is not null)
        {
            foreach (var path in output) CliCommon.Shell(exec.Replace("{}", path), io);
        }
        else
        {
            var sb = new StringBuilder();
            foreach (var path in output) sb.Append(path).Append(nul ? '\0' : '\n');
            io.Out.Write(sb.ToString());
        }
        return 0;
    }

    private static string IcnSortKey(string path)
    {
        string name = Path.GetFileName(path);
        int dot = name.IndexOf('.');
        return dot < 0 ? name : name[dot..] + name[..dot];
    }

    private static Kind Classify(string name)
    {
        bool xml = name.EndsWith(".XML", StringComparison.OrdinalIgnoreCase);
        bool S(string p) => name.StartsWith(p, StringComparison.Ordinal);
        // DME-/PME- names are extended data/publication modules (S1000D Chap 7.5.1 Para 2.3.3).
        if (IdentCodes.IsDataModuleFile(name)) return Kind.Dm;
        if (IdentCodes.IsPublicationModuleFile(name)) return Kind.Pm;
        if (S("COM-") && xml) return Kind.Com;
        if (S("IMF-") && xml) return Kind.Imf;
        if (S("ICN-")) return Kind.Icn;
        if (S("DDN-") && xml) return Kind.Ddn;
        if (S("DML-") && xml) return Kind.Dml;
        if ((S("SMC-") || S("SME-")) && xml) return Kind.Smc;
        if ((S("UPF-") || S("UPE-")) && xml) return Kind.Upf;
        if (name.StartsWith('.')) return Kind.None;
        return Kind.Other;
    }

    private static bool IsWritable(string path)
    {
        try { return !File.GetAttributes(path).HasFlag(FileAttributes.ReadOnly); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return true; }
    }

    private static bool PassesWritability(State st, string path)
    {
        if (!st.OnlyWritable && !st.OnlyReadOnly) return true;
        bool w = IsWritable(path);
        if (st.OnlyWritable && !w) return false;
        if (st.OnlyReadOnly && w) return false;
        return true;
    }

    private static void AddOperand(State st, string operand)
    {
        if (Directory.Exists(operand))
        {
            string prefix = operand == "." ? "" : operand.EndsWith('/') ? operand : operand + "/";
            ListDir(st, operand, prefix);
        }
        else if (File.Exists(operand))
        {
            var k = Classify(Path.GetFileName(operand));
            if (k != Kind.None && st.Selected.Contains(k) && PassesWritability(st, operand))
                st.Groups[(int)k].Add(operand);
        }
    }

    private static void ListDir(State st, string dir, string prefix)
    {
        IEnumerable<string> entries;
        try { entries = Directory.EnumerateFileSystemEntries(dir).Select(e => Path.GetFileName(e)).ToList(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return; }

        foreach (var name in entries)
        {
            string path = prefix + name;
            string fsPath = prefix.Length == 0 ? name : path;
            if (!PassesWritability(st, fsPath)) continue;
            var k = Classify(name);
            if (k != Kind.Other && k != Kind.None && st.Selected.Contains(k))
                st.Groups[(int)k].Add(path);
            else if (st.Recursive && Directory.Exists(fsPath))
                ListDir(st, fsPath, path + "/");
            else if (k == Kind.Other && st.Selected.Contains(Kind.Other))
                st.Groups[(int)k].Add(path);
        }
    }

    private static bool IsOfficial(State st, string path)
    {
        if (st.OmitIssue)
        {
            try
            {
                var doc = XmlUtils.ReadDoc(path);
                var a = doc.SelectSingleNode("(//@inWork|//@inwork)[1]");
                return a is null || a.Value == "00";
            }
            catch (Exception e) when (CliCommon.IsReadError(e))
            {
                return true;
            }
        }
        string name = Path.GetFileName(path);
        int u = name.IndexOf('_');
        if (u < 0 || name.Length - (u + 1) < 6 || name[u + 4] != '-') return true;
        return name.Substring(u + 5, 2) == "00";
    }

    /// <summary>Whether <paramref name="other"/> agrees with <paramref name="name"/> on the characters before <paramref name="name"/>'s first <c>_</c>.</summary>
    private static bool SameObject(string name, string other)
    {
        int u = name.IndexOf('_');
        if (u < 0) return name == other;
        return other.Length >= u && string.CompareOrdinal(name, 0, other, 0, u) == 0;
    }

    private static (string, string) IcnIdentity(string path)
    {
        string name = Path.GetFileName(path);
        int dash = name.LastIndexOf('-');
        if (dash < 0) return (name, "");
        return (name[..Math.Max(0, dash - 3)], name[dash..]);
    }

    private static List<string> Filter(State st, Kind k, List<string> g, bool official, bool inwork, bool latest, bool old)
    {
        switch (k)
        {
            case Kind.Com:
            case Kind.Ddn:
                return old ? [] : g;
            case Kind.Other:
                return g;
            case Kind.Icn:
                if (inwork) return [];
                if (latest || old)
                {
                    var r = new List<string>();
                    for (int i = 0; i < g.Count; i++)
                    {
                        bool nextSame = i + 1 < g.Count && IcnIdentity(g[i + 1]) == IcnIdentity(g[i]);
                        if (latest ? !nextSame : nextSame) r.Add(g[i]);
                    }
                    return r;
                }
                return g;
        }

        IEnumerable<string> items = g;
        if (official) items = items.Where(p => IsOfficial(st, p));
        else if (inwork) items = items.Where(p => !IsOfficial(st, p));
        var list = items.ToList();

        if (latest)
        {
            var r = new List<string>();
            for (int i = 0; i < list.Count; i++)
            {
                if (i + 1 < list.Count && SameObject(Path.GetFileName(list[i + 1]), Path.GetFileName(list[i]))) continue;
                r.Add(list[i]);
            }
            return r;
        }
        if (old)
        {
            var r = new List<string>();
            for (int i = 0; i < list.Count; i++)
            {
                string name = Path.GetFileName(list[i]);
                if (name.Count(c => c == '_') >= 2 && i + 1 < list.Count && SameObject(name, Path.GetFileName(list[i + 1])))
                    r.Add(list[i]);
            }
            return r;
        }
        return list;
    }
}
