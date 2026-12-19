// SPDX-License-Identifier: MIT

using System.Xml;
using S1kdTools.Creation;

using S1kdTools.IO;

namespace S1kdTools.Tools;

/// <summary>s1kd-newupf: create a data update file from two issues of a CIR (specs/tools/newupf.md).</summary>
public sealed class NewupfTool : Tool
{
    public override string Name => "newupf";
    public override string Description => "Create a new data update file.";
    public override string VersionLine => "s1kd-newupf (s1kd-tools) 4.0.0";

    private const int ExitExists = 1, ExitMissingArgs = 2, ExitBadArg = 3, ExitBadCir = 3, ExitBadIssue = 4,
        ExitNoTemplate = 5, ExitBadTemplDir = 6;

    private static readonly OptionSpec Spec = new OptionSpec()
        .Arg('$', "--issue").Arg('@', "--out").Arg('%', "--templates").Arg('~', "--dump-templates")
        .Arg('d', "--defaults").Flag('f', "--overwrite").Flag('h', "--help").Flag('?').Flag('q', "--quiet")
        .Flag('v', "--verbose").Long("--version", false, "--version");

    private static readonly string[] RepositoryNames =
    [
        "accessPointRepository", "applicRepository", "cautionRepository", "circuitBreakerRepository",
        "controlIndicatorRepository", "enterpriseRepository", "functionalItemRepository", "partRepository",
        "supplyRepository", "toolRepository", "warningRepository",
        // Not handled by the reference program, which wrote an empty, schema-invalid <update />
        // for them (REVIEW-rules F17). update.xsd (4.1+) covers them all; hazards and terminology
        // from Issue 6.
        "zoneRepository", "supplyRqmtRepository", "functionalPhysicalAreaRepository",
        "hazardRepository", "terminologyRepository",
    ];

    private static readonly string[] Issue6Repositories = ["hazardRepository", "terminologyRepository"];

    /// <summary>The code attributes of a functionalPhysicalAreaIdent, all of which identify it.</summary>
    private static readonly string[] FpaAttributes =
    [
        "systemDiffCode", "systemCode", "subSystemCode", "subSubSystemCode", "assyCode", "disassyCode", "disassyCodeVariant",
    ];

    private static readonly Dictionary<string, string> ObjectKeys = new(StringComparer.Ordinal)
    {
        ["accessPointSpec"] = "accessPointNumber",
        ["applicSpec"] = "applicIdentValue",
        ["cautionSpec"] = "cautionIdentNumber",
        ["circuitBreakerSpec"] = "circuitBreakerNumber",
        ["controlIndicatorSpec"] = "controlIndicatorNumber",
        ["enterpriseSpec"] = "manufacturerCodeValue",
        ["functionalItemSpec"] = "functionalItemNumber",
        ["partSpec"] = "partNumberValue",
        ["supplySpec"] = "supplyNumber",
        ["toolSpec"] = "toolNumber",
        ["warningSpec"] = "warningIdentNumber",
        ["zoneSpec"] = "zoneNumber",
        ["supplyRqmtSpec"] = "supplyRqmtNumber",
        ["functionalPhysicalAreaSpec"] = "systemCode",
        ["hazardSpec"] = "hazardIdentNumber",
        ["terminologySpec"] = "terminologyIdentNumber",
    };

