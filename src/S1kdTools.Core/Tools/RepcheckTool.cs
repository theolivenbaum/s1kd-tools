// SPDX-License-Identifier: MIT

using System.Xml;
using System.Xml.XPath;
using System.Xml.Xsl;

using S1kdTools.IO;

namespace S1kdTools.Tools;

/// <summary><c>s1kd-repcheck</c>: validate CIR references in CSDB objects.</summary>
public sealed class RepcheckTool : Tool
{
    public override string Name => "repcheck";
    public override string Description => "Validate CIR references in S1000D CSDB objects.";
    public override string VersionLine => "s1kd-repcheck (s1kd-tools) 1.10.0";

    private const string MarkNamespace = "urn:s1kd-tools:s1kd-repcheck";

    private const string Usage = """
        Usage: s1kd-repcheck [options] [<object>...]

        Options:
          -A, --all-refs         Validate indirect CIR references.
          -a, --all              Resolve against CIRs specified as objects to check.
          -d, --dir <dir>        Search for CIRs in <dir>.
          -F, --valid-filenames  List valid files.
          -f, --filenames        List invalid files.
          -h, -?, --help         Show help/usage message.
          -L, --list-refs        List CIR refs instead of validating them.
          -l, --list             Treat input as list of CSDB objects.
          -N, --omit-issue       Assume issue/inwork numbers are omitted.
          -o, --output-valid     Output valid CSDB objects to stdout.
          -p, --progress         Display a progress bar.
          -q, --quiet            Quiet mode.
          -R, --cir <CIR>        Check references against the given CIR.
          -r, --recursive        Search for CIRs recursively.
          -T, --summary          Print a summary of the check.
          -t, --type <type>      Type of CIR references to check.
          -v, --verbose          Verbose output.
          -X, --xsl <file>       Custom XSLT for extracting CIR references.
          -x, --xml              Output XML report.
          -^, --remove-deleted   Validate with elements marked as "delete" removed.
              --version          Show version information.
          <object>               CSDB object(s) to check.

        """;

    private static readonly OptionSpec Spec = new OptionSpec()
        .Flag('A', "--all-refs").Flag('a', "--all").Flag('D', "--dump-xsl").Arg('d', "--dir")
        .Flag('F', "--valid-filenames").Flag('f', "--filenames").Flag('h', "-?", "--help")
        .Flag('L', "--list-refs").Flag('l', "--list").Flag('N', "--omit-issue").Flag('o', "--output-valid")
        .Flag('p', "--progress", "--zenity-progress").Flag('q', "--quiet").Arg('R', "--cir").Flag('r', "--recursive")
        .Flag('T', "--summary").Arg('t', "--type").Flag('v', "--verbose").Arg('X', "--xsl").Flag('x', "--xml")
        .Flag('^', "--remove-deleted").Long("--version", false, "--version");

    private const int Quiet = 0, Normal = 1, Verbose = 2, Debug = 3;

    private sealed class Options
    {
        public bool AllRefs, All, DumpXsl, ListRefs, List, OmitIssue, OutputValid, Recursive, Summary, Xml, RemoveDeleted;
        public int Filenames;
        public int Verbosity = Normal;
        public string Dir = ".";
        public string? Type, Xsl;
        public readonly List<string> Cirs = [];
        public readonly List<string> Operands = [];
    }

    /// <summary>One extracted reference.</summary>
    private sealed record CirRef(XmlElement Element, XmlElement Copy, string Type, string Name, string Test, int Line, string XPath);

    private readonly Dictionary<string, XmlDocument?> _docs = new(StringComparer.Ordinal);

