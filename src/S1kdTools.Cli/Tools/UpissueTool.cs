// SPDX-License-Identifier: MIT

using System.Globalization;
using System.Xml;

namespace S1kdTools.Tools;

/// <summary><c>s1kd-upissue</c>: create a new issue of a CSDB object.</summary>
public sealed class UpissueTool : Tool
{
    public override string Name => "upissue";
    public override string Description => "Create a new issue of a CSDB object.";
    public override string VersionLine => "s1kd-upissue (s1kd-tools) 5.0.1";

    private const int ExitNoFile = 1;
    private const int ExitNoOverwrite = 2;
    private const int ExitBadFilename = 3;
    private const int ExitIcnInwork = 5;
    private const int ExitIssueTooLarge = 6;

    private const int Silent = 0, NormalLevel = 1, VerboseLevel = 2;

    private const string Usage = """
        Usage: s1kd-upissue [-045defHilmNQqRrsuvw^] [-1 <type>] [-2 <type>] [-c <reason>] [-I <date>] [-t <urt>] [-z <type>] [<file>...]

        Options:
          -0, --unverified             Set the quality assurance to unverified.
          -1, --first-ver <type>       Set first verification type.
          -2, --second-ver <type>      Set second verification type.
          -4, --remove-marks           Remove change marks (but not RFUs).
          -5, --print                  Print filenames of upissued objects.
          -c, --reason <reason>        Add an RFU to the upissued object.
          -d, --dry-run                Do not create or modify any files.
          -e, --erase                  Remove old issue.
          -f, --overwrite              Overwrite existing upissued object.
          -H, --highlight              Highlight the last RFU.
          -h, -?, --help               Show usage message.
          -I, --date <date>            The issue date to use for the upissued objects.
          -i, --official               Increase issue number instead of inwork.
          -l, --list                   Treat input as list of objects.
          -m, --modify                 Modify metadata without upissuing.
          -N, --omit-issue             Omit issue/inwork numbers from filename.
          -Q, --keep-qa                Keep quality assurance from old issue.
          -q, --quiet                  Quiet mode.
          -R, --keep-unassoc-marks     Only delete change marks associated with an RFU.
          -r, --(keep|remove)-changes  Keep RFUs and change marks from old issue. In -m mode, remove them.
          -s, --(keep|change)-date     Do not change issue date. In -m mode, change issue date.
          -t, --type <urt>             Set the updateReasonType of the last RFU.
          -u, --clean-rfus             Remove unassociated RFUs.
          -w, --lock                   Make old and official issues read-only.
          -z, --issue-type <type>      Set the issue type of the new issue.
          -^, --remove-deleted         Remove "delete"d elements.
              --version                Show version information

        XML parser options:
          --dtdload             Load external DTD.
          --huge                Remove any internal arbitrary parser limits.
          --net                 Allow network access.
          --noent               Resolve entities.
          --parser-errors       Emit errors from parser.
          --parser-warnings     Emit warnings from parser.
          --xinclude            Do XInclude processing.
          --xml-catalog <file>  Use an XML catalog.

        """;

    private static readonly OptionSpec Spec = new OptionSpec()
        .Flag('0', "--unverified").Arg('1', "--first-ver").Arg('2', "--second-ver").Flag('4', "--remove-marks")
        .Flag('5', "--print").Arg('c', "--reason").Flag('d', "--dry-run").Flag('e', "--erase").Flag('f', "--overwrite")
        .Flag('H', "--highlight").Flag('h', "--help").Flag('?').Arg('I', "--date").Flag('i', "--official")
        .Flag('l', "--list").Flag('m', "--modify").Flag('N', "--omit-issue").Flag('Q', "--keep-qa")
        .Flag('q', "--quiet").Flag('R', "--keep-unassoc-marks").Flag('r', "--keep-changes", "--remove-changes")
        .Flag('s', "--keep-date", "--change-date").Arg('t', "--type").Flag('u', "--clean-rfus").Flag('v', "--verbose")
        .Flag('w', "--lock").Arg('z', "--issue-type").Flag('^', "--remove-deleted")
        .Long("--version", false, "--version")
        .Long("parser", false, "--dtdload", "--huge", "--net", "--noent", "--parser-errors", "--parser-warnings", "--xinclude")
        .Long("parser", true, "--xml-catalog");

