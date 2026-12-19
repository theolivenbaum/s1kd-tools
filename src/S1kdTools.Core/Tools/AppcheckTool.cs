// SPDX-License-Identifier: MIT

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

using S1kdTools.IO;

namespace S1kdTools.Tools;

/// <summary><c>s1kd-appcheck</c>: validate the applicability of S1000D CSDB objects.</summary>
public sealed class AppcheckTool : Tool
{
    public override string Name => "appcheck";
    public override string Description => "Validate the applicability of S1000D CSDB objects.";
    public override string VersionLine => "s1kd-appcheck (s1kd-tools) 6.9.2";

    // Source lines of the object being checked, for the messages and the report (the reference
    // program always says line 0; REVIEW-samples B13). Unknown lines (standard input) stay 0.
    private LineInfo _lines = LineInfo.Build(XmlUtils.NewDocument(), "");

    // The ACT/CCT lookups of the object being checked.
    private Tables? _tables;

    private const int ExitInvalid = 1;
    private const int ExitBadOption = 1;
    private const int ExitBadObject = 2;

    private const int Quiet = 0, Normal = 1, Verbose = 2, Debug = 3;

    private const string Usage = """
        Usage: s1kd-appcheck [options] [<object>...]

        Options:
          -A, --act <file>        User-specified ACT.
          -a, --all               Validate against all property values.
          -b, --brexcheck         Validate against BREX.
          -C, --cct <file>        User-specified CCT.
          -c, --custom            Perform a customized check.
          -D, --duplicate         Check for duplicate applicability annotations.
          -d, --dir <dir>         Search for ACT/CCT/PCT in <dir>.
          -e, --exec <cmd>        Commands used to validate objects.
          -F, --valid-filenames   List valid files.
          -f, --filenames         List invalid files.
          -h, -?, --help          Show help/usage message.
          -i, --ignore <id:type>  Ignore an applicability property when validating.
          -K, --filter <cmd>      Command used to create objects.
          -k, --args <args>       Arguments used to create objects.
          -l, --list              Treat input as list of CSDB objects.
          -N, --omit-issue        Assume issue/inwork numbers are omitted.
          -n, --nested            Check nested applicability annotations.
          -o, --output-valid      Output valid CSDB objects to stdout.
          -P, --pct <file>        User-specified PCT.
          -p, --progress          Display a progress bar.
          -q, --quiet             Quiet mode.
          -R, --redundant         Check for redundant applicability annotations.
          -r, --recursive         Search for ACT/CCT/PCT recursively.
          -s, --strict            Check that all properties are defined.
          -T, --summary           Print a summary of the check.
          -t, --products          Validate against product instances.
          -u, --unstrict-nested   Perform a nested check in unstrict mode.
          -v, --verbose           Verbose output.
          -X, --xml-with-errors   Output an XML report, including all details on errors.
          -x, --xml               Output a simpler XML report.
          -8, --deep-copy-nodes   The XML report will include a deep copy of invalid nodes.
          -~, --dependencies      Check CCT dependencies.
          -^, --remove-deleted    Validate with elements marked as "delete" removed.
          -#, --threads <x[,y]>   Number of threads to use.
              --version           Show version information.
          <object>...             CSDB object(s) to check.

        """;

    private static readonly OptionSpec Spec = new OptionSpec()
        .Arg('A', "--act").Flag('a', "--all").Flag('b', "--brexcheck").Arg('C', "--cct").Flag('c', "--custom")
        .Flag('D', "--duplicate").Arg('d', "--dir").Arg('e', "--exec").Flag('F', "--valid-filenames")
        .Flag('f', "--filenames").Flag('h', "--help").Flag('?').Arg('i', "--ignore").Arg('K', "--filter")
        .Arg('k', "--args").Flag('l', "--list").Flag('N', "--omit-issue").Flag('n', "--nested")
        .Flag('o', "--output-valid").Arg('P', "--pct").Flag('p', "--progress").Flag('q', "--quiet")
        .Flag('R', "--redundant").Flag('r', "--recursive").Flag('s', "--strict").Flag('T', "--summary")
        .Flag('t', "--products").Flag('u', "--unstrict-nested").Flag('v', "--verbose")
        .Flag('X', "--xml-with-errors").Flag('x', "--xml").Flag('8', "--deep-copy-nodes")
        .Flag('~', "--dependencies").Flag('^', "--remove-deleted").Arg('#', "--threads")
        .Long("--version", false, "--version").Long("--zenity-progress", false, "--zenity-progress");

    private enum Mode { Standalone, All, Products, Custom }

    private sealed class Options
    {
        public string? Act, Cct, Pct;
        public string Dir = ".";
        public bool Recursive, Strict, Nested, Unstrict, Redundant, Duplicate, Depends, RemoveDeleted;
        public bool Brex, OutputValid, Summary, Xml, List;
        public int Filenames; // 0 none, 1 invalid (-f), 2 valid (-F)
        public Mode Mode = Mode.Standalone;
        public int Verbosity = Normal;
        public readonly List<string> Validators = [];
        public readonly HashSet<string> Ignored = new(StringComparer.Ordinal);
    }

