// SPDX-License-Identifier: MIT

using System.Collections.Concurrent;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Schema;
using System.Xml.XPath;
using S1kdTools.Tools;

namespace S1kdTools.Tests.Official;

/// <summary>Helpers shared by the official-material tests: independent checks to compare the tools with.</summary>
internal static class OfficialSupport
{
    // ------------------------------------------------------------------ running tools

    /// <summary>
    /// A fresh instance of a tool. Not the registry's shared instance: several tools keep their parsed
    /// options in fields that a later Run does not reset (see OfficialToolStateTests).
    /// </summary>
    public static Tool Fresh(string tool) => (Tool)Activator.CreateInstance(ToolRegistry.Find(tool)!.GetType())!;

    public static TestUtil.Result Run(string tool, params string[] args) =>
        TestUtil.RunTool(Fresh(tool), null, args);

    public static TestUtil.Result RunIn(string dir, string tool, params string[] args) =>
        TestUtil.InDirectory(dir, () => TestUtil.RunTool(Fresh(tool), null, args));

    // ------------------------------------------------------------------ reading

    /// <summary>Parses a file the way an independent reader would: DTD internal subsets processed, no external fetches.</summary>
    public static XmlDocument Load(string path)
    {
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Parse, XmlResolver = null };
        var doc = new XmlDocument { PreserveWhitespace = true, XmlResolver = null };
        using var reader = XmlReader.Create(path, settings);
        doc.Load(reader);
        return doc;
    }

    public static XmlDocument LoadText(string text)
    {
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Parse, XmlResolver = null };
        var doc = new XmlDocument { PreserveWhitespace = true, XmlResolver = null };
        using var reader = XmlReader.Create(new StringReader(text), settings);
        doc.Load(reader);
        return doc;
    }

    public static bool IsWellFormed(string text, out string? error)
    {
        try { LoadText(text); error = null; return true; }
        catch (XmlException e) { error = e.Message; return false; }
    }

    /// <summary>The last path segment of the root's <c>xsi:noNamespaceSchemaLocation</c>, or null.</summary>
    public static string? SchemaName(XmlDocument doc)
    {
        string? url = doc.DocumentElement?.GetAttribute("noNamespaceSchemaLocation", XmlSchema.InstanceNamespace);
        if (string.IsNullOrEmpty(url)) return null;
        return url[(url.LastIndexOf('/') + 1)..];
    }

    /// <summary>The text of a file with its DOCTYPE declaration (and internal subset) removed.</summary>
    public static string StripDoctype(string text) =>
        Regex.Replace(text, @"<!DOCTYPE[^\[>]*(\[.*?\]\s*)?>", "", RegexOptions.Singleline, TimeSpan.FromSeconds(10));

    // ------------------------------------------------------------------ independent XSD validation

    private static readonly ConcurrentDictionary<string, XmlSchemaSet> SchemaSets = new();

    /// <summary>A stand-in for <c>http://www.w3.org/2001/xml.xsd</c>, which the flat schemas of 4.2 and 5.0 import by URL.</summary>
    private const string XmlNamespaceSchema = """
        <?xml version="1.0"?>
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" targetNamespace="http://www.w3.org/XML/1998/namespace">
          <xs:attribute name="lang" type="xs:language"/>
          <xs:attribute name="space"><xs:simpleType><xs:restriction base="xs:NCName"><xs:enumeration value="default"/><xs:enumeration value="preserve"/></xs:restriction></xs:simpleType></xs:attribute>
          <xs:attribute name="base" type="xs:anyURI"/>
          <xs:attribute name="id" type="xs:ID"/>
          <xs:attributeGroup name="specialAttrs"><xs:attribute ref="xml:base"/><xs:attribute ref="xml:lang"/><xs:attribute ref="xml:space"/><xs:attribute ref="xml:id"/></xs:attributeGroup>
        </xs:schema>
        """;

    /// <summary>Answers local files, and the W3C xml.xsd with a local copy; nothing from the network.</summary>
    private sealed class LocalResolver : XmlUrlResolver
    {
        public override object? GetEntity(Uri absoluteUri, string? role, Type? ofObjectToReturn)
        {
            if (absoluteUri.IsFile)
            {
                if (File.Exists(absoluteUri.LocalPath)) return base.GetEntity(absoluteUri, role, ofObjectToReturn);
                if (Path.GetFileName(absoluteUri.LocalPath) == "xml.xsd") return XmlSchemaStream();
            }
            else if (absoluteUri.AbsoluteUri == "http://www.w3.org/2001/xml.xsd") return XmlSchemaStream();
            throw new XmlException($"Not resolvable offline: {absoluteUri}");
        }

        private static Stream XmlSchemaStream() => new MemoryStream(Encoding.UTF8.GetBytes(XmlNamespaceSchema));
    }

    private static XmlSchemaSet SchemaSet(string xsd) => SchemaSets.GetOrAdd(xsd, path =>
    {
        var set = new XmlSchemaSet { XmlResolver = new LocalResolver() };
        using (var r = XmlReader.Create(path, new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = new LocalResolver() }))
            set.Add(null, r);
        set.Compile();
        return set;
    });

    public sealed record Finding(XmlSeverityType Severity, string Message);

    /// <summary>
    /// Messages of the .NET validator that are about the validator, not the document: every
    /// <c>xs:ENTITY</c> attribute naming a declared NDATA entity is "Reference to an unparsed entity", and a
    /// schema-defaulted <c>xlink:</c> attribute cannot be added when the instance does not declare the xlink
    /// prefix. (Without the DOCTYPE, the ENTITY attributes are "undeclared entity" instead.)
    /// </summary>
    public static bool IsValidatorQuirk(string m) =>
        m.StartsWith("Reference to an undeclared entity", StringComparison.Ordinal) ||
        m.StartsWith("Reference to an unparsed entity", StringComparison.Ordinal) ||
        (m.StartsWith("Default attribute '", StringComparison.Ordinal) && m.Contains("could not be applied as the attribute namespace is not mapped to a prefix", StringComparison.Ordinal));

    /// <summary>Schema errors of a text against an official schema, without <see cref="IsValidatorQuirk"/> messages.</summary>
    public static List<string> ContentErrors(string text, string xsd, bool parseDtd = true) =>
        ValidateDirect(text, xsd, parseDtd).Where(f => f.Severity == XmlSeverityType.Error && !IsValidatorQuirk(f.Message)).Select(f => f.Message).ToList();

    /// <summary>
    /// Validates XML text against an official schema with the .NET validator directly. With
    /// <paramref name="parseDtd"/> the internal subset is processed (so declared ICN entities satisfy
    /// <c>xs:ENTITY</c> attributes); without it the text must have no DOCTYPE. A fatal parse error is
    /// returned as one error finding.
    /// </summary>
    public static List<Finding> ValidateDirect(string text, string xsd, bool parseDtd)
    {
        var findings = new List<Finding>();
        var settings = new XmlReaderSettings
        {
            ValidationType = ValidationType.Schema,
            DtdProcessing = parseDtd ? DtdProcessing.Parse : DtdProcessing.Prohibit,
            XmlResolver = null,
            Schemas = SchemaSet(xsd),
        };
        settings.ValidationFlags |= XmlSchemaValidationFlags.ReportValidationWarnings;
        settings.ValidationEventHandler += (_, e) => findings.Add(new Finding(e.Severity, e.Message));
        try
        {
            using var reader = XmlReader.Create(new StringReader(text), settings);
            while (reader.Read()) { }
        }
        catch (XmlException e) { findings.Add(new Finding(XmlSeverityType.Error, e.Message)); }
        return findings;
    }

    // ------------------------------------------------------------------ independent BREX evaluation

    public sealed record BrexVerdict(List<string> Violated, List<string> XPathErrors, List<string> Unevaluated);

    /// <summary>
    /// Evaluates the structure object rules of a BREX module against a document directly: rules in
    /// <c>contextRules</c> without <c>rulesContext</c> or with the document's schema URL; XPath 1.0 with no
    /// prefixes bound; flag 0 → violated when anything matches, 1 → when nothing matches; with
    /// <paramref name="values"/>, a rule with <c>objectValue</c>s is also violated when a matched node's value
    /// matches none of them (flag 0 with <c>objectValue</c>s restricts the values: violated only then, and
    /// never without <paramref name="values"/>; REVIEW-rules F11). Returns the object paths of the violated
    /// and of the unevaluable rules, and of the rules that use XPath 2.0 binding expressions
    /// (<c>for</c>/<c>let</c>/<c>some</c>/<c>every</c>), which XPath 1.0 cannot evaluate but the tool does
    /// (REVIEW-rules F14; covered by BrexConformanceTests).
    /// </summary>
    public static BrexVerdict EvaluateBrex(XmlDocument doc, XmlDocument brex, bool values)
    {
        string schema = doc.DocumentElement?.GetAttribute("noNamespaceSchemaLocation", XmlSchema.InstanceNamespace) ?? "";
        var violated = new List<string>();
        var errors = new List<string>();
        var unevaluated = new List<string>();
        var nav = doc.CreateNavigator()!;
        foreach (XmlElement rule in brex.SelectNodes("//structureObjectRule")!)
        {
            var context = rule.SelectSingleNode("ancestor::contextRules[1]") as XmlElement;
            if (context is null) continue;
            if (context.HasAttribute("rulesContext") && context.GetAttribute("rulesContext") != schema) continue;
            if (rule.SelectSingleNode("objectPath") is not XmlElement pathEl) continue;
            string path = pathEl.InnerText;
            string flag = pathEl.GetAttribute("allowedObjectFlag");
            List<XPathNavigator> matched;
            try
            {
                var expr = XPathExpression.Compile(path);
                if (expr.ReturnType != XPathResultType.NodeSet) { errors.Add(path); continue; }
                matched = nav.Select(expr).Cast<XPathNavigator>().Select(n => n.Clone()).ToList();
            }
            catch (Exception e) when (e is XPathException or ArgumentException or InvalidOperationException)
            {
                (XPath2Binder.IsMatch(path) ? unevaluated : errors).Add(path);
                continue;
            }

            var allowed = rule.SelectNodes("objectValue")!.Cast<XmlElement>().ToList();
            bool restricts = flag == "0" && allowed.Count > 0;
            bool bad = !restricts && flag switch { "0" => matched.Count > 0, "1" => matched.Count == 0, _ => false };
            if (!bad && values && allowed.Count > 0)
                bad = matched.Any(n => !allowed.Any(v => ValuePasses(n.Value, v)));
            if (bad) violated.Add(path);
        }
        return new BrexVerdict(violated, errors, unevaluated);
    }

    private static readonly Regex XPath2Binder = new(@"\b(for|let|some|every)\s+\$", RegexOptions.None, TimeSpan.FromSeconds(5));

    private static bool ValuePasses(string value, XmlElement objectValue)
    {
        string allowed = objectValue.GetAttribute("valueAllowed");
        switch (objectValue.GetAttribute("valueForm"))
        {
            case "range":
                return InSet(value, allowed);
            case "pattern":
                try { return Regex.IsMatch(value, "^(?:" + allowed + ")$", RegexOptions.None, TimeSpan.FromSeconds(5)); }
                catch (ArgumentException) { return false; }
            default:
                return value == allowed;
        }
    }

    /// <summary>S1000D set notation: <c>a|b|c</c>, members possibly ranges <c>x~y</c> (numeric when all parse as numbers).</summary>
    private static bool InSet(string value, string set)
    {
        foreach (var member in set.Split('|'))
        {
            int tilde = member.IndexOf('~');
            if (tilde < 0) { if (member == value) return true; continue; }
            string lo = member[..tilde], hi = member[(tilde + 1)..];
            if (double.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) &&
                double.TryParse(lo, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var l) &&
                double.TryParse(hi, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var h))
            {
                if (v >= l && v <= h) return true;
            }
            else if (string.CompareOrdinal(value, lo) >= 0 && string.CompareOrdinal(value, hi) <= 0) return true;
        }
        return false;
    }

    // ------------------------------------------------------------------ assertions

    /// <summary>Fails with every problem listed (up to a limit) when there are any.</summary>
    public static void AssertNone(IReadOnlyCollection<string> problems, string what)
    {
        if (problems.Count == 0) return;
        Assert.Fail($"{problems.Count} {what}:\n" + string.Join("\n", problems.Take(40)) + (problems.Count > 40 ? "\n…" : ""));
    }

    public static string Name(string path) => Path.GetFileName(path);

    /// <summary>A multiset difference, for comparing message lists.</summary>
    public static List<string> Minus(IEnumerable<string> a, IEnumerable<string> b)
    {
        var counts = b.GroupBy(x => x).ToDictionary(g => g.Key, g => g.Count());
        var rest = new List<string>();
        foreach (var x in a)
        {
            if (counts.TryGetValue(x, out int n) && n > 0) counts[x] = n - 1;
            else rest.Add(x);
        }
        return rest;
    }
}
