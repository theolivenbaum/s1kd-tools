// SPDX-License-Identifier: MIT

using System.Xml;

using S1kdTools.IO;

namespace S1kdTools.Tools;

/// <summary><c>s1kd-brexcheck</c>: check CSDB objects against BREX data modules.</summary>
public sealed class BrexcheckTool : Tool
{
    public override string Name => "brexcheck";
    public override string Description => "Check CSDB objects against BREX data modules.";
    public override string VersionLine => "brexcheck (s1kd-tools) 6.0.0";

    private const int ExitBrexError = 1;
    private const int ExitBadArgs = 2;
    private const int ExitNoBrex = 3;
    private const int ExitBadXPathVersion = 4;

    private const string Usage = """
        Usage: s1kd-brexcheck [-b <brex>] [-d <dir>] [-I <path>] [-X <version>] [-F|-f] [-BceLNnqrSvx^h?] [<object>...]

        Options:
          -B, --default-brex     Use the default BREX.
          -b, --brex <brex>      Use <brex> as the BREX data module.
          -c, --values           Check object values.
          -d, --dir <dir>        Directory to start search for BREX in.
          -e, --ignore-empty     Ignore empty/non-XML files.
          -F, --valid-filenames  Print the filenames of valid objects.
          -f, --filenames        Print the filenames of invalid objects.
          -I, --include <path>   Add <path> to BREX search path.
          -L, --list             Input is a list of data module filenames.
          -l, --layered          Check BREX referenced by other BREX.
          -n, --notations        Check notation rules.
          -q, --quiet            Quiet mode. Do not print errors.
          -S, --sns              Check SNS rules.
          -s, --short            Short (single-line) error messages.
          -t, --strict           Strict SNS checking.
          -u, --unstrict         Unstrict SNS checking.
          -v, --verbose          Verbose mode.
          -w, --severity-levels <file>  Use <file> as the severity levels list.
          -X, --xpath-version    Force XPath version (only 1.0 supported).
          -x, --xml              XML output.
          -^, --remove-deleted   Check with "delete" elements removed.
              --version          Show version information.
          <object>               CSDB object(s) to check.

        """;

    private static readonly OptionSpec Spec = new OptionSpec()
        .Flag('B', "--default-brex").Arg('b', "--brex").Flag('c', "--values").Arg('d', "--dir")
        .Flag('e', "--ignore-empty").Flag('F', "--valid-filenames").Flag('f', "--filenames")
        .Arg('I', "--include").Flag('L', "--list").Flag('l', "--layered").Flag('n', "--notations")
        .Flag('q', "--quiet").Flag('S', "--sns").Flag('t', "--strict").Flag('u', "--unstrict")
        .Flag('v', "--verbose").Arg('w', "--severity-levels").Arg('X', "--xpath-version").Flag('x', "--xml")
        .Flag('^', "--remove-deleted").Flag('h', "-?", "--help").Long("--version", false, "--version")
        .Flag('N', "--omit-issue").Flag('o', "--output-valid").Flag('p', "--progress").Flag('r', "--recursive")
        .Flag('s', "--short").Flag('T', "--summary").Flag('8', "--deep-copy-nodes");

    /// <summary>Thrown to stop the run with an exit code (messages already printed).</summary>
    private sealed class Stop(int exit) : Exception
    {
        public int Exit { get; } = exit;
    }

    private sealed class Options
    {
        public readonly List<string> Brex = [];
        public readonly List<string> SearchDirs = [];
        public readonly List<string> Operands = [];
        public string Dir = ".";
        public bool DefaultBrex, IgnoreEmpty, List, Layered, Quiet, Verbose, Xml, RemoveDeleted, Short;
        public int Filenames; // 0 none, 1 invalid (-f), 2 valid (-F)
        public string? SeverityFile;
        public BrexCheckOptions Check;
    }