    /// <summary>The ACT, CCT and PCT of one object, each looked up once and reported once.</summary>
    private sealed class Tables(AppcheckTool tool, Options o, XmlDocument obj, XmlElement report)
    {
        private bool _actDone, _cctDone, _pctDone;
        private XmlDocument? _act, _cct, _pct;

        /// <summary>The ACT if it has already been looked up (no lookup, no report entry).</summary>
        public XmlDocument? LoadedAct => _actDone ? _act : null;

        /// <summary>The CCT if it has already been looked up.</summary>
        public XmlDocument? LoadedCct => _cctDone ? _cct : null;

        public XmlDocument? Act
        {
            get
            {
                if (_actDone) return _act;
                _actDone = true;
                (_act, string? path) = o.Act is not null
                    ? (tool.TryRead(o.Act), o.Act)
                    : tool.FindReferenced(o, obj, ["applicCrossRefTableRef", "actref"]);
                if (_act is not null) AddPath("act", path!);
                return _act;
            }
        }

        public XmlDocument? Cct
        {
            get
            {
                if (_cctDone) return _cct;
                _cctDone = true;
                (XmlDocument?, string?) found = (null, null);
                if (o.Cct is not null) found = (tool.TryRead(o.Cct), o.Cct);
                else if (Act is { } act) found = tool.FindReferenced(o, act, ["condCrossRefTableRef", "cctref"]);
                (_cct, string? path) = found;
                if (_cct is not null) AddPath("cct", path!);
                return _cct;
            }
        }

        public XmlDocument? Pct
        {
            get
            {
                if (_pctDone) return _pct;
                _pctDone = true;
                (XmlDocument?, string?) found = (null, null);
                if (o.Pct is not null) found = (tool.TryRead(o.Pct), o.Pct);
                else if (Act is { } act) found = tool.FindReferenced(o, act, ["productCrossRefTableRef", "pctref"]);
                (_pct, string? path) = found;
                if (_pct is not null) AddPath("pct", path!);
                return _pct;
            }
        }

        private void AddPath(string name, string path)
        {
            var e = report.OwnerDocument.CreateElement(name);
            e.SetAttribute("path", path);
            report.AppendChild(e);
        }
    }

    protected override int Execute(IReadOnlyList<string> args, ToolIO io)
    {
        var o = new Options();
        var operands = new List<string>();
        bool omitIssue = false;

        foreach (var p in Spec.ParseGetopt(args))
        {
            switch (p.Kind)
            {
                case ParsedKind.Operand:
                    operands.Add(p.Name);
                    continue;
                case ParsedKind.Unknown:
                    Error(io, $"Unknown option: {p.Name}");
                    return ExitBadOption;
                case ParsedKind.MissingArgument:
                    Error(io, $"{p.Spelling} requires an argument");
                    return ExitBadOption;
            }
            switch (p.Name)
            {
                case "-A": o.Act = p.Value; break;
                case "-a": o.Mode = Mode.All; break;
                case "-b": o.Brex = true; break;
                case "-C": o.Cct = p.Value; break;
                case "-c": o.Mode = Mode.Custom; break;
                case "-D": o.Duplicate = true; break;
                case "-d": o.Dir = p.Value!; break;
                case "-e": o.Validators.Add(p.Value!); break;
                case "-F": o.Filenames = 2; break;
                case "-f": o.Filenames = 1; break;
                case "-h" or "-?": io.Out.Write(Usage); return 0;
                case "-i": o.Ignored.Add(p.Value!); break;
                case "-l": o.List = true; break;
                case "-N": omitIssue = true; break;
                case "-n": o.Nested = true; o.Unstrict = false; break;
                case "-o": o.OutputValid = true; break;
                case "-P": o.Pct = p.Value; break;
                case "-q": o.Verbosity--; break; // not clamped: below quiet, validate gets neither -q nor -v
                case "-R": o.Redundant = true; break;
                case "-r": o.Recursive = true; break;
                case "-s": o.Strict = true; break;
                case "-T": o.Summary = true; break;
                case "-t": o.Mode = Mode.Products; break;
                case "-u": o.Nested = true; o.Unstrict = true; break;
                case "-v": o.Verbosity++; break;
                case "-X" or "-x" or "-8": o.Xml = true; break;
                case "-~": o.Depends = true; break;
                case "-^": o.RemoveDeleted = true; break;
                case "--version": io.Out.WriteLine(VersionLine); return 0;
            }
        }

        if (omitIssue && o.Verbosity >= Verbose)
            Warning(io, "Option -N is not fully supported in this port.");

        var paths = new List<string>();
        if (o.List)
        {
            if (operands.Count == 0) ReadList("-", paths, o, io);
            else foreach (string list in operands) ReadList(list, paths, o, io);
        }
        else if (operands.Count == 0) paths.Add("-");
        else paths.AddRange(operands);

        var reportDoc = XmlUtils.NewDocument();
        var root = reportDoc.CreateElement("appCheck");
        root.SetAttribute("type", o.Mode switch { Mode.All => "all", Mode.Products => "pct", Mode.Custom => "custom", _ => "standalone" });
        root.SetAttribute("strict", o.Strict ? "yes" : "no");
        root.SetAttribute("checkNestedApplic", o.Nested ? "yes" : "no");
        root.SetAttribute("checkRedundantApplic", o.Redundant ? "yes" : "no");
        root.SetAttribute("checkDuplicateApplic", o.Duplicate ? "yes" : "no");
        reportDoc.AppendChild(root);

        int passed = 0, failed = 0;
        foreach (string path in paths)
        {
            XmlDocument doc;
            try
            {
                doc = CliCommon.LoadXml(path, io);
            }
            catch (Exception e) when (CliCommon.IsReadError(e))
            {
                if (o.Verbosity > Quiet) Error(io, $"Could not read object: {path}");
                return ExitBadObject;
            }

            _lines = path == "-" ? LineInfo.Build(doc, "") : LineInfo.BuildFromFile(doc, Fs, path);
            if (o.RemoveDeleted) XmlUtils.RemoveDeleteElements(doc);

            var obj = reportDoc.CreateElement("object");
            obj.SetAttribute("path", path);
            root.AppendChild(obj);

            int errors = CheckObject(o, doc, path, obj, io);
            bool valid = errors == 0;
            obj.SetAttribute("valid", valid ? "yes" : "no");
            if (valid) passed++; else failed++;

            if (o.Filenames == 1 && !valid || o.Filenames == 2 && valid) io.Out.WriteLine(path);
            if (o.OutputValid && valid)
            {
                CliCommon.WriteXml(io.Out, doc);
                io.Out.Write('\n');
            }
            if (o.Verbosity >= Verbose)
            {
                if (valid) Success(io, $"{path} passed the applicability check.");
                else io.Err.WriteLine($"{Prefix}: FAILED: {path} failed the applicability check.");
            }
        }

        if (o.Xml)
        {
            CliCommon.WriteXml(io.Out, reportDoc);
            io.Out.Write('\n');
        }
        if (o.Summary)
            io.Err.WriteLine($"Checked {passed + failed} object(s): {passed} passed, {failed} failed.");

        return failed == 0 ? 0 : ExitInvalid;
    }

