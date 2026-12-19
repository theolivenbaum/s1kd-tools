// SPDX-License-Identifier: MIT

using System.Xml;
using System.Xml.Xsl;

using S1kdTools.IO;

namespace S1kdTools.Tools;

/// <summary><c>s1kd-aspp</c>: applicability statement preprocessor.</summary>
public sealed class AsppTool : Tool
{
    public override string Name => "aspp";
    public override string Description => "Applicability statement preprocessor.";
    public override string VersionLine => "aspp (s1kd-tools) 5.1.0";

    private const int ExitBadArg = 2;

    private const string Usage = """
        Usage:
          s1kd-aspp [options] [<object> ...]

        Options:
          -., --dump-disptext   Dump the built-in .disptext file.
          -,, --dump-xsl        Dump the built-in XSLT for generating display text.
          -A, --act <ACT>       Use <ACT> when generating display text.
          -a, --id <ID>         Use <ID> for DM-level applic.
          -C, --cct <CCT>       Use <CCT> when generating display text.
          -c, --search          Search for ACT/CCT data modules.
          -D, --delete          Remove all display text.
          -d, --dir <dir>       Directory to start search for ACT/CCT in.
          -F, --format <fmt>    Use a custom format string for generating display text.
          -f, --overwrite       Overwrite input file(s).
          -G, --disptext <file> Specify .disptext file.
          -g, --generate        Generate display text for applicability annotations.
          -k, --keep            Do not overwrite existing display text.
          -l, --list            Treat input as list of modules.
          -N, --omit-issue      Assume issue/inwork number are omitted.
          -p, --presentation    Convert semantic applicability to presentation applicability.
          -q, --quiet           Quiet mode.
          -r, --recursive       Search for ACT/CCT recursively.
          -t, --tags <mode>     Add display text tags before elements with applicability.
          -v, --verbose         Verbose output.
          -x, --xsl <XSL>       Use custom XSLT script to generate display text.
          -h, -?, --help        Show help/usage message.
              --version         Show version information.
          <object> ...          CSDB objects to process.

        """;