    protected override int Execute(IReadOnlyList<string> args, ToolIO io)
    {
        string? issue = null, outPath = null, templates = null, defaultsFile = null;
        bool overwrite = false, quiet = false, verbose = false;
        var issueValue = S1000dIssue.Issue70;
        var inputs = new List<string>();

        foreach (var a in Spec.ParseLiteral(args))
        {
            switch (a.Kind)
            {
                case ParsedKind.Unknown:
                    Error(io, $"Unknown option: {a.Name}");
                    return ExitBadArg;
                case ParsedKind.MissingArgument:
                    Error(io, $"{a.Spelling} requires an argument");
                    return ExitMissingArgs;
                case ParsedKind.Operand:
                    inputs.Add(a.Name);
                    continue;
            }
            string v = a.Value ?? "";
            switch (a.Name)
            {
                case "-h" or "-?": io.Out.Write(CreationHelp.Newupf); return 0;
                case "--version": io.Out.WriteLine(VersionLine); return 0;
                case "-~":
                    if (!CreationSupport.DumpTemplates(io, v, "update"))
                    {
                        Error(io, $"Cannot dump template in directory: {v}");
                        return ExitBadTemplDir;
                    }
                    return 0;
                case "-$":
                    if (!S1000dIssues.TryParse(v, out issueValue) || issueValue < S1000dIssue.Issue41)
                    {
                        Error(io, $"Unsupported issue: {v}");
                        return ExitBadIssue;
                    }
                    issue = v;
                    break;
                case "-@": outPath = v; break;
                case "-%": templates = v; break;
                case "-d": defaultsFile = v; break;
                case "-f": overwrite = true; break;
                case "-q": quiet = true; break;
                case "-v": verbose = true; break;
            }
        }
        if (inputs.Count < 2) return ExitMissingArgs;

        XmlDocument source, target;
        try
        {
            source = CliCommon.LoadXml(inputs[0], io);
        }
        catch (Exception e) when (CliCommon.IsReadError(e))
        {
            Error(io, $"Could not read {inputs[0]}: {e.Message}");
            return CreationSupport.CrashExit;
        }
        try
        {
            target = CliCommon.LoadXml(inputs[1], io);
        }
        catch (Exception e) when (CliCommon.IsReadError(e))
        {
            Error(io, $"Could not read {inputs[1]}: {e.Message}");
            return CreationSupport.CrashExit;
        }

        foreach (var (key, value) in DefaultsFile.Read(Fs, DefaultsFile.Locate(Fs, defaultsFile)).Entries)
        {
            switch (key)
            {
                case "templates": CreationSupport.FillNull(ref templates, value); break;
                case "issue":
                    if (CreationSupport.Unset(issue))
                    {
                        if (!S1000dIssues.TryParse(value, out issueValue) || issueValue < S1000dIssue.Issue41) return ExitBadIssue;
                        issue = value;
                    }
                    break;
            }
        }

        XmlDocument doc;
        if (templates is not null)
        {
            var custom = Templates.LoadFrom(Fs, templates!, "update");
            if (custom is null)
            {
                Error(io, $"No schema update in template directory \"{templates}\".");
                return ExitNoTemplate;
            }
            doc = custom;
        }
        else doc = Templates.Load("update");

        string? sourceType = CirType(source), targetType = CirType(target);
        if (sourceType != targetType)
        {
            Error(io, "Source CIR and target CIR are of different types.");
            return ExitBadCir;
        }
        // Refuse what is not a known repository instead of writing an empty update (REVIEW-rules F17).
        if (sourceType is null || !RepositoryNames.Contains(sourceType))
        {
            Error(io, sourceType is null
                ? "Source and target are not common information repositories."
                : $"Unsupported CIR type: {sourceType}");
            return ExitBadCir;
        }
        if (issueValue < S1000dIssue.Issue60 && Issue6Repositories.Contains(sourceType))
        {
            Error(io, $"A {sourceType} update needs issue 6 or later.");
            return ExitBadCir;
        }

        var address = TemplateEdit.First(doc, "//updateIdentAndStatusSection/updateAddress");
        var status = TemplateEdit.First(doc, "//updateIdentAndStatusSection/updateStatus");
        var section = TemplateEdit.First(doc, "//updateIdentAndStatusSection");
        var srcIdent = source.SelectSingleNode("//dmIdent") as XmlElement;
        if (srcIdent is not null && address is not null)
        {
            var updateIdent = Renamed(doc, srcIdent, "updateIdent");
            if (updateIdent.SelectSingleNode("dmCode") is XmlElement code)
            {
                var updateCode = Renamed(doc, code, "updateCode");
                updateCode.SetAttribute("objectIdentCode", "UPF");
                updateIdent.ReplaceChild(updateCode, code);
            }
            address.AppendChild(updateIdent);
        }
        if (address is not null && target.SelectSingleNode("//dmAddressItems/issueDate") is XmlElement tDate)
            address.AppendChild(doc.ImportNode(tDate, true));
        if (status is not null)
        {
            if (srcIdent is not null) status.AppendChild(Renamed(doc, srcIdent, "sourceDmIdent"));
            if (target.SelectSingleNode("//dmIdent/issueInfo") is XmlElement tIssue) status.AppendChild(Renamed(doc, tIssue, "targetDmIssueInfo"));
            foreach (var x in new[] { "responsiblePartnerCompany", "originator", "brexDmRef", "qualityAssurance" })
                if (target.SelectSingleNode("//dmStatus/" + x) is XmlElement el) status.AppendChild(doc.ImportNode(el, true));
        }
        if (section is not null && target.SelectSingleNode("//dmStatus") is XmlElement tStatus)
            section.AppendChild(Renamed(doc, tStatus, "targetDmStatus"));

        if (!BuildGroups(doc, source, target))
        {
            // An update must hold at least one group (update.xsd); the reference program wrote <update />.
            Error(io, "Source CIR and target CIR have the same repository objects: no update file written.");
            return ExitBadCir;
        }

        if (issueValue != S1000dIssue.Issue70) DownIssue.Reroot(doc, issueValue);

        string name = "UPF-";
        if (doc.SelectSingleNode("//updateIdent/updateCode") is XmlElement uc)
            name += string.Join("-", new[]
            {
                uc.GetAttribute("modelIdentCode"), uc.GetAttribute("systemDiffCode"), uc.GetAttribute("systemCode"),
                uc.GetAttribute("subSystemCode") + uc.GetAttribute("subSubSystemCode"), uc.GetAttribute("assyCode"),
                uc.GetAttribute("disassyCode") + uc.GetAttribute("disassyCodeVariant"),
                uc.GetAttribute("infoCode") + uc.GetAttribute("infoCodeVariant"), uc.GetAttribute("itemLocationCode"),
            });
        var ii = doc.SelectSingleNode("//updateIdent/issueInfo") as XmlElement;
        var lang = doc.SelectSingleNode("//updateIdent/language") as XmlElement;
        name += $"_{ii?.GetAttribute("issueNumber")}-{ii?.GetAttribute("inWork")}_{lang?.GetAttribute("languageIsoCode").ToUpperInvariant()}-{lang?.GetAttribute("countryIsoCode")}.XML";
        string path = NewOutput.Resolve(Fs, name, outPath);
        return CreationSupport.Write(this, io, doc, path, overwrite, quiet, verbose) switch
        {
            CreationSupport.WriteOutcome.Exists => ExitExists,
            CreationSupport.WriteOutcome.Failed => CreationSupport.CrashExit,
            _ => 0,
        };
    }

