// SPDX-License-Identifier: MIT

using System.Text;
using System.Xml;

namespace S1kdTools.Tools;

/// <summary><c>s1kd-refs</c>: list, resolve and update references between CSDB objects.</summary>
public sealed class RefsTool : Tool
{
    public override string Name => "refs";
    public override string Description => "List references in CSDB objects.";
    public override string VersionLine => "s1kd-refs (s1kd-tools) 5.2.3";

    private const int ExitUnmatched = 1;
    private const int ExitBadOption = 2;
    private const int ExitBadStdin = 3;
    private const int ExitBadSns = 4;

    private const string Usage = """
        Usage: s1kd-refs [-aBCcDEFfGHIiKLlMmNnoPqRrSsTUuvwXxYZ^h?] [-b <SNS>] [-d <dir>] [-t <fmt>] [-k <pattern>] [-3 <file>] [<object>...]

        Options:
          -a, --all              Print unmatched codes.
          -B, --ipd              List IPD references.
          -b, --ipd-sns <SNS>    The SNS for non-chapterized IPDs.
          -C, --com              List comment references.
          -c, --content          Only show references in content section.
          -D, --dm               List data module references.
          -d, --dir <dir>        Directory to search for matches in.
          -E, --epr              List external pub refs.
          -e, --exec <cmd>       Execute <cmd> for each CSDB object matched.
          -F, --overwrite        Overwrite updated (-U) or tagged (-X) objects.
          -f, --filename         Print the source filename for each reference.
          -G, --icn              List ICN references.
          -H, --hotspot          List hotspot matches in ICNs.
          -I, --update-issue     Update references to the latest matched object (implies -U -i).
          -i, --ignore-issue     Ignore issue info when matching.
          -J, --namespace <ns=URL>   Register a namespace for the hotspot XPath.
          -j, --hotspot-xpath <xpath>  XPath to use for matching hotspots (-H).
          -K, --csn              List CSN references.
          -L, --dml              List DML references.
          -l, --list             Treat input as list of CSDB objects.
          -M, --no-match         Do not attempt to match references to CSDB objects.
          -m, --strict-match     Be more strict when matching filenames of objects.
          -N, --omit-issue       Assume filenames omit issue info.
          -n, --lineno           Print the source filename and line number for each reference.
          -o, --output-valid     Output valid CSDB objects to stdout.
          -P, --pm               List publication module references.
          -q, --quiet            Quiet mode.
          -R, --recursively      List references in matched objects recursively.
          -r, --recursive        Search for matches in directories recursively.
          -S, --smc              List SCORM content package references.
          -s, --include-src      Include the source object as a reference.
          -T, --fragment         List referred fragments in other DMs.
          -t, --format <fmt>     The format to use when printing references.
          -U, --update           Update address items in matched references.
          -u, --unmatched        Show only unmatched references.
          -v, --verbose          Verbose output.
          -w, --where-used       List places where an object is referenced.
          -X, --tag-unmatched    Tag unmatched references.
          -x, --xml              Output XML report.
          -Y, --repository       List repository source DMs.
          -Z, --source           List source DM or PM.
          -3, --externalpubs <file>  Use custom .externalpubs file.
          -^, --remove-deleted   List refs with elements marked as "delete" removed.
              --version          Show version information.
          <object>               CSDB object to list references in.

        """;

    [Flags]
    private enum Kind
    {
        None = 0,
        Dm = 1 << 0,
        Pm = 1 << 1,
        Smc = 1 << 2,
        Icn = 1 << 3,
        Com = 1 << 4,
        Dml = 1 << 5,
        Epr = 1 << 6,
        Src = 1 << 7,
        Rep = 1 << 8,
        Hotspot = 1 << 9,
        Frag = 1 << 10,
        Ipd = 1 << 11,
        Csn = 1 << 12,
        Dispatch = 1 << 13,
        All = (1 << 13) - 1,
    }

    private enum Mode { Plain, FileName, LineNo, WhereUsed, Xml, Custom }

    /// <summary>One printed reference.</summary>
    private sealed record Hit(string Src, XmlNode? Node, string Code, string? Fragment, string? File);

    private sealed class Options
    {
        public Kind Selected;
        public bool All, Content, Overwrite, FileName, LineNo, Update, UpdateIssue, IgnoreIssue, List, NoMatch;
        public bool StrictMatch, OmitIssue, OutputValid, RecursivelyList, RecursiveDir, IncludeSrc;
        public bool UnmatchedOnly, WhereUsed, Tag, Xml, RemoveDeleted;
        public int Verbosity = 1;
        public string Dir = ".";
        public string? Format, Exec, ExternalPubs, IpdSns;
        public string Dcv = "%";
        public string HotspotXPath = "/X3D//*[@DEF=$id]|//*[@id=$id]";
        public readonly List<(string Prefix, string Uri)> Namespaces = [];
        public readonly List<string> Operands = [];
    }

