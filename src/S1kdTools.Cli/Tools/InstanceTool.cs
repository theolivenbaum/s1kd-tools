// SPDX-License-Identifier: MIT

using System.Xml;
using System.Xml.Xsl;

namespace S1kdTools.Tools;

/// <summary><c>s1kd-instance</c>: produce filtered instances of S1000D CSDB objects.</summary>
public sealed class InstanceTool : Tool
{
    public override string Name => "instance";
    public override string Description => "Produce filtered instances of S1000D CSDB objects.";
    public override string VersionLine => "s1kd-instance (s1kd-tools) 14.0.0";

    private const int ExitMissingArgs = 1;
    private const int ExitMissingFile = 2;
    private const int ExitMissingSource = 3;
    private const int ExitBadApplic = 4;
    private const int ExitBadXml = 6;
    private const int ExitBadArg = 7;
    private const int ExitBadDate = 8;

    private const string Usage = """
        Usage: s1kd-instance [options] [<object>...]

        Options:
          -s, --assign <ident>:<type>=<value>   Applicability definition.
          -a, --reduce                          Remove unambiguous annotations.
          -A, --simplify                        Simplify and reduce annotations.
          -9, --prune                           Simplify by removing only false assertions.
          -T, --tag                             Tag non-applicable elements instead of removing.
          -J, --clean-display-text              Remove display text from simplified annotations.
          -6, --clean-annotations               Remove unused applicability annotations.
          -#, --remove-duplicate-annotations    Remove duplicate annotations.
          -^, --remove-deleted                  Remove deleted elements.
          -U, --security-classes <classes>      Filter on security classes.
          -K, --skill-levels <levels>           Filter on skill levels.
          -c, --code <code>                     New code of the instance.
          -e, --extension <ext>                 Extension on the instance code.
          -E, --no-extension                    Remove extension from instance.
          -t, --techname <name>                 New techName/pmTitle.
          -i, --infoname <name>                 New infoName.
          -V, --infoname-variant <variant>      New info name variant.
          -!, --no-infoname                     Remove infoName.
          -l, --language <lang>                 Language of the instance.
          -n, --issue <iss>                     Issue and inwork numbers.
          -I, --date <date>                     Issue date (- for today).
          -z, --issue-type <type>               Issue type.
          -u, --security <sec>                  Security classification.
          -m, --remarks <remarks>               Remarks for the instance.
          -R, --cir <CIR>                       Resolve externalized items using the given CIR (* to auto-find).
          -x, --xsl <XSL>                       Custom XSLT to resolve the preceding CIR's references.
          -D, --dump <CIR type>                 Dump the built-in XSLT for a CIR type and exit.
          -d, --dir <dir>                       Directory to search for CIRs/ACTs/PCTs.
          -r, --recursive                       Search for CIRs recursively.
          -S, --no-source-ident                 Do not add a sourceDmIdent/sourcePmIdent.
          -3, --no-repository-ident             Do not add a repositorySourceDmIdent.
          -W, --set-applic                      Overwrite whole-object applicability.
          -y, --update-applic                   Set whole-object applicability from the defs.
          -Y, --applic <text>                   Set whole-object applic with display text.
          -g, --set-orig                        Set originator to identify this tool.
          -G, --custom-orig <NCAGE/name>        Set a custom NCAGE/name originator.
          -k, --skill <level>                   Set the skill level of the instance.
          -C, --comment <comment>               Add an XML comment to the instance.
          -X, --comment-xpath <xpath>           XPath where the -C comment is inserted.
          -M, --fix-acronyms                    Keep acronyms valid after filtering.
          -j, --clean-ents                      Remove unused external entities.
          -Z, --add-required                    Fix certain elements after filtering.
          -w, --whole-objects                   Check the status of the whole object.
          -0, --print-non-applic                Print names of non-applicable objects.
          -H, --list-properties <method>        List applicability properties used.
          -L, --list                            Treat input as a list of objects.
          -%, --read-only                       Make output instances read-only.
          -P, --pct <PCT>                       PCT file to read products from.
          -p, --product <product>               ID/primary key of a product in the PCT to filter on.
          -1, --act <ACT>                       Use the given ACT data module.
          -2, --cct <CCT>                       Use the given CCT data module.
          -o, --out <file>                      Output to file instead of stdout.
          -O, --outdir <dir>                    Output to dir with an automatically generated filename.
          -5, --print                           Print the names of the output files.
          -N, --omit-issue                      Omit issue/inwork from automatic filenames.
          -F, --flatten-alts                    Flatten alts elements with a single child.
          -4, --flatten-alts-refs               Flatten alts and fix internalRefTargetType.
          -Q, --resolve-containers              Resolve references to container data modules.
          -@, --update-instances                Update existing instances from their source.
          -8, --reapply                         Reapply the source object's applicability.
          -7, --dry-run                         Do not actually create or update any instances.
          -f, --overwrite                       Overwrite output files.
          -q, --quiet                           Quiet mode.
          -v, --verbose                         Verbose output.
          -h, -?, --help                        Show help.
              --version                         Show version.
          <object>...                           Source CSDB object(s).

        """;

