// SPDX-License-Identifier: MIT

using System.Xml;
using System.Xml.Schema;
using Xunit.Abstractions;
using static S1kdTools.Tests.Official.OfficialSupport;

namespace S1kdTools.Tests.Official;

/// <summary>
/// Publication modules of the Bike sample sets: flatten (every reference to a data module of the set is
/// inlined) and fmgen on the flattened PMs (well-formed; front-matter data modules regenerated from them
/// stay schema-valid; the generated structure matches the official front-matter samples of the same type).
/// </summary>
public class OfficialPublicationTests(ITestOutputHelper output)
{
    private sealed record DmRef(string Code, bool HasLearnCode, string? Issue, string? Language);

    /// <summary>The data module references of a PM's content (pmEntry descendants), computed directly.</summary>
    private static List<DmRef> PmDmRefs(XmlDocument pm)
    {
        var list = new List<DmRef>();
        foreach (XmlElement r in pm.SelectNodes("//content//pmEntry/dmRef")!)
        {
            var d = (XmlElement)r.SelectSingleNode("dmRefIdent/dmCode")!;
            string A(XmlElement e, string n) => e.GetAttribute(n);
            string code = $"{A(d, "modelIdentCode")}-{A(d, "systemDiffCode")}-{A(d, "systemCode")}-{A(d, "subSystemCode")}{A(d, "subSubSystemCode")}-" +
                          $"{A(d, "assyCode")}-{A(d, "disassyCode")}{A(d, "disassyCodeVariant")}-{A(d, "infoCode")}{A(d, "infoCodeVariant")}-{A(d, "itemLocationCode")}";
            bool learn = A(d, "learnCode").Length > 0;
            if (learn) code += $"-{A(d, "learnCode")}{A(d, "learnEventCode")}";
            string? issue = r.SelectSingleNode("dmRefIdent/issueInfo") is XmlElement i ? $"{A(i, "issueNumber")}-{A(i, "inWork")}" : null;
            string? lang = r.SelectSingleNode("dmRefIdent/language") is XmlElement l ? $"{A(l, "languageIsoCode")}-{A(l, "countryIsoCode")}" : null;
            list.Add(new DmRef(code, learn, issue, lang));
        }
        return list;
    }

    private static bool Present(IEnumerable<string> names, DmRef r) =>
        names.Any(n => n.StartsWith($"DMC-{r.Code}_" + (r.Issue is null ? "" : r.Issue + "_"), StringComparison.OrdinalIgnoreCase) &&
                       (r.Language is null || n.Contains("_" + r.Language, StringComparison.OrdinalIgnoreCase)));

    private static (int Present, int PresentWithLearnCode) Expected(OfficialIssue issue, XmlDocument pm)
    {
        var names = Directory.GetFiles(issue.BikeDir!).Select(Name).ToList();
        var refs = PmDmRefs(pm).Where(r => Present(names, r)).ToList();
        return (refs.Count(r => !r.HasLearnCode), refs.Count(r => r.HasLearnCode));
    }

    [OfficialTheory]
    [InlineData("4.2"), InlineData("5.0"), InlineData("6"), InlineData("7")]
    public void Flatten_EveryBikePm_InlinesTheDataModulesOfTheSet(string issueName)
    {
        var issue = OfficialMaterial.Require(issueName);
        var problems = new List<string>();
        foreach (var pmFile in issue.BikePublicationModules)
        {
            var r = RunIn(issue.BikeDir!, "flatten", "-d", ".", Name(pmFile));
            Assert.Equal(0, r.Exit);
            if (!IsWellFormed(r.Out, out var err)) { problems.Add($"{Name(pmFile)}: output not well-formed: {err}"); continue; }
            var flat = LoadText(r.Out);
            int inlined = flat.SelectNodes("//dmodule")!.Count;
            var (expected, learn) = Expected(issue, Load(pmFile));
            if (inlined != expected + learn) problems.Add($"{Name(pmFile)}: {inlined} data modules inlined, {expected + learn} references ({learn} with a learn code) name a data module of the set; {r.Out.Length} chars, stderr {r.Err[..Math.Min(400, r.Err.Length)]}");
            output.WriteLine($"{Name(pmFile)}: {inlined} data modules inlined; {learn} references with a learn code to modules of the set");
            var simple = RunIn(issue.BikeDir!, "flatten", "-d", ".", "-p", Name(pmFile));
            Assert.Equal(0, simple.Exit);
            Assert.True(IsWellFormed(simple.Out, out err), $"{Name(pmFile)} -p: {err}");
        }
        AssertNone(problems, "flatten problems");
    }

