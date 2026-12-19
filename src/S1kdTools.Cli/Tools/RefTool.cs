// SPDX-License-Identifier: MIT

using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.XPath;

namespace S1kdTools.Tools;

/// <summary><c>s1kd-ref</c>: generate XML for references to CSDB objects.</summary>
public sealed class RefTool : Tool
{
    public override string Name => "ref";
    public override string Description => "Generate XML to reference CSDB objects.";
    public override string VersionLine => "ref (3.8.1)";

    private const int ExitMissingFile = 1;
    private const int ExitBadInput = 2;
    private const int ExitBadIssue = 3;
    private const int ExitBadXPath = 4;

    private const int Quiet = 0, Normal = 1, Verbose = 2, Debug = 3;

    private const string XLinkNs = "http://www.w3.org/1999/xlink";

    private const string Usage = """
        Usage: s1kd-ref [-cdfgiLlqRrStuvh?] [-$ <issue>] [-s <src>] [-T <opts>] [-o <dst>] [-x <xpath>] [-3 <file>] [<code>|<file> ...]

        Options:
          -$, --issue <issue>        Output XML for the specified issue of S1000D.
          -c, --content              Only transform textual references in the content section.
          -d, --include-date         Include issue date (target must be file).
          -f, --overwrite            Overwrite source data module instead of writing to stdout.
          -h, -?, --help             Show this help message.
          -i, --include-issue        Include issue info.
          -L, --list                 Treat input as a list of CSDB objects.
          -l, --include-lang         Include language.
          -o, --out <dst>            Output to <dst> instead of stdout.
          -g, --guess-prefix         Accept references without a prefix.
          -q, --quiet                Quiet mode. Do not print errors.
          -R, --repository-id        Generate a <repositorySourceDmIdent>.
          -r, --add                  Add reference to data module's <refs> table.
          -S, --source-id            Generate a <sourceDmIdent> or <sourcePmIdent>.
          -s, --source <src>         Source data module to add references to.
          -T, --transform <opts>     Transform textual references to XML in objects.
          -t, --include-title        Include title (target must be file)
          -u, --include-url          Include xlink:href to the full URL/filename.
          -v, --verbose              Verbose output.
          -x, --xpath <xpath>        Transform textual references using <xpath>.
          -3, --externalpubs <file>  Use a custom .externalpubs file.
          --version                  Show version information.
          <code>                     The code of the reference (must include prefix DMC/PMC/etc.).
          <file>                     A file to reference, or transform references in (-T).

        """;

    private static readonly OptionSpec Spec = new OptionSpec()
        .Arg('$', "--issue").Flag('c', "--content").Flag('d', "--include-date").Flag('f', "--overwrite")
        .Flag('h', "--help").Flag('?').Flag('i', "--include-issue").Flag('L', "--list").Flag('l', "--include-lang")
        .Arg('o', "--out").Flag('g', "--guess-prefix").Flag('q', "--quiet").Flag('R', "--repository-id")
        .Flag('r', "--add").Flag('S', "--source-id").Arg('s', "--source").Arg('T', "--transform")
        .Flag('t', "--include-title").Flag('u', "--include-url").Flag('v', "--verbose").Arg('x', "--xpath")
        .Arg('3', "--externalpubs").Long("--version", false, "--version");

    /// <summary>The letters that may be bundled into one argument.</summary>
    private const string ClusterLetters = "cdfgiLlrRStu";

    private static readonly string[] Issues = ["2.0", "2.1", "2.2", "2.3", "3.0", "4.0", "4.1", "4.2", "5.0"];

    private sealed class Options
    {
        public bool Content, Date, Overwrite, Guess, Issue, List, Lang, Repository, Add, SourceId, Title, Url;
        public string? Out, Transform, XPath, ExternalPubsFile;
        public string Source = "-";
        public string TargetIssue = "5.0";
        public int Verbosity = Normal;

        /// <summary>Whether a flag is set that makes the target file be read.</summary>
        public bool ReadsFile => Content || Date || Guess || Issue || Lang || Add || Repository || SourceId || Title || Url;
    }

    /// <summary>A failure that ends the run with an exit code (the message, if any, already printed).</summary>
    private sealed class RefException(int exit) : Exception
    {
        public int Exit { get; } = exit;
    }

    private Options _o = new();
    private ToolIO _io = null!;
    private XmlDocument _doc = XmlUtils.NewDocument();
    private XmlDocument? _extPubs;
    private byte[]? _stdinBytes;