    private readonly List<string> _acts = [], _ccts = [];
    private string _id = "app-0000", _dir = ".";
    private bool _search, _delete, _overwrite, _generate, _keep, _list, _omitIssue, _presentation, _recursive;
    private string? _format, _dispTextFile, _tags, _xslFile, _xslText;
    private int _verbosity = 1;
    private ToolIO _io = null!;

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
                    Error(io, $"{arg} requires an argument");
                    return false;
                }
                value = args[++i];
                return true;
            }

            switch (arg)
            {
                case "-h": case "-?": case "--help": io.Out.Write(Usage); return 0;
                case "--version": io.Out.WriteLine(VersionLine); return 0;
                case "-.": case "--dump-disptext": io.Out.Write(DispTextConfig.BuiltinText); return 0;
                case "-,": case "--dump-xsl": Error(io, "--dump-xsl is not supported in this port."); return 0;
                case "-A": case "--act": if (!Need()) return ExitBadArg; _acts.Add(value!); _search = false; break;
                case "-a": case "--id": if (!Need()) return ExitBadArg; _id = value!; break;
                case "-C": case "--cct": if (!Need()) return ExitBadArg; _ccts.Add(value!); _search = false; break;
                case "-c": case "--search": _search = true; break;
                case "-D": case "--delete": _delete = true; break;
                case "-d": case "--dir": if (!Need()) return ExitBadArg; _dir = value!; break;
                case "-F": case "--format": if (!Need()) return ExitBadArg; _format = value; _generate = true; break;
                case "-f": case "--overwrite": _overwrite = true; break;
                case "-G": case "--disptext": if (!Need()) return ExitBadArg; _dispTextFile = value; _generate = true; break;
                case "-g": case "--generate": _generate = true; break;
                case "-k": case "--keep": _keep = true; break;
                case "-l": case "--list": _list = true; break;
                case "-N": case "--omit-issue": _omitIssue = true; break;
                case "-p": case "--presentation": _presentation = true; break;
                case "-q": case "--quiet": _verbosity--; break;
                case "-r": case "--recursive": _recursive = true; break;
                case "-t": case "--tags": if (!Need()) return ExitBadArg; _tags = value; break;
                case "-v": case "--verbose": _verbosity++; break;
                case "-x": case "--xsl": if (!Need()) return ExitBadArg; _xslFile = value; _generate = true; break;
                default:
                    if (arg.Length > 1 && arg[0] == '-')
                    {
                        Error(io, $"Unknown option: {arg}");
                        return ExitBadArg;
                    }
                    operands.Add(arg);
                    break;
            }
        }

        if (_xslFile is not null)
        {
            try
            {
                _xslText = Fs.ReadAllText(_xslFile);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                Error(io, $"Could not read XSLT: {_xslFile}: {e.Message}");
                return ExitBadArg;
            }
        }

        DispTextConfig? config = null;
        if (_generate && _xslText is null)
        {
            // Deliberate fix: an unreadable .disptext crashes the oracle; here it is a clean error.
            try
            {
                if (_dispTextFile is not null) config = DispTextConfig.Parse(XmlUtils.ReadDoc(Fs, _dispTextFile));
                else if (Csdb.FindConfig(Fs, Csdb.DispTextFileName, out var found)) config = DispTextConfig.Parse(XmlUtils.ReadDoc(Fs, found));
                else config = DispTextConfig.Builtin();
            }
            catch (Exception e) when (CliCommon.IsReadError(e))
            {
                Error(io, $"Could not read {_dispTextFile ?? Csdb.DispTextFileName}: {e.Message}");
                return ExitBadArg;
            }
            if (_format is not null) config.UseFormat(_format);
        }

        var inputs = new List<string>();
        if (_list)
        {
            foreach (var l in operands.Count == 0 ? ["-"] : operands)
            {
                var lines = ReadList(l);
                if (lines is null)
                {
                    if (_verbosity >= 1) Error(io, $"Could not read list: {l}");
                    continue;
                }
                inputs.AddRange(lines);
            }
        }
        else
        {
            inputs.AddRange(operands.Count == 0 ? ["-"] : operands);
        }

        foreach (var input in inputs) ProcessObject(input, config);
        return 0;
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
            return text.Split('\n').Select(l => l.Trim(' ', '\t', '\r', '\n')).Where(l => l.Length > 0).ToList();
        }
        catch (Exception e) when (CliCommon.IsReadError(e))
        {
            return null;
        }
    }

    private void ProcessObject(string input, DispTextConfig? config)
    {
        if (_verbosity >= 2) Info(_io, $"Processing {input}...");

        XmlDocument doc;
        try
        {
            doc = CliCommon.LoadXml(input, _io);
        }
        catch (Exception e) when (CliCommon.IsReadError(e))
        {
            if (_verbosity >= 1) Error(_io, $"Could not read {input}: {e.Message}");
            return;
        }

        var acts = new List<XmlDocument>();
        var ccts = new List<XmlDocument>();
        foreach (var a in _acts) if (ReadTable(a) is { } d) acts.Add(d);
        foreach (var c in _ccts) if (ReadTable(c) is { } d) ccts.Add(d);
        if (_search) SearchTables(doc, acts, ccts);

        if (_presentation) Aspp.Presentation(doc, _id);

        if (_delete)
        {
            Aspp.DeleteDisplayText(doc);
        }
        else if (_generate)
        {
            if (_xslText is not null) GenerateWithXsl(doc, acts, ccts);
            else Aspp.GenerateDisplayText(doc, acts, ccts, config!, _keep);
        }

        if (_tags is not null) Aspp.Tags(doc, _tags);

        if (_overwrite && input != "-")
        {
            XmlUtils.SaveDoc(doc, Fs, input);
        }
        else
        {
            CliCommon.WriteXml(_io.Out, doc);
            _io.Out.Write('\n');
        }
    }

    private XmlDocument? ReadTable(string path)
    {
        try
        {
            return XmlUtils.ReadDoc(Fs, path);
        }
        catch (Exception e) when (CliCommon.IsReadError(e))
        {
            if (_verbosity >= 1) Warning(_io, $"Could not read referenced object: {path}");
            return null;
        }
    }

    private void GenerateWithXsl(XmlDocument doc, List<XmlDocument> acts, List<XmlDocument> ccts)
    {
        XslCompiledTransform xsl;
        try
        {
            xsl = new XslCompiledTransform();
            using var reader = XmlReader.Create(new StringReader(_xslText!));
            xsl.Load(reader, XsltSettings.Default, null);
        }
        catch (Exception e) when (e is XsltException or XmlException)
        {
            if (_verbosity >= 1) Error(_io, $"Invalid XSLT: {(e is XmlException ? "XSLT compile error." : e.Message)}");
            return;
        }

        var mux = XmlUtils.NewDocument();
        var m = mux.CreateElement("mux");
        mux.AppendChild(m);
        if (doc.DocumentElement is not null) m.AppendChild(mux.ImportNode(doc.DocumentElement, true));
        var actsEl = mux.CreateElement("acts");
        foreach (var a in acts) if (a.DocumentElement is not null) actsEl.AppendChild(mux.ImportNode(a.DocumentElement, true));
        m.AppendChild(actsEl);
        var cctsEl = mux.CreateElement("ccts");
        foreach (var c in ccts) if (c.DocumentElement is not null) cctsEl.AppendChild(mux.ImportNode(c.DocumentElement, true));
        m.AppendChild(cctsEl);

        var args = new XsltArgumentList();
        args.AddParam("overwrite-display-text", "", !_keep);
        var result = Instance.Transform(xsl, mux, args);
        Instance.ReplaceRootFromMux(doc, result);
    }

    // ------------------------------------------------------------------ -c

    private void SearchTables(XmlDocument doc, List<XmlDocument> acts, List<XmlDocument> ccts)
    {
        var actRef = RefOf(doc, "applicCrossRefTableRef", "actref");
        if (actRef is null) return;
        var act = Locate(actRef);
        if (act is null) return;
        acts.Add(act);

        var cctRef = RefOf(act, "condCrossRefTableRef", "cctref");
        if (cctRef is null) return;
        var cct = Locate(cctRef);
        if (cct is not null) ccts.Add(cct);
    }

    private static XmlElement? RefOf(XmlDocument doc, string name, string legacy)
    {
        foreach (var e in Instance.Descendants(doc))
        {
            if (e.Name == name)
            {
                var dmRef = Instance.FirstChild(e, "dmRef");
                var ident = dmRef is null ? null : Instance.FirstChild(dmRef, "dmRefIdent");
                if (ident is not null) return ident;
            }
            else if (e.Name == legacy)
            {
                var refdm = Instance.FirstChild(e, "refdm");
                if (refdm is not null) return refdm;
            }
        }
        return null;
    }

    private XmlDocument? Locate(XmlElement ident)
    {
        string prefix = BuildPrefix(ident);
        string? found = null;
        try
        {
            string dir = Fs.GetFullPath(_dir);
            foreach (var f in Fs.EnumerateFiles(dir, _recursive))
            {
                string name = Path.GetFileName(f);
                if (!name.StartsWith(prefix, StringComparison.Ordinal)) continue;
                if (!name.StartsWith("DMC-", StringComparison.Ordinal) || !name.EndsWith(".XML", StringComparison.OrdinalIgnoreCase)) continue;
                found = f;
                break;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            found = null;
        }

        if (found is not null)
        {
            try { return XmlUtils.ReadDoc(Fs, found); }
            catch (Exception e) when (CliCommon.IsReadError(e)) { }
        }
        if (_verbosity >= 1) Warning(_io, $"Could not read referenced object: {prefix}");
        return null;
    }

    private string BuildPrefix(XmlElement ident)
    {
        string mic, sdc, sc, ss, sss, ac, dc, dcv, ic, icv, ilc, lc;
        var code = Instance.FirstChild(ident, "dmCode");
        if (code is not null)
        {
            string A(string n) => code.GetAttribute(n);
            mic = A("modelIdentCode"); sdc = A("systemDiffCode"); sc = A("systemCode"); ss = A("subSystemCode");
            sss = A("subSubSystemCode"); ac = A("assyCode"); dc = A("disassyCode"); dcv = A("disassyCodeVariant");
            ic = A("infoCode"); icv = A("infoCodeVariant"); ilc = A("itemLocationCode");
            lc = code.HasAttribute("learnCode") ? A("learnCode") + A("learnEventCode") : "";
        }
        else
        {
            var avee = Instance.FirstDescendant(ident, "avee");
            string C(string n) => avee is null ? "" : Instance.FirstChild(avee, n)?.InnerText ?? "";
            mic = C("modelic"); sdc = C("sdc"); sc = C("chapnum"); ss = C("section"); sss = C("subsect"); ac = C("subject");
            dc = C("discode"); dcv = C("discodev"); ic = C("incode"); icv = C("incodev"); ilc = C("itemloc");
            lc = "";
        }

        string prefix = $"DMC-{mic}-{sdc}-{sc}-{ss}{sss}-{ac}-{dc}{dcv}-{ic}{icv}-{ilc}";
        if (lc.Length > 0) prefix += "-" + lc;

        var iss = Instance.FirstChild(ident, "issueInfo") ?? Instance.FirstChild(ident, "issno");
        var lang = Instance.FirstChild(ident, "language");
        if (!_omitIssue)
        {
            if (iss is not null)
            {
                string n = iss.GetAttributeNode("issueNumber")?.Value ?? iss.GetAttribute("issno");
                string w = iss.GetAttributeNode("inWork")?.Value ?? iss.GetAttribute("inwork");
                if (w.Length == 0) w = "00";
                prefix += $"_{n}-{w}";
            }
            else if (lang is not null)
            {
                prefix += "_???-??";
            }
        }
        if (lang is not null)
        {
            string l = lang.GetAttributeNode("languageIsoCode")?.Value ?? lang.GetAttribute("language");
            string c = lang.GetAttributeNode("countryIsoCode")?.Value ?? lang.GetAttribute("country");
            prefix += $"_{l}-{c}";
        }
        return prefix;
    }
}