    [OfficialTheory]
    [InlineData("4.2"), InlineData("5.0"), InlineData("6"), InlineData("7")]
    public void Flatten_ResolvesReferencesWithLearnCodes(string issueName)
    {
        var issue = OfficialMaterial.Require(issueName);
        foreach (var pmFile in issue.BikePublicationModules)
        {
            var r = RunIn(issue.BikeDir!, "flatten", "-d", ".", Name(pmFile));
            var (expected, learn) = Expected(issue, Load(pmFile));
            Assert.Equal(expected + learn, LoadText(r.Out).SelectNodes("//dmodule")!.Count);
        }
    }

    /// <summary>
    /// Deliberate deviation (fmgen, nested TOC): the reference program writes a whole TOC
    /// (<c>content/frontMatter/…</c>) inside the <c>tocEntry</c> of an inlined pm, which the frontmatter
    /// schema of 4.2–7 does not allow. Here the inlined publication is one <c>tocEntry</c> with its title and
    /// its entries in order, and the regenerated TOC data module validates against the official schema.
    /// </summary>
    [OfficialTheory]
    [InlineData("4.2"), InlineData("5.0"), InlineData("6"), InlineData("7")]
    public void Fmgen_Toc_OfAFlattenedPmWithAnInlinedPm_IsSchemaValid(string issueName)
    {
        var issue = OfficialMaterial.Require(issueName);
        string pm = issue.BikePublicationModules.Last(p => Name(p).Contains("-LOAP", StringComparison.Ordinal));
        var flat = RunIn(issue.BikeDir!, "flatten", "-d", ".", Name(pm));
        var flatDoc = LoadText(flat.Out);
        var inlined = flatDoc.SelectNodes("//pmEntry/pm")!.Cast<XmlElement>().ToList();
        Assert.True(inlined.Count > 0, "the referenced PM is inlined");
        string flatFile = Path.Combine(TestUtil.TempDir(), "flat.xml");
        File.WriteAllText(flatFile, flat.Out);

        var r = Run("fmgen", "-P", flatFile, "-t", "TOC");
        Assert.Equal(0, r.Exit);
        var toc = LoadText(r.Out);
        Assert.Empty(toc.SelectNodes("//pm")!.Cast<XmlNode>());
        Assert.Empty(toc.SelectNodes("//tocEntry//content | //tocEntry//frontMatter")!.Cast<XmlNode>());
        Assert.Single(toc.SelectNodes("//frontMatterTableOfContent")!.Cast<XmlNode>());
        var seen = new Dictionary<string, int>();
        foreach (var inner in inlined)
        {
            // The inlined publication is an entry titled with its pmTitle (in order: titles may repeat),
            // listing its data modules in order.
            string title = inner.SelectSingleNode("identAndStatusSection/pmAddress/pmAddressItems/pmTitle")!.InnerText;
            int k = seen[title] = seen.GetValueOrDefault(title) + 1;
            var entry = toc.SelectNodes("//tocEntry")!.Cast<XmlElement>().Where(t => t.SelectSingleNode("title")?.InnerText == title).Skip(k - 1).FirstOrDefault();
            Assert.True(entry is not null, $"no tocEntry titled '{title}' (occurrence {k})");
            string Codes(XmlNode n, string path) => string.Join(" ", n.SelectNodes(path)!.Cast<XmlElement>().Select(c => c.GetAttribute("infoCode") + c.GetAttribute("systemCode")));
            Assert.Equal(Codes(inner, "content//pmEntry/dmodule[not(identAndStatusSection/dmStatus/@issueType='deleted')]/identAndStatusSection/dmAddress/dmIdent/dmCode | content//pmEntry/dmRef/dmRefIdent/dmCode"),
                Codes(entry!, ".//tocEntry/dmRef/dmRefIdent/dmCode"));
        }

        // Regenerating the set's TOC data module from this PM gives a schema-valid data module.
        string tocDm = issue.BikeDataModules.First(f => FrontMatterKind(Load(f)) == "frontMatterTableOfContent");
        var regen = Run("fmgen", "-P", flatFile, tocDm);
        Assert.Equal(0, regen.Exit);
        Assert.Empty(ContentErrors(regen.Out, issue.SchemaFor(Load(tocDm))!));
    }

