// SPDX-License-Identifier: MIT

using System.Xml;
using Xunit.Abstractions;
using static S1kdTools.Tests.Official.OfficialSupport;

namespace S1kdTools.Tests.Official;

/// <summary>
/// brexcheck over the Bike sample sets: the built-in default BREX modules against the official ones, and
/// every object checked against its issue's default BREX and against the BREX it references, compared rule
/// by rule with a direct XPath evaluation of the same rules (<see cref="OfficialSupport.EvaluateBrex"/>).
/// </summary>
public class OfficialBrexTests(ITestOutputHelper output)
{
    /// <summary>The issue a schema URL names, per the default-BREX table (core/brexcheck.md §3.7), for the issues in the material.</summary>
    private static string? IssueOfSchemaUrl(string url) =>
        url.Length == 0 || url.Contains("S1000D_7") ? "7"
        : url.Contains("S1000D_6") ? "6"
        : url.Contains("S1000D_5-0") ? "5.0"
        : url.Contains("S1000D_4-2") ? "4.2"
        : null;

    [OfficialTheory]
    [InlineData("4.2"), InlineData("5.0"), InlineData("6"), InlineData("7")]
    public void EmbeddedDefaultBrex_IsTheOfficialModule(string issueName)
    {
        var issue = OfficialMaterial.Require(issueName);
        string official = issue.DefaultBrex!;
        string fileName = Path.GetFileName(official);
        string code = fileName[..34];
        var embedded = BrexCheck.LoadDefaultBrex(code);
        Assert.NotNull(embedded);

        // The schema URL of the issue's own objects selects this module.
        var dm = Load(issue.BikeDataModules.First());
        Assert.Equal(code, BrexCheck.DefaultBrexDmc(dm));

        string resource = "brexcheck/" + fileName;
        if (EmbeddedResources.Exists(resource))
        {
            Assert.Equal(File.ReadAllBytes(official), EmbeddedResources.ReadBytes(resource));
            output.WriteLine($"{code}: built-in module is byte-identical to the official {fileName}");
        }
        else
        {
            // A different issue/inwork of the same module: report what differs.
            var o = Load(official);
            string Issue(XmlDocument d) => (d.SelectSingleNode("//dmIdent/issueInfo") as XmlElement) is { } e
                ? $"{e.GetAttribute("issueNumber")}-{e.GetAttribute("inWork")}" : "?";
            output.WriteLine($"{code}: built-in is issue {Issue(embedded!)}, official is {Issue(o)}");
            Assert.Fail($"no built-in copy of {fileName} (built-in issue {Issue(embedded!)})");
        }
    }

    /// <summary>Parses a brexcheck -x report into, per document path, its brex elements (path, errors, xpathErrors).</summary>
    private static Dictionary<string, List<(string Brex, List<string> Errors, List<string> XPathErrors)>> ParseReport(string xml)
    {
        var report = new XmlDocument();
        report.LoadXml(xml);
        var result = new Dictionary<string, List<(string, List<string>, List<string>)>>();
        foreach (XmlElement d in report.SelectNodes("/brexCheck/document")!)
        {
            var list = new List<(string, List<string>, List<string>)>();
            foreach (XmlElement b in d.SelectNodes("brex")!)
                list.Add((b.GetAttribute("path"),
                    b.SelectNodes("error/objectPath")!.Cast<XmlElement>().Select(e => e.InnerText).ToList(),
                    b.SelectNodes("xpathError")!.Cast<XmlElement>().Select(e => e.InnerText).ToList()));
            result[d.GetAttribute("path")] = list;
        }
        return result;
    }

    private static void Compare(string name, string brexName, List<string> errors, List<string> xpathErrors, OfficialSupport.BrexVerdict direct, List<string> problems)
    {
        // Rules with XPath 2.0 binding expressions: evaluated by the tool, not by the XPath 1.0 direct evaluation.
        errors = errors.Where(e => !direct.Unevaluated.Contains(e)).ToList();
        if (xpathErrors.Intersect(direct.Unevaluated).FirstOrDefault() is { } binder)
            problems.Add($"{name} vs {brexName}: the tool cannot evaluate an XPath 2.0 binding rule: {binder.ReplaceLineEndings(" ")}");
        var e1 = Minus(errors, direct.Violated);
        var e2 = Minus(direct.Violated, errors);
        if (e1.Count + e2.Count > 0)
            problems.Add($"{name} vs {brexName}: tool-only violations [{string.Join(" | ", e1.Take(3)).ReplaceLineEndings(" ")}], direct-only [{string.Join(" | ", e2.Take(3)).ReplaceLineEndings(" ")}]");
        var x1 = Minus(xpathErrors, direct.XPathErrors);
        var x2 = Minus(direct.XPathErrors, xpathErrors);
        if (x1.Count + x2.Count > 0)
            problems.Add($"{name} vs {brexName}: xpathErrors differ: tool-only {x1.Count}, direct-only {x2.Count} (first: {(x1.Concat(x2).First()).ReplaceLineEndings(" ")})");
    }