    private sealed class CirSpec(string file)
    {
        public string File { get; } = file;
        public string? Xsl { get; set; }
    }

    private sealed class Options
    {
        public readonly List<string> Assigns = [];
        public bool Reduce, Simplify, Prune, Tag, CleanDispText, CleanAnnotations, RemoveDuplicates, RemoveDeleted;
        public string? Securities, Skills;
        public string? Code, Extension, TechName, InfoName, InfoNameVariant, Language, Issue, Date, IssueType, Security, Remarks;
        public bool NoExtension, NoInfoName;
        public readonly List<CirSpec> Cirs = [];
        public bool FindAllCirs;
        public string? DefaultXsl;
        public string Dir = ".";
        public bool Recursive, NoSourceIdent, NoRepositoryIdent;
        public bool SetApplic, UpdateApplic;
        public string? ApplicText;
        public bool SetOrig;
        public string? CustomOrig;
        public string? Skill;
        public string? Comment;
        public string CommentXPath = "/";
        public bool FixAcronyms, CleanEnts, AddRequired, WholeObjects, PrintNonApplic;
        public string? ListProps;
        public bool List, ReadOnly;
        public string? Pct, Product, Act, Cct;
        public string? Out, OutDir;
        public bool Print, OmitIssue, FlattenAlts, FlattenAltsRefs, ResolveContainers, UpdateInstances, Reapply, DryRun, Overwrite;
        public bool Quiet;
        public int Verbosity;
        public readonly List<string> Operands = [];
    }

    private Options _o = new();
    private ToolIO _io = null!;
    private int _status;

    private void Err(string text) { if (!_o.Quiet) Error(_io, text); }
    private void Warn(string text) { if (!_o.Quiet) Warning(_io, text); }
    private void Inf(string text) { if (!_o.Quiet && _o.Verbosity > 0) Info(_io, text); }
    private void LongErr(string text) { if (!_o.Quiet) _io.Err.WriteLine("s1kd-instance: ERROR: " + text); }
    private void LongWarn(string text) { if (!_o.Quiet) _io.Err.WriteLine("s1kd-instance: WARNING: " + text); }