    protected override int Execute(IReadOnlyList<string> args, ToolIO io)
    {
        var o = new Options();

        for (int i = 0; i < args.Count; i++)
        {
            string arg = args[i];

            bool Value(string shown, out string value)
            {
                if (i + 1 < args.Count)
                {
                    value = args[++i];
                    return true;
                }
                Error(io, $"{shown} requires an argument");
                value = "";
                return false;
            }

            switch (arg)
            {
                case "-a": case "--all": o.All = true; break;
                case "-B": case "--ipd": o.Selected |= Kind.Ipd; break;
                case "-b":
                case "--ipd-sns":
                    if (!Value("-b", out var sns)) return ExitBadOption;
                    if (!ValidSns(sns))
                    {
                        Error(io, $"Invalid non-chapterized IPD SNS: {sns}");
                        return ExitBadSns;
                    }
                    o.IpdSns = sns;
                    break;
                case "-C": case "--com": o.Selected |= Kind.Com; break;
                case "-c": case "--content": o.Content = true; break;
                case "-D": case "--dm": o.Selected |= Kind.Dm; break;
                case "-d":
                case "--dir":
                    if (!Value("-d", out o.Dir)) return ExitBadOption;
                    break;
                case "-E": case "--epr": o.Selected |= Kind.Epr; break;
                case "-e":
                case "--exec":
                    if (!Value(arg, out var exec)) return ExitBadOption;
                    o.Exec = exec;
                    break;
                case "-F": case "--overwrite": o.Overwrite = true; break;
                case "-f": case "--filename": o.FileName = true; break;
                case "-G": case "--icn": o.Selected |= Kind.Icn; break;
                case "-H": case "--hotspot": o.Selected |= Kind.Hotspot; break;
                case "-h":
                case "-?":
                case "--help":
                    io.Out.Write(Usage);
                    return 0;
                case "-I":
                case "--update-issue":
                    o.UpdateIssue = o.Update = o.IgnoreIssue = true;
                    break;
                case "-i": case "--ignore-issue": o.IgnoreIssue = true; break;
                case "-J":
                case "--namespace":
                    if (!Value(arg, out var ns)) return ExitBadOption;
                    int eq = ns.IndexOf('=');
                    o.Namespaces.Add(eq < 0 ? (ns, "") : (ns[..eq], ns[(eq + 1)..]));
                    break;
                case "-j":
                case "--hotspot-xpath":
                    if (!Value(arg, out o.HotspotXPath)) return ExitBadOption;
                    break;
                case "-K": case "--csn": o.Selected |= Kind.Csn; break;
                case "-k":
                case "--ipd-dcv":
                    if (!Value("-k", out o.Dcv)) return ExitBadOption;
                    break;
                case "-L": case "--dml": o.Selected |= Kind.Dml; break;
                case "-l": case "--list": o.List = true; break;
                case "-M": case "--no-match": o.NoMatch = o.All = true; break;
                case "-m": case "--strict-match": o.StrictMatch = true; break;
                case "-N": case "--omit-issue": o.OmitIssue = true; break;
                case "-n": case "--lineno": o.LineNo = o.FileName = true; break;
                case "-o": case "--output-valid": o.OutputValid = true; break;
                case "-P": case "--pm": o.Selected |= Kind.Pm; break;
                case "-q": case "--quiet": o.Verbosity--; break;
                case "-R": case "--recursively": o.RecursivelyList = true; break;
                case "-r": case "--recursive": o.RecursiveDir = true; break;
                case "-S": case "--smc": o.Selected |= Kind.Smc; break;
                case "-s": case "--include-src": o.IncludeSrc = true; break;
                case "-T": case "--fragment": o.Selected |= Kind.Frag; break;
                case "-t":
                case "--format":
                    if (!Value("-t", out var fmt)) return ExitBadOption;
                    o.Format = fmt;
                    break;
                case "-U": case "--update": o.Update = true; break;
                case "-u": case "--unmatched": o.UnmatchedOnly = true; break;
                case "-v": case "--verbose": o.Verbosity++; break;
                case "-w": case "--where-used": o.WhereUsed = true; break;
                case "-X": case "--tag-unmatched": o.Tag = true; break;
                case "-x": case "--xml": o.Xml = true; break;
                case "-Y": case "--repository": o.Selected |= Kind.Rep; break;
                case "-Z": case "--source": o.Selected |= Kind.Src; break;
                case "-3":
                case "--externalpubs":
                    if (!Value(arg, out var pubs)) return ExitBadOption;
                    o.ExternalPubs = pubs;
                    break;
                case "-^": case "--remove-deleted": o.RemoveDeleted = true; break;
                case "--version":
                    io.Out.WriteLine(VersionLine);
                    return 0;
                default:
                    if (arg.Length > 1 && arg[0] == '-')
                    {
                        Error(io, $"Unknown option: {arg}");
                        return ExitBadOption;
                    }
                    o.Operands.Add(arg);
                    break;
            }
        }

        if (o.Selected == Kind.None) o.Selected = Kind.All;
        o.Selected |= Kind.Dispatch;

        return new Runner(this, o, io).Run();
    }

    /// <summary>The <c>-b</c> syntax: <c>-</c>, or SYS(1–3)-S S-ASSY(1–4) in upper case and digits.</summary>
    private static bool ValidSns(string s)
    {
        if (s == "-") return true;
        int i = 0;
        int n = 0;
        while (i < s.Length && IsSnsChar(s[i]) && n < 3) { i++; n++; }
        if (n == 0 || i >= s.Length || s[i] != '-') return false;
        i++;
        if (i + 2 > s.Length) return false;
        i += 2;
        if (i >= s.Length || s[i] != '-') return false;
        i++;
        n = 0;
        while (i < s.Length && IsSnsChar(s[i]) && n < 4) { i++; n++; }
        return n > 0;
    }

    private static bool IsSnsChar(char c) => c is >= '0' and <= '9' or >= 'A' and <= 'Z';

    private sealed class Runner(RefsTool tool, Options o, ToolIO io)
    {
        private readonly HashSet<string> _listed = new(StringComparer.Ordinal);
        private readonly HashSet<string> _searched = new(StringComparer.Ordinal);
        private List<(string Path, string Name)>? _dirEntries;
        private XmlDocument? _externalPubs;
        private bool _externalPubsLoaded;
        private bool _inWhereUsed;

        private Mode PrintMode =>
            o.Format is not null ? Mode.Custom :
            o.Xml ? Mode.Xml :
            o.WhereUsed ? Mode.WhereUsed :
            o.LineNo ? Mode.LineNo :
            o.FileName ? Mode.FileName : Mode.Plain;

        public int Run()
        {
            if (o.Xml) io.Out.Write("<?xml version=\"1.0\"?>\n<results>");

            int unmatched = 0;
            bool stdinError = false;

            void One(string path)
            {
                if (stdinError) return;
                int n = o.WhereUsed ? WhereUsed(path) : ListRefs(path, out stdinError);
                unmatched += n;
            }

            if (o.List)
            {
                if (o.Operands.Count == 0)
                {
                    foreach (var p in CliCommon.ReadListFile("-", io) ?? []) One(p);
                }
                else
                {
                    foreach (var listFile in o.Operands)
                    {
                        var paths = CliCommon.ReadListFile(listFile, io);
                        if (paths is null)
                        {
                            tool.Error(io, $"Could not read list: {listFile}");
                            continue;
                        }
                        foreach (var p in paths) One(p);
                    }
                }
            }
            else if (o.Operands.Count == 0)
            {
                One("-");
            }
            else
            {
                foreach (var p in o.Operands) One(p);
            }

            if (stdinError)
            {
                tool.Error(io, "stdin does not contain valid XML.");
                return ExitBadStdin;
            }

            if (o.Xml) io.Out.Write("</results>\n");
            return unmatched > 0 ? ExitUnmatched : 0;
        }

        // ---- reading ------------------------------------------------------------------

        /// <summary>Source line numbers of the documents read, for <c>-n</c>, <c>%line%</c> and <c>-x</c>.</summary>
        private readonly Dictionary<XmlDocument, LineInfo> _lines = new(ReferenceEqualityComparer.Instance);

        private bool NeedLines => PrintMode is Mode.LineNo or Mode.Xml || PrintMode == Mode.Custom && o.Format!.Contains("%line%");

        private XmlDocument? Load(string path)
        {
            try
            {
                if (path == "-")
                {
                    using var stdin = io.OpenStdin();
                    var buffer = new MemoryStream();
                    stdin.CopyTo(buffer);
                    buffer.Position = 0;
                    var fromStdin = XmlUtils.ReadStream(buffer);
                    buffer.Position = 0;
                    using var reader = new StreamReader(buffer);
                    if (NeedLines) _lines[fromStdin] = LineInfo.Build(fromStdin, reader.ReadToEnd());
                    return fromStdin;
                }
                var doc = XmlUtils.ReadDoc(path);
                if (NeedLines) _lines[doc] = LineInfo.BuildFromFile(doc, path);
                return doc;
            }
            catch (Exception e) when (CliCommon.IsReadError(e))
            {
                return null;
            }
        }