    protected override int Execute(IReadOnlyList<string> args, ToolIO io)
    {
        var o = new Options();
        foreach (var p in Spec.ParseLiteral(args))
        {
            switch (p.Kind)
            {
                case ParsedKind.Unknown:
                    Error(io, $"Unknown option: {p.Name}");
                    return ExitBadArgs;
                case ParsedKind.MissingArgument:
                    Error(io, $"{p.Name} requires an argument");
                    return ExitBadArgs;
                case ParsedKind.Operand:
                    o.Operands.Add(p.Name);
                    continue;
            }
            switch (p.Name)
            {
                case "-B": o.DefaultBrex = true; break;
                case "-b": o.Brex.Add(p.Value!); break;
                case "-c": o.Check |= BrexCheckOptions.Values; break;
                case "-d": o.Dir = p.Value!; break;
                case "-e": o.IgnoreEmpty = true; break;
                case "-F": o.Filenames = 2; break;
                case "-f": o.Filenames = 1; break;
                case "-I": o.SearchDirs.Add(p.Value!); break;
                case "-L": o.List = true; break;
                case "-l": o.Layered = true; break;
                case "-n": o.Check |= BrexCheckOptions.Notations; break;
                case "-q": o.Quiet = true; break;
                case "-S": o.Check |= BrexCheckOptions.Sns; break;
                case "-t": o.Check |= BrexCheckOptions.StrictSns; break;
                case "-u": o.Check |= BrexCheckOptions.UnstrictSns; break;
                case "-v": o.Verbose = true; break;
                case "-w": o.SeverityFile = p.Value; break;
                case "-X":
                    if (p.Value != "1.0")
                    {
                        if (!o.Quiet) Error(io, $"Unsupported XPath version: {p.Value}");
                        return ExitBadXPathVersion;
                    }
                    break;
                case "-x": o.Xml = true; break;
                case "-s": o.Short = true; break;
                case "-^": o.RemoveDeleted = true; break;
                case "-h": io.Out.Write(Usage); return 0;
                case "--version": io.Out.WriteLine(VersionLine); return 0;
            }
        }

        try
        {
            return Execute(o, io);
        }
        catch (Stop s)
        {
            return s.Exit;
        }
    }