    /// <summary>The built-in front-matter types: info code → type name.</summary>
    private static Dictionary<string, string> FmTypes()
    {
        var r = Run("fmgen", "-.");
        Assert.Equal(0, r.Exit);
        return r.Out.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.Split('\t')).ToDictionary(p => p[0], p => p[1]);
    }

    private static string? FrontMatterKind(XmlDocument doc) =>
        doc.SelectSingleNode("//content/frontMatter/*[1]")?.LocalName;

    [OfficialTheory]
    [InlineData("4.2"), InlineData("5.0"), InlineData("6"), InlineData("7")]
    public void Fmgen_OnFlattenedBikePms_MatchesOfficialFrontMatterStructure(string issueName)
    {
        var issue = OfficialMaterial.Require(issueName);
        var types = FmTypes();
        string work = TestUtil.TempDir();
        var problems = new List<string>();

        // The structure each type has in the official front-matter samples (all issues: the sample sets
        // shipped with an issue are sometimes those of the previous one).
        var sampleKinds = new Dictionary<string, SortedSet<string>>();
        foreach (var f in OfficialMaterial.IssueNames.Select(OfficialMaterial.Issue).Where(i => i is not null).SelectMany(i => i!.FrontMatterFiles))
        {
            XmlDocument d;
            try { d = Load(f); } catch (XmlException) { continue; }
            if (d.SelectSingleNode("//dmIdent/dmCode/@infoCode")?.Value is { } ic && types.TryGetValue(ic, out var t) && FrontMatterKind(d) is { } k)
                (sampleKinds.TryGetValue(t, out var s) ? s : sampleKinds[t] = new SortedSet<string>()).Add(k);
        }

        foreach (var pmFile in issue.BikePublicationModules)
        {
            var flat = RunIn(issue.BikeDir!, "flatten", "-d", ".", Name(pmFile));
            string flatFile = Path.Combine(work, "flat-" + Name(pmFile));
            File.WriteAllText(flatFile, flat.Out);
            foreach (var type in types.Values.Distinct())
            {
                var r = Run("fmgen", "-P", flatFile, "-t", type);
                if (r.Exit != 0) { problems.Add($"{Name(pmFile)} -t {type}: exit {r.Exit}: {r.Err.Trim()}"); continue; }
                if (!IsWellFormed(r.Out, out var err)) { problems.Add($"{Name(pmFile)} -t {type}: not well-formed: {err}"); continue; }
                var content = LoadText(r.Out);
                // Front matter proper (TITLE, TOC, LOEDM, HIGH) is content/frontMatter/<kind>; the lists of
                // abbreviations, terms, … are descriptive content.
                string? kind = content.SelectSingleNode("/content/frontMatter/*[1]")?.LocalName
                               ?? content.SelectSingleNode("/content/description")?.LocalName;
                if (kind is null) problems.Add($"{Name(pmFile)} -t {type}: neither content/frontMatter/* nor content/description in the output");
                else if (sampleKinds.TryGetValue(type, out var official) && !official.Contains(kind))
                    problems.Add($"{Name(pmFile)} -t {type}: generates {kind}, the official samples of {type} use {string.Join("/", official)}");
            }
        }
        output.WriteLine("official sample structure by type: " + string.Join(", ", sampleKinds.Select(kv => $"{kv.Key}={string.Join("/", kv.Value)}")));
        AssertNone(problems, "fmgen problems");
    }

    /// <summary>
    /// Deliberate deviations (fmgen TITLE and TOC): the reference program's title page took a second
    /// <c>issueInfo</c> from a copyright reference, and its TOC wrote empty entries and dangling
    /// <c>applicRefId</c>s, invalid against the 4.2/5.0 schemas. The regenerated title page and TOC validate.
    /// </summary>
    [OfficialTheory]
    [InlineData("4.2"), InlineData("5.0"), InlineData("6"), InlineData("7")]
    public void Fmgen_RegeneratedFrontMatter_IsStrictlyValid(string issueName)
    {
        var issue = OfficialMaterial.Require(issueName);
        string pm = issue.BikePublicationModules.First(p => Name(p).Contains("S1000DBIKE-B6865-EPWG1", StringComparison.Ordinal));
        string flatFile = Path.Combine(TestUtil.TempDir(), "flat.xml");
        File.WriteAllText(flatFile, RunIn(issue.BikeDir!, "flatten", "-d", ".", Name(pm)).Out);
        foreach (var dmFile in issue.BikeDataModules.Where(f => Name(f).Contains("-001A-") || Name(f).Contains("-009A-")))
        {
            var r = Run("fmgen", "-P", flatFile, dmFile);
            var errors = ValidateDirect(r.Out, issue.SchemaFor(Load(dmFile))!, true).Where(f => f.Severity == XmlSeverityType.Error && !IsValidatorQuirk(f.Message));
            Assert.Empty(errors);
        }
    }

    [OfficialTheory]
    [InlineData("4.2"), InlineData("5.0"), InlineData("6"), InlineData("7")]
    public void Fmgen_RegeneratedBikeFrontMatter_StaysSchemaValid(string issueName)
    {
        var issue = OfficialMaterial.Require(issueName);
        var types = FmTypes();
        string work = TestUtil.TempDir();
        var problems = new List<string>();
        int regenerated = 0;
        string pm = issue.BikePublicationModules.First(p => Name(p).Contains("S1000DBIKE", StringComparison.Ordinal) && Name(p).Contains("EPWG1", StringComparison.Ordinal));
        var flat = RunIn(issue.BikeDir!, "flatten", "-d", ".", Name(pm));
        string flatFile = Path.Combine(work, "flat.xml");
        File.WriteAllText(flatFile, flat.Out);

        foreach (var dmFile in issue.BikeDataModules)
        {
            var dm = Load(dmFile);
            if (FrontMatterKind(dm) is null) continue;
            string ic = dm.SelectSingleNode("//dmIdent/dmCode/@infoCode")?.Value ?? "";
            if (!types.ContainsKey(ic)) continue;
            var r = Run("fmgen", "-P", flatFile, dmFile);
            if (r.Exit != 0) { problems.Add($"{Name(dmFile)}: fmgen exit {r.Exit}: {r.Err.Trim()}"); continue; }
            if (!IsWellFormed(r.Out, out var err)) { problems.Add($"{Name(dmFile)}: not well-formed: {err}"); continue; }
            regenerated++;
            var xsd = issue.SchemaFor(dm)!;
            var before = ValidateDirect(File.ReadAllText(dmFile), xsd, true).Where(f => f.Severity == XmlSeverityType.Error && !IsValidatorQuirk(f.Message)).Select(f => f.Message).ToList();
            var after = ValidateDirect(r.Out, xsd, true).Where(f => f.Severity == XmlSeverityType.Error && !IsValidatorQuirk(f.Message)).Select(f => f.Message).ToList();
            var added = Minus(after, before);
            if (added.Count > 0) problems.Add($"{Name(dmFile)} ({types[ic]}): regenerated module has {added.Count} new schema error(s): {string.Join(" | ", added.Distinct())}");
            if (FrontMatterKind(LoadText(r.Out)) != FrontMatterKind(dm))
                problems.Add($"{Name(dmFile)}: regenerated {FrontMatterKind(LoadText(r.Out))}, the shipped module has {FrontMatterKind(dm)}");
        }
        output.WriteLine($"issue {issueName}: {regenerated} front-matter data modules regenerated from {Name(pm)}");
        Assert.True(regenerated > 0, "no front-matter data module of a built-in type in the set");
        AssertNone(problems, "fmgen problems");
    }
}
