// SPDX-License-Identifier: MIT

using System.Xml;

using S1kdTools.IO;

namespace S1kdTools.Tools;

/// <summary><c>s1kd-fmgen</c>: generate front matter content from a publication module.</summary>
public sealed class FmgenTool : Tool
{
    public override string Name => "fmgen";
    public override string Description => "Generate front matter content for a data module from a publication module.";
    public override string VersionLine => "s1kd-fmgen (s1kd-tools) 4.0.0";

    private const int ExitBadDate = 1;
    private const int ExitNoType = 2;
    private const int ExitBadType = 3;
    private const int ExitMerge = 4;
    private const int ExitBadPm = 7;

    private const string Usage = """
        Usage: s1kd-fmgen [-D <TYPE>] [-F <FMTYPES>] [-I <date>] [-P <PM>] [-p <name>=<val> ...] [-t <TYPE>] [-x <XSL>] [-,flqvh?] [<DM>...]

        Options:
          -,, --dump-fmtypes-xml      Dump the built-in .fmtypes file in XML format.
          -., --dump-fmtypes          Dump the built-in .fmtypes file in simple text format.
          -D, --dump-xsl <TYPE>       Dump the built-in XSLT for a type of front matter.
          -F, --fmtypes <FMTYPES>     Specify .fmtypes file.
          -f, --overwrite             Overwrite input data modules.
          -h, -?, --help              Show usage message.
          -I, --date <date>           Set the issue date of the generated front matter.
          -l, --list                  Treat input as list of data modules.
          -P, --pm <PM>               Generate front matter from the specified PM.
          -p, --param <name>=<value>  Pass parameters to the XSLT used to generate the front matter.
          -q, --quiet                 Quiet mode.
          -t, --type <TYPE>           Generate the specified type of front matter.
          -v, --verbose               Verbose output.
          -x, --xsl <XSL>             Override built-in or user-configured XSLT.
          --version                   Show version information.
          <DM>                        Generate front matter content based on the specified data modules.

        """;

    private int _verbosity = 1;
    private bool _sawUnsupported;
    private ToolIO _io = null!;
    private string? _fmTypesFile, _date, _pmFile, _type, _xsl;
    private bool _overwrite, _list;
    private readonly List<KeyValuePair<string, string>> _params = [];

    private void Err(string text) { if (_verbosity >= 1) Error(_io, text); }

    protected override int Execute(IReadOnlyList<string> args, ToolIO io)
    {
        _io = io;
        var operands = new List<string>();

        for (int i = 0; i < args.Count; i++)
        {
            string arg = args[i];
            string? value = null;
            bool Need()
            {
                if (i + 1 >= args.Count)
                {
                    Err($"{arg} requires an argument");
                    return false;
                }
                value = args[++i];
                return true;
            }

            switch (arg)
            {
                case "-h": case "-?": case "--help": io.Out.Write(Usage); return 0;
                case "--version": io.Out.WriteLine(VersionLine); return 0;
                case "-,": case "--dump-fmtypes-xml":
                    io.Out.Write(FrontMatter.BuiltinFmTypesXmlText);
                    return 0;
                case "-.": case "--dump-fmtypes": io.Out.Write(FrontMatter.BuiltinFmTypesText); return 0;
                case "-D": case "--dump-xsl":
                {
                    if (!Need()) return ExitNoType;
                    var text = FrontMatter.BuiltinXsl(value!);
                    if (text is null)
                    {
                        Err($"Unknown front matter type: {value}");
                        return ExitBadType;
                    }
                    io.Out.Write(text);
                    return 0;
                }
                case "-F": case "--fmtypes": if (!Need()) return ExitNoType; _fmTypesFile ??= value; break;
                case "-f": case "--overwrite": _overwrite = true; break;
                case "-I": case "--date": if (!Need()) return ExitNoType; _date = value; break;
                case "-l": case "--list": _list = true; break;
                case "-P": case "--pm": if (!Need()) return ExitNoType; _pmFile = value; break;
                case "-p": case "--param":
                {
                    if (!Need()) return ExitNoType;
                    int eq = value!.IndexOf('=');
                    string name = eq < 0 ? value : value[..eq];
                    string val = eq < 0 ? "" : value[(eq + 1)..];
                    if (!_params.Any(p => p.Key == name)) _params.Add(new(name, val));
                    break;
                }
                case "-q": case "--quiet": if (_verbosity > 0) _verbosity--; break;
                case "-t": case "--type": if (!Need()) return ExitNoType; _type = value; break;
                case "-v": case "--verbose": if (_verbosity < 3) _verbosity++; break;
                case "-x": case "--xsl": if (!Need()) return ExitNoType; _xsl = value; break;
                default:
                    if (arg.Length > 1 && arg[0] == '-')
                    {
                        Err($"Unknown option: {arg}");
                        return ExitNoType;
                    }
                    operands.Add(arg);
                    break;
            }
        }

        string pmPath = _pmFile ?? "-";
        XmlDocument pm;
        try
        {
            pm = CliCommon.LoadXml(pmPath, io);
        }
        catch (Exception e) when (CliCommon.IsReadError(e))
        {
            Err($"Error reading PM {pmPath}");
            return ExitBadPm;
        }

        List<FmTypeEntry> fmTypes;
        try
        {
            if (_fmTypesFile is not null) fmTypes = FrontMatter.ReadFmTypes(Fs, _fmTypesFile);
            else if (Csdb.FindConfig(Fs, Csdb.FmTypesFileName, out var found)) fmTypes = FrontMatter.ReadFmTypes(Fs, found);
            else fmTypes = FrontMatter.ParseFmTypes(FrontMatter.BuiltinFmTypesXml());
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            // Deliberate fix: an unreadable -F file crashes the oracle; here it is a clean error.
            Err($"Could not read {_fmTypesFile}: {e.Message}");
            return ExitNoType;
        }

        var dms = new List<string>();
        if (operands.Count == 0)
        {
            if (_type is not null)
            {
                var generated = Generate(pm, _type, null, FrontMatter.DefaultIgnoreDel(_type), null, out int code);
                if (generated is null) return code;
                CliCommon.WriteXml(io.Out, generated);
                io.Out.Write('\n');
                return 0;
            }
            if (!_list)
            {
                Err("No FM type specified.");
                return ExitNoType;
            }
            dms.AddRange(ReadList("-") ?? []);
        }
        else if (_list)
        {
            foreach (var l in operands)
            {
                var lines = ReadList(l);
                if (lines is null)
                {
                    Err($"Could not read list: {l}");
                    continue;
                }
                dms.AddRange(lines);
            }
        }
        else
        {
            dms.AddRange(operands);
        }

        foreach (var dm in dms)
        {
            int r = ProcessDm(pm, dm, fmTypes);
            if (r != 0) return r;
        }
        // Deliberate deviation (review F16/F25/C2): a front-matter DM of a type this tool cannot
        // generate is reported (the run goes on with the other DMs) and the exit status says so.
        return _sawUnsupported ? ExitBadType : 0;
    }