    /// <summary>An RFU to add: its text and its attributes in the order they were set.</summary>
    private sealed class Reason(string text)
    {
        public string Text { get; } = text;
        public List<(string Name, string Value)> Attributes { get; } = [];

        public void Set(string name, string value)
        {
            int i = Attributes.FindIndex(a => a.Name == name);
            if (i >= 0) Attributes[i] = (name, value);
            else Attributes.Add((name, value));
        }
    }

    private sealed class Options
    {
        public bool Unverified, RemoveMarks, Print, DryRun, Erase, Overwrite, Official, List, Modify, OmitIssue;
        public bool KeepQa, KeepUnassocMarks, KeepChanges, KeepDate, CleanRfus, Lock, RemoveDeleted;
        public int Verbosity = NormalLevel;
        public string? FirstVer, SecondVer, Date, IssueType;
        public readonly List<Reason> Reasons = [];
        public readonly List<string> Operands = [];
    }

    /// <summary>Stops processing with an exit code (the message is already printed).</summary>
    private sealed class Stop(int exit) : Exception
    {
        public int Exit { get; } = exit;
    }

    /// <summary>The element and attribute names of one S1000D vocabulary (4.x, or 3.0 and earlier).</summary>
    private sealed record Vocab(
        bool Is30, string IssueAttr, string InworkAttr, string Qa, string Unverified,
        string FirstVer, string SecondVer, string VerType, string ChangeTypeAttr, string[] ChangeAttrs,
        string[] InlineChangeAttrs, string InlineChange, string[] Anchors, string AnchorSection, string AnchorInSection)
    {
        public static readonly Vocab V4 = new(false, "issueNumber", "inWork", "qualityAssurance", "unverified",
            "firstVerification", "secondVerification", "verificationType", "changeType",
            ["changeType", "changeMark", "reasonForUpdateRefIds"], ["changeMark", "changeType", "reasonForUpdateRefIds"],
            "changeInline", ["qualityAssurance", "systemBreakdownCode", "functionalItemCode", "skillLevel", "reasonForUpdate"],
            "identAndStatusSection", "functionalItemRef");

        public static readonly Vocab V30 = new(true, "issno", "inwork", "qa", "unverif",
            "firstver", "secver", "type", "change",
            ["change", "mark", "rfc", "level"], ["mark", "change", "rfc"],
            "change", ["qa", "sbc", "fic", "skill", "rfu"], "idstatus", "ein");
    }