    private void ReadList(string list, List<string> paths, Options o, ToolIO io)
    {
        try
        {
            using TextReader reader = list == "-" ? io.StdinText() : new StreamReader(Fs.OpenRead(list), new UTF8Encoding(false));
            string? line;
            while ((line = reader.ReadLine()) is not null)
            {
                string path = line.Trim(' ', '\t', '\r', '\n');
                if (path.Length > 0) paths.Add(path);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            if (o.Verbosity >= Normal) Error(io, $"Could not read list: {list}");
        }
    }

    // ---------------------------------------------------------------- one object

    private int CheckObject(Options o, XmlDocument doc, string path, XmlElement report, ToolIO io)
    {
        var tables = new Tables(this, o, doc, report);
        _tables = tables;
        int errors = 0;

        if (o.Depends)
        {
            _ = tables.Act; // looked up (and reported) first, as for -s
            if (tables.Cct is { } cct) Applicability.AddCctDepends(doc, cct, null);
        }
        // As the reference program: with -a or -t, an object whose ACT cannot be found gets only the
        // "no ACT" error of the mode, not the -s errors for each property (REVIEW-samples A1).
        bool modeNeedsAct = o.Mode == Mode.All || (o.Mode == Mode.Products && o.Pct is null);
        if (o.Strict && !(modeNeedsAct && tables.Act is null && doc.SelectSingleNode("//assert") is not null))
            errors += CheckDefinitions(o, doc, path, report, tables, io);
        if (o.Duplicate) errors += CheckDuplicates(o, doc, path, report, io);
        if (o.Nested || o.Redundant) errors += CheckNesting(o, doc, path, report, io);

        switch (o.Mode)
        {
            case Mode.Standalone:
                errors += CheckCombinations(o, doc, path, report, StandaloneSets(doc), io);
                break;
            case Mode.All:
                errors += CheckAll(o, doc, path, report, tables, io);
                break;
            case Mode.Products:
                errors += CheckProducts(o, doc, path, report, tables, io);
                break;
        }
        return errors;
    }

    /// <summary>(ident, type, values) of an assert, 4.x names first, 3.0 names second.</summary>
    private static (string? Ident, string? Type, string? Values) AssertParts(XmlElement a) => (
        Attr(a, "applicPropertyIdent") ?? Attr(a, "actidref"),
        Attr(a, "applicPropertyType") ?? Attr(a, "actreftype"),
        Attr(a, "applicPropertyValues") ?? Attr(a, "actvalues"));

    private static string? Attr(XmlElement e, string name) => e.GetAttributeNode(name)?.Value;

    private static IEnumerable<XmlElement> Elements(XmlNode context, string xpath) =>
        context.SelectNodes(xpath)?.OfType<XmlElement>() ?? [];

    private static string[] SplitValues(string values) =>
        values.Split(['|', '~'], StringSplitOptions.None);

    // ---------------------------------------------------------------- property sets and combinations

    private sealed record PropertySet(string Ident, string Type, List<string> Values);

    private static List<PropertySet> StandaloneSets(XmlDocument doc)
    {
        var sets = new List<PropertySet>();
        foreach (var a in Elements(doc, "//assert"))
        {
            var (ident, type, values) = AssertParts(a);
            if (ident is null || type is null || values is null) continue;
            var set = sets.FirstOrDefault(s => s.Ident == ident);
            if (set is null) sets.Add(set = new PropertySet(ident, type, []));
            foreach (string v in SplitValues(values))
                if (!set.Values.Contains(v)) set.Values.Add(v);
        }
        return sets;
    }

    private static bool IsUsed(XmlDocument doc, string ident, string type)
    {
        foreach (var a in Elements(doc, "//content//assert|//inlineapplics//assert"))
        {
            var (i, t, _) = AssertParts(a);
            if (i == ident && t == type) return true;
        }
        return false;
    }

    private int CheckAll(Options o, XmlDocument doc, string path, XmlElement report, Tables tables, ToolIO io)
    {
        var act = tables.Act;
        if (act is null)
        {
            if (doc.SelectSingleNode("//assert") is null) return 0;
            if (o.Verbosity >= Normal) Error(io, $"{path} uses computable applicability, but no ACT could be found.");
            report.AppendChild(report.OwnerDocument.CreateElement("actNotFound"));
            return 1;
        }

        int errors = 0;
        var sets = new List<PropertySet>();
        foreach (var pa in Elements(act, "//productAttribute|//prodattr"))
        {
            string? id = Attr(pa, "id");
            if (id is null || !IsUsed(doc, id, "prodattr") || o.Ignored.Contains(id + ":prodattr")) continue;
            AddEnumerations(sets, id, "prodattr", pa);
        }

        var cct = tables.Cct;
        if (cct is not null)
        {
            foreach (var cond in Elements(cct, "//cond|//condition"))
            {
                string? id = Attr(cond, "id");
                if (id is null || !IsUsed(doc, id, "condition") || o.Ignored.Contains(id + ":condition")) continue;
                string? typeRef = Attr(cond, "condTypeRefId") ?? Attr(cond, "condtyperef");
                var condType = typeRef is null ? null : Elements(cct, "//*[@id]").FirstOrDefault(e => e.GetAttribute("id") == typeRef);
                if (condType is not null) AddEnumerations(sets, id, "condition", condType);
            }
        }
        else if (Elements(doc, "//assert").Any(a => AssertParts(a).Type == "condition"))
        {
            if (o.Verbosity >= Normal) Error(io, $"{path} uses conditions, but no CCT could be found.");
            report.AppendChild(report.OwnerDocument.CreateElement("cctNotFound"));
            errors++;
        }

        return errors + CheckCombinations(o, doc, path, report, sets, io);
    }

    private static void AddEnumerations(List<PropertySet> sets, string ident, string type, XmlElement definition)
    {
        var values = new List<string>();
        foreach (var en in Elements(definition, "enumeration|enum"))
        {
            string? v = Attr(en, "applicPropertyValues") ?? Attr(en, "actvalues");
            if (v is null) continue;
            foreach (string piece in SplitValues(v))
                if (!values.Contains(piece)) values.Add(piece);
        }
        if (values.Count > 0) sets.Add(new PropertySet(ident, type, values));
    }

    private int CheckCombinations(Options o, XmlDocument doc, string path, XmlElement report, List<PropertySet> sets, ToolIO io)
    {
        if (sets.Count == 0) return 0;
        int errors = 0;
        var index = new int[sets.Count];
        while (true)
        {
            var assigns = sets.Select((s, i) => (s.Ident, s.Type, s.Values[index[i]])).ToList();
            if (!CheckAssignments(o, doc, path, report, assigns, null, io)) errors++;

            int k = sets.Count - 1;
            while (k >= 0 && ++index[k] == sets[k].Values.Count)
            {
                index[k] = 0;
                k--;
            }
            if (k < 0) break;
        }
        return errors;
    }

    private int CheckProducts(Options o, XmlDocument doc, string path, XmlElement report, Tables tables, ToolIO io)
    {
        XmlDocument? pct;
        if (o.Pct is not null) pct = tables.Pct;
        else
        {
            if (tables.Act is null)
            {
                if (doc.SelectSingleNode("//assert") is null) return 0;
                if (o.Verbosity >= Normal) Error(io, $"{path} uses computable applicability, but no ACT could be found.");
                report.AppendChild(report.OwnerDocument.CreateElement("actNotFound"));
                return 1;
            }
            pct = tables.Pct;
        }
        if (pct is null) return 0;

        int errors = 0;
        foreach (var product in Elements(pct, "//product"))
        {
            var assigns = new List<(string, string, string)>();
            foreach (var a in Elements(product, ".//assign"))
            {
                string? ident = Attr(a, "applicPropertyIdent") ?? Attr(a, "actidref");
                string? type = Attr(a, "applicPropertyType") ?? Attr(a, "actreftype");
                string? value = Attr(a, "applicPropertyValue") ?? Attr(a, "actvalue");
                if (ident is not null && type is not null && value is not null) assigns.Add((ident, type, value));
            }
            if (!CheckAssignments(o, doc, path, report, assigns, Attr(product, "id"), io)) errors++;
        }
        return errors;
    }

    // ---------------------------------------------------------------- one combination

    private bool CheckAssignments(Options o, XmlDocument doc, string path, XmlElement report,
        List<(string Ident, string Type, string Value)> assigns, string? product, ToolIO io)
    {
        var defs = new Applicability();
        foreach (var (ident, type, value) in assigns) defs.Assign(ident, type, value);
        // Compare values by their declared data type (Chap 7.8 §2.2.1.2), from the tables the mode
        // has already looked up.
        defs.ApplyDataTypes(_tables?.LoadedAct, _tables?.LoadedCct);

        var copy = (XmlDocument)doc.CloneNode(true);
        Filter(copy, defs);
        bool valid = !HasBrokenInternalRefs(copy) && RunValidators(o, copy, io) == 0;

        var rd = report.OwnerDocument;
        var asserts = rd.CreateElement("asserts");
        if (product is not null) asserts.SetAttribute("product", product);
        asserts.SetAttribute("valid", valid ? "yes" : "no");
        foreach (var (ident, type, value) in assigns)
        {
            var a = rd.CreateElement("assign");
            a.SetAttribute("applicPropertyIdent", ident);
            a.SetAttribute("applicPropertyType", type);
            a.SetAttribute("applicPropertyValue", value);
            asserts.AppendChild(a);
        }
        report.AppendChild(asserts);

        if (!valid && o.Verbosity >= Normal)
        {
            Error(io, $"{path} is invalid when:");
            foreach (var (ident, type, value) in assigns) Error(io, $"  {type} {ident} = {value}");
        }
        return valid;
    }

    /// <summary>Removes every element whose annotation is false for <paramref name="defs"/> (assuming false).</summary>
    private static void Filter(XmlDocument doc, Applicability defs)
    {
        var applics = new Dictionary<string, XmlElement>(StringComparer.Ordinal);
        foreach (var a in Elements(doc, "//applic[@id]")) applics[a.GetAttribute("id")] = a;

        var remove = new List<XmlElement>();
        foreach (var e in Elements(doc, "//*[@applicRefId or @refapplic]"))
        {
            string id = Attr(e, "applicRefId") ?? Attr(e, "refapplic")!;
            if (!applics.TryGetValue(id, out var applic)) continue;
            var test = FirstAnnotation(applic);
            // A property the combination or product does not assign makes its assert true: content
            // that cannot be shown to be inappropriate is kept (Chap 7.8 §2.2.1.2, rule 4;
            // REVIEW-samples B10). The reference program takes it as false.
            if (test is not null && !defs.Eval(test, true)) remove.Add(e);
        }
        foreach (var e in remove) e.ParentNode?.RemoveChild(e);
    }

    private static XmlElement? FirstAnnotation(XmlElement applic) =>
        applic.ChildNodes.OfType<XmlElement>().FirstOrDefault(c => c.LocalName is "assert" or "evaluate");

    private static bool HasBrokenInternalRefs(XmlDocument doc)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var e in Elements(doc, "//*[@id]")) ids.Add(e.GetAttribute("id"));
        foreach (var r in Elements(doc, "//internalRef[@internalRefId]"))
        {
            string id = r.GetAttribute("internalRefId");
            if (id.Length > 0 && !ids.Contains(id)) return true;
        }
        return false;
    }

    private int RunValidators(Options o, XmlDocument doc, ToolIO io)
    {
        string tmp = Path.Combine(RunOptions.TempDirectory ?? Fs.CurrentDirectory, $"s1kd-appcheck-{Guid.NewGuid():N}.XML");
        XmlUtils.SaveDoc(doc, Fs, tmp);
        var vio = new ToolIO(TextWriter.Null, io.Err, io.OpenStdin, options: io.Options);
        int status = 0;
        try
        {
            if (o.Validators.Count == 0)
            {
                // The temporary copy's schema URL rarely resolves locally; keep that a warning here.
                var vargs = new List<string> { "--allow-unavailable-schema" };
                if (o.Verbosity is Quiet or Normal) vargs.Add("-q");
                else if (o.Verbosity >= Debug) vargs.Add("-v");
                vargs.Add(tmp);
                status += Invoke("validate", vargs, vio);

                if (o.Brex)
                {
                    var bargs = new List<string> { "-c", "-l", "-d", o.Dir };
                    if (o.Recursive) bargs.Add("-r");
                    if (o.Verbosity is Quiet or Normal) bargs.Add("-q");
                    else if (o.Verbosity >= Debug) bargs.Add("-v");
                    bargs.Add(tmp);
                    status += Invoke("brexcheck", bargs, vio);
                }
            }
            else
            {
                foreach (string command in o.Validators)
                {
                    var words = command.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                    if (words.Length == 0) continue; // an empty command validates nothing
                    string tool = words.Length > 0 ? words[0] : "";
                    if (tool.StartsWith("s1kd-", StringComparison.Ordinal)) tool = tool[5..];
                    if (tool.Length == 0 || ToolRegistry.Find(tool) is null)
                    {
                        Error(io, $"Custom validator '{(words.Length > 0 ? words[0] : "")}' is not an available in-process tool.");
                        status += 1;
                        continue;
                    }
                    var vargs = words.Skip(1).ToList();
                    vargs.Add(tmp);
                    status += Invoke(tool, vargs, vio);
                }
            }
        }
        finally
        {
            try { Fs.DeleteFile(tmp); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        return status;
    }

    private static int Invoke(string tool, List<string> args, ToolIO io)
    {
        try
        {
            return ToolRegistry.Run(tool, args, io) ?? 1;
        }
        catch (Exception)
        {
            return 1;
        }
    }

    // ---------------------------------------------------------------- -s

    private int CheckDefinitions(Options o, XmlDocument doc, string path, XmlElement report, Tables tables, ToolIO io)
    {
        var act = tables.Act;
        var cct = tables.Cct;
        var rd = report.OwnerDocument;
        int errors = 0;

        foreach (var a in Elements(doc, "//assert"))
        {
            string? ident = Attr(a, "applicPropertyIdent") ?? Attr(a, "actidref");
            string? type = Attr(a, "applicPropertyType") ?? Attr(a, "actreftype");
            string? values = Attr(a, "applicPropertyValues") ?? Attr(a, "applicPropertyValue") ?? Attr(a, "actvalues") ?? Attr(a, "actvalue");
            if (ident is null || type is null || values is null) continue;
            if (o.Ignored.Contains(ident + ":" + type)) continue;

            XmlElement? def = null;
            bool external = false;
            if (type == "condition" && cct is not null)
            {
                // An externalCond (Chap 3.9.5.3.2 §2.4.2) names a condType of this CCT, so it is
                // checked like a cond.
                var cond = Elements(cct, "//cond|//condition|//externalCond").FirstOrDefault(c => Attr(c, "id") == ident);
                if (cond is not null)
                {
                    string? typeRef = Attr(cond, "condTypeRefId") ?? Attr(cond, "condtyperef");
                    def = typeRef is null
                        ? cond
                        : Elements(cct, "//condType|//conditiontype").FirstOrDefault(c => Attr(c, "id") == typeRef);
                }
            }
            else if (type == "prodattr" && act is not null)
            {
                def = Elements(act, "//productAttribute|//prodattr").FirstOrDefault(p => Attr(p, "id") == ident);
                if (def is null)
                {
                    // An externalProductAttribute (Chap 3.9.5.3.1 §2.3.2) is declared here but defined in
                    // another ACT, found through the ACT catalog (Chap 4.14.4), which is not supported.
                    def = Elements(act, "//externalProductAttribute").FirstOrDefault(p => Attr(p, "id") == ident);
                    external = def is not null;
                }
            }

            int line = _lines.LineOf(a);
            string xpath = XmlUtils.XPathOf(a);
            if (def is null)
            {
                if (o.Verbosity >= Normal) Error(io, $"{path}: {type} {ident} is not defined (line {line})");
                report.AppendChild(Undefined(rd, ident, type, null, xpath, line));
                errors++;
                continue;
            }
            if (external)
            {
                if (o.Verbosity >= Normal)
                    io.Err.WriteLine($"{Prefix}: WARNING: {path}: {type} {ident} is an external product attribute; its values are not checked (the ACT catalog is not supported) (line {line})");
                continue;
            }

            foreach (string value in SplitValues(values))
            {
                if (IsDefinedValue(def, value)) continue;
                if (o.Verbosity >= Normal) Error(io, $"{path}: {value} is not a defined value of {type} {ident} (line {line})");
                report.AppendChild(Undefined(rd, ident, type, value, xpath, line));
                errors++;
            }
        }
        return errors;
    }

    /// <summary>
    /// Whether <paramref name="value"/> is allowed by a product attribute or condition type
    /// (S1000D Chap 4.14.1 §2.1.2.1, Chap 3.9.5.3.1): it must be of the declared
    /// <c>valueDataType</c>; a <c>valuePattern</c> attribute (3.0 <c>pattern</c>) and the
    /// enumerations each further restrict it, where an enumeration lists values and ranges
    /// (<c>1~999</c> holds 7). With neither, any value of the type is allowed (open text,
    /// BRDP-S1-00320).
    /// </summary>
    private static bool IsDefinedValue(XmlElement def, string value)
    {
        string? dataType = Attr(def, "valueDataType");
        if (!Csdb.IsValidOfType(value, dataType)) return false;

        string? pattern = Attr(def, "valuePattern") ?? Attr(def, "pattern");
        if (pattern is not null && !MatchesWhole(pattern, value)) return false;

        bool anyEnumeration = false;
        foreach (var en in Elements(def, "enumeration|enum"))
        {
            if ((Attr(en, "applicPropertyValues") ?? Attr(en, "actvalues")) is not { } ev) continue;
            anyEnumeration = true;
            if (Csdb.IsInSet(value, ev, dataType)) return true;
        }
        return !anyEnumeration;
    }

    private static bool MatchesWhole(string pattern, string value)
    {
        try
        {
            return Regex.IsMatch(value, "^(?:" + pattern + ")$");
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static XmlElement Undefined(XmlDocument rd, string ident, string type, string? value, string xpath, int line)
    {
        var u = rd.CreateElement("undefined");
        u.SetAttribute("applicPropertyIdent", ident);
        u.SetAttribute("applicPropertyType", type);
        if (value is not null) u.SetAttribute("applicPropertyValue", value);
        u.SetAttribute("line", line.ToString(CultureInfo.InvariantCulture));
        u.SetAttribute("xpath", xpath);
        return u;
    }

    // ---------------------------------------------------------------- -D

    private int CheckDuplicates(Options o, XmlDocument doc, string path, XmlElement report, ToolIO io)
    {
        var applics = Elements(doc, "//applic").Select(a => (Applic: a, Test: FirstAnnotation(a))).ToList();
        var rd = report.OwnerDocument;
        bool any = false;
        for (int i = 0; i < applics.Count; i++)
        {
            if (applics[i].Test is not { } ti) continue;
            for (int j = i + 1; j < applics.Count; j++)
            {
                if (applics[j].Test is not { } tj || !Applicability.SameAnnotation(ti, tj)) continue;
                int lj = _lines.LineOf(applics[j].Applic), li = _lines.LineOf(applics[i].Applic);
                if (o.Verbosity >= Normal) Error(io, $"{path}: Annotation on line {lj} is a duplicate of annotation on line {li}.");
                var e = rd.CreateElement("duplicateApplicError");
                e.SetAttribute("line", Num(lj));
                e.SetAttribute("xpath", XmlUtils.XPathOf(applics[j].Applic));
                e.SetAttribute("duplicateOfLine", Num(li));
                e.SetAttribute("duplicateOfXPath", XmlUtils.XPathOf(applics[i].Applic));
                report.AppendChild(e);
                any = true;
            }
        }
        return any ? 1 : 0;
    }

    // ---------------------------------------------------------------- -n, -u, -R

    private int CheckNesting(Options o, XmlDocument doc, string path, XmlElement report, ToolIO io)
    {
        XmlElement? FirstApplic(string id) =>
            Elements(doc, "//applic").FirstOrDefault(a => a.GetAttributeNode("id")?.Value == id);

        var whole = doc.SelectSingleNode("//applic") as XmlElement;
        var rd = report.OwnerDocument;
        int errors = 0;

        foreach (var e in Elements(doc, "//*[@applicRefId or @refapplic]"))
        {
            string id = Attr(e, "applicRefId") ?? Attr(e, "refapplic")!;
            var app = FirstApplic(id);
            bool elementFailed = false;

            for (var anc = e.ParentNode as XmlElement; anc is not null; anc = anc.ParentNode as XmlElement)
            {
                string? pid = Attr(anc, "applicRefId") ?? Attr(anc, "refapplic");
                if (pid is null) continue;

                if (o.Nested && app is not null && FirstApplic(pid) is { } parentApplic)
                {
                    foreach (var (ident, type, values) in NotSubset(o, app, parentApplic))
                    {
                        if (o.Verbosity >= Normal)
                            Error(io, $"{path}: {e.Name} on line {_lines.LineOf(e)} is applicable when {type} {ident} = {values}, which is not a subset of the applicability of the parent {anc.Name} on line {_lines.LineOf(anc)}");
                        var n = NestedError(rd, ident, type, values, XmlUtils.XPathOf(e), _lines.LineOf(e));
                        n.SetAttribute("parentLine", Num(_lines.LineOf(anc)));
                        n.SetAttribute("parentXpath", XmlUtils.XPathOf(anc));
                        report.AppendChild(n);
                        elementFailed = true;
                    }
                }

                if (o.Redundant && id == pid)
                {
                    if (o.Verbosity >= Normal)
                        Error(io, $"{path}: {e.Name} on line {_lines.LineOf(e)} has the same applicability as its parent {anc.Name} on line {_lines.LineOf(anc)} ({id})");
                    var r = rd.CreateElement("redundantApplicError");
                    r.SetAttribute("line", Num(_lines.LineOf(e)));
                    r.SetAttribute("xpath", XmlUtils.XPathOf(e));
                    r.SetAttribute("parentLine", Num(_lines.LineOf(anc)));
                    r.SetAttribute("parentXpath", XmlUtils.XPathOf(anc));
                    report.AppendChild(r);
                    elementFailed = true;
                }
            }

            if (o.Nested && app is not null && whole is not null)
            {
                foreach (var (ident, type, values) in NotSubset(o, app, whole))
                {
                    if (o.Verbosity >= Normal)
                        Error(io, $"{path}: {e.Name} on line {_lines.LineOf(e)} is applicable when {type} {ident} = {values}, which is not a subset of the applicability of the whole object.");
                    report.AppendChild(NestedError(rd, ident, type, values, XmlUtils.XPathOf(e), _lines.LineOf(e)));
                    elementFailed = true;
                }
            }

            if (elementFailed) errors++;
        }
        return errors;
    }

    /// <summary>The asserts of <paramref name="app"/> that are not within the parent annotation.</summary>
    private List<(string Ident, string Type, string Values)> NotSubset(Options o, XmlElement app, XmlElement parent)
    {
        var failing = new List<(string, string, string)>();
        var test = FirstAnnotation(parent);
        if (test is null) return failing;
        var asserts = Elements(app, ".//assert").Select(a => AssertParts(a)).ToList();
        if (asserts.Count == 0) return failing;

        if (o.Unstrict)
        {
            var all = new Applicability();
            foreach (var (ident, type, values) in asserts) all.Assign(ident ?? "", type ?? "", values ?? "");
            all.ApplyDataTypes(_tables?.LoadedAct, _tables?.LoadedCct);
            if (all.Eval(test, true)) return failing;
        }

        foreach (var (ident, type, values) in asserts)
        {
            var one = new Applicability();
            one.Assign(ident ?? "", type ?? "", values ?? "");
            one.ApplyDataTypes(_tables?.LoadedAct, _tables?.LoadedCct);
            if (!one.Eval(test, true)) failing.Add((ident ?? "", type ?? "", values ?? ""));
        }
        return failing;
    }

    private static string Num(int n) => n.ToString(CultureInfo.InvariantCulture);

    private XmlElement NestedError(XmlDocument rd, string ident, string type, string values, string xpath, int line)
    {
        var n = rd.CreateElement("nestedApplicError");
        n.SetAttribute("applicPropertyIdent", ident);
        n.SetAttribute("applicPropertyType", type);
        n.SetAttribute("applicPropertyValue", values);
        n.SetAttribute("line", Num(line));
        n.SetAttribute("xpath", xpath);
        return n;
    }

    // ---------------------------------------------------------------- ACT/CCT/PCT lookup

    private XmlDocument? TryRead(string path)
    {
        try
        {
            return XmlUtils.ReadDoc(Fs, path);
        }
        catch (Exception e) when (CliCommon.IsReadError(e))
        {
            return null;
        }
    }

    /// <summary>Finds the data module referenced by the first <c>refElements/dmRef/dmRefIdent</c> (or 3.0 <c>refdm</c>) of <paramref name="doc"/>.</summary>
    private (XmlDocument?, string?) FindReferenced(Options o, XmlDocument doc, string[] refElements)
    {
        string? code = null;
        var ident = doc.SelectSingleNode($"//{refElements[0]}/dmRef/dmRefIdent/dmCode") as XmlElement;
        if (ident is not null)
        {
            string A(string n) => ident.GetAttribute(n);
            code = $"DMC-{A("modelIdentCode")}-{A("systemDiffCode")}-{A("systemCode")}-{A("subSystemCode")}{A("subSubSystemCode")}-{A("assyCode")}-{A("disassyCode")}{A("disassyCodeVariant")}-{A("infoCode")}{A("infoCodeVariant")}-{A("itemLocationCode")}";
        }
        else if (doc.SelectSingleNode($"//{refElements[1]}/refdm/avee") is XmlElement avee)
        {
            string C(string n) => avee.SelectSingleNode(n)?.InnerText ?? "";
            code = $"DMC-{C("modelic")}-{C("sdc")}-{C("chapnum")}-{C("section")}{C("subsect")}-{C("subject")}-{C("discode")}{C("discodev")}-{C("incode")}{C("incodev")}-{C("itemloc")}";
        }
        if (code is null) return (null, null);

        string? best = null;
        try
        {
            Search(Fs.GetFullPath(o.Dir), code, o.Recursive, ref best);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
        }
        if (best is null) return (null, null);
        var found = TryRead(best);
        return found is null ? (null, null) : (found, best);
    }

    private void Search(string dir, string code, bool recursive, ref string? best)
    {
        foreach (string file in Fs.EnumerateFiles(dir))
        {
            string name = Path.GetFileName(file);
            if (!Csdb.IsDataModule(name) || !Csdb.StrMatch(code, name)) continue;
            if (best is null || string.Compare(name, Path.GetFileName(best), StringComparison.OrdinalIgnoreCase) > 0)
                best = file;
        }
        if (!recursive) return;
        foreach (string sub in Fs.EnumerateDirectories(dir))
        {
            try { Search(sub, code, true, ref best); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }
}