        // ---- listing ------------------------------------------------------------------

        private int ListRefs(string path, out bool stdinError)
        {
            stdinError = false;
            if (o.RecursivelyList && !_listed.Add(path)) return 0;

            if (o.IncludeSrc) PrintFound(new Hit(path, null, path, null, path));

            var doc = Load(path);
            if (doc is null)
            {
                if (path == "-" && !o.List) stdinError = true;
                return 0;
            }

            XmlDocument? pristine = o.OutputValid ? (XmlDocument)doc.CloneNode(true) : null;
            if (o.RemoveDeleted) XmlUtils.RemoveDeleteElements(doc);

            int unmatched = ListDocument(doc, path, null);

            if (o.OutputValid && unmatched == 0 && pristine is not null) WriteStdout(pristine);

            if (o.Update || o.Tag)
            {
                if (o.Overwrite && path != "-") XmlUtils.SaveDoc(doc, path);
                else WriteStdout(doc);
            }

            if (o.Verbosity >= 2 && !_inWhereUsed)
            {
                if (unmatched > 0) io.Err.WriteLine($"{tool.Prefix}: FAILURE: Unmatched references in {path}");
                else io.Err.WriteLine($"{tool.Prefix}: SUCCESS: No unmatched references in {path}");
            }

            return unmatched;
        }

        private void WriteStdout(XmlDocument doc)
        {
            CliCommon.WriteXml(io.Out, doc);
            io.Out.Write('\n');
        }

        /// <summary>Lists (or, with a target code, checks) the references of a parsed document.</summary>
        private int ListDocument(XmlDocument doc, string src, string? target)
        {
            XmlNode? context = doc.DocumentElement;
            if (o.Content)
                context = doc.SelectSingleNode("(//content|//dmlContent|//dml|//ddnContent|//delivlst)[1]");
            if (context is null) return 0;

            var nodes = new List<XmlNode>();
            Collect(context, nodes);

            Kind kinds = target is null
                ? o.Selected
                : Kind.Com | Kind.Dm | Kind.Dml | Kind.Pm | Kind.Smc | Kind.Icn | Kind.Src | Kind.Rep | Kind.Ipd | Kind.Epr;

            int unmatched = 0;
            foreach (var node in nodes)
                unmatched += HandleNode(node, src, kinds, target);
            return unmatched;
        }

        private static void Collect(XmlNode parent, List<XmlNode> acc)
        {
            for (var child = parent.FirstChild; child is not null; child = child.NextSibling)
            {
                if (child is not XmlElement e) continue;
                if (KindOfElement(e) != Kind.None) acc.Add(e);
                foreach (XmlAttribute a in e.Attributes)
                    if (KindOfAttribute(a) != Kind.None) acc.Add(a);
                Collect(e, acc);
            }
        }

        private static Kind KindOfElement(XmlElement e) => e.Name switch
        {
            "dmRef" or "refdm" or "addresdm" => Kind.Dm,
            "pmRef" or "refpm" => Kind.Pm,
            "scormContentPackageRef" => Kind.Smc,
            "infoEntityRef" => Kind.Icn,
            "commentRef" => Kind.Com,
            "dmlRef" => Kind.Dml,
            "externalPubRef" or "reftp" => Kind.Epr,
            "dispatchFileName" or "ddnfilen" => Kind.Dispatch,
            "sourceDmIdent" or "sourcePmIdent" => Kind.Src,
            "repositorySourceDmIdent" => Kind.Rep,
            "catalogSeqNumberRef" or "csnref" => Kind.Ipd,
            "graphic" when e.SelectSingleNode("hotspot") is not null => Kind.Hotspot,
            _ => Kind.None,
        };

        private static Kind KindOfAttribute(XmlAttribute a)
        {
            string owner = a.OwnerElement?.Name ?? "";
            return a.Name switch
            {
                "infoEntityIdent" or "boardno" => Kind.Icn,
                "referredFragment" when owner == "dmRef" => Kind.Frag,
                "target" when owner == "refdm" => Kind.Frag,
                "item" or "catalogSeqNumberValue" when owner == "catalogSeqNumberRef" => Kind.Csn,
                "refcsn" => Kind.Csn,
                _ => Kind.None,
            };
        }

        private int HandleNode(XmlNode node, string src, Kind kinds, string? target)
        {
            Kind kind = node is XmlElement e ? KindOfElement(e) : KindOfAttribute((XmlAttribute)node);
            if ((kinds & kind) == 0) return 0;

            switch (kind)
            {
                case Kind.Hotspot:
                    return HandleHotspots((XmlElement)node, src);
                case Kind.Frag:
                    return 0;
                case Kind.Csn:
                {
                    var attr = (XmlAttribute)node;
                    var owner = attr.OwnerElement!;
                    string code = IpdCode(owner);
                    string frag = "Item " + owner.GetAttribute("item") + owner.GetAttribute("itemVariant");
                    return HandleRef(src, node, owner, code, frag, kind, target);
                }
            }

            string? refCode = CodeOf(node, kind);
            if (refCode is null) return 0;
            var element = node as XmlElement ?? ((XmlAttribute)node).OwnerElement!;
            return HandleRef(src, node, element, refCode, null, kind, target);
        }

        private string? CodeOf(XmlNode node, Kind kind)
        {
            switch (kind)
            {
                case Kind.Dm:
                {
                    var e = (XmlElement)node;
                    return DmCode(Child(e, "dmRefIdent") ?? e);
                }
                case Kind.Pm:
                {
                    var e = (XmlElement)node;
                    return PmCode(Child(e, "pmRefIdent") ?? e);
                }
                case Kind.Smc:
                {
                    var e = (XmlElement)node;
                    return SmcCode(Child(e, "scormContentPackageRefIdent") ?? e);
                }
                case Kind.Com:
                {
                    var e = (XmlElement)node;
                    return ComCode(Child(e, "commentRefIdent") ?? e);
                }
                case Kind.Dml:
                {
                    var e = (XmlElement)node;
                    return DmlCode(Child(e, "dmlRefIdent") ?? e);
                }
                case Kind.Icn:
                    if (node is XmlElement icnRef) return icnRef.GetAttribute("infoEntityRefIdent");
                    return IcnAttributeCode(IcnFileName((XmlAttribute)node));
                case Kind.Epr:
                {
                    var e = (XmlElement)node;
                    var code = e.SelectSingleNode("externalPubRefIdent/externalPubCode|externalPubRefIdent/externalPubTitle|pubcode");
                    return code is not null ? code.InnerText : e.InnerText;
                }
                case Kind.Dispatch:
                    return node.InnerText;
                case Kind.Src:
                    return node.Name == "sourcePmIdent" ? PmCode((XmlElement)node) : DmCode((XmlElement)node);
                case Kind.Rep:
                    return DmCode((XmlElement)node);
                case Kind.Ipd:
                    return IpdCode((XmlElement)node);
                default:
                    return null;
            }
        }