    [OfficialTheory]
    [InlineData("4.2"), InlineData("5.0"), InlineData("6"), InlineData("7")]
    public void DefaultBrex_EveryBikeObject_AgreesWithDirectEvaluation(string issueName)
    {
        var issue = OfficialMaterial.Require(issueName);
        var files = issue.BikeXml.Select(Name).ToList();
        var r = RunIn(issue.BikeDir!, "brexcheck", ["-B", "-c", "-x", .. files]);
        Assert.True(r.Exit is 0 or 1, $"brexcheck exit {r.Exit}: {r.Err}");
        Assert.Equal("", r.Err);
        var report = ParseReport(r.Out);

        var problems = new List<string>();
        int failing = 0, violations = 0, xpathErrors = 0;
        foreach (var name in files)
        {
            if (!report.TryGetValue(name, out var brexes)) { problems.Add($"{name}: not in the report"); continue; }
            var doc = Load(Path.Combine(issue.BikeDir!, name));
            string url = doc.DocumentElement!.GetAttribute("noNamespaceSchemaLocation", "http://www.w3.org/2001/XMLSchema-instance");
            string? brexIssue = IssueOfSchemaUrl(url);
            Assert.Single(brexes);
            if (brexIssue is null || OfficialMaterial.Issue(brexIssue)?.DefaultBrex is not { } brexFile)
            {
                output.WriteLine($"{name}: schema {url} is outside the material; not compared");
                continue;
            }
            Assert.Equal(Path.GetFileName(brexFile)[..34], brexes[0].Brex);
            var direct = EvaluateBrex(doc, Load(brexFile), values: true);
            Compare(name, brexes[0].Brex, brexes[0].Errors, brexes[0].XPathErrors, direct, problems);
            if (brexes[0].Errors.Count > 0) failing++;
            violations += brexes[0].Errors.Count;
            xpathErrors += brexes[0].XPathErrors.Count;
        }
        Assert.Equal(failing > 0 ? 1 : 0, r.Exit);
        output.WriteLine($"issue {issueName}: {files.Count} objects against the default BREX (-c): {failing} with violations ({violations} in all), {xpathErrors} xpathErrors");
        AssertNone(problems, "disagreements");
    }

    [OfficialTheory]
    [InlineData("4.2"), InlineData("5.0"), InlineData("6"), InlineData("7")]
    public void ReferencedBrex_EveryBikeDataModule_AgreesWithDirectEvaluation(string issueName)
    {
        // No -b/-B: each object's brexDmRef is looked up in the Bike folder (-d), then the built-ins.
        var issue = OfficialMaterial.Require(issueName);
        var files = issue.BikeDataModules.Select(Name).ToList();
        var r = RunIn(issue.BikeDir!, "brexcheck", ["-x", "-d", ".", .. files]);
        Assert.True(r.Exit is 0 or 1 or 3, $"brexcheck exit {r.Exit}: {r.Err}");
        if (r.Exit == 3) Assert.Fail($"a referenced BREX was not found: {r.Err}");
        var report = ParseReport(r.Out);

        var problems = new List<string>();
        var usedBrex = new SortedSet<string>(StringComparer.Ordinal);
        int compared = 0;
        foreach (var name in files)
        {
            if (!report.TryGetValue(name, out var brexes))
            {
                if (!r.Err.Contains(name)) problems.Add($"{name}: neither in the report nor warned about");
                continue;
            }
            var doc = Load(Path.Combine(issue.BikeDir!, name));
            foreach (var (brexPath, errors, xerrs) in brexes)
            {
                usedBrex.Add(brexPath);
                string? file = File.Exists(Path.Combine(issue.BikeDir!, brexPath)) ? Path.Combine(issue.BikeDir!, brexPath)
                    : brexPath.StartsWith("DMC-S1000D-", StringComparison.Ordinal)
                        ? OfficialMaterial.IssueNames.Select(OfficialMaterial.Issue).FirstOrDefault(i => i?.DefaultBrex is { } b && Path.GetFileName(b).StartsWith(brexPath[..34], StringComparison.Ordinal))?.DefaultBrex
                        : null;
                if (file is null) { output.WriteLine($"{name}: BREX {brexPath} is not in the material; not compared"); continue; }
                Compare(name, brexPath, errors, xerrs, EvaluateBrex(doc, Load(file), values: false), problems);
                compared++;
            }
        }
        output.WriteLine($"issue {issueName}: {files.Count} data modules, {compared} (object, BREX) pairs compared; BREX used: {string.Join(", ", usedBrex)}");
        if (r.Err.Length > 0) output.WriteLine("stderr:\n" + r.Err);
        AssertNone(problems, "disagreements");
    }
}
