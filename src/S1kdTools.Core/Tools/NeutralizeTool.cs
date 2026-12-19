// SPDX-License-Identifier: MIT

using System.Xml;

namespace S1kdTools.Tools;

/// <summary><c>s1kd-neutralize</c>: add or remove IETP-neutral metadata.</summary>
public sealed class NeutralizeTool : Tool
{
    public override string Name => "neutralize";
    public override string Description => "Generate IETP-neutral metadata for CSDB objects.";
    public override string VersionLine => "s1kd-neutralize (s1kd-tools) 1.11.0";

    private const int ExitBadOption = 2;

    private const string Usage = """
        Usage: s1kd-neutralize [-o <file>] [-Dflnqvh?] [<object>...]

        Options:
          -D, --delete      Remove neutral metadata.
          -f, --overwrite   Overwrite CSDB objects automatically.
          -h, -?, --help    Show usage message.
          -l, --list        Treat input as list of CSDB objects.
          -n, --namespace   Include IETP namespaces on elements.
          -o, --out <file>  Output to <file> instead of stdout.
          -q, --quiet       Quiet mode.
          -v, --verbose     Verbose output.
          --version         Show version information.

        """;

    private static readonly OptionSpec Spec = new OptionSpec()
        .Flag('D', "--delete").Flag('f', "--overwrite").Flag('h', "--help").Flag('?').Flag('l', "--list")
        .Flag('n', "--namespace").Arg('o', "--out").Flag('q', "--quiet").Flag('v', "--verbose")
        .Long("--version", false, "--version");

    private enum Level { Quiet, Normal, Verbose }

    private sealed class Options
    {
        public bool Delete, Overwrite, List, Namespaces;
        public string? Out;
        public Level Verbosity = Level.Normal;
    }

    protected override int Execute(IReadOnlyList<string> args, ToolIO io)
    {
        var o = new Options();
        var operands = new List<string>();

        for (int i = 0; i < args.Count; i++)
        {
            string a = args[i];
            bool exact = a.Length == 2 && a[0] == '-' && Spec.TryShort(a[1], out var opt) || Spec.TryLong(a, out opt);
            if (exact)
            {
                string? value = null;
                if (opt.HasArg)
                {
                    if (i + 1 >= args.Count)
                    {
                        if (o.Verbosity > Level.Quiet) Error(io, $"{a} requires an argument");
                        return ExitBadOption;
                    }
                    value = args[++i];
                }
                if (Apply(o, opt.Key, value, io) is int code) return code;
                continue;
            }
            if (a.Length > 2 && a[0] == '-' && a[1] != '-')
            {
                // A cluster of flags, applied left to right until a letter that is not one.
                bool ok = true;
                foreach (char c in a.AsSpan(1))
                {
                    if (!Spec.TryShort(c, out var f) || f.HasArg) { ok = false; break; }
                    if (Apply(o, f.Key, null, io) is int code) return code;
                }
                if (ok) continue;
            }
            if (a.Length > 1 && a[0] == '-')
            {
                if (o.Verbosity > Level.Quiet) Error(io, $"Unknown option: {a}");
                return ExitBadOption;
            }
            operands.Add(a);
        }

        if (o.List)
        {
            if (operands.Count == 0) ProcessList("-", o, io);
            else foreach (string list in operands) ProcessList(list, o, io);
        }
        else if (operands.Count == 0) Process("-", o, io, listed: false);
        else foreach (string path in operands) Process(path, o, io, listed: false);

        return 0;
    }

    private int? Apply(Options o, string key, string? value, ToolIO io)
    {
        switch (key)
        {
            case "-D": o.Delete = true; break;
            case "-f": o.Overwrite = true; break;
            case "-h" or "-?": io.Out.Write(Usage); return 0;
            case "-l": o.List = true; break;
            case "-n": o.Namespaces = true; break;
            case "-o": o.Out = value; break;
            case "-q": o.Verbosity = Level.Quiet; break;
            case "-v": o.Verbosity = Level.Verbose; break;
            case "--version": io.Out.WriteLine(VersionLine); return 0;
        }
        return null;
    }

    private void ProcessList(string list, Options o, ToolIO io)
    {
        var paths = CliCommon.ReadListFile(list, io);
        if (paths is null)
        {
            if (o.Verbosity > Level.Quiet) Error(io, $"Could not read list: {list}");
            return;
        }
        foreach (string path in paths) Process(path, o, io, listed: true);
    }

    private void Process(string path, Options o, ToolIO io, bool listed)
    {
        if (o.Verbosity >= Level.Verbose) Info(io, $"Adding neutral metadata to {path}...");

        XmlDocument doc;
        try
        {
            doc = CliCommon.LoadXml(path, io);
        }
        catch (Exception e) when (CliCommon.IsReadError(e))
        {
            if (o.Verbosity > Level.Quiet) Error(io, $"Could not read {path}: {e.Message}");
            return;
        }

        var result = o.Delete ? Neutralizer.RemoveNeutralMetadata(doc) : Neutralizer.Neutralize(doc, o.Namespaces);

        if (o.Overwrite && path != "-")
            XmlUtils.SaveDoc(result, Fs, path);
        else if (o.Out is not null)
            XmlUtils.SaveDoc(result, Fs, o.Out);
        else if (!listed)
        {
            // In list mode without -f or -o the original writes nothing (neutralize.md 4.5); kept.
            CliCommon.WriteXml(io.Out, result);
            io.Out.Write('\n');
        }
    }
}