    protected override int Execute(IReadOnlyList<string> args, ToolIO io)
    {
        var o = new Options();
        foreach (var p in Spec.ParseGetopt(args))
        {
            switch (p.Kind)
            {
                case ParsedKind.Unknown:
                    Error(io, $"Unknown option: {p.Name}");
                    return ExitNoOverwrite;
                case ParsedKind.MissingArgument:
                    Error(io, $"{p.Spelling} requires an argument");
                    return ExitNoOverwrite;
                case ParsedKind.Operand:
                    o.Operands.Add(p.Name);
                    continue;
            }
            switch (p.Name)
            {
                case "-0": o.Unverified = true; break;
                case "-1": o.FirstVer = p.Value; break;
                case "-2": o.SecondVer = p.Value; break;
                case "-4": o.RemoveMarks = true; break;
                case "-5": o.Print = true; break;
                case "-c": o.Reasons.Add(new Reason(p.Value!)); break;
                case "-d": o.DryRun = true; break;
                case "-e": o.Erase = true; break;
                case "-f": o.Overwrite = true; break;
                case "-H": if (o.Reasons.Count > 0) o.Reasons[^1].Set("updateHighlight", "1"); break;
                case "-h":
                case "-?":
                    io.Out.Write(Usage);
                    return 0;
                case "-I": o.Date = p.Value; break;
                case "-i": o.Official = true; break;
                case "-l": o.List = true; break;
                case "-m": o.Modify = true; break;
                case "-N": o.OmitIssue = true; o.Overwrite = true; break;
                case "-Q": o.KeepQa = true; break;
                case "-q": o.Verbosity = Math.Max(Silent, o.Verbosity - 1); break;
                case "-R": o.KeepUnassocMarks = true; break;
                case "-r": o.KeepChanges = true; break;
                case "-s": o.KeepDate = true; break;
                case "-t": if (o.Reasons.Count > 0) o.Reasons[^1].Set("updateReasonType", p.Value!); break;
                case "-u": o.CleanRfus = true; break;
                case "-v": o.Verbosity++; break;
                case "-w": o.Lock = true; break;
                case "-z":
                    o.IssueType = p.Value;
                    if (p.Value is not ("changed" or "rinstate-changed")) o.RemoveMarks = true;
                    break;
                case "-^": o.RemoveDeleted = true; break;
                case "--version": io.Out.WriteLine(VersionLine); return 0;
                case "parser": break;
            }
        }

        try
        {
            if (o.List)
            {
                var lists = o.Operands.Count == 0 ? ["-"] : o.Operands;
                foreach (var l in lists)
                {
                    List<string>? entries;
                    try
                    {
                        using var reader = l == "-" ? io.StdinText() : new StreamReader(l);
                        entries = CliCommon.ReadList(reader);
                    }
                    catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
                    {
                        entries = null;
                    }
                    if (entries is null)
                    {
                        if (o.Verbosity >= NormalLevel) Error(io, $"Could not read list: {l}");
                        continue;
                    }
                    foreach (var e in entries) Upissue(o, io, e, false);
                }
            }
            else if (o.Operands.Count == 0)
            {
                Upissue(o, io, "-", true);
            }
            else
            {
                foreach (var path in o.Operands) Upissue(o, io, path, false);
            }
        }
        catch (Stop s)
        {
            return s.Exit;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The oracle does not catch a failed write (e.g. a target in a directory that does not
            // exist, spec §4.9): it dies with the runtime's unhandled-exception report, exit 134.
            io.Err.WriteLine($"Unhandled exception. {e}");
            return 134;
        }

        return 0;
    }

    private void Fail(ToolIO io, int exit, string message, bool normalOnly, Options o)
    {
        if (!normalOnly || o.Verbosity >= NormalLevel) Error(io, message);
        throw new Stop(exit);
    }

    /// <summary>C <c>atoi</c>: optional whitespace and sign, then leading digits; anything else is 0.</summary>
    private static int Atoi(string s)
    {
        int i = 0;
        while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
        bool neg = false;
        if (i < s.Length && (s[i] == '+' || s[i] == '-')) neg = s[i++] == '-';
        long n = 0;
        while (i < s.Length && s[i] is >= '0' and <= '9' && n < int.MaxValue) n = n * 10 + (s[i++] - '0');
        return (int)(neg ? -n : n);
    }

    private static string Replace(string s, int at, string with)
    {
        var chars = s.ToCharArray();
        for (int k = 0; k < with.Length && at + k < chars.Length; k++) chars[at + k] = with[k];
        return new string(chars);
    }

    private void Upissue(Options o, ToolIO io, string path, bool stdin)
    {
        bool omitIssue = o.OmitIssue || stdin;
        bool overwrite = o.Overwrite || stdin;

        XmlDocument? doc = null;
        if (stdin)
        {
            try
            {
                using var s = io.OpenStdin();
                doc = XmlUtils.ReadStream(s);
            }
            catch (Exception e) when (CliCommon.IsReadError(e))
            {
                doc = null;
            }
        }
        else
        {
            if (!File.Exists(path)) Fail(io, ExitNoFile, $"Could not read file {path}.", true, o);
            try
            {
                doc = XmlUtils.ReadDoc(path);
            }
            catch (Exception e) when (CliCommon.IsReadError(e))
            {
                doc = null;
            }
        }

        var issueEl = doc?.SelectSingleNode("(//issueInfo|//issno)[1]") as XmlElement;
        var v = issueEl?.Name == "issno" ? Vocab.V30 : Vocab.V4;

        int issue, inwork = 0;
        bool hasInwork = true;
        int position = -1; // where the issue number is in the file name, -1 when it has none
        int icnIssueWidth = 3; // the width of an ICN name's issue field

        if (issueEl is not null)
        {
            issue = Atoi(issueEl.GetAttribute(v.IssueAttr));
            var iw = issueEl.GetAttributeNode(v.InworkAttr);
            inwork = iw is null ? 0 : Atoi(iw.Value);
            int u = path.IndexOf('_');
            if (u >= 0) position = u + 1;
        }
        else
        {
            if (omitIssue || o.Modify)
                Fail(io, ExitNoOverwrite, "Cannot use -m, -N or read from stdin when file does not contain issue info metadata.", true, o);

            const string noInfo = "Filename does not contain issue info and -N not specified.";
            string baseName = Path.GetFileName(path);
            // Comments and data dispatch notes have no issue numbering (S1000D Chap 4.6.1, Chap 7.5.1):
            // their code parts are not an issue and an inwork number.
            bool noIssueKind = baseName.StartsWith("COM-", StringComparison.Ordinal) || baseName.StartsWith("DDN-", StringComparison.Ordinal);
            int u = path.IndexOf('_');
            if (noIssueKind)
            {
                Fail(io, ExitBadFilename, noInfo, true, o);
                return;
            }
            else if (u >= 0)
            {
                int i = u + 1;
                if (path.Length - i < 6) Fail(io, ExitBadFilename, noInfo, true, o);
                issue = Atoi(path.Substring(i, 3));
                inwork = Atoi(path.Substring(i + 4, 2));
                position = i;
            }
            else if (baseName.StartsWith("ICN-", StringComparison.Ordinal))
            {
                if (!o.Official) Fail(io, ExitIcnInwork, "ICNs cannot have inwork issues.", true, o);
                int last = path.LastIndexOf('-');
                int second = last > 0 ? path.LastIndexOf('-', last - 1) : -1;
                if (second < 0 || path.Length - (second + 1) < 6) Fail(io, ExitBadFilename, noInfo, true, o);
                position = second + 1;
                // The issue is the field between the last two hyphens: three digits, or two in the
                // pre-4.0 ICN form (…-A-02-1.CGM, S1000D Chap 4.4), whose width is kept.
                icnIssueWidth = last - position is 2 ? 2 : 3;
                issue = Atoi(path.Substring(position, icnIssueWidth));
                hasInwork = false;
            }
            else
            {
                Fail(io, ExitBadFilename, noInfo, true, o);
                return;
            }
        }

        if (o.Modify)
        {
            Modify(o, io, doc!, v, path, overwrite);
            return;
        }

        if (issue >= (icnIssueWidth == 2 ? 99 : 999)) Fail(io, ExitIssueTooLarge, $"{path} is at the max issue number.", true, o);
        if (hasInwork && inwork >= 99) Fail(io, ExitIssueTooLarge, $"{path} is at the max inwork number.", true, o);

        int newIssue = o.Official ? issue + 1 : issue;
        int newInwork = o.Official ? 0 : inwork + 1;
        string issueText = newIssue.ToString(icnIssueWidth == 2 ? "D2" : "D3", CultureInfo.InvariantCulture);
        string inworkText = newInwork.ToString("D2", CultureInfo.InvariantCulture);

        if (issueEl is not null)
        {
            issueEl.SetAttribute(v.IssueAttr, issueText);
            issueEl.SetAttribute(v.InworkAttr, inworkText);
            ApplyUpissueChanges(o, doc!, v, inwork == 0, newIssue);
        }

        string newName = path;
        if (!omitIssue && position >= 0)
        {
            newName = Replace(newName, position, issueText);
            if (hasInwork) newName = Replace(newName, position + 4, inworkText);
        }

        bool isXml = doc is not null;
        if (!o.DryRun)
        {
            if (!omitIssue)
            {
                if (o.Erase && isXml) File.Delete(path);
                else if (o.Lock) MakeReadOnly(path);
            }

            if (File.Exists(newName) && !overwrite)
                Fail(io, ExitNoOverwrite, $"{newName} already exists. Use -f to overwrite.", true, o);

            if (isXml) XmlUtils.SaveDoc(doc!, newName);
            else
            {
                if (Path.GetFullPath(newName) != Path.GetFullPath(path)) File.Copy(path, newName, true);
                if (o.Erase && Path.GetFullPath(newName) != Path.GetFullPath(path)) File.Delete(path);
            }

            if (o.Lock && o.Official) MakeReadOnly(newName);
        }

        if (o.Verbosity >= VerboseLevel) Info(io, $"Upissued {path} to {newName}");
        if (o.Print) io.Out.WriteLine(newName);
    }

    private static void MakeReadOnly(string path)
    {
        var attrs = File.GetAttributes(path);
        File.SetAttributes(path, attrs | FileAttributes.ReadOnly);
    }

    private void Modify(Options o, ToolIO io, XmlDocument doc, Vocab v, string path, bool overwrite)
    {
        if (!v.Is30 && o.CleanRfus) CleanRfus(doc);
        if (o.RemoveDeleted) XmlUtils.RemoveDeleteElements(doc);
        if (o.Unverified) SetUnverified(doc, v);
        AddReasons(o, doc, v);
        SetVerifications(o, doc, v);
        if (o.IssueType is not null) SetIssueType(doc, v, o.IssueType);
        if (o.KeepDate) SetDate(o, doc);
        if (o.KeepChanges) RemoveRfus(o, doc, v);
        else if (o.RemoveMarks) RemoveMarks(doc, v, true);

        if (overwrite)
        {
            // -d does not apply to -m (the oracle overwrites regardless).
            XmlUtils.SaveDoc(doc, path);
        }
        else
        {
            CliCommon.WriteXml(io.Out, doc);
            io.Out.Write('\n');
        }
    }

    private void ApplyUpissueChanges(Options o, XmlDocument doc, Vocab v, bool wasOfficial, int newIssue)
    {
        string oldType = GetIssueType(doc, v);
        if (!v.Is30 && o.CleanRfus) CleanRfus(doc);

        if (wasOfficial)
        {
            if (!o.KeepChanges) RemoveRfus(o, doc, v);
            if (!o.KeepQa) SetUnverified(doc, v);
        }
        else
        {
            if (o.RemoveDeleted) XmlUtils.RemoveDeleteElements(doc);
            if (o.Unverified) SetUnverified(doc, v);
        }

        if (!o.KeepDate) SetDate(o, doc);
        SetVerifications(o, doc, v);
        AddReasons(o, doc, v);

        if (o.IssueType is not null) SetIssueType(doc, v, o.IssueType);
        else if (NextIssueType(oldType, wasOfficial, newIssue) is { } next) SetIssueType(doc, v, next);

        if (o.RemoveMarks) RemoveMarks(doc, v, true);
    }

    /// <summary>
    /// The issue type of the new issue when <c>-z</c> is not given, or null to keep the old one
    /// (S1000D Chap 3.9.5.1): after <c>deleted</c> only a reinstatement is permitted (Table 2), so an
    /// official deleted issue becomes <c>rinstate-status</c>; issue numbers 000 and 001, inwork versions
    /// included, keep <c>new</c>, and from 002 on <c>new</c> is not permitted (Table 3). Otherwise
    /// leaving an official issue gives <c>status</c>.
    /// </summary>
    internal static string? NextIssueType(string oldType, bool wasOfficial, int newIssue)
    {
        if (oldType == "deleted") return wasOfficial ? "rinstate-status" : null;
        if (oldType == "new") return newIssue <= 1 ? null : "status";
        return wasOfficial ? "status" : null;
    }

    private static string GetIssueType(XmlDocument doc, Vocab v) =>
        v.Is30 ? First(doc, "issno")?.GetAttributeNode("type")?.Value ?? "new" /* the 3.0 schema default */ :First(doc, "dmStatus", "pmStatus")?.GetAttribute("issueType") ?? "";

    private static IEnumerable<XmlElement> Elements(XmlDocument doc) =>
        doc.GetElementsByTagName("*").OfType<XmlElement>().ToList();

    private static XmlElement? First(XmlDocument doc, params string[] names) =>
        Elements(doc).FirstOrDefault(e => names.Contains(e.Name));

    private static void SetIssueType(XmlDocument doc, Vocab v, string type)
    {
        if (v.Is30)
        {
            (First(doc, "issno"))?.SetAttribute("type", type);
        }
        else
        {
            First(doc, "dmStatus", "pmStatus")?.SetAttribute("issueType", type);
        }
    }

    private void SetDate(Options o, XmlDocument doc)
    {
        string year, month, day;
        if (o.Date is not null)
        {
            var parts = o.Date.Split('-');
            static string Cut(string[] p, int i, int max) => i < p.Length ? (p[i].Length > max ? p[i][..max] : p[i]) : "";
            year = Cut(parts, 0, 4);
            month = Cut(parts, 1, 2);
            day = Cut(parts, 2, 2);
        }
        else
        {
            var now = DateTime.Now;
            year = now.ToString("yyyy", CultureInfo.InvariantCulture);
            month = now.ToString("MM", CultureInfo.InvariantCulture);
            day = now.ToString("dd", CultureInfo.InvariantCulture);
        }

        if (First(doc, "issueDate", "issdate") is { } date)
        {
            date.SetAttribute("year", year);
            date.SetAttribute("month", month);
            date.SetAttribute("day", day);
        }
    }

    private static void SetUnverified(XmlDocument doc, Vocab v)
    {
        if (First(doc, v.Qa) is not { } qa) return;
        qa.RemoveAll();
        qa.AppendChild(doc.CreateElement(v.Unverified));
    }

    private void SetVerifications(Options o, XmlDocument doc, Vocab v)
    {
        if (o.FirstVer is null && o.SecondVer is null) return;
        if (First(doc, v.Qa) is not { } qa) return;

        Remove(First(doc, v.Unverified));
        if (o.FirstVer is not null && o.SecondVer is null) Remove(First(doc, v.SecondVer));

        if (o.FirstVer is not null)
        {
            Remove(First(doc, v.FirstVer));
            var f = doc.CreateElement(v.FirstVer);
            f.SetAttribute(v.VerType, o.FirstVer);
            qa.AppendChild(f);
        }

        if (o.SecondVer is not null)
        {
            if (First(doc, v.FirstVer) is null)
            {
                var f = doc.CreateElement(v.FirstVer);
                f.SetAttribute(v.VerType, o.SecondVer);
                qa.AppendChild(f);
            }
            foreach (var e in Elements(doc).Where(e => e.Name == v.SecondVer)) Remove(e);
            var s = doc.CreateElement(v.SecondVer);
            s.SetAttribute(v.VerType, o.SecondVer);
            qa.AppendChild(s);
        }
    }

    private static void Remove(XmlNode? node) => node?.ParentNode?.RemoveChild(node);

    private static void AddReasons(Options o, XmlDocument doc, Vocab v)
    {
        if (o.Reasons.Count == 0) return;

        XmlElement? anchor = null;
        foreach (var e in Elements(doc))
        {
            bool isAnchor = v.Anchors.Contains(e.Name)
                || e.Name == v.AnchorInSection && HasAncestor(e, v.AnchorSection);
            if (isAnchor) anchor = e;
        }
        if (anchor is null) return;

        for (var next = NextElementSibling(anchor); next is not null && next.Name is "reasonForUpdate" or "rfu"; next = NextElementSibling(anchor))
            anchor = next;

        XmlNode after = anchor;
        foreach (var r in o.Reasons)
        {
            XmlElement rfu;
            if (v.Is30)
            {
                rfu = doc.CreateElement("rfu");
                rfu.AppendChild(doc.CreateTextNode(r.Text));
            }
            else
            {
                rfu = doc.CreateElement("reasonForUpdate");
                foreach (var (name, value) in r.Attributes) rfu.SetAttribute(name, value);
                var para = doc.CreateElement("simplePara");
                para.AppendChild(doc.CreateTextNode(r.Text));
                rfu.AppendChild(para);
            }
            after.ParentNode!.InsertAfter(rfu, after);
            after = rfu;
        }
    }

    private static XmlElement? NextElementSibling(XmlNode node)
    {
        for (var n = node.NextSibling; n is not null; n = n.NextSibling)
            if (n is XmlElement e) return e;
        return null;
    }

    private static bool HasAncestor(XmlElement e, string name)
    {
        for (var p = e.ParentNode; p is XmlElement pe; p = pe.ParentNode)
            if (pe.Name == name) return true;
        return false;
    }

    private static string[] Tokens(string s) => s.Split(' ', StringSplitOptions.RemoveEmptyEntries);

    private static void CleanRfus(XmlDocument doc)
    {
        var referenced = new HashSet<string>(StringComparer.Ordinal);
        foreach (var e in Elements(doc))
            if (e.GetAttributeNode("reasonForUpdateRefIds") is { } a)
                foreach (var t in Tokens(a.Value)) referenced.Add(t);

        foreach (var rfu in Elements(doc).Where(e => e.Name == "reasonForUpdate"))
            if (!referenced.Contains(rfu.GetAttribute("id"))) Remove(rfu);
    }

    private void RemoveRfus(Options o, XmlDocument doc, Vocab v)
    {
        var rfus = Elements(doc).Where(e => e.Name == "reasonForUpdate").ToList();
        if (rfus.Count > 0)
        {
            if (o.KeepUnassocMarks)
            {
                foreach (var rfu in rfus)
                {
                    string id = rfu.GetAttribute("id");
                    foreach (var e in Elements(doc))
                    {
                        if (e.GetAttributeNode("reasonForUpdateRefIds") is { } a && Tokens(a.Value).Contains(id))
                        {
                            e.RemoveAttribute("changeType");
                            e.RemoveAttribute("changeMark");
                            e.RemoveAttribute("reasonForUpdateRefIds");
                        }
                    }
                    Remove(rfu);
                }
                RemoveMarks(doc, v, false);
                return;
            }
            foreach (var rfu in rfus) Remove(rfu);
            RemoveMarks(doc, v, true);
            return;
        }
        RemoveMarks(doc, v, false);
    }

    /// <summary>Removes change marks: step 1 (change attributes, deleted elements) if asked, then step 2 (unwrap inline changes).</summary>
    private static void RemoveMarks(XmlDocument doc, Vocab v, bool attributes)
    {
        if (attributes)
        {
            foreach (var e in Elements(doc))
            {
                if (!v.ChangeAttrs.Any(e.HasAttribute)) continue;
                if (e.GetAttribute(v.ChangeTypeAttr) == "delete")
                {
                    Remove(e);
                    continue;
                }
                foreach (var a in v.ChangeAttrs) e.RemoveAttribute(a);
            }
        }

        var inline = Elements(doc).Where(e => e.Name == v.InlineChange).Reverse().ToList();
        foreach (var e in inline)
        {
            if (v.InlineChangeAttrs.Any(e.HasAttribute)) continue;
            var parent = e.ParentNode;
            if (parent is null) continue;
            while (e.FirstChild is { } child) parent.InsertBefore(child, e);
            parent.RemoveChild(e);
        }
    }
}