    public override int Run(IReadOnlyList<string> args, ToolIO io)
    {
        _o = new Options();
        _io = io;
        _doc = XmlUtils.NewDocument();
        _extPubs = null;
        _stdinBytes = null;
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
                    if (i + 1 >= args.Count) return ExitBadInput;
                    value = args[++i];
                }
                if (Apply(opt.Key, value) is int code) return code;
                continue;
            }
            if (a.Length > 1 && a[0] == '-' && a[1] != '-' && a.Skip(1).All(c => ClusterLetters.Contains(c)))
            {
                foreach (char c in a.AsSpan(1))
                {
                    Spec.TryShort(c, out var f);
                    Apply(f.Key, null);
                }
                continue;
            }
            if (a.Length > 1 && a[0] == '-')
            {
                Err($"Unknown option: {a}");
                return ExitBadInput;
            }
            operands.Add(a);
        }

        LoadExternalPubs();

        try
        {
            if (_o.Transform is not null) return TransformAll(operands);

            if (operands.Count == 0)
            {
                using var reader = io.StdinText();
                string? line;
                while ((line = reader.ReadLine()) is not null)
                {
                    string code = line.Trim();
                    if (code.Length == 0) continue;
                    ProcessOperand(code, null, "");
                }
            }
            else
            {
                foreach (string operand in operands)
                {
                    if (operand.StartsWith("URN:S1000D:", StringComparison.Ordinal))
                        ProcessOperand(operand["URN:S1000D:".Length..], null, operand);
                    else
                        ProcessOperand(Icn.BaseName(operand), operand, operand);
                }
            }
        }
        catch (RefException e)
        {
            return e.Exit;
        }
        return 0;
    }

    private int? Apply(string key, string? value)
    {
        switch (key)
        {
            case "-$":
                if (!Issues.Contains(value))
                {
                    Err($"Unsupported issue: {value}");
                    return ExitBadIssue;
                }
                _o.TargetIssue = value!;
                break;
            case "-c": _o.Content = true; break;
            case "-d": _o.Date = true; break;
            case "-f": _o.Overwrite = true; break;
            case "-h" or "-?": _io.Out.Write(Usage); return 0;
            case "-i": _o.Issue = true; break;
            case "-L": _o.List = true; break;
            case "-l": _o.Lang = true; break;
            case "-o": _o.Out = value; break;
            case "-g": _o.Guess = true; break;
            case "-q": _o.Verbosity = Math.Max(Quiet, _o.Verbosity - 1); break;
            case "-R": _o.Repository = true; _o.SourceId = true; _o.Issue = true; _o.Lang = true; break;
            case "-r": _o.Add = true; break;
            case "-S": _o.SourceId = true; _o.Issue = true; _o.Lang = true; break;
            case "-s": _o.Source = value!; break;
            case "-T": _o.Transform = value; break;
            case "-t": _o.Title = true; break;
            case "-u": _o.Url = true; break;
            case "-v": _o.Verbosity = Math.Min(Debug, _o.Verbosity + 1); break;
            case "-x": _o.XPath = value; break;
            case "-3": _o.ExternalPubsFile = value; break;
            case "--version": _io.Out.WriteLine(VersionLine); return 0;
        }
        return null;
    }

    private void Err(string text)
    {
        if (_o.Verbosity > Quiet) Error(_io, text);
    }

    private void Warn(string text)
    {
        if (_o.Verbosity > Quiet) Warning(_io, text);
    }

    private void LoadExternalPubs()
    {
        string? path = _o.ExternalPubsFile;
        if (path is null && Csdb.FindConfig(Csdb.ExternalPubsFileName, out string found)) path = found;
        if (path is null) return;
        try
        {
            _extPubs = XmlUtils.ReadDoc(path);
        }
        catch (Exception e) when (CliCommon.IsReadError(e))
        {
            _extPubs = null;
        }
    }

    // ================================================================ operands

    private void ProcessOperand(string code, string? file, string href)
    {
        var reference = Build(code, file, href);
        reference = Downgrade(reference);

        if (_o.Add)
        {
            Insert(reference, code);
            return;
        }

        if (_o.Out is not null)
            File.WriteAllText(_o.Out, reference.OuterXml, new UTF8Encoding(false));
        else
            _io.Out.Write(reference.OuterXml + "\n");
    }

    private XmlDocument? ReadXml(string? file)
    {
        if (file is null) return null;
        try
        {
            return XmlUtils.ReadDoc(file);
        }
        catch (Exception e) when (CliCommon.IsReadError(e))
        {
            return null;
        }
    }

    private static readonly string[] Prefixes = ["DMC-", "DME-", "PMC-", "PME-", "SMC-", "SME-", "COM-", "DML-", "ICN-", "CSN-"];

    private static bool HasPrefix(string code) => Prefixes.Any(p => code.StartsWith(p, StringComparison.Ordinal));

    /// <summary>Builds the reference element for one code (and the file it came from, if any).</summary>
    private XmlElement Build(string code, string? file, string href)
    {
        if (_o.Guess) code = GuessPrefix(code);

        XmlDocument? target = _o.ReadsFile ? ReadXml(file) : null;

        if (!HasPrefix(code))
        {
            if (FindExternalPub(code) is { } def) return (XmlElement)_doc.ImportNode(def, true);

            var content = target ?? ReadXml(file);
            if (content is not null && CodeOfDocument(content) is { } derived && HasPrefix(derived) && !derived.StartsWith("CSN-", StringComparison.Ordinal))
            {
                code = derived;
                target = _o.ReadsFile ? content : null;
            }
            else
                return ExternalPubRef(code, href);
        }

        if (code.StartsWith("DMC-", StringComparison.Ordinal) || code.StartsWith("DME-", StringComparison.Ordinal))
            return DmRef(code, target, href);
        if (code.StartsWith("PMC-", StringComparison.Ordinal) || code.StartsWith("PME-", StringComparison.Ordinal))
            return PmRef(code, target, href);
        if (code.StartsWith("SMC-", StringComparison.Ordinal) || code.StartsWith("SME-", StringComparison.Ordinal))
            return SmcRef(code, target, href);
        if (code.StartsWith("COM-", StringComparison.Ordinal))
            return CommentRef(code, target, href);
        if (code.StartsWith("DML-", StringComparison.Ordinal))
            return DmlRef(code, target, href);
        if (code.StartsWith("ICN-", StringComparison.Ordinal))
        {
            var icn = _doc.CreateElement("infoEntityRef");
            icn.SetAttribute("infoEntityRefIdent", code);
            return icn;
        }
        return CsnRef(code, href);
    }

    // ---------------------------------------------------------------- guessing prefixes

    private const string X = "[0-9A-Z]";
    private const string IssuePart = "(?:_[0-9]{3}-[0-9]{2})?";
    private const string LangPart = "(?:_[A-Z]{2}-[A-Z]{2})?";
    private static readonly string DmShape = $"{X}{{2,14}}-{X}{{1,4}}-{X}{{2,3}}-{X}{{2}}-{X}{{2,4}}-{X}{{3,5}}-{X}{{4}}-[ABCDT](?:-{X}{{4}})?{IssuePart}{LangPart}";
    private static readonly string DmeShape = $"{X}+-{X}+-{DmShape}";
    private static readonly string PmShape = $"{X}{{2,14}}-{X}{{5}}-{X}{{5}}-[0-9]{{2}}{IssuePart}{LangPart}";
    private static readonly string PmeShape = $"{X}+-{X}+-{PmShape}";
    private static readonly string ComShape = $"{X}{{2,14}}-{X}{{5}}-[0-9]{{4}}-[0-9]{{5}}-[QIR]{LangPart}";
    private static readonly string DmlShape = $"{X}{{2,14}}-{X}{{5}}-[CPS]-[0-9]{{4}}-[0-9]{{5}}{IssuePart}";
    private static readonly string CsnShape = $"{X}{{2,14}}-{X}{{1,4}}-{X}{{2,3}}-{X}{{2}}-{X}{{2,4}}-{X}{{3,5}}-{X}{{4}}-[ABCDT]";
    private static readonly string IcnShape = $"ICN-(?:{X}{{5}}-{X}{{5,10}}-[0-9]{{3}}-[0-9]{{2}}|{X}{{2,14}}-{X}{{1,4}}-{X}{{6,9}}-{X}-{X}{{5}}-{X}{{5}}-[A-Z]-[0-9]{{2,3}}-[0-9]{{1,2}})";

    private static readonly (string Prefix, Regex Shape)[] Guesses =
    [
        ("DME-", new Regex($"^{DmeShape}$")),
        ("DMC-", new Regex($"^{DmShape}$")),
        ("PME-", new Regex($"^{PmeShape}$")),
        ("PMC-", new Regex($"^{PmShape}$")),
        ("COM-", new Regex($"^{ComShape}$")),
        ("DML-", new Regex($"^{DmlShape}$")),
    ];

    private static string GuessPrefix(string code)
    {
        if (HasPrefix(code)) return code;
        foreach (var (prefix, shape) in Guesses)
            if (shape.IsMatch(code)) return prefix + code;
        return code;
    }

    // ---------------------------------------------------------------- .externalpubs

    private XmlElement? FindExternalPub(string code)
    {
        if (_extPubs is null) return null;
        var defs = _extPubs.SelectNodes("/externalPubs/externalPubRef")?.OfType<XmlElement>().ToList() ?? [];
        string? CodeOf(XmlElement d) => d.SelectSingleNode("externalPubRefIdent/externalPubCode")?.InnerText;
        return defs.FirstOrDefault(d => CodeOf(d) == code)
            ?? defs.FirstOrDefault(d => CodeOf(d) is { } c && code.StartsWith(c, StringComparison.Ordinal));
    }

    private XmlElement ExternalPubRef(string code, string href)
    {
        var r = _doc.CreateElement("externalPubRef");
        var ident = Append(r, "externalPubRefIdent");
        Append(ident, _o.Title ? "externalPubTitle" : "externalPubCode").InnerText = code;
        AddHref(r, href);
        return r;
    }

    // ---------------------------------------------------------------- codes of documents (non-standard file names)

    /// <summary>The code a document's ident spells, or null (ref.md 4.2).</summary>
    private static string? CodeOfDocument(XmlDocument doc)
    {
        if (doc.DocumentElement is null) return null;
        var sb = new StringBuilder();
        Visit(doc.DocumentElement, sb);
        string code = sb.ToString().Trim();
        return code.Length == 0 ? null : code;
    }

    private static readonly HashSet<string> SkippedRefs = ["commentRef", "dmRef", "refdm", "dmlRef", "pmRef", "refpm"];

    private static void Visit(XmlElement e, StringBuilder sb)
    {
        if (SkippedRefs.Contains(e.Name)) return;
        switch (e.Name)
        {
            case "dmIdent" or "dmaddres": DmIdentCode(e, sb); break;
            case "pmIdent" or "pmaddres": PmIdentCode(e, sb); break;
            case "scormContentPackageIdent": SmcIdentCode(e, sb); break;
            case "commentIdent" or "cstatus": CommentIdentCode(e, sb); break;
            case "dmlIdent": DmlIdentCode(e, sb); break;
            case "dml" when e["dmlc"] is not null: DmlIdentCode(e, sb); break;
            case "imfIdent": sb.Append("ICN-").Append((e["imfCode"])?.GetAttribute("imfIdentIcn")); break;
        }
        foreach (var child in e.ChildNodes.OfType<XmlElement>()) Visit(child, sb);
    }

    private static string Child(XmlElement? e, string name) => e?[name]?.InnerText ?? "";

    private static void Extension(XmlElement ident, StringBuilder sb, string ext3)
    {
        if (ident["identExtension"] is { } x)
            sb.Append(x.GetAttribute("extensionProducer")).Append('-').Append(x.GetAttribute("extensionCode")).Append('-');
        else if (ident[ext3] is { } x3)
            sb.Append(Child(x3, "dmeproducer")).Append('-').Append(Child(x3, "dmecode")).Append('-');
    }

    private static void IssueAndLanguage(XmlElement ident, StringBuilder sb, bool issue = true, bool language = true)
    {
        if (issue)
        {
            if (ident["issueInfo"] is { } ii) sb.Append('_').Append(ii.GetAttribute("issueNumber")).Append('-').Append(ii.GetAttribute("inWork"));
            else if (ident["issno"] is { } i3) sb.Append('_').Append(i3.GetAttribute("issno")).Append('-').Append(i3.GetAttribute("inwork"));
        }
        if (language && ident["language"] is { } l)
        {
            if (l.HasAttribute("languageIsoCode")) sb.Append('_').Append(l.GetAttribute("languageIsoCode")).Append('-').Append(l.GetAttribute("countryIsoCode"));
            else sb.Append('_').Append(l.GetAttribute("language")).Append('-').Append(l.GetAttribute("country"));
        }
    }

    private static void DmIdentCode(XmlElement e, StringBuilder sb)
    {
        bool ext = e["identExtension"] is not null || e["dmcextension"] is not null;
        sb.Append(ext ? "DME-" : "DMC-");
        Extension(e, sb, "dmcextension");
        if (e["dmCode"] is { } c)
        {
            string A(string n) => c.GetAttribute(n);
            sb.Append($"{A("modelIdentCode")}-{A("systemDiffCode")}-{A("systemCode")}-{A("subSystemCode")}{A("subSubSystemCode")}-{A("assyCode")}-{A("disassyCode")}{A("disassyCodeVariant")}-{A("infoCode")}{A("infoCodeVariant")}-{A("itemLocationCode")}");
            if (c.HasAttribute("learnCode")) sb.Append('-').Append(A("learnCode")).Append(A("learnEventCode"));
        }
        else if (e["dmc"]?["avee"] is { } v)
        {
            string C(string n) => Child(v, n);
            sb.Append($"{C("modelic")}-{C("sdc")}-{C("chapnum")}-{C("section")}{C("subsect")}-{C("subject")}-{C("discode")}{C("discodev")}-{C("incode")}{C("incodev")}-{C("itemloc")}");
        }
        IssueAndLanguage(e, sb);
    }

    private static void PmIdentCode(XmlElement e, StringBuilder sb)
    {
        bool ext = e["identExtension"] is not null || e["pmcextension"] is not null;
        sb.Append(ext ? "PME-" : "PMC-");
        Extension(e, sb, "pmcextension");
        // Only the 3.0 pmc spells a code here; a 4.x pmCode contributes nothing (ref.md 8, kept).
        if (e["pmc"] is { } p)
            sb.Append($"{Child(p, "modelic")}-{Child(p, "pmissuer")}-{Child(p, "pmnumber")}-{Child(p, "pmvolume")}");
        IssueAndLanguage(e, sb);
    }

    private static void SmcIdentCode(XmlElement e, StringBuilder sb)
    {
        sb.Append(e["identExtension"] is not null ? "SME-" : "SMC-");
        Extension(e, sb, "-");
        if (e["scormContentPackageCode"] is { } c)
            sb.Append($"{c.GetAttribute("modelIdentCode")}-{c.GetAttribute("scormContentPackageIssuer")}-{c.GetAttribute("scormContentPackageNumber")}-{c.GetAttribute("scormContentPackageVolume")}");
        IssueAndLanguage(e, sb);
    }

    private static void CommentIdentCode(XmlElement e, StringBuilder sb)
    {
        sb.Append("COM-");
        if (e["commentCode"] is { } c)
            sb.Append($"{c.GetAttribute("modelIdentCode")}-{c.GetAttribute("senderIdent")}-{c.GetAttribute("yearOfDataIssue")}-{c.GetAttribute("seqNumber")}-{c.GetAttribute("commentType")}");
        else if (e["ccode"] is { } c3)
            sb.Append($"{Child(c3, "modelic")}-{Child(c3, "sendid")}-{Child(c3, "diyear")}-{Child(c3, "seqnum")}-{c3["ctype"]?.GetAttribute("type")}");
        IssueAndLanguage(e, sb, issue: false);
    }

    private static void DmlIdentCode(XmlElement e, StringBuilder sb)
    {
        sb.Append("DML-");
        if (e["dmlCode"] is { } c)
            sb.Append($"{c.GetAttribute("modelIdentCode")}-{c.GetAttribute("senderIdent")}-{c.GetAttribute("dmlType")}-{c.GetAttribute("yearOfDataIssue")}-{c.GetAttribute("seqNumber")}");
        else if (e["dmlc"] is { } c3)
            sb.Append($"{Child(c3, "modelic")}-{Child(c3, "sendid")}-{c3["dmltype"]?.GetAttribute("type")}-{Child(c3, "diyear")}-{Child(c3, "seqnum")}");
        IssueAndLanguage(e, sb, language: false);
    }

    // ---------------------------------------------------------------- building

    private XmlElement Append(XmlElement parent, string name)
    {
        var e = _doc.CreateElement(name);
        parent.AppendChild(e);
        return e;
    }

    private void AddHref(XmlElement e, string href)
    {
        if (!_o.Url) return;
        var a = _doc.CreateAttribute("xlink", "href", XLinkNs);
        a.Value = href;
        e.Attributes.Append(a);
    }

    private static string Field(string[] f, int i) => i < f.Length ? f[i] : "";
    private static string Head(string s, int n) => s.Length <= n ? s : s[..n];
    private static string Tail(string s, int n) => s.Length <= n ? "" : s[n..];

    private static (string[] Fields, string Suffix) SplitCode(string code)
    {
        int u = code.IndexOf('_');
        string head = u < 0 ? code : code[..u];
        string suffix = u < 0 ? "" : code[u..];
        return (head.Split('-'), suffix);
    }

    private static readonly Regex IssueFromCode = new(@"^_([^-]{1,3})-([^_]{2})");
    private static readonly Regex LanguageFromCode = new(@"^([^-]{1,3})-([^_]{2})");

    /// <summary>An issueInfo from the code's suffix, or null (with a warning when the suffix has none).</summary>
    private XmlElement? IssueFromSuffix(string code, string suffix, string kind)
    {
        if (suffix.Length < 2 || suffix[0] != '_' || !char.IsAsciiDigit(suffix[1]))
        {
            Warn($"Could not read issue info from {kind}: {code}");
            return null;
        }
        var m = IssueFromCode.Match(suffix);
        if (!m.Success) return null;
        var ii = _doc.CreateElement("issueInfo");
        ii.SetAttribute("issueNumber", m.Groups[1].Value);
        ii.SetAttribute("inWork", m.Groups[2].Value);
        return ii;
    }

    /// <summary>
    /// A language from the text after the code's second <c>_</c>, or null. A text that does not
    /// match warns only for comments and SCORM content packages (as in the oracle).
    /// </summary>
    private XmlElement? LanguageFromSuffix(string code, string kind)
    {
        int first = code.IndexOf('_');
        int second = first < 0 ? -1 : code.IndexOf('_', first + 1);
        if (second < 0)
        {
            Warn($"Could not read language from {kind}: {code}");
            return null;
        }
        var m = LanguageFromCode.Match(code[(second + 1)..]);
        if (!m.Success)
        {
            if (kind is "comment" or "SCORM content package") Warn($"Could not read language from {kind}: {code}");
            return null;
        }
        var l = _doc.CreateElement("language");
        l.SetAttribute("languageIsoCode", m.Groups[1].Value.ToLowerInvariant());
        l.SetAttribute("countryIsoCode", m.Groups[2].Value);
        return l;
    }

    private XmlElement IssueFromFile(XmlElement? issueInfo)
    {
        var ii = _doc.CreateElement("issueInfo");
        string number = issueInfo?.GetAttributeNode("issueNumber")?.Value ?? issueInfo?.GetAttributeNode("issno")?.Value ?? "";
        string inWork = issueInfo?.GetAttributeNode("inWork")?.Value ?? issueInfo?.GetAttributeNode("inwork")?.Value ?? "00";
        ii.SetAttribute("issueNumber", number);
        ii.SetAttribute("inWork", inWork);
        return ii;
    }

    private XmlElement LanguageFromFile(XmlElement? language)
    {
        var l = _doc.CreateElement("language");
        string lang = language?.GetAttributeNode("languageIsoCode")?.Value ?? language?.GetAttributeNode("language")?.Value ?? "";
        string country = language?.GetAttributeNode("countryIsoCode")?.Value ?? language?.GetAttributeNode("country")?.Value ?? "";
        l.SetAttribute("languageIsoCode", lang);
        l.SetAttribute("countryIsoCode", country);
        return l;
    }

    private static XmlElement? Select(XmlDocument? doc, string xpath) => doc?.SelectSingleNode(xpath) as XmlElement;

    /// <summary>A copy of <paramref name="source"/> named <paramref name="name"/>, attributes and children kept.</summary>
    private XmlElement CopyAs(XmlElement source, string name)
    {
        var e = _doc.CreateElement(name);
        foreach (XmlAttribute a in source.Attributes) e.SetAttribute(a.Name, a.Value);
        foreach (XmlNode child in source.ChildNodes) e.AppendChild(_doc.ImportNode(child, true));
        return e;
    }

    private void Fail(string message)
    {
        Err(message);
        throw new RefException(ExitBadInput);
    }

    private XmlElement DmRef(string code, XmlDocument? file, string href)
    {
        var (f, suffix) = SplitCode(code);
        bool ext = code.StartsWith("DME-", StringComparison.Ordinal);
        int o = ext ? 2 : 0;
        if (f.Length < 9 + o) Fail(ext ? $"Data module extended code invalid: {code}" : $"Data module code invalid: {code}");

        var dmCode = _doc.CreateElement("dmCode");
        dmCode.SetAttribute("modelIdentCode", f[1 + o]);
        dmCode.SetAttribute("systemDiffCode", f[2 + o]);
        dmCode.SetAttribute("systemCode", f[3 + o]);
        dmCode.SetAttribute("subSystemCode", Head(f[4 + o], 1));
        dmCode.SetAttribute("subSubSystemCode", Tail(f[4 + o], 1));
        dmCode.SetAttribute("assyCode", f[5 + o]);
        dmCode.SetAttribute("disassyCode", Head(f[6 + o], 2));
        dmCode.SetAttribute("disassyCodeVariant", Tail(f[6 + o], 2));
        dmCode.SetAttribute("infoCode", Head(f[7 + o], 3));
        dmCode.SetAttribute("infoCodeVariant", Tail(f[7 + o], 3));
        dmCode.SetAttribute("itemLocationCode", f[8 + o]);
        if (f.Length >= 11 + o)
        {
            dmCode.SetAttribute("learnCode", f[9 + o]);
            dmCode.SetAttribute("learnEventCode", f[10 + o]);
        }

        XmlElement? issue = null, language = null;
        if (_o.Issue)
            issue = file is not null
                ? IssueFromFile(Select(file, "//dmAddress/dmIdent/issueInfo|//dmaddres/issno"))
                : IssueFromSuffix(code, suffix, "data module");
        if (_o.Lang)
            language = file is not null
                ? LanguageFromFile(Select(file, "//dmAddress/dmIdent/language|//dmaddres/language"))
                : LanguageFromSuffix(code, "data module");

        if (_o.SourceId)
        {
            var src = _doc.CreateElement(_o.Repository ? "repositorySourceDmIdent" : "sourceDmIdent");
            AddHref(src, href);
            src.AppendChild(dmCode);
            if (language is not null) src.AppendChild(language);
            if (issue is not null) src.AppendChild(issue);
            return src;
        }

        var r = _doc.CreateElement("dmRef");
        AddHref(r, href);
        var ident = Append(r, "dmRefIdent");
        if (ext)
        {
            var x = Append(ident, "identExtension");
            x.SetAttribute("extensionProducer", f[1]);
            x.SetAttribute("extensionCode", f[2]);
        }
        ident.AppendChild(dmCode);
        if (issue is not null) ident.AppendChild(issue);
        if (language is not null) ident.AppendChild(language);

        if (_o.Title || _o.Date)
        {
            XmlElement? items = file is null ? null : _doc.CreateElement("dmRefAddressItems");
            if (_o.Title)
            {
                var title = Select(file, "//dmAddressItems/dmTitle|//dmaddres/dmtitle");
                if (title is null || items is null) Warn($"Could not read title from data module: {code}");
                else
                {
                    var t = Append(items, "dmTitle");
                    Append(t, "techName").InnerText = (title["techName"] ?? title["techname"])?.InnerText ?? "";
                    if ((title["infoName"] ?? title["infoname"]) is { } info) Append(t, "infoName").InnerText = info.InnerText;
                    if (title["infoNameVariant"] is { } variant) Append(t, "infoNameVariant").InnerText = variant.InnerText;
                }
            }
            if (_o.Date)
            {
                var date = Select(file, "//dmAddressItems/issueDate|//dmaddres/issdate");
                if (date is null || items is null) Warn($"Could not read issue date from data module: {code}");
                else items.AppendChild(CopyAs(date, "issueDate"));
            }
            if (items is not null) r.AppendChild(items);
        }
        return r;
    }

    private XmlElement PmRef(string code, XmlDocument? file, string href)
    {
        var (f, suffix) = SplitCode(code);
        bool ext = code.StartsWith("PME-", StringComparison.Ordinal);
        int o = ext ? 2 : 0;
        if (f.Length < 5 + o) Fail(ext ? $"Publication module extended code invalid: {code}" : $"Publication module code invalid: {code}");

        var pmCode = _doc.CreateElement("pmCode");
        pmCode.SetAttribute("modelIdentCode", f[1 + o]);
        pmCode.SetAttribute("pmIssuer", f[2 + o]);
        pmCode.SetAttribute("pmNumber", f[3 + o]);
        pmCode.SetAttribute("pmVolume", Head(f[4 + o], 2));

        XmlElement? issue = null, language = null;
        if (_o.Issue)
            issue = file is not null
                ? IssueFromFile(Select(file, "//pmAddress/pmIdent/issueInfo|//pmaddres/issno"))
                : IssueFromSuffix(code, suffix, "publication module");
        if (_o.Lang)
            language = file is not null
                ? LanguageFromFile(Select(file, "//pmAddress/pmIdent/language|//pmaddres/language"))
                : LanguageFromSuffix(code, "publication module");

        if (_o.SourceId)
        {
            var src = _doc.CreateElement("sourcePmIdent");
            AddHref(src, href);
            src.AppendChild(pmCode);
            if (language is not null) src.AppendChild(language);
            if (issue is not null) src.AppendChild(issue);
            return src;
        }

        var r = _doc.CreateElement("pmRef");
        AddHref(r, href);
        var ident = Append(r, "pmRefIdent");
        if (ext)
        {
            var x = Append(ident, "identExtension");
            x.SetAttribute("extensionProducer", f[1]);
            x.SetAttribute("extensionCode", f[2]);
        }
        ident.AppendChild(pmCode);
        if (issue is not null) ident.AppendChild(issue);
        if (language is not null) ident.AppendChild(language);

        if (_o.Title || _o.Date)
        {
            XmlElement? items = file is null ? null : _doc.CreateElement("pmRefAddressItems");
            if (_o.Title)
            {
                var title = Select(file, "//pmAddressItems/pmTitle|//pmaddres/pmtitle");
                if (title is null || items is null) Warn($"Could not read title from publication module: {code}");
                else items.AppendChild(CopyAs(title, "pmTitle"));
            }
            if (_o.Date)
            {
                var date = Select(file, "//pmAddressItems/issueDate|//pmaddres/issdate");
                if (date is null || items is null) Warn($"Could not read date from publication module: {code}");
                else items.AppendChild(CopyAs(date, "issueDate"));
            }
            if (items is not null) r.AppendChild(items);
        }
        return r;
    }

    private XmlElement SmcRef(string code, XmlDocument? file, string href)
    {
        var (f, suffix) = SplitCode(code);
        bool ext = code.StartsWith("SME-", StringComparison.Ordinal);
        int o = ext ? 2 : 0;
        if (f.Length < 5 + o) Fail(ext ? $"SCORM content package extended code invalid: {code}" : $"SCORM content package code invalid: {code}");

        var smcCode = _doc.CreateElement("scormContentPackageCode");
        smcCode.SetAttribute("modelIdentCode", f[1 + o]);
        smcCode.SetAttribute("scormContentPackageIssuer", f[2 + o]);
        smcCode.SetAttribute("scormContentPackageNumber", f[3 + o]);
        smcCode.SetAttribute("scormContentPackageVolume", Head(f[4 + o], 2));

        XmlElement? issue = null, language = null;
        if (_o.Issue)
            issue = file is not null
                ? (Select(file, "//scormContentPackageAddress/scormContentPackageIdent/issueInfo") is { } ii ? (XmlElement)_doc.ImportNode(ii, true) : null)
                : IssueFromSuffix(code, suffix, "SCORM content package");
        if (_o.Lang)
            language = file is not null
                ? (Select(file, "//scormContentPackageAddress/scormContentPackageIdent/language") is { } ll ? (XmlElement)_doc.ImportNode(ll, true) : null)
                : LanguageFromSuffix(code, "SCORM content package");

        if (_o.SourceId)
        {
            var src = _doc.CreateElement("sourceScormContentPackageIdent");
            AddHref(src, href);
            src.AppendChild(smcCode);
            if (language is not null) src.AppendChild(language);
            if (issue is not null) src.AppendChild(issue);
            return src;
        }

        var r = _doc.CreateElement("scormContentPackageRef");
        AddHref(r, href);
        var ident = Append(r, "scormContentPackageRefIdent");
        if (ext)
        {
            var x = Append(ident, "identExtension");
            x.SetAttribute("extensionProducer", f[1]);
            x.SetAttribute("extensionCode", f[2]);
        }
        ident.AppendChild(smcCode);
        if (issue is not null) ident.AppendChild(issue);
        if (language is not null) ident.AppendChild(language);

        if (_o.Title || _o.Date)
        {
            XmlElement? items = file is null ? null : _doc.CreateElement("scormContentPackageRefAddressItems");
            if (_o.Title)
            {
                var title = Select(file, "//scormContentPackageAddressItems/scormContentPackageTitle");
                if (title is null || items is null) Warn($"Could not read title from SCORM content package: {code}");
                else items.AppendChild(_doc.ImportNode(title, true));
            }
            if (_o.Date)
            {
                var date = Select(file, "//scormContentPackageAddressItems/issueDate");
                if (date is null || items is null) Warn($"Could not read date from SCORM content package: {code}");
                else items.AppendChild(_doc.ImportNode(date, true));
            }
            if (items is not null) r.AppendChild(items);
        }
        return r;
    }

    private XmlElement CommentRef(string code, XmlDocument? file, string href)
    {
        var (f, _) = SplitCode(code);
        if (f.Length < 6) Fail($"Comment code invalid: {code}");

        var r = _doc.CreateElement("commentRef");
        AddHref(r, href);
        var ident = Append(r, "commentRefIdent");
        var c = Append(ident, "commentCode");
        c.SetAttribute("modelIdentCode", f[1]);
        c.SetAttribute("senderIdent", f[2]);
        c.SetAttribute("yearOfDataIssue", f[3]);
        c.SetAttribute("seqNumber", f[4]);
        c.SetAttribute("commentType", Head(f[5], 1).ToLowerInvariant());
        if (_o.Lang)
        {
            XmlElement? language = file is not null
                ? (Select(file, "//commentAddress/commentIdent/language") is { } l ? (XmlElement)_doc.ImportNode(l, true) : null)
                : LanguageFromSuffix(code, "comment");
            if (language is not null) ident.AppendChild(language);
        }
        return r;
    }

    private XmlElement DmlRef(string code, XmlDocument? file, string href)
    {
        var (f, suffix) = SplitCode(code);
        if (f.Length < 6) Fail($"DML code invalid: {code}");

        var r = _doc.CreateElement("dmlRef");
        AddHref(r, href);
        var ident = Append(r, "dmlRefIdent");
        var c = Append(ident, "dmlCode");
        c.SetAttribute("modelIdentCode", f[1]);
        c.SetAttribute("senderIdent", f[2]);
        c.SetAttribute("dmlType", Head(f[3], 1).ToLowerInvariant());
        c.SetAttribute("yearOfDataIssue", f[4]);
        c.SetAttribute("seqNumber", f[5]);
        if (_o.Issue)
        {
            XmlElement? issue = file is not null
                ? (Select(file, "//dmlAddress/dmlIdent/issueInfo") is { } ii ? (XmlElement)_doc.ImportNode(ii, true) : null)
                : IssueFromSuffix(code, suffix, "DML");
            if (issue is not null) ident.AppendChild(issue);
        }
        return r;
    }

    private XmlElement CsnRef(string code, string href)
    {
        var (f, _) = SplitCode(code);
        if (f.Length < 9) Fail($"CSN invalid: {code}");

        var r = _doc.CreateElement("catalogSeqNumberRef");
        r.SetAttribute("modelIdentCode", f[1]);
        r.SetAttribute("systemDiffCode", f[2]);
        r.SetAttribute("systemCode", f[3]);
        r.SetAttribute("subSystemCode", Head(f[4], 1));
        r.SetAttribute("subSubSystemCode", Tail(f[4], 1));
        r.SetAttribute("assyCode", f[5]);
        r.SetAttribute("figureNumber", Head(f[6], 2));
        string figv = Tail(f[6], 2);
        if (figv.Length > 0 && figv != "*") r.SetAttribute("figureNumberVariant", figv);
        r.SetAttribute("item", Head(f[7], 3));
        string itemv = Tail(f[7], 3);
        if (itemv.Length > 0 && itemv != "*") r.SetAttribute("itemVariant", itemv);
        r.SetAttribute("itemLocationCode", f[8]);
        AddHref(r, href);
        return r;
    }

    // ================================================================ issue conversion (-$)

    private XmlElement Downgrade(XmlElement e)
    {
        string issue = _o.TargetIssue;
        if (issue == "5.0") return e;
        bool old = string.CompareOrdinal(issue, "3.0") <= 0;

        if (e.Name is "scormContentPackageRef" or "sourceScormContentPackageIdent" && old)
        {
            // The original dies with an unhandled XSLT exception here; this build reports it.
            Err($"{e.Name} cannot be converted to issue {issue}.");
            throw new RefException(ExitBadInput);
        }

        if (old && e.SelectSingleNode("descendant-or-self::dmCode[@learnCode]") is not null)
        {
            // Likewise for a data module code with a learn code (Q-701): the oracle crashes.
            Err($"{e.Name} with a learn code cannot be converted to issue {issue}.");
            throw new RefException(ExitBadInput);
        }

        MergeInfoNameVariant(e);

        if (string.CompareOrdinal(issue, "4.0") > 0) return e;

        if (e.Name == "catalogSeqNumberRef")
        {
            string A(string n) => e.GetAttributeNode(n)?.Value ?? " ";
            string value = A("systemCode") + A("subSystemCode") + A("subSubSystemCode") + A("assyCode") +
                           A("figureNumber") + A("figureNumberVariant") + A("item") + A("itemVariant");
            var csn = _doc.CreateElement(old ? "csnref" : "catalogSeqNumberRef");
            csn.SetAttribute(old ? "refcsn" : "catalogSeqNumberValue", value);
            return csn;
        }
        if (!old) return e;

        // 3.0 and 2.x: the original carries over the structure but none of the code values (ref.md 8, kept).
        switch (e.Name)
        {
            case "dmRef":
            {
                var r = NewLike(e, "refdm");
                r.AppendChild(EmptyAvee());
                if (e.SelectSingleNode("dmRefIdent/issueInfo") is { } ii) r.AppendChild(EmptyIssno(ii));
                if (e.SelectSingleNode("dmRefAddressItems/dmTitle") is XmlElement t)
                {
                    var dt = Append(r, "dmtitle");
                    Append(dt, "techname").InnerText = t["techName"]?.InnerText ?? "";
                    if (t["infoName"] is { } info) Append(dt, "infoname").InnerText = info.InnerText;
                }
                if (e.SelectSingleNode("dmRefIdent/language") is { } lang && issue is "3.0" or "2.3") r.AppendChild(EmptyLanguage(lang));
                return r;
            }
            case "pmRef":
            {
                var r = NewLike(e, "pmRef");
                r.AppendChild(EmptyPmc());
                if (e["pmRefAddressItems"] is { } items)
                {
                    var ni = Append(r, "pmRefAddressItems");
                    if (items["pmTitle"] is { } t) Append(ni, "pmtitle").InnerText = t.InnerText;
                    if (items["issueDate"] is { } d) ni.AppendChild(CopyAs(d, "issdate"));
                }
                return r;
            }
            case "commentRef":
            {
                var r = NewLike(e, "commentRef");
                var ident = Append(r, "commentRefIdent");
                var cc = Append(ident, "ccode");
                foreach (string n in new[] { "modelic", "sendid", "diyear", "seqnum" }) Append(cc, n);
                Append(cc, "ctype").SetAttribute("type", (e.SelectSingleNode("commentRefIdent/commentCode") as XmlElement)?.GetAttribute("commentType") ?? "");
                if (e.SelectSingleNode("commentRefIdent/language") is { } lang) ident.AppendChild(EmptyLanguage(lang));
                return r;
            }
            case "dmlRef":
            {
                var r = NewLike(e, "dmlRef");
                var ident = Append(r, "dmlRefIdent");
                var dc = Append(ident, "dmlc");
                Append(dc, "modelic");
                Append(dc, "sendid");
                Append(dc, "dmltype").SetAttribute("type", (e.SelectSingleNode("dmlRefIdent/dmlCode") as XmlElement)?.GetAttribute("dmlType") ?? "");
                Append(dc, "diyear");
                Append(dc, "seqnum");
                if (e.SelectSingleNode("dmlRefIdent/issueInfo") is { } ii) ident.AppendChild(EmptyIssno(ii));
                return r;
            }
            case "sourceDmIdent" when issue == "3.0":
            {
                var r = _doc.CreateElement("srcdmaddres");
                Append(r, "dmc").AppendChild(EmptyAvee());
                if (e["issueInfo"] is { } ii) r.AppendChild(EmptyIssno(ii));
                if (e["language"] is { } lang) r.AppendChild(EmptyLanguage(lang));
                return r;
            }
            case "sourceDmIdent" or "repositorySourceDmIdent":
            {
                var r = NewLike(e, e.Name);
                r.AppendChild(EmptyAvee());
                if (e["language"] is { } lang) r.AppendChild(EmptyLanguage(lang));
                if (e["issueInfo"] is { } ii) r.AppendChild(EmptyIssno(ii));
                return r;
            }
            case "sourcePmIdent":
            {
                var r = NewLike(e, e.Name);
                r.AppendChild(EmptyPmc());
                if (e["language"] is { } lang) r.AppendChild(EmptyLanguage(lang));
                if (e["issueInfo"] is { } ii) r.AppendChild(EmptyIssno(ii));
                return r;
            }
        }
        return e;
    }

    /// <summary>infoNameVariant merged into infoName (<c>name, variant</c>), or dropped when there is no infoName.</summary>
    private static void MergeInfoNameVariant(XmlElement e)
    {
        foreach (var title in e.SelectNodes(".//dmTitle")!.OfType<XmlElement>().ToList())
        {
            if (title["infoNameVariant"] is not { } variant) continue;
            if (title["infoName"] is { } info) info.InnerText = info.InnerText + ", " + variant.InnerText;
            title.RemoveChild(variant);
        }
    }

    /// <summary>A new element carrying the xlink:href of <paramref name="e"/>, if it has one.</summary>
    private XmlElement NewLike(XmlElement e, string name)
    {
        var r = _doc.CreateElement(name);
        if (e.GetAttributeNode("href", XLinkNs) is { } href)
        {
            var a = _doc.CreateAttribute("xlink", "href", XLinkNs);
            a.Value = href.Value;
            r.Attributes.Append(a);
        }
        return r;
    }

    private XmlElement EmptyAvee()
    {
        var avee = _doc.CreateElement("avee");
        foreach (string n in new[] { "modelic", "sdc", "chapnum", "section", "subsect", "subject", "discode", "discodev", "incode", "incodev", "itemloc" })
            Append(avee, n);
        return avee;
    }

    private XmlElement EmptyPmc()
    {
        var pmc = _doc.CreateElement("pmc");
        foreach (string n in new[] { "modelic", "pmissuer", "pmnumber", "pmvolume" }) Append(pmc, n);
        return pmc;
    }

    /// <summary>An issno for an issueInfo: its attributes renamed, in their order, with empty values.</summary>
    private XmlElement EmptyIssno(XmlNode? issueInfo) => EmptyRenamed("issno", issueInfo,
        new() { ["issueNumber"] = "issno", ["inWork"] = "inwork" });

    /// <summary>A 3.0 language for a language: its attributes renamed, in their order, with empty values.</summary>
    private XmlElement EmptyLanguage(XmlNode? language) => EmptyRenamed("language", language,
        new() { ["languageIsoCode"] = "language", ["countryIsoCode"] = "country" });

    private XmlElement EmptyRenamed(string name, XmlNode? source, Dictionary<string, string> names)
    {
        var e = _doc.CreateElement(name);
        foreach (var a in source?.Attributes?.OfType<XmlAttribute>() ?? [])
            if (names.TryGetValue(a.Name, out string? n)) e.SetAttribute(n, "");
        return e;
    }

    // ================================================================ -r

    private XmlDocument ReadSource()
    {
        try
        {
            if (_o.Source == "-")
            {
                if (_stdinBytes is null)
                {
                    using var stdin = _io.OpenStdin();
                    using var ms = new MemoryStream();
                    stdin.CopyTo(ms);
                    _stdinBytes = ms.ToArray();
                }
                return XmlUtils.ReadStream(new MemoryStream(_stdinBytes));
            }
            return XmlUtils.ReadDoc(_o.Source);
        }
        catch (Exception e) when (CliCommon.IsReadError(e))
        {
            Err($"Could not read source data module: {_o.Source}");
            throw new RefException(ExitMissingFile);
        }
    }

    private void Insert(XmlElement reference, string code)
    {
        var doc = ReadSource();
        if (_o.Verbosity >= Verbose) Info(_io, $"Adding reference {code} to {_o.Source}...");

        var node = doc.ImportNode(reference, true);
        if (_o.SourceId)
        {
            var anchor = doc.SelectSingleNode("//dmStatus/repositorySourceDmIdent|//dmStatus/security|//pmStatus/security|//status/security");
            if (anchor is not null)
            {
                var old = doc.SelectSingleNode("//dmStatus/sourceDmIdent|//pmStatus/sourcePmIdent|//status/srcdmaddres");
                old?.ParentNode?.RemoveChild(old);
                anchor.ParentNode!.InsertBefore(node, anchor);
            }
        }
        else if (doc.SelectSingleNode("//content//refs") is { } refs)
            refs.AppendChild(node);
        else if (doc.SelectSingleNode("//content") is { } content)
        {
            var newRefs = doc.CreateElement("refs");
            newRefs.AppendChild(node);
            var first = content.ChildNodes.OfType<XmlElement>().FirstOrDefault();
            if (first is not null) content.InsertBefore(newRefs, first);
            else content.AppendChild(newRefs);
        }

        if (_o.Overwrite && _o.Source != "-")
            XmlUtils.SaveDoc(doc, _o.Source);
        else if (_o.Out is not null)
            XmlUtils.SaveDoc(doc, _o.Out);
        else
        {
            CliCommon.WriteXml(_io.Out, doc);
            _io.Out.Write('\n');
        }
    }

    // ================================================================ -T

    private int TransformAll(List<string> operands)
    {
        var paths = new List<string>();
        if (_o.List)
        {
            foreach (string list in operands.Count == 0 ? ["-"] : operands)
            {
                var entries = CliCommon.ReadListFile(list, _io);
                if (entries is null) Err($"Could not read list: {list}");
                else paths.AddRange(entries);
            }
        }
        else if (operands.Count == 0) paths.Add("-");
        else paths.AddRange(operands);

        foreach (string path in paths)
        {
            XmlDocument doc;
            try
            {
                doc = CliCommon.LoadXml(path, _io);
            }
            catch (Exception e) when (CliCommon.IsReadError(e))
            {
                Err($"Could not read object: {path}");
                return ExitMissingFile;
            }
            if (_o.Verbosity >= Verbose) Info(_io, $"Transforming textual references in {path}...");

            string types = _o.Transform == "all" ? "CDEGLPSY" : _o.Transform!;
            foreach (char t in types)
                if (TransformType(doc, t) is int code) return code;

            if (_o.Overwrite && path != "-")
                XmlUtils.SaveDoc(doc, path);
            else
            {
                CliCommon.WriteXml(_io.Out, doc);
                _io.Out.Write('\n');
            }
        }
        return 0;
    }

    private static readonly Dictionary<string, string> ElementLists = new(StringComparer.Ordinal);

    private static string ListXPath(string name)
    {
        lock (ElementLists)
        {
            if (ElementLists.TryGetValue(name, out var xp)) return xp;
            var names = EmbeddedResources.ReadText($"ref/elems/{name}.txt")
                .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            xp = string.Join("|", names.Select(n => $"descendant-or-self::{n}/text()"));
            ElementLists[name] = xp;
            return xp;
        }
    }

    /// <summary>One alternative of a reference pattern: the regex, the prefix to add when the match lacks one, and prefixes that must not precede it.</summary>
    private sealed record Pattern(Regex Regex, string Prefix, string? Conflict);

    private int? TransformType(XmlDocument doc, char type)
    {
        string? list;
        List<Pattern> patterns;
        string opt = _o.Guess ? "?" : "";
        Pattern P(string prefix, string shape, string? conflict = null) =>
            new(new Regex($"(?:{Regex.Escape(prefix)}){opt}{shape}"), prefix, _o.Guess ? conflict : null);

        switch (type)
        {
            case 'C': list = null; patterns = [P("COM-", ComShape)]; break;
            case 'D': list = "dmc"; patterns = [P("DME-", DmeShape, "CSN-"), P("DMC-", DmShape, "CSN-")]; break;
            case 'E':
                if (_extPubs is null) return null;
                list = "epr";
                patterns = (_extPubs.SelectNodes("/externalPubs/externalPubRef/externalPubRefIdent/externalPubCode")?.OfType<XmlElement>() ?? [])
                    .Select(c => c.InnerText).Where(c => c.Length > 0)
                    .Select(c => new Pattern(new Regex(Regex.Escape(c)), "", null)).ToList();
                break;
            case 'G': list = "icn"; patterns = [new Pattern(new Regex(IcnShape), "ICN-", null)]; break;
            case 'L': list = "dml"; patterns = [P("DML-", DmlShape)]; break;
            case 'P': list = "pmc"; patterns = [P("PME-", PmeShape, "SMC-"), P("PMC-", PmShape, "SMC-")]; break;
            case 'S': list = "smc"; patterns = [P("SME-", PmeShape, "PMC-"), P("SMC-", PmShape, "PMC-")]; break;
            case 'Y': list = "csn"; patterns = [P("CSN-", CsnShape, "DMC-")]; break;
            default:
                Warn($"Unknown reference type: {type}");
                return null;
        }

        XmlNode? context = _o.Content ? doc.SelectSingleNode("//content") : doc.DocumentElement;
        if (context is null) return null;

        // Each pattern is a pass of its own over a freshly selected node set, so text inside an element
        // built by an earlier pass is searched again when the node set includes it (as the original does).
        string xpath = _o.XPath ?? (list is null ? "descendant::text()" : ListXPath(list));
        foreach (var pattern in patterns)
        {
            List<XmlNode> nodes;
            try
            {
                nodes = context.SelectNodes(xpath)!.OfType<XmlNode>()
                    .Where(n => n.NodeType is XmlNodeType.Text or XmlNodeType.Whitespace or XmlNodeType.SignificantWhitespace or XmlNodeType.CDATA)
                    .ToList();
            }
            catch (XPathException)
            {
                Err($"Invalid XPath expression: {_o.XPath}");
                return ExitBadXPath;
            }

            foreach (var node in nodes) TransformText(node, type, [pattern]);
        }
        return null;
    }

    private void TransformText(XmlNode node, char type, List<Pattern> patterns)
    {
        var parent = node.ParentNode;
        if (parent is null) return;
        string text = node.Value ?? "";
        int pos = 0, from = 0;
        var pieces = new List<XmlNode>();

        while (true)
        {
            Match? best = null;
            Pattern? bestPattern = null;
            foreach (var p in patterns)
            {
                var m = p.Regex.Match(text, from);
                if (m.Success && (best is null || m.Index < best.Index))
                {
                    best = m;
                    bestPattern = p;
                }
            }
            if (best is null) break;

            string matched = best.Value;
            if (bestPattern!.Conflict is { } conflict && best.Index >= conflict.Length &&
                string.CompareOrdinal(text, best.Index - conflict.Length, conflict, 0, conflict.Length) == 0)
            {
                from = best.Index + best.Length;
                continue;
            }

            string code = type == 'E' || matched.StartsWith(bestPattern.Prefix, StringComparison.Ordinal) ? matched : bestPattern.Prefix + matched;
            XmlElement built;
            if (type == 'E')
            {
                built = _doc.CreateElement("externalPubRef");
                Append(Append(built, "externalPubRefIdent"), "externalPubCode").InnerText = matched;
            }
            else
                built = Build(code, null, ""); // no issue conversion, and an empty xlink:href, as in the original

            if (best.Index > pos) pieces.Add(node.OwnerDocument!.CreateTextNode(text[pos..best.Index]));
            pieces.Add(node.OwnerDocument!.ImportNode(built, true));
            pos = from = best.Index + best.Length;
        }

        if (pieces.Count == 0) return;
        if (pos < text.Length) pieces.Add(node.OwnerDocument!.CreateTextNode(text[pos..]));
        foreach (var piece in pieces) parent.InsertBefore(piece, node);
        parent.RemoveChild(node);
    }
}