    private int Execute(Options o, ToolIO io)
    {
        BrexSeverityLevels? brsl = null;
        string? sevPath = o.SeverityFile;
        if (sevPath is null && Csdb.FindConfig(Fs, ".brseveritylevels", out var found)) sevPath = found;
        if (sevPath is not null)
        {
            try
            {
                brsl = new BrexSeverityLevels(XmlUtils.ReadDoc(Fs, sevPath));
            }
            catch (Exception e) when (CliCommon.IsReadError(e))
            {
                if (!o.Quiet) Error(io, $"Could not read severity levels file \"{sevPath}\".");
                return ExitBadArgs;
            }
        }

        bool fromStdin = o.Operands.Count == 0;
        var objects = new List<string>();
        if (fromStdin) objects.Add("-");
        else if (o.List)
        {
            foreach (var l in o.Operands)
            {
                try
                {
                    foreach (var line in Fs.ReadAllLines(l))
                    {
                        string t = line.Trim();
                        if (t.Length > 0) objects.Add(t);
                    }
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
                {
                    io.Err.WriteLine($"s1kd-brexcheck: ERROR: Could not read list: {l}");
                }
            }
        }
        else objects.AddRange(o.Operands);

        XmlElement? combinedRoot = null;
        var combined = XmlUtils.NewDocument();
        var invalid = new List<string>();
        var valid = new List<string>();
        int total = 0;

        foreach (var path in objects)
        {
            XmlDocument doc;
            try
            {
                doc = CliCommon.LoadXml(path, io);
                if (doc.DocumentElement is null) throw new XmlException("Empty document.");
            }
            catch (Exception e) when (CliCommon.IsReadError(e))
            {
                if (o.IgnoreEmpty) continue;
                if (!o.Quiet)
                {
                    if (fromStdin) Error(io, "stdin does not contain valid XML.");
                    else Error(io, $"Could not read file \"{path}\".");
                }
                return ExitBadArgs;
            }

            bool text = !o.Quiet && !o.Xml;
            var lines = text && path != "-" ? LineInfo.BuildFromFile(doc, Fs, path) : null;
            if (o.RemoveDeleted) XmlUtils.RemoveDeleteElements(doc);

            var chain = ResolveChain(o, io, doc, path, objects);
            if (chain is null) continue;

            int errors = BrexCheck.Check(doc, chain, o.Check, path, o.Layered, brsl, out var report);

            if (combinedRoot is null)
            {
                combinedRoot = (XmlElement)combined.ImportNode(report.DocumentElement!, false);
                combined.AppendChild(combinedRoot);
            }
            var docEl = report.DocumentElement!["document"]!;
            combinedRoot.AppendChild(combined.ImportNode(docEl, true));

            if (text) PrintFindings(io, doc, lines, path, docEl, o.Short);

            if (o.Verbose && !o.Quiet)
            {
                if (errors == 0) Success(io, $"{path} validated successfully against BREX {chain[0].Path}.");
                else io.Err.WriteLine($"{Prefix}: FAILED: {path} failed to validate against BREX {chain[0].Path}.");
            }

            bool hasBrexError = docEl.SelectSingleNode("brex/error") is not null;
            (hasBrexError ? invalid : valid).Add(path);
            total += errors;
        }

        if (o.Filenames == 1) foreach (var p in invalid) io.Out.WriteLine(p);
        else if (o.Filenames == 2) foreach (var p in valid) io.Out.WriteLine(p);

        if (o.Xml)
        {
            if (combinedRoot is null) combined.AppendChild(combined.CreateElement("brexCheck"));
            CliCommon.WriteXml(io.Out, combined);
            io.Out.Write('\n');
        }

        return total > 0 ? ExitBrexError : 0;
    }

    private List<BrexModule>? ResolveChain(Options o, ToolIO io, XmlDocument doc, string path, List<string> objects)
    {
        var chain = new List<BrexModule>();

        if (o.Brex.Count > 0)
        {
            foreach (var b in o.Brex)
            {
                if (BrexCheck.LoadDefaultBrex(b) is { } builtin) chain.Add(new BrexModule(builtin, b));
                else if (b == "-") chain.Add(new BrexModule((XmlDocument)doc.CloneNode(true), b));
                else if (Fs.FileExists(b))
                {
                    try
                    {
                        chain.Add(new BrexModule(XmlUtils.ReadDoc(Fs, b), b));
                    }
                    catch (Exception e) when (CliCommon.IsReadError(e))
                    {
                        if (!o.Quiet) Error(io, $"Could not read file \"{b}\".");
                        throw new Stop(ExitBadArgs);
                    }
                }
                else
                {
                    if (!o.Quiet) Error(io, $"Could not find BREX data module: {b}");
                    throw new Stop(ExitBadArgs);
                }
            }
        }
        else if (o.DefaultBrex)
        {
            string code = BrexCheck.DefaultBrexDmc(doc);
            var builtin = BrexCheck.LoadDefaultBrex(code);
            if (builtin is null)
            {
                if (!o.Quiet) Error(io, $"No default BREX data module found for {code}.");
                throw new Stop(ExitNoBrex);
            }
            chain.Add(new BrexModule(builtin, code));
        }
        else
        {
            var pattern = BrexPattern(doc);
            if (pattern is null)
            {
                if (!o.Quiet)
                    Warning(io, path == "-" ? "Object on stdin does not reference a BREX data module."
                        : $"{path} does not reference a BREX data module.");
                return null;
            }
            var module = FindBrex(o, pattern, objects);
            if (module is null)
            {
                if (!o.Quiet)
                {
                    Error(io, $"Could not find BREX data module: {pattern}");
                    Error(io, path == "-" ? "No BREX data module found for object on stdin." : $"No BREX data module found for {path}.");
                }
                throw new Stop(ExitNoBrex);
            }
            chain.Add(module.Value);
            if (path != "-" && path != module.Value.Path && doc.GetElementsByTagName("brex").Count > 0)
                chain.Add(new BrexModule(doc, path));
        }

        if (o.Layered)
        {
            for (int i = 0; i < chain.Count; i++)
            {
                var pattern = BrexPattern(chain[i].Document);
                if (pattern is null) continue;
                var module = FindBrex(o, pattern, objects);
                if (module is null)
                {
                    if (!o.Quiet)
                    {
                        Error(io, $"Could not find BREX data module: {pattern}");
                        Error(io, $"No BREX data module found for BREX {chain[i].Path}.");
                    }
                    throw new Stop(ExitNoBrex);
                }
                // Each module once, recognised by its data module code: the default BREX references itself
                // (Chap 4.10.3) through a pattern that differs from the project BREX's reference to it.
                string? code = ModuleCode(module.Value.Document);
                if (!chain.Any(m => m.Path == module.Value.Path || (code is not null && ModuleCode(m.Document) == code)))
                    chain.Add(module.Value);
            }
        }

        return chain;
    }

    /// <summary>
    /// The plain-text report on stderr (the default when neither <c>-x</c> nor <c>-q</c> is given): each error
    /// with its rule, <c>objectUse</c> message, line number and a copy of the offending element, as the
    /// upstream manual describes; <c>-s</c> gives one line per finding. Errors whose severity level does not
    /// fail are printed as warnings; rules that could not be applied (an object path or value pattern that
    /// cannot be evaluated) are reported as warnings.
    /// </summary>
    private void PrintFindings(ToolIO io, XmlDocument doc, LineInfo? lines, string path, XmlElement docEl, bool shortForm)
    {
        string where = path == "-" ? "stdin" : path;

        int LineOf(string xpath)
        {
            if (lines is null) return 0;
            try
            {
                return lines.LineOfNode(doc.SelectSingleNode(xpath));
            }
            catch (System.Xml.XPath.XPathException)
            {
                return 0;
            }
        }

        static string Flat(string s) => string.Join(' ', s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

        void Emit(bool fails, string head, List<string> details, List<(int Line, string Xpath, string Xml)> objects)
        {
            string level = fails ? "ERROR" : "WARNING";
            if (shortForm)
            {
                string body = string.Join(": ", new[] { head }.Concat(details));
                if (objects.Count == 0) io.Err.WriteLine($"{Prefix}: {level}: {where}: {body}");
                foreach (var (line, xpath, _) in objects)
                    io.Err.WriteLine($"{Prefix}: {level}: {where}{(line > 0 ? $" ({line})" : "")}: {body} ({xpath})");
                return;
            }
            io.Err.WriteLine($"{Prefix}: {level}: {where}: {head}");
            foreach (var d in details) io.Err.WriteLine("  " + d);
            foreach (var (line, xpath, xml) in objects)
            {
                io.Err.WriteLine(line > 0 ? $"  line {line}: {xpath}" : $"  {xpath}");
                if (xml.Length > 0) io.Err.WriteLine("    " + xml);
            }
        }

        foreach (XmlElement section in docEl.ChildNodes.OfType<XmlElement>())
        {
            if (section.Name == "sns")
            {
                foreach (XmlElement e in section.SelectNodes("error")!)
                    Emit(true, "SNS error", [$"invalid {e["code"]?.InnerText} {e["invalidValue"]?.InnerText}"], []);
            }
            else if (section.Name == "notations")
            {
                foreach (XmlElement e in section.SelectNodes("error")!)
                {
                    var details = new List<string>();
                    if (e["objectUse"] is { } use) details.Add(Flat(use.InnerText));
                    Emit(true, $"notation {e["invalidNotation"]?.InnerText} is not allowed", details, []);
                }
            }
            else if (section.Name == "brex")
            {
                string brex = section.GetAttribute("path");
                foreach (XmlElement e in section.ChildNodes.OfType<XmlElement>())
                {
                    switch (e.Name)
                    {
                        case "xpathError":
                            Emit(false, $"BREX {brex}: rule not applied, its object path cannot be evaluated", [Flat(e.InnerText)], []);
                            break;
                        case "patternError":
                            Emit(false, $"BREX {brex}: values of a rule not checked, its pattern is not an XML Schema regular expression",
                                 [Flat(e.InnerText)], []);
                            break;
                        case "error":
                        {
                            var details = new List<string>();
                            string rule = e["brDecisionRef"]?.GetAttribute("brDecisionIdentNumber") ?? "";
                            string type = e["type"]?.InnerText ?? "";
                            if (rule.Length > 0) details.Add(rule + (type.Length > 0 ? $" ({type})" : ""));
                            else if (type.Length > 0) details.Add(type);
                            details.Add(Flat(e["objectUse"]?.InnerText ?? ""));
                            var objects = new List<(int, string, string)>();
                            foreach (XmlElement obj in e.SelectNodes("object")!)
                            {
                                string xpath = obj.GetAttribute("xpath");
                                string xml = obj.FirstChild is XmlElement copy ? copy.OuterXml : "";
                                objects.Add((LineOf(xpath), xpath, xml));
                            }
                            if (!shortForm) details.Add("object path: " + Flat(e["objectPath"]?.InnerText ?? ""));
                            Emit(e.GetAttribute("fail") != "no", $"BREX {brex}", details, objects);
                            break;
                        }
                    }
                }
            }
        }
    }

    /// <summary>The data module code (without issue and language) a BREX module identifies itself by, or null.</summary>
    private string? ModuleCode(XmlDocument doc)
    {
        if (doc.SelectSingleNode("//identAndStatusSection/dmAddress/dmIdent/dmCode|//idstatus/dmaddres/dmc/avee") is not XmlElement c)
            return null;
        if (c.Name == "avee")
            return string.Join("-", c.ChildNodes.OfType<XmlElement>().Select(e => e.InnerText.Trim()));
        string A(string n) => c.GetAttribute(n);
        return $"{A("modelIdentCode")}-{A("systemDiffCode")}-{A("systemCode")}-{A("subSystemCode")}{A("subSubSystemCode")}-{A("assyCode")}-{A("disassyCode")}{A("disassyCodeVariant")}-{A("infoCode")}{A("infoCodeVariant")}-{A("itemLocationCode")}-{A("learnCode")}{A("learnEventCode")}";
    }

    /// <summary>The file-name pattern of the BREX the document references, or null when it references none.</summary>
    private string? BrexPattern(XmlDocument doc)
    {
        if (doc.SelectSingleNode("(//brexDmRef|//brexref)[1]") is not XmlElement r) return null;
        if (r.SelectSingleNode(".//dmCode") is not XmlElement c) return null;
        string A(string n) => c.GetAttribute(n);
        string pattern = $"DMC-{A("modelIdentCode")}-{A("systemDiffCode")}-{A("systemCode")}-{A("subSystemCode")}{A("subSubSystemCode")}-{A("assyCode")}-{A("disassyCode")}{A("disassyCodeVariant")}-{A("infoCode")}{A("infoCodeVariant")}-{A("itemLocationCode")}_???-??";
        if (r.SelectSingleNode(".//language") is not null) pattern += "_??-??";
        return pattern;
    }

    private BrexModule? FindBrex(Options o, string pattern, List<string> objects)
    {
        foreach (var dir in new[] { o.Dir }.Concat(o.SearchDirs))
        {
            IEnumerable<string> names;
            try
            {
                names = Fs.EnumerateFiles(dir).Select(Path.GetFileName).OfType<string>().ToList();
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
            {
                continue;
            }
            var name = names.FirstOrDefault(n => n.EndsWith(".XML", StringComparison.OrdinalIgnoreCase) && Csdb.StrMatch(pattern, n));
            if (name is null) continue;
            string full = dir + "/" + name;
            try
            {
                return new BrexModule(XmlUtils.ReadDoc(Fs, full), full);
            }
            catch (Exception e) when (CliCommon.IsReadError(e))
            {
            }
        }

        foreach (var obj in objects)
        {
            if (obj == "-" || !Csdb.StrMatch(pattern, Path.GetFileName(obj))) continue;
            try
            {
                return new BrexModule(XmlUtils.ReadDoc(Fs, obj), obj);
            }
            catch (Exception e) when (CliCommon.IsReadError(e))
            {
            }
        }

        if (pattern.Length >= 34 && BrexCheck.LoadDefaultBrex(pattern[..34]) is { } builtin)
            return new BrexModule(builtin, pattern);

        return null;
    }
}
