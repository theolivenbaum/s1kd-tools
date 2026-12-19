// SPDX-License-Identifier: MIT

using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.XPath;
using Xunit.Abstractions;
using static S1kdTools.Tests.Official.OfficialSupport;

namespace S1kdTools.Tests.Official;

/// <summary>
/// SNS and units of measure against the official material. The Example SNS are shipped as PDF only, so
/// their system breakdown is read from the PDF text (with pdfdump), turned into a BREX's snsRules, and
/// printed with sns. The built-in maintained SNS are compared with the specification text, and the built-in
/// unit conversions with the official unit-of-measure dictionary (reported where they differ).
/// </summary>
public class OfficialSnsUomTests(ITestOutputHelper output)
{
    private static string Normalize(string s) => Regex.Replace(s, @"\s+", " ").Trim();

    /// <summary>The "System X - Title" entries of an Example SNS document's table of contents.</summary>
    private static List<(string Code, string Title)> ExampleSystems(string pdf)
    {
        var r = Run("pdfdump", "-x", pdf);
        Assert.True(r.Exit == 0, $"pdfdump {Name(pdf)}: exit {r.Exit}: {r.Err}");
        var list = new List<(string, string)>();
        foreach (Match m in Regex.Matches(r.Out, @"^(?:[\d.]+\s+)?System ([A-Z0-9]{1,3}) - (.+?)\s*\.{3,}\s*\d+\s*$", RegexOptions.Multiline))
            if (!list.Any(x => x.Item1 == m.Groups[1].Value)) list.Add((m.Groups[1].Value, Normalize(m.Groups[2].Value)));
        return list;
    }

    private static string SnsBrex(IEnumerable<(string Code, string Title)> systems)
    {
        var sb = new System.Text.StringBuilder();
        sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?><dmodule><identAndStatusSection><dmAddress><dmIdent>")
          .Append("<dmCode modelIdentCode=\"EX\" systemDiffCode=\"A\" systemCode=\"00\" subSystemCode=\"0\" subSubSystemCode=\"0\" assyCode=\"00\" disassyCode=\"00\" disassyCodeVariant=\"A\" infoCode=\"022\" infoCodeVariant=\"A\" itemLocationCode=\"D\"/>")
          .Append("<language languageIsoCode=\"en\" countryIsoCode=\"US\"/><issueInfo issueNumber=\"001\" inWork=\"00\"/></dmIdent></dmAddress></identAndStatusSection>")
          .Append("<content><brex><snsRules><snsDescr>");
        foreach (var (code, title) in systems)
            sb.Append("<snsSystem><snsCode>").Append(System.Security.SecurityElement.Escape(code)).Append("</snsCode><snsTitle>")
              .Append(System.Security.SecurityElement.Escape(title)).Append("</snsTitle></snsSystem>");
        sb.Append("</snsDescr></snsRules></brex></content></dmodule>");
        return sb.ToString();
    }

    [OfficialTheory]
    [InlineData("4.2"), InlineData("5.0"), InlineData("6"), InlineData("7")]
    public void ExampleSns_SystemBreakdownPrintsAsAnOutline(string issueName)
    {
        var issue = OfficialMaterial.Require(issueName);
        var pdfs = issue.ExampleSnsPdfs;
        Assert.NotEmpty(pdfs);
        var problems = new List<string>();
        int documents = 0, systems = 0;
        foreach (var pdf in pdfs)
        {
            var entries = ExampleSystems(pdf);
            if (entries.Count == 0) { output.WriteLine($"{Name(pdf)}: no 'System X - title' entries in its table of contents"); continue; }
            documents++;
            systems += entries.Count;
            string brex = Path.Combine(TestUtil.TempDir(), "DMC-EX-A-00-00-00-00A-022A-D_001-00_EN-US.XML");
            File.WriteAllText(brex, SnsBrex(entries));
            var r = Run("sns", "-p", brex);
            if (r.Exit != 0) { problems.Add($"{Name(pdf)}: sns -p exit {r.Exit}: {r.Err.Trim()}"); continue; }
            var lines = r.Out.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            var expected = entries.Select(e => $"{e.Code} - {e.Title}").ToList();
            if (!lines.SequenceEqual(expected))
                problems.Add($"{Name(pdf)}: sns -p printed [{string.Join(" | ", lines.Take(4))}…], the document lists [{string.Join(" | ", expected.Take(4))}…]");
        }
        output.WriteLine($"issue {issueName}: {pdfs.Count} Example SNS documents, {documents} with a system table of contents, {systems} systems");
        Assert.True(documents > 0, "no Example SNS document had a readable table of contents");
        AssertNone(problems, "sns problems");
    }

    private static readonly string[] Maintained =
    [
        "Generic", "Support and training equipment", "Ordnance", "General communications",
        "Air vehicle, engines and equipment", "Tactical missiles", "General surface vehicles", "General sea vehicles",
    ];