        /// <summary>
        /// The ICN an attribute names: the base name of the system identifier of the entity it names
        /// when the document declares one (the entity is the ICN, so its file is the one declared,
        /// e.g. the CGM and not a PNG of the same code), else the attribute value.
        /// </summary>
        private static string IcnFileName(XmlAttribute? attribute)
        {
            if (attribute is null) return "";
            if (attribute.OwnerDocument?.DocumentType?.Entities.GetNamedItem(attribute.Value) is XmlEntity { SystemId: { Length: > 0 } system })
            {
                string name = system.Replace('\\', '/');
                int slash = name.LastIndexOf('/');
                return slash >= 0 ? name[(slash + 1)..] : name;
            }
            return attribute.Value;
        }

        private string IcnAttributeCode(string value)
        {
            if (!o.IgnoreIssue) return value;
            int cut = value.LastIndexOf('-') - 3;
            return cut >= 0 ? value[..cut] : value;
        }

        private int HandleRef(string src, XmlNode node, XmlElement element, string code, string? frag, Kind kind, string? target)
        {
            if (target is not null)
            {
                if (!Agrees(code, target)) return 0;
                code = target;
            }

            string? file = o.NoMatch ? null : Resolve(code);

            if (file is not null)
            {
                if (o.Update && target is null)
                {
                    UpdateRef(element, kind, file);
                }
                else if (!o.Tag || target is not null)
                {
                    if (!o.UnmatchedOnly) PrintFound(new Hit(src, node, code, frag, file));
                    if (o.RecursivelyList)
                    {
                        if (target is not null) WhereUsed(src);
                        else if (kind != Kind.Icn) ListRefs(file, out _);
                    }
                }
                return 0;
            }

            if (o.Tag && target is null)
            {
                // Attribute references (ICN idents) are not tagged; a CSN item tags its owner.
                if (node is XmlElement || kind == Kind.Csn)
                    element.PrependChild(element.OwnerDocument.CreateProcessingInstruction("unmatched", ""));
            }
            else if (o.All)
            {
                PrintFound(new Hit(src, node, code, frag, null));
            }
            else if (o.Verbosity >= 1)
            {
                PrintMissing(new Hit(src, node, code, frag, null));
            }

            if (o.Update && kind == Kind.Epr && target is null) UpdateExternalPub(element, code);
            return 1;
        }

        /// <summary>Whether a reference's code agrees with the target code over the reference code's length.</summary>
        private static bool Agrees(string refCode, string target)
        {
            if (target.Length < refCode.Length) return false;
            for (int i = 0; i < refCode.Length; i++)
            {
                char t = target[i];
                char r = refCode[i];
                if (t == '?') continue;
                if (char.ToLowerInvariant(t) != char.ToLowerInvariant(r)) return false;
            }
            return true;
        }

        // ---- hotspots -----------------------------------------------------------------

        private int HandleHotspots(XmlElement graphic, string src)
        {
            var apsids = graphic.SelectNodes(".//hotspot/@applicationStructureIdent|.//hotspot/@apsid");
            if (apsids is null || apsids.Count == 0) return 0;

            string icn = IcnAttributeCode(IcnFileName((graphic.GetAttributeNode("infoEntityIdent") ?? graphic.GetAttributeNode("boardno"))!));

            string? icnFile = o.NoMatch ? null : Resolve(icn);
            XmlDocument? icnDoc = null;
            if (icnFile is not null)
            {
                icnDoc = Load(icnFile);
                if (icnDoc is not null && o.RemoveDeleted) XmlUtils.RemoveDeleteElements(icnDoc);
            }

            int unmatched = 0;
            foreach (XmlAttribute apsid in apsids)
            {
                var hotspot = apsid.OwnerElement!;
                bool matched = false;
                if (icnDoc is not null)
                {
                    var ctx = new XPathVariables().Set("id", apsid.Value);
                    foreach (var (prefix, uri) in o.Namespaces) ctx.AddNamespace(prefix, uri);
                    var found = ctx.Select(icnDoc, o.HotspotXPath);
                    matched = found is not null && found.Count > 0;
                }

                if (matched)
                {
                    if (!o.UnmatchedOnly && !o.Tag && !o.Update)
                        PrintFound(new Hit(src, apsid, icn, apsid.Value, icnFile));
                    continue;
                }

                unmatched++;
                if (o.Tag)
                    hotspot.PrependChild(hotspot.OwnerDocument.CreateProcessingInstruction("unmatched", ""));
                else if (o.All)
                    PrintFound(new Hit(src, apsid, icn, apsid.Value, icnDoc is not null ? icnFile : null));
                else if (o.Verbosity >= 1)
                    PrintMissing(new Hit(src, apsid, icn, apsid.Value, null));
            }
            return unmatched;
        }

        // ---- matching -----------------------------------------------------------------

        private List<(string Path, string Name)> DirEntries()
        {
            if (_dirEntries is not null) return _dirEntries;
            _dirEntries = [];
            if (Directory.Exists(o.Dir)) Scan(o.Dir, o.Dir, _dirEntries);
            return _dirEntries;
        }

        private void Scan(string fsDir, string shown, List<(string, string)> acc)
        {
            IEnumerable<string> entries;
            try
            {
                entries = Directory.EnumerateFileSystemEntries(fsDir).ToList();
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                return;
            }

            foreach (var entry in entries)
            {
                string name = Path.GetFileName(entry);
                string path = shown == "." ? name : shown.EndsWith('/') ? shown + name : shown + "/" + name;
                if (Directory.Exists(entry))
                {
                    if (o.RecursiveDir) Scan(entry, path, acc);
                    continue;
                }
                acc.Add((path, name));
            }
        }

        private string? Resolve(string code)
        {
            string? best = null, bestName = null;
            foreach (var (path, name) in DirEntries())
            {
                if (!Csdb.StrMatch(code, name)) continue;
                if (bestName is null || string.Compare(name, bestName, StringComparison.OrdinalIgnoreCase) > 0)
                {
                    best = path;
                    bestName = name;
                }
            }

            // Strict: the name minus extension is the code, or (an ICN named by its entity's file) the name is.
            if (best is not null && o.StrictMatch && bestName!.LastIndexOf('.') != code.Length
                && !bestName.Equals(code, StringComparison.OrdinalIgnoreCase)) return null;
            return best;
        }

        // ---- codes --------------------------------------------------------------------

        private static XmlElement? Child(XmlNode parent, string name)
        {
            for (var c = parent.FirstChild; c is not null; c = c.NextSibling)
                if (c is XmlElement e && e.Name == name) return e;
            return null;
        }

        private static XmlElement? FirstChild(XmlNode parent, params string[] names)
        {
            for (var c = parent.FirstChild; c is not null; c = c.NextSibling)
                if (c is XmlElement e && Array.IndexOf(names, e.Name) >= 0) return e;
            return null;
        }

        private static string Attr(XmlElement? e, string name) => e?.GetAttribute(name) ?? "";

        private static string ChildText(XmlElement? e, string name) => e is null ? "" : Child(e, name)?.InnerText ?? "";