    protected override int Execute(IReadOnlyList<string> args, ToolIO io)
    {
        _o = new Options();
        _io = io;
        _status = 0;
        var o = _o;
        CirSpec? lastExplicit = null;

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
                case "-h": case "-?": case "--help":
                    io.Out.Write(Usage);
                    return 0;
                case "--version":
                    io.Out.WriteLine(VersionLine);
                    return 0;
                case "-s": case "--assign": if (!Need()) return ExitMissingArgs; o.Assigns.Add(value!); break;
                case "-a": case "--reduce": o.Reduce = true; break;
                case "-A": case "--simplify": o.Simplify = true; break;
                case "-9": case "--prune": o.Prune = true; break;
                case "-T": case "--tag": o.Tag = true; break;
                case "-J": case "--clean-display-text": o.CleanDispText = true; break;
                case "-6": case "--clean-annotations": o.CleanAnnotations = true; break;
                case "-#": case "--remove-duplicate-annotations": o.RemoveDuplicates = true; break;
                case "-^": case "--remove-deleted": o.RemoveDeleted = true; break;
                case "-U": case "--security-classes": if (!Need()) return ExitMissingArgs; o.Securities = value; break;
                case "-K": case "--skill-levels": if (!Need()) return ExitMissingArgs; o.Skills = value; break;
                case "-c": case "--code": if (!Need()) return ExitMissingArgs; o.Code = value; break;
                case "-e": case "--extension": if (!Need()) return ExitMissingArgs; o.Extension = value; break;
                case "-E": case "--no-extension": o.NoExtension = true; break;
                case "-t": case "--techname": if (!Need()) return ExitMissingArgs; o.TechName = value; break;
                case "-i": case "--infoname": if (!Need()) return ExitMissingArgs; o.InfoName = value; break;
                case "-V": case "--infoname-variant": if (!Need()) return ExitMissingArgs; o.InfoNameVariant = value; break;
                case "-!": case "--no-infoname": o.NoInfoName = true; break;
                case "-l": case "--language": if (!Need()) return ExitMissingArgs; o.Language = value; break;
                case "-n": case "--issue": if (!Need()) return ExitMissingArgs; o.Issue = value; break;
                case "-I": case "--date": if (!Need()) return ExitMissingArgs; o.Date = value; break;
                case "-z": case "--issue-type": if (!Need()) return ExitMissingArgs; o.IssueType = value; break;
                case "-u": case "--security": if (!Need()) return ExitMissingArgs; o.Security = value; break;
                case "-m": case "--remarks": if (!Need()) return ExitMissingArgs; o.Remarks = value; break;
                case "-R": case "--cir":
                    if (!Need()) return ExitMissingArgs;
                    if (value == "*") o.FindAllCirs = true;
                    else { lastExplicit = new CirSpec(value!); o.Cirs.Add(lastExplicit); }
                    break;
                case "-x": case "--xsl":
                    if (!Need()) return ExitMissingArgs;
                    if (lastExplicit is not null) lastExplicit.Xsl = value;
                    else o.DefaultXsl ??= value;
                    break;
                case "-D": case "--dump":
                {
                    if (!Need()) return ExitMissingArgs;
                    var text = Instance.DumpCirXsl(value!);
                    if (text is null)
                    {
                        Warn($"No built-in XSLT for CIR type: {value}");
                        return ExitBadArg;
                    }
                    io.Out.Write(text);
                    return 0;
                }
                case "-d": case "--dir": if (!Need()) return ExitMissingArgs; o.Dir = value!; break;
                case "-r": case "--recursive": o.Recursive = true; break;
                case "-S": case "--no-source-ident": o.NoSourceIdent = true; break;
                case "-3": case "--no-repository-ident": o.NoRepositoryIdent = true; break;
                case "-W": case "--set-applic": o.SetApplic = true; break;
                case "-y": case "--update-applic": o.UpdateApplic = true; break;
                case "-Y": case "--applic": if (!Need()) return ExitMissingArgs; o.UpdateApplic = true; o.ApplicText = value; break;
                case "-g": case "--set-orig": o.SetOrig = true; break;
                case "-G": case "--custom-orig": if (!Need()) return ExitMissingArgs; o.CustomOrig = value; break;
                case "-k": case "--skill": if (!Need()) return ExitMissingArgs; o.Skill = value; break;
                case "-C": case "--comment": if (!Need()) return ExitMissingArgs; o.Comment = value; break;
                case "-X": case "--comment-xpath": if (!Need()) return ExitMissingArgs; o.CommentXPath = value!; break;
                case "-M": case "--fix-acronyms": o.FixAcronyms = true; break;
                case "-j": case "--clean-ents": o.CleanEnts = true; break;
                case "-Z": case "--add-required": o.AddRequired = true; break;
                case "-w": case "--whole-objects": o.WholeObjects = true; break;
                case "-0": case "--print-non-applic": o.PrintNonApplic = true; o.WholeObjects = true; break;
                case "-H": case "--list-properties": if (!Need()) return ExitMissingArgs; o.ListProps ??= value; break;
                case "-L": case "--list": o.List = true; break;
                case "-%": case "--read-only": o.ReadOnly = true; break;
                case "-P": case "--pct": if (!Need()) return ExitMissingArgs; o.Pct = value; break;
                case "-p": case "--product": if (!Need()) return ExitMissingArgs; o.Product = value; break;
                case "-1": case "--act": if (!Need()) return ExitMissingArgs; o.Act = value; break;
                case "-2": case "--cct": if (!Need()) return ExitMissingArgs; o.Cct = value; break;
                case "-o": case "--out": if (!Need()) return ExitMissingArgs; o.Out = value; break;
                case "-O": case "--outdir": if (!Need()) return ExitMissingArgs; o.OutDir = value; break;
                case "-5": case "--print": o.Print = true; break;
                case "-N": case "--omit-issue": o.OmitIssue = true; break;
                case "-F": case "--flatten-alts": o.FlattenAlts = true; break;
                case "-4": case "--flatten-alts-refs": o.FlattenAlts = true; o.FlattenAltsRefs = true; break;
                case "-Q": case "--resolve-containers": o.ResolveContainers = true; break;
                case "-@": case "--update-instances": o.UpdateInstances = true; break;
                case "-8": case "--reapply": o.Reapply = true; break;
                case "-7": case "--dry-run": o.DryRun = true; break;
                case "-f": case "--overwrite": o.Overwrite = true; break;
                case "-q": case "--quiet": o.Quiet = true; break;
                case "-v": case "--verbose": o.Verbosity++; break;
                default:
                    if (arg.Length > 1 && arg[0] == '-')
                    {
                        Err($"Unknown or unsupported option: {arg}");
                        return ExitBadArg;
                    }
                    o.Operands.Add(arg);
                    break;
            }
        }

        return Process();
    }

    // ------------------------------------------------------------------ the run

    private XmlDocument _defsDoc = null!;
    private XmlElement _defs = null!;
    private int _napplics;
    private XslCompiledTransform? _defaultXsl;

    private int Process()
    {
        var o = _o;
        _defsDoc = XmlUtils.NewDocument();
        _defs = _defsDoc.CreateElement("applic");
        _defsDoc.AppendChild(_defs);

        var seen = new HashSet<(string, string)>();
        foreach (var a in o.Assigns)
        {
            var d = Instance.ParseDefinition(a);
            if (d is null)
            {
                LongErr($"Malformed applicability definition: \"{a}\". Definitions must be in the form of \"<ident>:<type>=<value>\".");
                return ExitBadApplic;
            }
            Instance.DefineApplicValue(_defs, d.Value.Ident, d.Value.Type, d.Value.Value, false, true);
            seen.Add((d.Value.Ident, d.Value.Type));
        }
        _napplics = seen.Count;

        if (o.ListProps is not null) return ListProperties();

        if (o.Pct is not null && !string.IsNullOrEmpty(o.Product))
        {
            XmlDocument pct;
            try { pct = XmlUtils.ReadDoc(o.Pct); }
            catch (Exception e) when (CliCommon.IsReadError(e))
            {
                Err($"Could not read PCT {o.Pct}");
                return ExitMissingFile;
            }
            if (Instance.LoadApplicFromPct(_defs, pct, o.Product!, false) == 0)
                Warn($"No product matching '{o.Product}' in PCT '{o.Pct}'.");
        }
        else if (o.Pct is not null)
        {
            try { XmlUtils.ReadDoc(o.Pct); }
            catch (Exception e) when (CliCommon.IsReadError(e))
            {
                Err($"Could not read PCT {o.Pct}");
                return ExitMissingFile;
            }
        }

        if (o.DefaultXsl is not null)
        {
            _defaultXsl = LoadXsl(o.DefaultXsl);
            if (_defaultXsl is null)
            {
                Err($"Could not read XSLT {o.DefaultXsl}");
                return ExitMissingFile;
            }
        }

        var inputs = new List<string>();
        if (o.List)
        {
            var lists = o.Operands.Count == 0 ? ["-"] : o.Operands;
            foreach (var l in lists)
            {
                var paths = ReadList(l);
                if (paths is null)
                {
                    Err($"Could not read list file: {l}");
                    return ExitMissingFile;
                }
                inputs.AddRange(paths);
            }
        }
        else
        {
            inputs.AddRange(o.Operands.Count == 0 ? ["-"] : o.Operands);
        }

        if (o.Date is not null && !Instance.IsValidIssueDate(o.Date))
        {
            Err($"Bad issue date: {o.Date}");
            return ExitBadDate;
        }

        // Deliberate fix: a malformed -X expression crashes the oracle (unhandled XPathException, abort);
        // here it is rejected before any object is processed.
        if (o.Comment is not null)
        {
            bool ok;
            try { ok = System.Xml.XPath.XPathExpression.Compile(o.CommentXPath).ReturnType == System.Xml.XPath.XPathResultType.NodeSet; }
            catch (System.Xml.XPath.XPathException) { ok = false; }
            if (!ok)
            {
                Err($"Invalid XPath expression: {o.CommentXPath}");
                return ExitBadArg;
            }
        }

        foreach (var input in inputs)
        {
            int r = ProcessInput(input);
            if (r < 0) return -r;
        }

        return _status;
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
                text = File.ReadAllText(path);
            }
            var list = new List<string>();
            foreach (var line in text.Split('\n'))
            {
                string t = line.Trim();
                if (t.Length > 0) list.Add(t);
            }
            return list;
        }
        catch (Exception e) when (CliCommon.IsReadError(e))
        {
            return null;
        }
    }

    private static XslCompiledTransform? LoadXsl(string path)
    {
        try
        {
            var doc = XmlUtils.ReadDoc(path);
            var xsl = new XslCompiledTransform();
            xsl.Load(doc, XsltSettings.TrustedXslt, new XmlUrlResolver());
            return xsl;
        }
        catch (Exception e) when (CliCommon.IsReadError(e) || e is XsltException)
        {
            return null;
        }
    }

    private XmlDocument? TryRead(string path)
    {
        try { return CliCommon.LoadXml(path, _io); }
        catch (Exception e) when (CliCommon.IsReadError(e)) { return null; }
    }

    private bool IsMissing(string path) => path != "-" && !File.Exists(path);

    /// <summary>Processes one input; a negative value stops the run with that (negated) exit code.</summary>
    private int ProcessInput(string input)
    {
        var o = _o;
        string src = input;
        string outputName = input;
        string? skills = o.Skills, securities = o.Securities;
        var extraCirs = new List<string>();

        if (o.UpdateInstances)
        {
            if (IsMissing(input))
            {
                Err($"Could not read source object: {input}");
                return -ExitMissingFile;
            }
            var inst = TryRead(input);
            if (inst is null)
            {
                Err($"{input} does not contain valid XML.");
                _status = ExitBadXml;
                return 0;
            }
            var sourceIdent = Instance.FindSourceIdent(inst);
            string? source = sourceIdent is null ? null : FindByIdent(sourceIdent, sourceIdent.Name == "sourcePmIdent");
            if (source is null)
            {
                Err($"Could not find source object for instance {input}");
                _status = ExitMissingSource;
                return 0;
            }
            Inf($"Updating instance {input} from source {source}...");

            Instance.LoadApplicFromInst(_defs, inst);
            securities = Instance.LoadSecFromInst(inst) ?? securities;
            skills = Instance.LoadSkillFromInst(inst) ?? skills;
            foreach (var rsi in inst.GetElementsByTagName("repositorySourceDmIdent").Cast<XmlNode>().ToList())
            {
                var cir = FindByIdent(rsi, false);
                if (cir is not null) extraCirs.Add(cir);
            }
            src = source;
        }

        try
        {
            return ProcessObject(src, outputName, securities, skills, extraCirs);
        }
        finally
        {
            Instance.ClearPerDmApplic(_defs);
        }
    }

    private int ProcessObject(string src, string outputName, string? securities, string? skills, List<string> extraCirs)
    {
        var o = _o;

        if (IsMissing(src))
        {
            Err($"Could not read source object: {src}");
            _status = ExitMissingFile;
            return 0;
        }
        var doc = TryRead(src);
        if (doc is null || doc.DocumentElement is null)
        {
            Err($"{src} does not contain valid XML.");
            _status = ExitBadXml;
            return 0;
        }

        if (o.Reapply) Instance.LoadApplicFromInst(_defs, doc);

        if (!string.IsNullOrEmpty(o.Product) && o.Pct is null) LoadProductPerObject(doc);

        ApplyDataTypes(doc);

        if (o.WholeObjects && !Instance.CreateInstance(doc, _defs, o.Skills, o.Securities, o.RemoveDeleted))
        {
            if (o.PrintNonApplic) _io.Out.WriteLine(outputName);
            Inf($"Ignoring non-applicable object: {outputName}");
            return 0;
        }

        if (o.FixAcronyms) Instance.FixAcronymsPre(doc);

        if (!o.NoSourceIdent && (!string.IsNullOrEmpty(o.Extension) || !string.IsNullOrEmpty(o.Code)
                || !string.IsNullOrEmpty(o.Issue) || !string.IsNullOrEmpty(o.Language)))
            Instance.AddSource(doc);

        ResolveCirs(doc, extraCirs);

        FilterApplicability(doc);

        if (securities is not null) RemoveUnder(doc, "securityClassification", securities);
        if (skills is not null) RemoveUnder(doc, "skillLevelCode", skills);
        if (o.RemoveDeleted) XmlUtils.RemoveDeleteElements(doc);

        SetMetadata(doc);

        if (o.Comment is not null) InsertComment(doc, o.Comment, o.CommentXPath);

        if (doc.DocumentElement?.Name == "pm") Instance.RemoveEmptyPmEntries(doc);
        if (o.CleanEnts) Instance.CleanEntities(doc);
        if (o.AddRequired) Instance.Autocomplete(doc);
        if (o.FixAcronyms) Instance.FixAcronymsPost(doc);
        if (o.FlattenAlts) Instance.FlattenAlts(doc, o.FlattenAltsRefs);
        if (o.ResolveContainers)
            Instance.ResolveContainers(doc, _defs, ResolveRef, path => Warn($"Could not resolve container {path}"));

        return Output(doc, src, outputName);
    }

    // ------------------------------------------------------------------ steps

    private readonly Dictionary<string, XmlDocument?> _tables = new(StringComparer.Ordinal);

    private XmlDocument? ReadTable(string path)
    {
        if (!_tables.TryGetValue(path, out var doc)) _tables[path] = doc = TryRead(path);
        return doc;
    }

    /// <summary>
    /// Records the declared data types of the defined properties, from the object's ACT (-1, else
    /// the referenced one) and CCT (-2, else the one the ACT references), so that integer and real
    /// values are compared as numbers (S1000D Chap 7.8 §2.2.1.2; the reference program compares
    /// text only).
    /// </summary>
    private void ApplyDataTypes(XmlDocument doc)
    {
        if (!Instance.HasElementChild(_defs)) return;
        XmlDocument? act = null, cct = null;
        if (_o.Act is not null) act = ReadTable(_o.Act);
        else if (RefIdent(doc, "applicCrossRefTableRef", "actref") is { } r && FindByIdent(r, false) is { } p) act = ReadTable(p);
        if (_o.Cct is not null) cct = ReadTable(_o.Cct);
        else if (act is not null && RefIdent(act, "condCrossRefTableRef", "cctref") is { } r2 && FindByIdent(r2, false) is { } p2) cct = ReadTable(p2);
        Applicability.ApplyDataTypes(_defs, act, cct);
    }

    private void LoadProductPerObject(XmlDocument doc)
    {
        XmlDocument? act = null;
        if (_o.Act is not null)
        {
            act = TryRead(_o.Act);
        }
        else
        {
            var r = RefIdent(doc, "applicCrossRefTableRef", "actref");
            if (r is not null && FindByIdent(r, false) is { } actPath) act = TryRead(actPath);
        }
        if (act is null) return;

        var pr = RefIdent(act, "productCrossRefTableRef", "pctref");
        if (pr is null) return;
        var pctPath = FindByIdent(pr, false);
        if (pctPath is null) return;
        var pct = TryRead(pctPath);
        if (pct is null) return;

        if (Instance.LoadApplicFromPct(_defs, pct, _o.Product!, true) == 0)
            LongWarn($"No product matching '{_o.Product}' in PCT '{pctPath}'.");
    }

    /// <summary>The <c>dmRefIdent</c> (3.0: <c>refdm</c>) inside the first <paramref name="refName"/>.</summary>
    private static XmlElement? RefIdent(XmlDocument doc, string refName, string legacyName)
    {
        foreach (XmlElement e in doc.GetElementsByTagName("*"))
        {
            if (e.Name == refName)
            {
                var dmRef = Instance.FirstDescendant(e, "dmRef");
                var ident = dmRef is null ? null : Instance.FirstDescendant(dmRef, "dmRefIdent");
                if (ident is not null) return ident;
            }
            else if (e.Name == legacyName)
            {
                var refdm = Instance.FirstDescendant(e, "refdm");
                if (refdm is not null) return refdm;
            }
        }
        return null;
    }

    private void FilterApplicability(XmlDocument doc)
    {
        var o = _o;
        XmlNode? group = Instance.FirstDescendant(doc, "referencedApplicGroup", "inlineapplics");
        if (group is null) return;
        var root = doc.DocumentElement!;

        if (Instance.HasElementChild(_defs))
        {
            Instance.StripApplic(_defs, group, doc, o.Tag);

            if (o.Reduce || o.Simplify)
            {
                bool remTrue = !o.Prune;
                Instance.CleanApplicStmts(_defs, group, remTrue);
                if (!Instance.HasElementChild(group))
                {
                    Instance.Remove(group);
                    group = null;
                }
                Instance.CleanApplic(group, root);
                if ((o.Simplify || o.Prune) && group is not null)
                    group = Instance.SimplApplicClean(_defs, group, remTrue, o.CleanDispText);
                if (remTrue && group is not null)
                    group = Instance.RemSupersets(_defs, group, root, !o.Simplify);
            }
        }

        if (o.RemoveDuplicates && group is not null) group = Instance.RemDuplAnnotations(doc, group);
        if (o.CleanAnnotations && group is not null) Instance.RemUnusedAnnotations(doc, group);
    }

    private static void RemoveUnder(XmlDocument doc, string attr, string allowed)
    {
        foreach (var content in Instance.Descendants(doc).Where(e => e.Name == "content").ToList())
        {
            foreach (var e in Instance.Descendants(content).ToList())
            {
                var a = e.GetAttributeNode(attr);
                if (a is not null && !allowed.Contains(a.Value, StringComparison.Ordinal)) Instance.Remove(e);
            }
        }
    }

    private void SetMetadata(XmlDocument doc)
    {
        var o = _o;
        if (o.Extension is not null) Instance.SetExtension(doc, o.Extension);
        if (o.NoExtension) Instance.RemoveExtension(doc);
        if (o.Code is not null)
        {
            if (Instance.SetCode(doc, o.Code, out bool isPm) == false)
                LongErr(isPm ? $"Bad publication module code: {o.Code}." : $"Bad data module code: {o.Code}.");
        }
        if (o.TechName is not null || o.InfoName is not null || o.InfoNameVariant is not null || o.NoInfoName)
            Instance.SetTitles(doc, o.TechName, o.InfoName, o.InfoNameVariant, o.NoInfoName);
        if (o.Language is not null) Instance.SetLanguage(doc, o.Language);

        if ((o.SetApplic || o.UpdateApplic) && _napplics > 0)
        {
            bool combine = o.UpdateApplic && !o.SetApplic;
            if (combine) Instance.SimplWholeApplic(_defs, doc, !o.Prune);
            Instance.SetApplic(doc, _defs, _napplics, o.ApplicText ?? "", combine);
        }

        if (o.Issue is not null && Instance.SetIssue(doc, o.Issue) == false)
        {
            LongErr("Invalid format for issue/in-work number.");
            _status = ExitMissingArgs;
        }
        if (o.Date is not null) Instance.SetIssueDate(doc, o.Date);
        if (o.IssueType is not null) Instance.SetIssueType(doc, o.IssueType);
        if (o.Security is not null) Instance.SetSecurity(doc, o.Security);
        if (o.CustomOrig is not null) Instance.SetOrig(doc, o.CustomOrig);
        else if (o.SetOrig) Instance.SetOrig(doc, null);
        if (o.Skill is not null) Instance.SetSkill(doc, o.Skill);
        if (o.Remarks is not null) Instance.SetRemarks(doc, o.Remarks);
    }

    /// <summary>
    /// <c>-C</c>. Deliberate fix: inserting before the XML declaration crashes the oracle (tool spec §8.5);
    /// here the comment goes right after the declaration instead.
    /// </summary>
    private static void InsertComment(XmlDocument doc, string text, string xpath)
    {
        if (xpath == "/" && doc.FirstChild is XmlDeclaration decl)
        {
            doc.InsertAfter(doc.CreateComment(text), decl);
            return;
        }
        Instance.InsertComment(doc, text, xpath);
    }

    // ------------------------------------------------------------------ CIRs

    private void ResolveCirs(XmlDocument doc, List<string> extraCirs)
    {
        var o = _o;
        var list = new List<(string File, string? Xsl)>();
        foreach (var c in o.Cirs) list.Add((c.File, c.Xsl));
        if (o.FindAllCirs) foreach (var c in FindAllCirs()) list.Add((c, null));
        foreach (var c in extraCirs) list.Add((c, null));

        bool addSource = !o.NoRepositoryIdent && doc.DocumentElement?.Name != "pm";

        foreach (var (file, xslPath) in list)
        {
            if (!File.Exists(file))
            {
                Warn($"Could not find CIR {file}.");
                continue;
            }
            XmlDocument cir;
            try { cir = XmlUtils.ReadDoc(file); }
            catch (Exception e) when (CliCommon.IsReadError(e))
            {
                Err($"{file} is not a valid CIR data module.");
                _status = ExitBadXml;
                continue;
            }

            XslCompiledTransform? xsl = _defaultXsl;
            if (xslPath is not null)
            {
                xsl = LoadXsl(xslPath);
                if (xsl is null)
                {
                    Err($"Could not read XSLT {xslPath}");
                    _status = ExitMissingFile;
                    continue;
                }
            }

            if (!Instance.ResolveCir(doc, _defs, cir, addSource, xsl) && xsl is null
                && _unsupportedCirs.Add(file))
            {
                // The reference program silently does nothing (REVIEW-rules F16).
                string? type = Instance.CirTypeOf(cir);
                Warn(type is null || type == cir.DocumentElement?.Name
                    ? $"{file} has no common information repository: nothing resolved."
                    : $"No built-in XSLT for CIR type {type}: references to {file} are not resolved.");
            }
        }
    }

    private readonly HashSet<string> _unsupportedCirs = new(StringComparer.Ordinal);

    private IEnumerable<string> FindAllCirs()
    {
        var files = ListFiles(_o.Dir).Where(f => Csdb.IsDataModule(Path.GetFileName(f))).ToList();
        var cirs = files.Where(Instance.IsCir).ToList();
        return Csdb.ExtractLatestObjects(cirs);
    }

    // ------------------------------------------------------------------ searching the CSDB

    /// <summary>Every file in <paramref name="dir"/> (recursively with -r), in name order, as dir/name.</summary>
    private List<string> ListFiles(string dir)
    {
        var result = new List<string>();
        void Walk(string d)
        {
            IEnumerable<string> entries;
            try { entries = Directory.EnumerateFileSystemEntries(d).Select(Path.GetFileName).OrderBy(n => n, StringComparer.Ordinal)!; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { return; }
            foreach (var name in entries)
            {
                string path = d + "/" + name;
                if (File.Exists(path)) result.Add(path);
                else if (_o.Recursive && Directory.Exists(path)) Walk(path);
            }
        }
        Walk(dir);
        return result;
    }

    /// <summary>The file name prefix for a data/publication module reference (§3.1).</summary>
    private static string? CodePrefix(XmlNode ident, bool pm)
    {
        if (pm)
        {
            var pc = Instance.FirstDescendant(ident, "pmCode");
            if (pc is not null)
                return "PMC-" + pc.GetAttribute("modelIdentCode") + "-" + pc.GetAttribute("pmIssuer") + "-"
                    + pc.GetAttribute("pmNumber") + "-" + pc.GetAttribute("pmVolume");
            var pmc = Instance.FirstDescendant(ident, "pmc");
            if (pmc is null) return null;
            string P(string n) => Instance.FirstChild(pmc, n)?.InnerText ?? "";
            return "PMC-" + P("modelic") + "-" + P("pmissuer") + "-" + P("pmnumber") + "-" + P("pmvolume");
        }

        var dc = Instance.FirstDescendant(ident, "dmCode");
        if (dc is not null)
        {
            string A(string n) => dc.GetAttribute(n);
            return "DMC-" + A("modelIdentCode") + "-" + A("systemDiffCode") + "-" + A("systemCode") + "-"
                + A("subSystemCode") + A("subSubSystemCode") + "-" + A("assyCode") + "-" + A("disassyCode")
                + A("disassyCodeVariant") + "-" + A("infoCode") + A("infoCodeVariant") + "-" + A("itemLocationCode");
        }
        var avee = Instance.FirstDescendant(ident, "avee");
        if (avee is null) return null;
        string C(string n) => Instance.FirstChild(avee, n)?.InnerText ?? "";
        return "DMC-" + C("modelic") + "-" + C("sdc") + "-" + C("chapnum") + "-" + C("section") + C("subsect") + "-"
            + C("subject") + "-" + C("discode") + C("discodev") + "-" + C("incode") + C("incodev") + "-" + C("itemloc");
    }

    /// <summary>Locates the object an ident refers to in the search directory; null when none.</summary>
    private string? FindByIdent(XmlNode ident, bool pm)
    {
        var prefix = CodePrefix(ident, pm);
        if (prefix is null) return null;
        string? best = null;
        foreach (var f in ListFiles(_o.Dir))
        {
            string name = Path.GetFileName(f);
            if (!name.StartsWith(prefix, StringComparison.Ordinal)) continue;
            if (pm ? !Csdb.IsPublicationModule(name) : !Csdb.IsDataModule(name)) continue;
            if (best is null || string.CompareOrdinal(name, Path.GetFileName(best)) >= 0) best = f;
        }
        return best;
    }

    private (XmlDocument doc, string path)? ResolveRef(XmlNode dmRefIdent)
    {
        var path = FindByIdent(dmRefIdent, false);
        if (path is null) return null;
        var doc = TryRead(path);
        return doc is null ? null : (doc, path);
    }

    // ------------------------------------------------------------------ output

    private int Output(XmlDocument doc, string src, string outputName)
    {
        var o = _o;
        string? target = null;

        if (o.OutDir is not null)
        {
            if (!Directory.Exists(o.OutDir))
            {
                try { Directory.CreateDirectory(o.OutDir); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
                {
                    Err($"Could not create directory {o.OutDir}");
                    return -ExitBadArg;
                }
            }
            target = Instance.AutoName(outputName, doc, o.OutDir, o.OmitIssue);
            if (target is null)
            {
                Err("Cannot automatically name unsupported object types.");
                return -ExitBadXml;
            }
        }
        else if (o.Out is not null)
        {
            target = o.Out;
        }
        else if (o.Overwrite && outputName != "-")
        {
            target = outputName;
        }

        if (target is null)
        {
            if (!o.DryRun)
            {
                CliCommon.WriteXml(_io.Out, doc);
                _io.Out.Write('\n');
            }
            return 0;
        }

        if (File.Exists(target) && !o.Overwrite)
        {
            Warn($"{target} already exists. Use -f to overwrite.");
            return 0;
        }

        if (!o.DryRun)
        {
            try
            {
                XmlUtils.SaveDoc(doc, target);
                if (o.ReadOnly && !OperatingSystem.IsWindows())
                {
                    var mode = File.GetUnixFileMode(target);
                    File.SetUnixFileMode(target, mode & ~(UnixFileMode.UserWrite | UnixFileMode.GroupWrite | UnixFileMode.OtherWrite));
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                Err($"Could not write {target}");
                _status = ExitMissingFile;
                return 0;
            }
        }

        if (o.Print) _io.Out.WriteLine(target);
        return 0;
    }

    // ------------------------------------------------------------------ -H

    private int ListProperties()
    {
        var o = _o;
        var method = o.ListProps switch
        {
            "applic" => Instance.ListPropsMethod.Applic,
            "all" => Instance.ListPropsMethod.All,
            _ => Instance.ListPropsMethod.Standalone,
        };

        var paths = new List<string>();
        var operands = o.Operands.Count == 0 ? ["-"] : o.Operands;
        if (o.List)
        {
            foreach (var l in operands) if (ReadList(l) is { } p) paths.AddRange(p);
        }
        else
        {
            paths.AddRange(operands);
        }

        XmlDocument? FindAct(XmlDocument doc)
        {
            if (o.Act is not null) return TryRead(o.Act);
            var r = RefIdent(doc, "applicCrossRefTableRef", "actref");
            return r is not null && FindByIdent(r, false) is { } p ? TryRead(p) : null;
        }
        XmlDocument? FindCct(XmlDocument act)
        {
            if (o.Cct is not null) return TryRead(o.Cct);
            var r = RefIdent(act, "condCrossRefTableRef", "cctref");
            return r is not null && FindByIdent(r, false) is { } p ? TryRead(p) : null;
        }
        XmlDocument? FindPct(XmlDocument act)
        {
            if (o.Pct is not null) return TryRead(o.Pct);
            var r = RefIdent(act, "productCrossRefTableRef", "pctref");
            return r is not null && FindByIdent(r, false) is { } p ? TryRead(p) : null;
        }

        var report = Instance.BuildPropertiesReport(paths, method, TryRead, FindAct, FindCct, FindPct);
        CliCommon.WriteXml(_io.Out, report);
        _io.Out.Write('\n');
        return 0;
    }
}