    private static string? CirType(XmlDocument doc)
    {
        var first = doc.SelectSingleNode("//content/commonRepository/*[1]") as XmlElement;
        return first?.Name;
    }

    /// <summary>A deep copy of <paramref name="el"/> into <paramref name="doc"/> under another name.</summary>
    private static XmlElement Renamed(XmlDocument doc, XmlElement el, string name)
    {
        var copy = doc.CreateElement(name);
        foreach (XmlAttribute a in el.Attributes) copy.Attributes.Append((XmlAttribute)doc.ImportNode(a, true));
        foreach (XmlNode c in el.ChildNodes) copy.AppendChild(doc.ImportNode(c, true));
        return copy;
    }

    /// <summary>An XPath string literal for a value (quoted with <c>'</c> where it can be, as the reference does).</summary>
    private static string Literal(string v)
    {
        if (!v.Contains('\'')) return $"'{v}'";
        if (!v.Contains('"')) return $"\"{v}\"";
        return "concat('" + v.Replace("'", "', \"'\", '") + "')";
    }

    private static XmlElement? FirstElementChild(XmlElement el) => el.ChildNodes.OfType<XmlElement>().FirstOrDefault();

    /// <summary>Selectors, ident nodes and the synthetic control indicator idents (newupf.md §4.3).</summary>
    private sealed class Identity
    {
        private readonly Dictionary<XmlElement, (string Selector, XmlElement? Ident)> _cache = new(ReferenceEqualityComparer.Instance);

        public (string Selector, XmlElement? Ident) Of(XmlElement obj)
        {
            if (_cache.TryGetValue(obj, out var known)) return known;
            var result = Compute(obj);
            _cache[obj] = result;
            return result;
        }