        /// <summary>A value of a 4.x attribute or, for 3.0 markup, a child element.</summary>
        private static string Part(XmlElement? code, bool attrs, string attr, string element) =>
            attrs ? Attr(code, attr) : ChildText(code, element);

        private string DmCode(XmlElement ident)
        {
            var sb = new StringBuilder();
            var ext = FirstChild(ident, "identExtension", "dmcextension");
            if (ext is not null)
            {
                bool a = ext.Name == "identExtension";
                sb.Append("DME-").Append(Part(ext, a, "extensionProducer", "dmeproducer")).Append('-')
                  .Append(Part(ext, a, "extensionCode", "dmecode")).Append('-');
            }
            else
            {
                sb.Append("DMC-");
            }

            var code = Child(ident, "dmCode");
            if (code is null)
            {
                var dmc = Child(ident, "dmc");
                code = dmc is not null ? Child(dmc, "avee") : Child(ident, "avee");
            }

            if (code is not null)
            {
                bool a = code.Name == "dmCode";
                string mic = Part(code, a, "modelIdentCode", "modelic");
                bool hasMic = a ? code.HasAttribute("modelIdentCode") : Child(code, "modelic") is not null;
                if (hasMic)
                {
                    sb.Append(mic).Append('-')
                      .Append(Part(code, a, "systemDiffCode", "sdc")).Append('-')
                      .Append(Part(code, a, "systemCode", "chapnum")).Append('-')
                      .Append(Part(code, a, "subSystemCode", "section"))
                      .Append(Part(code, a, "subSubSystemCode", "subsect")).Append('-')
                      .Append(Part(code, a, "assyCode", "subject")).Append('-')
                      .Append(Part(code, a, "disassyCode", "discode"))
                      .Append(Part(code, a, "disassyCodeVariant", "discodev")).Append('-')
                      .Append(Part(code, a, "infoCode", "incode"))
                      .Append(Part(code, a, "infoCodeVariant", "incodev")).Append('-')
                      .Append(Part(code, a, "itemLocationCode", "itemloc"));
                    if (a) sb.Append(IdentCodes.LearnSuffix(code));
                }
            }

            AppendIssueAndLanguage(sb, ident, "00");
            return sb.ToString();
        }

        private void AppendIssueAndLanguage(StringBuilder sb, XmlElement ident, string? defaultInWork, bool requireAll = false)
        {
            var issue = FirstChild(ident, "issueInfo", "issno");
            var lang = Child(ident, "language");

            if (requireAll)
            {
                if (issue is not null && !(HasEither(issue, "issueNumber", "issno") && HasEither(issue, "inWork", "inwork"))) issue = null;
                if (lang is not null && !(HasEither(lang, "languageIsoCode", "language") && HasEither(lang, "countryIsoCode", "country"))) lang = null;
            }

            if (!o.OmitIssue)
            {
                if (issue is not null && !o.IgnoreIssue)
                {
                    string number = Either(issue, "issueNumber", "issno") ?? "";
                    string inWork = Either(issue, "inWork", "inwork") ?? defaultInWork ?? "";
                    sb.Append('_').Append(number).Append('-').Append(inWork);
                }
                else if (lang is not null)
                {
                    sb.Append("_???-??");
                }
            }

            if (lang is not null)
            {
                sb.Append('_').Append((Either(lang, "languageIsoCode", "language") ?? "").ToUpperInvariant())
                  .Append('-').Append(Either(lang, "countryIsoCode", "country") ?? "");
            }
        }

        private static string? Either(XmlElement e, string a, string b) =>
            e.HasAttribute(a) ? e.GetAttribute(a) : e.HasAttribute(b) ? e.GetAttribute(b) : null;

        private static bool HasEither(XmlElement e, string a, string b) => e.HasAttribute(a) || e.HasAttribute(b);

        private string PmCode(XmlElement ident)
        {
            var sb = new StringBuilder();
            var ext = Child(ident, "identExtension");
            if (ext is not null)
                sb.Append("PME-").Append(ext.GetAttribute("extensionProducer")).Append('-').Append(ext.GetAttribute("extensionCode")).Append('-');
            else
                sb.Append("PMC-");

            var code = FirstChild(ident, "pmCode", "pmc");
            bool a = code is null || code.Name == "pmCode";
            sb.Append(Part(code, a, "modelIdentCode", "modelic")).Append('-')
              .Append(Part(code, a, "pmIssuer", "pmissuer")).Append('-')
              .Append(Part(code, a, "pmNumber", "pmnumber")).Append('-')
              .Append(Part(code, a, "pmVolume", "pmvolume"));

            AppendIssueAndLanguage(sb, ident, null);
            return sb.ToString();
        }

        private string SmcCode(XmlElement ident)
        {
            var sb = new StringBuilder();
            var ext = Child(ident, "identExtension");
            if (ext is not null)
            {
                sb.Append("SME-");
                if (ext.HasAttribute("extensionProducer") && ext.HasAttribute("extensionCode"))
                    sb.Append(ext.GetAttribute("extensionProducer")).Append('-').Append(ext.GetAttribute("extensionCode")).Append('-');
            }
            else
            {
                sb.Append("SMC-");
            }

            var code = Child(ident, "scormContentPackageCode");
            if (code is not null && code.HasAttribute("modelIdentCode") && code.HasAttribute("scormContentPackageIssuer")
                && code.HasAttribute("scormContentPackageNumber") && code.HasAttribute("scormContentPackageVolume"))
            {
                sb.Append(code.GetAttribute("modelIdentCode")).Append('-')
                  .Append(code.GetAttribute("scormContentPackageIssuer")).Append('-')
                  .Append(code.GetAttribute("scormContentPackageNumber")).Append('-')
                  .Append(code.GetAttribute("scormContentPackageVolume"));
            }

            AppendIssueAndLanguage(sb, ident, null, requireAll: true);
            return sb.ToString();
        }

        private static string ComCode(XmlElement ident)
        {
            var code = Child(ident, "commentCode");
            var sb = new StringBuilder("COM-");
            sb.Append(Attr(code, "modelIdentCode")).Append('-')
              .Append(Attr(code, "senderIdent")).Append('-')
              .Append(Attr(code, "yearOfDataIssue")).Append('-')
              .Append(Attr(code, "seqNumber")).Append('-')
              .Append(Attr(code, "commentType"));
            var lang = Child(ident, "language");
            if (lang is not null)
                sb.Append('_').Append(lang.GetAttribute("languageIsoCode").ToUpperInvariant()).Append('-').Append(lang.GetAttribute("countryIsoCode"));
            return sb.ToString();
        }

        private static string DmlCode(XmlElement ident)
        {
            var code = Child(ident, "dmlCode");
            var sb = new StringBuilder("DML-");
            sb.Append(Attr(code, "modelIdentCode")).Append('-')
              .Append(Attr(code, "senderIdent")).Append('-')
              .Append(Attr(code, "dmlType").ToUpperInvariant()).Append('-')
              .Append(Attr(code, "yearOfDataIssue")).Append('-')
              .Append(Attr(code, "seqNumber"));
            var issue = Child(ident, "issueInfo");
            if (issue is not null)
                sb.Append('_').Append(issue.GetAttribute("issueNumber")).Append('-').Append(issue.GetAttribute("inWork"));
            return sb.ToString();
        }