    [OfficialFact]
    public void MaintainedSns_SystemTitlesAgreeWithTheSpecification()
    {
        // Report, not assert entry by entry: the built-in tables are the upstream tool's data, which may
        // follow another issue of the specification, and the Issue 7 document reproduces only some of the
        // maintained SNS. Asserted: the Generic SNS's system titles are found verbatim.
        var issue = OfficialMaterial.Require("7");
        if (issue.SpecText is not { } textFile) { output.WriteLine("no specification text for issue 7; nothing compared"); return; }
        string text = Normalize(File.ReadAllText(textFile));
        int found = 0, total = 0, genericFound = 0, genericTotal = 0;
        foreach (var name in Maintained)
        {
            string dir = TestUtil.TempDir();
            var made = RunIn(dir, "newdm", "-T", "brex", "-M", name, "-#", "EX-A-00-00-00-00A-022A-D");
            Assert.True(made.Exit == 0, $"newdm -M {name}: {made.Err}");
            var r = Run("sns", "-p", Directory.GetFiles(dir).Single());
            Assert.Equal(0, r.Exit);
            var systems = r.Out.Split('\n', StringSplitOptions.RemoveEmptyEntries).Where(l => !l.StartsWith(' ')).ToList();
            var missing = systems.Where(l => !text.Contains("System " + Normalize(l), StringComparison.Ordinal)).ToList();
            found += systems.Count - missing.Count;
            total += systems.Count;
            if (name == "Generic") { genericFound = systems.Count - missing.Count; genericTotal = systems.Count; }
            output.WriteLine($"{name}: {systems.Count - missing.Count}/{systems.Count} system titles found in the Issue 7 text" +
                             (missing.Count > 0 ? "; not found: " + string.Join(" | ", missing.Take(8)) : ""));
        }
        Assert.True(total > 0);
        output.WriteLine($"in all: {found}/{total} (the Issue 7 document does not reproduce every maintained SNS table)");
        Assert.True(genericFound * 10 >= genericTotal * 8, $"only {genericFound} of {genericTotal} Generic SNS system titles appear in the specification");
    }

    // ------------------------------------------------------------------ units of measure

    private sealed record OfficialUnit(string Symbol, string Base, Func<double, double> ToBase, Func<double, double> FromBase);

    private static Dictionary<string, OfficialUnit> OfficialUnits(string file)
    {
        var doc = new XmlDocument();
        doc.Load(file);
        var ns = new XmlNamespaceManager(doc.NameTable);
        ns.AddNamespace("u", "http://www.posc.org/schemas");
        double D(XmlNode n, string path) => double.Parse(n.SelectSingleNode(path, ns)!.InnerText.Trim(), CultureInfo.InvariantCulture);
        var units = new Dictionary<string, OfficialUnit>(StringComparer.Ordinal);
        foreach (XmlElement u in doc.SelectNodes("//u:UnitOfMeasure", ns)!)
        {
            string symbol = u.GetAttribute("annotation");
            if (symbol.Length == 0) continue;
            if (u.SelectSingleNode("u:BaseUnit", ns) is not null)
                units.TryAdd(symbol, new OfficialUnit(symbol, symbol, x => x, x => x));
            else if (u.SelectSingleNode("u:ConversionToBaseUnit", ns) is XmlElement c)
            {
                string b = c.GetAttribute("baseUnit");
                if (c.SelectSingleNode("u:Factor", ns) is { } f)
                {
                    double k = double.Parse(f.InnerText.Trim(), CultureInfo.InvariantCulture);
                    units.TryAdd(symbol, new OfficialUnit(symbol, b, x => x * k, y => y / k));
                }
                else if (c.SelectSingleNode("u:Fraction", ns) is { } fr)
                {
                    double k = D(fr, "u:Numerator") / D(fr, "u:Denominator");
                    units.TryAdd(symbol, new OfficialUnit(symbol, b, x => x * k, y => y / k));
                }
                else if (c.SelectSingleNode("u:Formula", ns) is { } fo)
                {
                    double A = D(fo, "u:A"), B = D(fo, "u:B"), C = D(fo, "u:C"), Dd = D(fo, "u:D");
                    units.TryAdd(symbol, new OfficialUnit(symbol, b, x => (A + B * x) / (C + Dd * x), y => (C * y - A) / (B - Dd * y)));
                }
            }
        }
        return units;
    }

    private static double EvalFormula(string formula, double value)
    {
        // The .uom formula language is XPath 1.0 arithmetic plus exponent literals (uom.md §4.2) and $pi.
        string Plain(double d) => d.ToString("0.############################", CultureInfo.InvariantCulture);
        string expr = Regex.Replace(formula, @"\d+(?:\.\d+)?[eE][+-]?\d+", m => Plain(double.Parse(m.Value, CultureInfo.InvariantCulture)))
            .Replace("$pi", "3.14159265359")
            .Replace("$value", "(" + Plain(value) + ")");
        var nav = new XmlDocument().CreateNavigator()!;
        return Convert.ToDouble(nav.Evaluate(expr), CultureInfo.InvariantCulture);
    }