    private List<string>? ReadList(string path)
    {
        try
        {
            string text;
            if (path == "-")
            {
                using var r = _io.StdinText();
                text = r.ReadToEnd();
            }
            else
            {
                text = Fs.ReadAllText(path);
            }
            var list = new List<string>();
            foreach (var raw in text.Split('\n'))
            {
                int cut = raw.IndexOfAny(['\t', '\r', '\n']);
                string line = cut < 0 ? raw : raw[..cut];
                if (line.Length > 0) list.Add(line);
            }
            return list;
        }
        catch (Exception e) when (CliCommon.IsReadError(e))
        {
            return null;
        }
    }

    private XmlDocument? Generate(XmlDocument pm, string type, string? fmXsl, bool ignoreDel, string? dmName, out int code)
    {
        string? xsl = _xsl ?? fmXsl;
        if (xsl is null && !FrontMatter.BuiltinTypes.Contains(type) && FrontMatter.FindUnsupported(type: type) is { } unsupported)
        {
            string message = FrontMatter.NotSupportedMessage(unsupported);
            Err(dmName is null ? message : $"{dmName}: {message}");
            code = ExitBadType;
            return null;
        }
        var doc = FrontMatter.Generate(pm, type, xsl, _params, ignoreDel, RunOptions, out var error);
        code = (int)error;
        if (doc is not null) return doc;

        switch (error)
        {
            case FrontMatterError.UnknownType: Err($"Unknown front matter type: {type}"); break;
            case FrontMatterError.StylesheetNotFound: Err($"Failed to parse stylesheet {xsl}"); break;
        }
        if (dmName is not null) Err($"Failed to update {dmName}: Transformation using {xsl} failed.");
        return null;
    }

    private int ProcessDm(XmlDocument pm, string path, List<FmTypeEntry> fmTypes)
    {
        XmlDocument dm;
        try { dm = CliCommon.LoadXml(path, _io); }
        catch (Exception e) when (CliCommon.IsReadError(e)) { return 0; }

        string type;
        string? fmXsl = null;
        bool ignoreDel;
        if (_type is not null)
        {
            type = _type;
            ignoreDel = FrontMatter.DefaultIgnoreDel(type);
        }
        else
        {
            string code = FrontMatter.InfoCodeOf(dm);
            var entry = FrontMatter.FindType(fmTypes, code);
            if (entry is null && FrontMatter.FindUnsupported(infoCode: code) is { } unsupported)
            {
                Err($"{path}: {FrontMatter.NotSupportedMessage(unsupported)}");
                _sawUnsupported = true;
                return 0;
            }
            if (entry is null)
            {
                if (_verbosity >= 3) Info(_io, $"Skipping {path} as no FM type is associated with info code: {code}");
                return 0;
            }
            if (entry.Type.Length == 0) return 0;
            type = entry.Type;
            if (!string.IsNullOrEmpty(entry.Xsl)) fmXsl = entry.Xsl;
            ignoreDel = entry.IgnoreDel ?? FrontMatter.DefaultIgnoreDel(type);
        }

        if (_verbosity >= 2) Info(_io, $"Generating FM content for {path} ({type})...");

        var generated = Generate(pm, type, fmXsl, ignoreDel, path, out int gen);
        if (generated is null) return gen;

        if (type == "TITLE") FrontMatter.MergeTitlePage(generated, dm);

        var root = generated.DocumentElement;
        if (root is null)
        {
            Err($"Failed to update {path}: no front matter contents generated.");
            return ExitMerge;
        }
        var target = Instance.Descendants(dm).FirstOrDefault(e => e.Name == root.Name);
        if (target is null)
        {
            Err($"Failed to update {path}: no <{root.Name}> element to merge on.");
            return ExitMerge;
        }
        target.ParentNode!.ReplaceChild(dm.ImportNode(root, true), target);

        if (_date is not null && !FrontMatter.SetIssueDate(dm, pm, _date))
        {
            Err($"Bad date: {_date}");
            return ExitBadDate;
        }

        if (_overwrite && path != "-")
        {
            XmlUtils.SaveDoc(dm, Fs, path);
        }
        else
        {
            CliCommon.WriteXml(_io.Out, dm);
            _io.Out.Write('\n');
        }
        return 0;
    }
}