        // ---- IPD / CSN ----------------------------------------------------------------

        private sealed class Csn
        {
            public string? Mic, Sdc, Sys, Sub, SubSub, Assy, Fig, FigVar, Ilc;
        }

        private static string? Opt(XmlElement e, string name) => e.HasAttribute(name) ? e.GetAttribute(name) : null;

        private string IpdCode(XmlElement csnRef)
        {
            var c = new Csn();
            string? value = Opt(csnRef, "catalogSeqNumberValue") ?? Opt(csnRef, "refcsn");
            bool usesValue = value is not null;

            if (usesValue)
            {
                ParseCsnValue(value!, c);
            }
            else
            {
                c.Mic = Opt(csnRef, "modelIdentCode");
                c.Sdc = Opt(csnRef, "systemDiffCode");
                c.Sys = Opt(csnRef, "systemCode");
                c.Sub = Opt(csnRef, "subSystemCode");
                c.SubSub = Opt(csnRef, "subSubSystemCode");
                c.Assy = Opt(csnRef, "assyCode");
                c.Fig = Opt(csnRef, "figureNumber");
                c.FigVar = Opt(csnRef, "figureNumberVariant");
                c.Ilc = Opt(csnRef, "itemLocationCode");
            }

            if (o.IpdSns is not null || usesValue)
            {
                var dm = OwnDmCode(csnRef.OwnerDocument);
                if (dm is not null)
                {
                    c.Mic ??= dm.Mic;
                    c.Sdc ??= dm.Sdc;
                    if (o.IpdSns == "-")
                    {
                        c.Sys ??= dm.Sys;
                        c.Sub ??= dm.Sub;
                        c.SubSub ??= dm.SubSub;
                        c.Assy ??= dm.Assy;
                    }
                }
                c.Ilc ??= "?";
                if (o.IpdSns is not null && o.IpdSns != "-")
                {
                    var (sys, sub, subsub, assy) = ParseSns(o.IpdSns);
                    c.Sys ??= sys;
                    c.Sub ??= sub;
                    c.SubSub ??= subsub;
                    c.Assy ??= assy;
                }
            }

            if (c.Mic is not null && c.Sdc is not null && c.Sys is not null && c.Sub is not null && c.SubSub is not null
                && c.Assy is not null && c.Fig is not null)
            {
                string variant = string.IsNullOrEmpty(c.FigVar) ? "0" : c.FigVar;
                string dcv = o.Dcv.Replace("%", variant[..1]);
                return $"DMC-{c.Mic}-{c.Sdc}-{c.Sys}-{c.Sub}{c.SubSub}-{c.Assy}-{c.Fig}{dcv}-941A-{c.Ilc ?? "?"}";
            }

            return "Fig " + (c.Fig ?? "??") + (c.FigVar ?? "");
        }

        private static (string, string, string, string) ParseSns(string sns)
        {
            int dash1 = sns.IndexOf('-');
            string sys = sns[..dash1];
            string sub = sns.Substring(dash1 + 1, 1);
            string subsub = sns.Substring(dash1 + 2, 1);
            int start = dash1 + 4;
            int end = start;
            while (end < sns.Length && end - start < 4 && IsSnsChar(sns[end])) end++;
            return (sys, sub, subsub, sns[start..end]);
        }

        private static void ParseCsnValue(string value, Csn c)
        {
            (int sys, int assy) = value.Length switch
            {
                16 => (3, 4),
                15 => (2, 4),
                14 => (3, 2),
                13 => (2, 2),
                _ => (0, 0),
            };
            if (sys == 0) return;

            int p = 0;
            string Take(int n)
            {
                string s = value.Substring(p, n);
                p += n;
                return s;
            }
            static string? Blank(string s) => string.IsNullOrWhiteSpace(s) ? null : s;

            c.Sys = Blank(Take(sys));
            c.Sub = Blank(Take(1));
            c.SubSub = Blank(Take(1));
            c.Assy = Blank(Take(assy));
            c.Fig = Take(2);
            c.FigVar = Blank(Take(1));
        }

        private static Csn? OwnDmCode(XmlDocument doc)
        {
            if (doc.SelectSingleNode("/dmodule/identAndStatusSection/dmAddress/dmIdent/dmCode") is XmlElement code)
            {
                return new Csn
                {
                    Mic = code.GetAttribute("modelIdentCode"),
                    Sdc = code.GetAttribute("systemDiffCode"),
                    Sys = code.GetAttribute("systemCode"),
                    Sub = code.GetAttribute("subSystemCode"),
                    SubSub = code.GetAttribute("subSubSystemCode"),
                    Assy = code.GetAttribute("assyCode"),
                };
            }
            if (doc.SelectSingleNode("/dmodule/idstatus/dmaddres/dmc/avee") is XmlElement avee)
            {
                return new Csn
                {
                    Mic = ChildText(avee, "modelic"),
                    Sdc = ChildText(avee, "sdc"),
                    Sys = ChildText(avee, "chapnum"),
                    Sub = ChildText(avee, "section"),
                    SubSub = ChildText(avee, "subsect"),
                    Assy = ChildText(avee, "subject"),
                };
            }
            return null;
        }

        // ---- where used ---------------------------------------------------------------

        private int WhereUsed(string path)
        {
            if (o.RecursivelyList && !_searched.Add(path)) return 0;

            if (o.Verbosity >= 2) io.Err.WriteLine($"{tool.Prefix}: INFO: Searching for references to {path}...");

            string? code;
            string baseName = Path.GetFileName(path);
            if (baseName.StartsWith("ICN-", StringComparison.Ordinal))
            {
                int dot = baseName.IndexOf('.');
                code = dot < 0 ? baseName : baseName[..dot];
            }
            else
            {
                // stdin is never read here: "-" is taken as a literal code, like any missing file.
                var doc = File.Exists(path) ? Load(path) : null;
                if (doc is not null)
                {
                    if (o.RemoveDeleted) XmlUtils.RemoveDeleteElements(doc);
                    var ident = doc.SelectSingleNode("(//dmIdent|//pmIdent|//commentIdent|//dmlIdent|//scormContentPackageIdent)[1]") as XmlElement;
                    if (ident is null) return 1;
                    code = ident.Name switch
                    {
                        "dmIdent" => DmCode(ident),
                        "pmIdent" => PmCode(ident),
                        "commentIdent" => ComCode(ident),
                        "dmlIdent" => DmlCode(ident),
                        _ => SmcCode(ident),
                    };
                }
                else
                {
                    code = path;
                }
            }

            Kind types = o.Selected & (Kind.Com | Kind.Dm | Kind.Dml | Kind.Pm | Kind.Smc);
            int unmatched = 0;
            bool saved = _inWhereUsed;
            _inWhereUsed = true;

            foreach (var (candidate, name) in DirEntries())
            {
                bool wanted =
                    ((types & Kind.Com) != 0 && Csdb.IsComment(name)) ||
                    ((types & Kind.Dm) != 0 && Csdb.IsDataModule(name)) ||
                    ((types & Kind.Dml) != 0 && Csdb.IsDataManagementList(name)) ||
                    ((types & Kind.Pm) != 0 && Csdb.IsPublicationModule(name)) ||
                    ((types & Kind.Smc) != 0 && Csdb.IsScormContentPackage(name));
                if (!wanted) continue;

                var doc = Load(candidate);
                if (doc is null) continue;
                if (o.RemoveDeleted) XmlUtils.RemoveDeleteElements(doc);
                unmatched += ListDocument(doc, candidate, code);
            }

            _inWhereUsed = saved;
            return unmatched;
        }