    [OfficialTheory]
    [InlineData("4.2"), InlineData("5.0"), InlineData("6"), InlineData("7")]
    public void Uom_BuiltInConversions_AgainstTheOfficialUnitDictionary(string issueName)
    {
        var issue = OfficialMaterial.Require(issueName);
        var units = OfficialUnits(issue.Units!);
        Assert.True(units.Count > 500, $"only {units.Count} units read from {issue.Units}");

        var dump = Run("uom", "-,");
        Assert.Equal(0, dump.Exit);
        var uom = LoadText(dump.Out);
        var unknown = new SortedSet<string>(StringComparer.Ordinal);
        var differing = new List<string>();
        int compared = 0, agreeing = 0;
        foreach (XmlElement c in uom.SelectNodes("//convert[@formula]")!)
        {
            string from = c.GetAttribute("from"), to = c.GetAttribute("to"), formula = c.GetAttribute("formula");
            if (!units.TryGetValue(from, out var f)) { unknown.Add(from); continue; }
            if (!units.TryGetValue(to, out var t)) { unknown.Add(to); continue; }
            if (f.Base != t.Base) { differing.Add($"{from}→{to}: different base units ({f.Base}, {t.Base})"); continue; }
            compared++;
            bool ok = true;
            foreach (double x in new[] { 1.0, 10.0, 123.5 })
            {
                double want = t.FromBase(f.ToBase(x)), got = EvalFormula(formula, x);
                if (Math.Abs(got - want) > 1e-4 * Math.Max(1, Math.Abs(want))) { ok = false; differing.Add($"{from}→{to} at {x}: built-in {got:G6}, official {want:G6} ({formula})"); break; }
            }
            if (ok) agreeing++;
        }
        output.WriteLine($"issue {issueName}: {units.Count} official units; {compared} built-in conversions compared, {agreeing} agree");
        if (unknown.Count > 0) output.WriteLine($"built-in unit symbols not in the official dictionary: {string.Join(" ", unknown)}");
        foreach (var d in differing) output.WriteLine("  differs: " + d);
        Assert.True(compared > 0);
        Assert.True(agreeing * 10 >= compared * 8, $"only {agreeing} of {compared} built-in conversions agree with the official dictionary");
    }

    // Deliberate deviation (uom, REVIEW-data F07): the reference program's table has these wrong (cm4↔in4 off by
    // a factor of 10, lbf/ft↔lbf/in inverted, per-degree and difference temperatures with offsets, mg→tonUS).
    [OfficialTheory]
    [InlineData("cm4", "in4"), InlineData("in4", "cm4"), InlineData("lbf/ft", "lbf/in"), InlineData("lbf/in", "lbf/ft"),
     InlineData("1/degC", "1/K"), InlineData("1/degF", "1/degC"), InlineData("ddegC", "ddegF"), InlineData("ddegF", "ddegK"),
     InlineData("mg", "tonUS")]
    public void Uom_BuiltInConversion_EqualsTheOfficialDictionary(string from, string to)
    {
        var units = OfficialUnits(OfficialMaterial.Require("7").Units!);
        var formula = ((XmlElement)LoadText(Run("uom", "-,").Out).SelectSingleNode($"//convert[@from='{from}' and @to='{to}']")!).GetAttribute("formula");
        foreach (double x in new[] { 1.0, 10.0 })
            Assert.Equal(units[to].FromBase(units[from].ToBase(x)), EvalFormula(formula, x), 4);
    }

    [OfficialTheory]
    [InlineData("4.2"), InlineData("5.0"), InlineData("6"), InlineData("7")]
    public void Uom_PresetsOverEveryBikeDataModule_GiveWellFormedOutput(string issueName)
    {
        var issue = OfficialMaterial.Require(issueName);
        var problems = new List<string>();
        int changed = 0;
        foreach (var dm in issue.BikeDataModules)
        {
            string before = File.ReadAllText(dm);
            foreach (var opts in new[] { new[] { "-s", "SI" }, ["-s", "US", "-d"], ["-p", "SI"] })
            {
                var r = Run("uom", [.. opts, dm]);
                if (r.Exit != 0) { problems.Add($"{Name(dm)} {string.Join(" ", opts)}: exit {r.Exit}: {r.Err.Trim()}"); continue; }
                if (!IsWellFormed(r.Out, out var err)) problems.Add($"{Name(dm)} {string.Join(" ", opts)}: not well-formed: {err}");
                else if (opts[0] == "-s" && opts[1] == "SI" && Normalize(r.Out) != Normalize(before)) changed++;
            }
        }
        output.WriteLine($"issue {issueName}: {changed} data modules changed by -s SI");
        AssertNone(problems, "uom problems");
    }
}