    protected override int Execute(IReadOnlyList<string> args, ToolIO io)
    {
        // The instance is shared (ToolRegistry) and paths are relative to this run's directory.
        _docs.Clear();
        var o = new Options();
        foreach (var p in Spec.ParseLiteral(args))
        {
            switch (p.Kind)
            {
                case ParsedKind.Unknown:
                    Error(io, $"Unknown option: {p.Name}");
                    return 0;
                case ParsedKind.MissingArgument:
                    Error(io, $"{p.Name} requires an argument");
                    return 0;
                case ParsedKind.Operand:
                    o.Operands.Add(p.Name);
                    continue;
            }
            switch (p.Name)
            {
                case "-A": o.AllRefs = true; break;
                case "-a": o.All = true; break;
                case "-D": o.DumpXsl = true; break;
                case "-d": o.Dir = p.Value!; break;
                case "-F": o.Filenames = 2; break;
                case "-f": o.Filenames = 1; break;
                case "-L": o.ListRefs = true; break;
                case "-l": o.List = true; break;
                case "-N": o.OmitIssue = true; break;
                case "-o": o.OutputValid = true; break;
                case "-p": break;
                case "-q": o.Verbosity = Math.Max(Quiet, o.Verbosity - 1); break;
                case "-R": o.Cirs.Add(p.Value!); break;
                case "-r": o.Recursive = true; break;
                case "-T": o.Summary = true; break;
                case "-t": o.Type = p.Value; break;
                case "-v": o.Verbosity = Math.Min(Debug, o.Verbosity + 1); break;
                case "-X": o.Xsl = p.Value; break;
                case "-x": o.Xml = true; break;
                case "-^": o.RemoveDeleted = true; break;
                case "-h": io.Out.Write(Usage); return 0;
                case "--version": io.Out.WriteLine(VersionLine); return 0;
            }
        }

        if (o.DumpXsl)
        {
            io.Out.Write(o.Xsl is not null ? Fs.ReadAllText(o.Xsl) : BuiltinStylesheet(o.AllRefs));
            return 0;
        }

        var objects = new List<string>();
        if (o.List)
        {
            var lists = o.Operands.Count == 0 ? ["-"] : o.Operands;
            foreach (var l in lists)
            {
                try
                {
                    var lines = l == "-" ? ReadAllLines(io.StdinText()) : Fs.ReadAllLines(l);
                    foreach (var line in lines)
                    {
                        string t = line.Trim(' ', '\t', '\r', '\n');
                        if (t.Length > 0) objects.Add(t);
                    }
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
                {
                    if (o.Verbosity >= Normal) Error(io, $"Could not read list: {l}");
                }
            }
        }
        else if (o.Operands.Count == 0) objects.Add("-");
        else objects.AddRange(o.Operands);

        // Discovered CIRs (-R '*') come after the explicit ones.
        var cirs = o.Cirs.Where(c => c != "*").ToList();
        if (o.Cirs.Contains("*")) cirs.AddRange(DiscoverCirs(o));

        XslCompiledTransform transform;
        try
        {
            transform = new XslCompiledTransform();
            if (o.Xsl is not null)
            {
                var resolver = new FileSystemXmlResolver(Fs);
                using var stream = Fs.OpenRead(o.Xsl);
                using var xslReader = XmlReader.Create(stream, new XmlReaderSettings { XmlResolver = resolver }, Fs.UriOf(o.Xsl).AbsoluteUri);
                transform.Load(xslReader, XsltSettings.Default, resolver);
            }
            else
            {
                using var reader = XmlReader.Create(new StringReader(BuiltinStylesheet(o.AllRefs)));
                transform.Load(reader);
            }
        }
        catch (Exception e) when (e is XsltException or XmlException or IOException or UnauthorizedAccessException)
        {
            Error(io, $"Could not read stylesheet {o.Xsl}: {e.Message}");
            return 1;
        }

        var report = XmlUtils.NewDocument();
        var root = report.CreateElement("repCheck");
        report.AppendChild(root);

        bool allValid = true;
        foreach (var path in objects)
            if (!CheckObject(o, io, path, objects, cirs, transform, root)) allValid = false;

        if (o.Xml)
        {
            CliCommon.WriteXml(io.Out, report);
            io.Out.Write('\n');
        }

        if (o.Summary)
        {
            var objs = root.ChildNodes.OfType<XmlElement>().ToList();
            int n = objs.Count;
            int bad = objs.Count(e => e.GetAttribute("valid") == "no");
            int good = n - bad;
            static string S(int k) => k == 1 ? "" : "s";
            io.Err.Write($"Checked {n} CSDB object{S(n)}\nPassed {good} CSDB object{S(good)}\nFailed {bad} CSDB object{S(bad)}\n");
        }

        return allValid ? 0 : 1;
    }

    private static string[] ReadAllLines(TextReader reader)
    {
        using (reader) return reader.ReadToEnd().Split('\n');
    }

    /// <summary>The built-in extraction stylesheet (with the indirect-reference templates for <c>-A</c>).</summary>
    public static string BuiltinStylesheet(bool allRefs)
    {
        string text = EmbeddedResources.ReadText("repcheck/cirrefs.xsl");
        if (!allRefs) return text;
        string indirect = EmbeddedResources.ReadText("repcheck/cirrefs-indirect.xsl");
        int b = indirect.IndexOf("<!--BEGIN-->", StringComparison.Ordinal);
        int e = indirect.IndexOf("<!--END-->", StringComparison.Ordinal);
        return text.Replace("<!--INDIRECT-->", indirect[(b + "<!--BEGIN-->".Length)..e].Trim());
    }

    private bool IsDataModuleName(string name) =>
        name.StartsWith("DMC-", StringComparison.Ordinal) && name.EndsWith(".XML", StringComparison.OrdinalIgnoreCase);

    /// <summary>The data module files of the search directory, as <c>dir/relative path</c>, in directory order.</summary>
    private List<string> DataModuleFiles(Options o)
    {
        var result = new List<string>();
        void Walk(string dir, string prefix)
        {
            List<string> entries;
            try { entries = Fs.EnumerateEntries(dir).ToList(); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { return; }
            foreach (var entry in entries)
            {
                string name = Path.GetFileName(entry);
                string path = prefix + name;
                if (Fs.DirectoryExists(entry))
                {
                    if (o.Recursive) Walk(entry, path + "/");
                }
                else if (IsDataModuleName(name)) result.Add(path);
            }
        }
        Walk(o.Dir, o.Dir + "/");
        return result;
    }

    private List<string> DiscoverCirs(Options o)
    {
        var found = new List<string>();
        foreach (var path in DataModuleFiles(o))
        {
            var doc = LoadCir(o, path);
            if (doc is null) continue;
            if (doc.SelectSingleNode("//commonRepository|//techRepository|//techrep") is null) continue;
            if (o.RemoveDeleted)
            {
                string? type = (doc.SelectSingleNode("//dmStatus/@issueType") ?? doc.SelectSingleNode("//status/issno/@type"))?.Value;
                if (type == "deleted") continue;
            }
            found.Add(path);
        }
        found.Sort(Csdb.CompareBaseName);
        return Csdb.ExtractLatestObjects(found);
    }

    /// <summary>A CIR (or object used as one), parsed once; null when it cannot be read.</summary>
    private XmlDocument? LoadCir(Options o, string path)
    {
        if (_docs.TryGetValue(path, out var cached)) return cached;
        XmlDocument? doc;
        try
        {
            doc = path == "-" ? null : XmlUtils.ReadDoc(Fs, path);
            if (doc is not null && o.RemoveDeleted) XmlUtils.RemoveDeleteElements(doc);
        }
        catch (Exception e) when (CliCommon.IsReadError(e))
        {
            doc = null;
        }
        _docs[path] = doc;
        return doc;
    }

    private static bool Contains(XmlDocument cir, string test)
    {
        try
        {
            return cir.SelectSingleNode(test) is not null;
        }
        catch (XPathException)
        {
            return false;
        }
    }

    private List<CirRef> Extract(Options o, XmlDocument doc, LineInfo lines, XslCompiledTransform transform)
    {
        var result = XmlUtils.NewDocument();
        using (var writer = result.CreateNavigator()!.AppendChild())
            transform.Transform(doc, null, writer);

        var source = doc.GetElementsByTagName("*").OfType<XmlElement>().ToList();
        var output = result.GetElementsByTagName("*").OfType<XmlElement>().ToList();
        bool builtin = o.Xsl is null && source.Count == output.Count;

        var refs = new List<CirRef>();
        for (int i = 0; i < output.Count; i++)
        {
            var e = output[i];
            var test = e.GetAttributeNode("test", MarkNamespace);
            if (test is null) continue;
            string type = e.GetAttribute("type", MarkNamespace);
            string name = e.GetAttribute("name", MarkNamespace);
            if (builtin)
            {
                var src = source[i];
                refs.Add(new CirRef(src, src, type, name, test.Value, lines.LineOf(src), XmlUtils.XPathOf(src)));
            }
            else
            {
                e.RemoveAttribute("type", MarkNamespace);
                e.RemoveAttribute("name", MarkNamespace);
                e.RemoveAttribute("test", MarkNamespace);
                refs.Add(new CirRef(e, e, type, name, test.Value, 0, XmlUtils.XPathOf(e)));
            }
        }
        return refs;
    }

    private bool CheckObject(Options o, ToolIO io, string path, List<string> objects, List<string> cirs,
                             XslCompiledTransform transform, XmlElement root)
    {
        var report = root.OwnerDocument;
        string text;
        XmlDocument doc;
        try
        {
            if (path == "-")
            {
                using var reader = io.StdinText();
                text = reader.ReadToEnd();
            }
            else text = Fs.ReadAllText(path);
            doc = XmlUtils.NewDocument();
            doc.Load(new StringReader(text));
        }
        catch (Exception e) when (CliCommon.IsReadError(e))
        {
            if (o.Verbosity >= Normal) Error(io, $"Could not read {path}: {e.Message}");
            return false;
        }

        if (o.Verbosity >= Debug) Info(io, $"Checking CIR references in {path}...");

        var lines = LineInfo.Build(doc, text);
        string? original = o.OutputValid ? XmlUtils.ToXmlString(doc) : null;
        if (o.RemoveDeleted) XmlUtils.RemoveDeleteElements(doc);

        var objEl = report.CreateElement("object");
        objEl.SetAttribute("path", path);
        if (!o.ListRefs) objEl.SetAttribute("valid", "yes");
        root.AppendChild(objEl);

        bool valid = true;
        foreach (var r in Extract(o, doc, lines, transform))
        {
            if (o.Type is not null && r.Type != o.Type) continue;

            var refEl = report.CreateElement("ref");
            refEl.SetAttribute("type", r.Type);
            refEl.SetAttribute("name", r.Name);
            refEl.SetAttribute("line", r.Line.ToString(System.Globalization.CultureInfo.InvariantCulture));
            refEl.SetAttribute("xpath", r.XPath);

            if (o.ListRefs)
            {
                if (!o.Xml) io.Out.WriteLine($"{path}:{r.Line}:{r.Name}");
            }
            else
            {
                string? cir = Resolve(o, io, r, objects, cirs);
                if (cir is not null) refEl.SetAttribute("cir", cir);
                else
                {
                    valid = false;
                    if (o.Verbosity >= Normal) Error(io, $"{path} ({r.Line}): {r.Name} not found.");
                }
            }

            refEl.AppendChild(report.ImportNode(r.Copy, true));
            objEl.AppendChild(refEl);
        }

        if (!o.ListRefs && !valid) objEl.SetAttribute("valid", "no");

        if (o.Verbosity >= Verbose)
        {
            if (valid) Success(io, $"All CIR references were resolved in {path}.");
            else io.Err.WriteLine($"{Prefix}: FAILED: Could not resolve some CIR references in {path}.");
        }

        if (o.Filenames == 1 && !valid || o.Filenames == 2 && valid) io.Out.WriteLine(path);
        if (valid && original is not null) io.Out.Write(original + "\n");

        return valid;
    }

    /// <summary>The path of the CIR that resolves the reference, or null.</summary>
    private string? Resolve(Options o, ToolIO io, CirRef r, List<string> objects, List<string> cirs)
    {
        bool Try(string cir)
        {
            if (o.Verbosity >= Debug) Info(io, $"Searching for {r.Name} in CIR {cir}...");
            var doc = LoadCir(o, cir);
            bool found = doc is not null && Contains(doc, r.Test);
            if (o.Verbosity >= Debug)
            {
                if (found) Info(io, $"Found {r.Name} in CIR {cir}");
                else Info(io, $"Not found in CIR {cir}");
            }
            return found;
        }

        var explicitRefs = ExplicitRefs(r.Element);
        if (explicitRefs.Count > 0)
        {
            foreach (var dmRef in explicitRefs)
            {
                string pattern = Pattern(o, dmRef);
                string? file = DataModuleFiles(o).FirstOrDefault(f => Csdb.StrMatch(pattern, Path.GetFileName(f)))
                    ?? cirs.FirstOrDefault(f => Csdb.StrMatch(pattern, Path.GetFileName(f)))
                    ?? objects.FirstOrDefault(f => f != "-" && Csdb.StrMatch(pattern, Path.GetFileName(f)));
                if (file is null)
                {
                    if (o.Verbosity >= Normal) Warning(io, $"Could not read referenced object: {pattern}");
                    continue;
                }
                if (Try(file)) return file;
            }
            return null;
        }

        foreach (var cir in cirs)
            if (Try(cir)) return cir;

        if (o.All)
            foreach (var obj in objects)
                if (obj != "-" && Try(obj)) return obj;

        return null;
    }

    /// <summary>The <c>refs/dmRef/dmRefIdent</c> (or 3.0 <c>refs/refdm</c>) children of a reference element.</summary>
    private static List<XmlElement> ExplicitRefs(XmlElement e)
    {
        var result = new List<XmlElement>();
        foreach (var refs in e.ChildNodes.OfType<XmlElement>().Where(c => c.LocalName == "refs"))
        {
            foreach (var c in refs.ChildNodes.OfType<XmlElement>())
            {
                if (c.LocalName == "dmRef")
                    result.AddRange(c.ChildNodes.OfType<XmlElement>().Where(i => i.LocalName == "dmRefIdent"));
                else if (c.LocalName == "refdm")
                    result.Add(c);
            }
        }
        return result;
    }

    /// <summary>The value of a 3.0 code part: an attribute or a descendant element's text.</summary>
    private static string Part(XmlElement ident, string name)
    {
        foreach (XmlElement e in ident.GetElementsByTagName("*"))
        {
            if (e.LocalName == name) return e.InnerText;
            if (e.GetAttributeNode(name) is { } a) return a.Value;
        }
        return ident.GetAttribute(name);
    }

    private static string Pattern(Options o, XmlElement ident)
    {
        string pattern;
        XmlElement? issue, language;
        if (ident.LocalName == "dmRefIdent")
        {
            var code = ident.ChildNodes.OfType<XmlElement>().FirstOrDefault(c => c.LocalName == "dmCode");
            string A(string n) => code?.GetAttribute(n) ?? "";
            pattern = $"DMC-{A("modelIdentCode")}-{A("systemDiffCode")}-{A("systemCode")}-{A("subSystemCode")}{A("subSubSystemCode")}-{A("assyCode")}-{A("disassyCode")}{A("disassyCodeVariant")}-{A("infoCode")}{A("infoCodeVariant")}-{A("itemLocationCode")}";
            if (code?.GetAttributeNode("learnCode") is { } lc) pattern += $"-{lc.Value}{A("learnEventCode")}";
            issue = ident.ChildNodes.OfType<XmlElement>().FirstOrDefault(c => c.LocalName == "issueInfo");
            language = ident.ChildNodes.OfType<XmlElement>().FirstOrDefault(c => c.LocalName == "language");
            if (!o.OmitIssue)
            {
                if (issue is not null)
                {
                    string iw = issue.GetAttribute("inWork");
                    pattern += $"_{issue.GetAttribute("issueNumber")}-{(iw.Length > 0 ? iw : "00")}";
                }
                else if (language is not null) pattern += "_???-??";
            }
            if (language is not null)
                pattern += $"_{language.GetAttribute("languageIsoCode")}-{language.GetAttribute("countryIsoCode")}";
        }
        else
        {
            string P(string n) => Part(ident, n);
            pattern = $"DMC-{P("modelic")}-{P("sdc")}-{P("chapnum")}-{P("section")}{P("subsect")}-{P("subject")}-{P("discode")}{P("discodev")}-{P("incode")}{P("incodev")}-{P("itemloc")}";
            issue = ident.GetElementsByTagName("issno").OfType<XmlElement>().FirstOrDefault();
            language = ident.GetElementsByTagName("language").OfType<XmlElement>().FirstOrDefault();
            if (!o.OmitIssue)
            {
                if (issue is not null)
                {
                    string iw = issue.GetAttribute("inwork");
                    pattern += $"_{issue.GetAttribute("issno")}-{(iw.Length > 0 ? iw : "00")}";
                }
                else if (language is not null) pattern += "_???-??";
            }
            if (language is not null)
                pattern += $"_{language.GetAttribute("language")}-{language.GetAttribute("country")}";
        }
        return pattern;
    }
}