        // ---- printing -----------------------------------------------------------------

        private static string Display(Hit h) => (h.File ?? h.Code) + (h.Fragment is not null ? "#" + h.Fragment : "");

        private void PrintFound(Hit h)
        {
            if (o.Exec is not null)
            {
                CliCommon.Shell(o.Exec.Replace("{}", h.File ?? h.Code), io);
                return;
            }

            switch (PrintMode)
            {
                case Mode.Plain: io.Out.Write(Display(h) + "\n"); break;
                case Mode.FileName: io.Out.Write($"{h.Src}: {Display(h)}\n"); break;
                case Mode.LineNo: io.Out.Write($"{h.Src} ({LineOf(h)}): {Display(h)}\n"); break;
                case Mode.WhereUsed: io.Out.Write(h.Src + "\n"); break;
                case Mode.Xml: io.Out.Write(XmlRecord("found", h)); break;
                case Mode.Custom: io.Out.Write(Expand(o.Format!, h) + "\n"); break;
            }
        }

        private void PrintMissing(Hit h)
        {
            string p = tool.Prefix;
            string shown = h.Code + (h.Fragment is not null ? "#" + h.Fragment : "");
            switch (PrintMode)
            {
                case Mode.Plain: io.Err.Write($"{p}: ERROR: Unmatched reference: {shown}\n"); break;
                case Mode.FileName:
                case Mode.WhereUsed:
                    io.Err.Write($"{p}: ERROR: {h.Src}: Unmatched reference: {shown}\n"); break;
                case Mode.LineNo: io.Err.Write($"{p}: ERROR: {h.Src} ({LineOf(h)}): Unmatched reference: {shown}\n"); break;
                case Mode.Xml: io.Out.Write(XmlRecord("missing", h)); break;
                case Mode.Custom: io.Err.Write($"{p}: ERROR: Unmatched reference: {Expand(o.Format!, h)}\n"); break;
            }
        }

        /// <summary>The source line of a reference (0 when unknown, e.g. a source printed by -s).</summary>
        private int LineOf(Hit h) =>
            h.Node?.OwnerDocument is { } d && _lines.TryGetValue(d, out var info) ? info.LineOfNode(h.Node) : 0;

        private static string Escape(string s) =>
            s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");

        private string XmlRecord(string tag, Hit h)
        {
            var sb = new StringBuilder();
            sb.Append('<').Append(tag).Append("><ref>");
            if (h.Node is not null)
            {
                var element = h.Node as XmlElement ?? ((XmlAttribute)h.Node).OwnerElement!;
                sb.Append(element.OuterXml).Append('\n');
            }
            sb.Append("</ref><source line=\"").Append(LineOf(h)).Append("\" xpath=\"").Append(Escape(h.Node is null ? "" : XmlUtils.XPathOf(h.Node)))
              .Append("\">").Append(Escape(h.Src)).Append("</source><code>").Append(Escape(h.Code)).Append("</code>");
            if (h.Fragment is not null) sb.Append("<fragment>").Append(Escape(h.Fragment)).Append("</fragment>");
            if (h.File is not null) sb.Append("<filename>").Append(Escape(h.File)).Append("</filename>");
            sb.Append("</").Append(tag).Append('>');
            return sb.ToString();
        }