        private static (string, XmlElement?) Compute(XmlElement obj)
        {
            string name = obj.Name;
            var first = FirstElementChild(obj);
            if (obj.HasAttribute("id")) return ($"//{name}[@id={Literal(obj.GetAttribute("id"))}]", first);
            switch (name)
            {
                case "partSpec":
                    return ($"//partSpec[partIdent/@partNumberValue={Literal(first?.GetAttribute("partNumberValue") ?? "")} and partIdent/@manufacturerCodeValue={Literal(first?.GetAttribute("manufacturerCodeValue") ?? "")}]", first);
                case "functionalPhysicalAreaSpec" when first is not null:
                    return ($"//functionalPhysicalAreaSpec[{first.Name}[" + string.Join(" and ",
                        FpaAttributes.Select(a => $"string(@{a})={Literal(first.GetAttribute(a))}")) + "]]", first);
                case "toolSpec":
                    return ($"//toolSpec[toolIdent/@toolNumber={Literal(first?.GetAttribute("toolNumber") ?? "")} and toolIdent/@manufacturerCodeValue={Literal(first?.GetAttribute("manufacturerCodeValue") ?? "")}]", first);
                case "controlIndicatorSpec":
                {
                    string n = obj.GetAttribute("controlIndicatorNumber");
                    var ident = obj.OwnerDocument.CreateElement("controlIndicatorIdent");
                    ident.SetAttribute("controlIndicatorNumber", n);
                    obj.ParentNode?.InsertAfter(ident, obj);
                    return ($"//controlIndicatorSpec[@controlIndicatorNumber={Literal(n)}]", ident);
                }
                default:
                {
                    if (!ObjectKeys.TryGetValue(name, out var key) || first is null) return ("", first);
                    return ($"//{name}[{first.Name}/@{key}={Literal(first.GetAttribute(key))}]", first);
                }
            }
        }
    }

    private static List<XmlElement> Objects(XmlDocument doc) =>
        doc.SelectNodes("//*")!.OfType<XmlElement>().Where(e => ObjectKeys.ContainsKey(e.Name)).ToList();

    private static XmlElement? Select(XmlDocument doc, string selector)
    {
        if (selector.Length == 0) return null;
        try { return doc.SelectSingleNode(selector) as XmlElement; }
        catch (System.Xml.XPath.XPathException) { return null; }
    }

    /// <summary>Builds the groups; false when there is no difference to record.</summary>
    private static bool BuildGroups(XmlDocument doc, XmlDocument source, XmlDocument target)
    {
        var ids = new Identity();
        var srcObjects = Objects(source);
        var tgtObjects = Objects(target);

        var delete = doc.CreateElement("deleteObjectGroup");
        foreach (var o in srcObjects)
        {
            var (sel, ident) = ids.Of(o);
            if (Select(target, sel) is null)
            {
                var d = doc.CreateElement("deleteObject");
                if (ident is not null) d.AppendChild(doc.ImportNode(ident, true));
                delete.AppendChild(d);
            }
        }

        var insert = doc.CreateElement("insertObjectGroup");
        foreach (var o in tgtObjects)
        {
            var (sel, _) = ids.Of(o);
            if (Select(source, sel) is not null) continue;
            var ins = doc.CreateElement("insertObject");
            var prev = Sibling(o, -1);
            var next = Sibling(o, +1);
            if (prev is not null)
            {
                ins.SetAttribute("targetPath", ObjectKeys.ContainsKey(prev.Name) ? ids.Of(prev).Selector : "");
                ins.SetAttribute("insertionOrder", "after");
            }
            else if (next is not null)
            {
                ins.SetAttribute("targetPath", ObjectKeys.ContainsKey(next.Name) ? ids.Of(next).Selector : "");
                ins.SetAttribute("insertionOrder", "before");
            }
            ins.AppendChild(doc.ImportNode(o, true));
            insert.AppendChild(ins);
        }

        var replace = doc.CreateElement("replaceObjectGroup");
        foreach (var o in srcObjects)
        {
            var (sel, _) = ids.Of(o);
            if (Select(target, sel) is { } t && t.OuterXml != o.OuterXml)
            {
                var r = doc.CreateElement("replaceObject");
                r.AppendChild(doc.ImportNode(t, true));
                replace.AppendChild(r);
            }
        }

        if (TemplateEdit.First(doc, "//content/update") is { } update)
        {
            if (delete.HasChildNodes) update.AppendChild(delete);
            if (insert.HasChildNodes) update.AppendChild(insert);
            if (replace.HasChildNodes) update.AppendChild(replace);
        }
        return delete.HasChildNodes || insert.HasChildNodes || replace.HasChildNodes;
    }

    private static XmlElement? Sibling(XmlElement el, int dir)
    {
        XmlNode? n = dir < 0 ? el.PreviousSibling : el.NextSibling;
        while (n is not null && n is not XmlElement) n = dir < 0 ? n.PreviousSibling : n.NextSibling;
        return n as XmlElement;
    }
}