        private string Expand(string format, Hit h)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < format.Length; i++)
            {
                char c = format[i];
                if (c == '%')
                {
                    int end = format.IndexOf('%', i + 1);
                    if (end < 0) break;
                    string name = format[(i + 1)..end];
                    sb.Append(name switch
                    {
                        "" => "%",
                        "src" => h.Src,
                        "ref" => Display(h),
                        "code" => h.Code,
                        "fragment" => h.Fragment ?? "",
                        "file" => h.File ?? "",
                        "line" => LineOf(h).ToString(System.Globalization.CultureInfo.InvariantCulture),
                        "xpath" => h.Node is null ? "" : XmlUtils.XPathOf(h.Node),
                        _ => "",
                    });
                    i = end;
                }
                else if (c == '\\' && i + 1 < format.Length && format[i + 1] is 'n' or 't' or '0')
                {
                    sb.Append(format[i + 1] switch { 'n' => '\n', 't' => '\t', _ => '\0' });
                    i++;
                }
                else
                {
                    sb.Append(c);
                }
            }
            return sb.ToString();
        }

        // ---- updating -----------------------------------------------------------------

        private void UpdateRef(XmlElement element, Kind kind, string file)
        {
            if (kind == Kind.Epr)
            {
                UpdateExternalPub(element, CodeOf(element, kind) ?? "");
                return;
            }
            if (element.Name is not ("dmRef" or "pmRef" or "refdm")) return;

            var target = Load(file);
            if (target is null) return;

            switch (element.Name)
            {
                case "dmRef": UpdateDmRef(element, target); break;
                case "pmRef": UpdatePmRef(element, target); break;
                case "refdm": UpdateRefdm(element, target); break;
            }
        }

        private static XmlElement? First(XmlDocument doc, string xpath) => doc.SelectSingleNode("(" + xpath + ")[1]") as XmlElement;

        private void UpdateDmRef(XmlElement dmRef, XmlDocument target)
        {
            var doc = dmRef.OwnerDocument;
            foreach (var old in dmRef.SelectNodes("dmRefAddressItems")!.Cast<XmlNode>().ToList()) dmRef.RemoveChild(old);

            var items = doc.CreateElement("dmRefAddressItems");
            var title = doc.CreateElement("dmTitle");
            items.AppendChild(title);

            var techName = First(target, "//dmAddressItems/dmTitle/techName|//dmaddres/dmtitle/techname");
            var infoName = First(target, "//dmAddressItems/dmTitle/infoName|//dmaddres/dmtitle/infoname");
            var infoNameVariant = First(target, "//infoNameVariant");

            AppendText(title, "techName", techName?.InnerText ?? "");
            if (infoName is not null) AppendText(title, "infoName", infoName.InnerText);
            if (infoNameVariant is not null) AppendText(title, "infoNameVariant", infoNameVariant.InnerText);

            if (o.UpdateIssue)
            {
                if (Child(dmRef, "dmRefIdent") is { } ident) UpdateIdentIssue(ident, target);
                if (First(target, "//issueDate|//issdate") is { } date) items.AppendChild(Renamed(doc, date, "issueDate"));
            }

            dmRef.AppendChild(items);
        }

        private void UpdatePmRef(XmlElement pmRef, XmlDocument target)
        {
            var doc = pmRef.OwnerDocument;
            foreach (var old in pmRef.SelectNodes("pmRefAddressItems")!.Cast<XmlNode>().ToList()) pmRef.RemoveChild(old);

            var items = doc.CreateElement("pmRefAddressItems");
            var title = First(target, "//pmAddressItems/pmTitle|//pmaddres/pmtitle");
            AppendText(items, "pmTitle", title?.InnerText ?? "");

            if (o.UpdateIssue)
            {
                if (Child(pmRef, "pmRefIdent") is { } ident) UpdateIdentIssue(ident, target);
                if (First(target, "//issueDate|//issdate") is { } date) items.AppendChild(Renamed(doc, date, "issueDate"));
            }

            pmRef.AppendChild(items);
        }

        private static void UpdateIdentIssue(XmlElement ident, XmlDocument target)
        {
            var doc = ident.OwnerDocument;
            if (First(target, "//issueInfo|//issno") is { } issue)
            {
                foreach (var old in ident.SelectNodes("issueInfo")!.Cast<XmlNode>().ToList()) ident.RemoveChild(old);
                ident.AppendChild(ToIssueInfo(doc, issue));
            }
            if (First(target, "//language") is { } lang)
            {
                foreach (var old in ident.SelectNodes("language")!.Cast<XmlNode>().ToList()) ident.RemoveChild(old);
                ident.AppendChild(ToLanguage4(doc, lang));
            }
        }

        private void UpdateRefdm(XmlElement refdm, XmlDocument target)
        {
            var doc = refdm.OwnerDocument;
            var title = doc.CreateElement("dmtitle");
            var techName = First(target, "//dmAddressItems/dmTitle/techName|//dmaddres/dmtitle/techname");
            var infoName = First(target, "//dmAddressItems/dmTitle/infoName|//dmaddres/dmtitle/infoname");
            AppendText(title, "techname", techName?.InnerText ?? "");
            if (infoName is not null) AppendText(title, "infoname", infoName.InnerText);

            if (Child(refdm, "dmtitle") is { } oldTitle)
            {
                refdm.ReplaceChild(title, oldTitle);
            }
            else
            {
                var after = LastChild(refdm, "avee", "issno");
                if (after is not null) refdm.InsertAfter(title, after);
                else refdm.AppendChild(title);
            }

            if (!o.UpdateIssue) return;

            if (First(target, "//issueInfo|//issno") is { } issue)
            {
                var issno = ToIssno(doc, issue);
                if (Child(refdm, "issno") is { } old)
                {
                    refdm.InsertAfter(issno, old);
                    refdm.RemoveChild(old);
                }
                else if (Child(refdm, "avee") is { } avee)
                {
                    refdm.InsertAfter(issno, avee);
                }
                else
                {
                    refdm.AppendChild(issno);
                }
            }

            if (First(target, "//language") is { } lang)
            {
                var language = ToLanguage3(doc, lang);
                if (Child(refdm, "language") is { } old) refdm.ReplaceChild(language, old);
                else refdm.AppendChild(language);
            }
        }

        private static XmlElement? LastChild(XmlElement parent, params string[] names)
        {
            XmlElement? last = null;
            for (var c = parent.FirstChild; c is not null; c = c.NextSibling)
                if (c is XmlElement e && Array.IndexOf(names, e.Name) >= 0) last = e;
            return last;
        }

        private static void AppendText(XmlElement parent, string name, string text)
        {
            var e = parent.OwnerDocument.CreateElement(name);
            e.InnerText = text;
            parent.AppendChild(e);
        }

        private static XmlElement Renamed(XmlDocument doc, XmlElement source, string name)
        {
            var e = doc.CreateElement(name);
            foreach (XmlAttribute a in source.Attributes) e.SetAttribute(a.Name, a.Value);
            foreach (XmlNode c in source.ChildNodes) e.AppendChild(doc.ImportNode(c, true));
            return e;
        }

        private static XmlElement ToIssueInfo(XmlDocument doc, XmlElement issue)
        {
            if (issue.Name == "issueInfo") return (XmlElement)doc.ImportNode(issue, true);
            var e = doc.CreateElement("issueInfo");
            e.SetAttribute("issueNumber", issue.GetAttribute("issno"));
            e.SetAttribute("inWork", issue.HasAttribute("inwork") ? issue.GetAttribute("inwork") : "00");
            return e;
        }

        private static XmlElement ToIssno(XmlDocument doc, XmlElement issue)
        {
            if (issue.Name == "issno") return (XmlElement)doc.ImportNode(issue, true);
            var e = doc.CreateElement("issno");
            e.SetAttribute("issno", issue.GetAttribute("issueNumber"));
            if (issue.HasAttribute("inWork")) e.SetAttribute("inwork", issue.GetAttribute("inWork"));
            return e;
        }

        private static XmlElement ToLanguage4(XmlDocument doc, XmlElement lang)
        {
            if (lang.HasAttribute("languageIsoCode") || !lang.HasAttribute("language")) return (XmlElement)doc.ImportNode(lang, true);
            var e = doc.CreateElement("language");
            e.SetAttribute("languageIsoCode", lang.GetAttribute("language"));
            e.SetAttribute("countryIsoCode", lang.GetAttribute("country"));
            return e;
        }

        private static XmlElement ToLanguage3(XmlDocument doc, XmlElement lang)
        {
            if (!lang.HasAttribute("languageIsoCode")) return (XmlElement)doc.ImportNode(lang, true);
            var e = doc.CreateElement("language");
            e.SetAttribute("language", lang.GetAttribute("languageIsoCode"));
            e.SetAttribute("country", lang.GetAttribute("countryIsoCode"));
            return e;
        }

        private void UpdateExternalPub(XmlElement element, string code)
        {
            if (element.Name != "externalPubRef") return;
            var pubs = ExternalPubs();
            if (pubs is null) return;

            foreach (XmlElement candidate in pubs.SelectNodes("//externalPubRef")!)
            {
                if (candidate.SelectSingleNode("externalPubRefIdent/externalPubCode")?.InnerText != code) continue;
                var copy = element.OwnerDocument.ImportNode(candidate, true);
                element.ParentNode!.ReplaceChild(copy, element);
                return;
            }
        }

        private XmlDocument? ExternalPubs()
        {
            if (_externalPubsLoaded) return _externalPubs;
            _externalPubsLoaded = true;
            string? path = o.ExternalPubs;
            if (path is null && Csdb.FindConfig(Csdb.ExternalPubsFileName, out var found)) path = found;
            if (path is not null)
            {
                try { _externalPubs = XmlUtils.ReadDoc(path); }
                catch (Exception e) when (CliCommon.IsReadError(e)) { _externalPubs = null; }
            }
            return _externalPubs;
        }
    }
}
