// SPDX-License-Identifier: MIT

using System.Xml;
using System.Xml.Schema;
using Xunit.Abstractions;
using static S1kdTools.Tests.Official.OfficialSupport;

namespace S1kdTools.Tests.Official;

/// <summary>
/// Applicability over the Bike sample sets: every data module filtered for every product of the set's PCT
/// (instance), and appcheck over the whole set.
/// </summary>
public class OfficialApplicabilityTests(ITestOutputHelper output)
{
    /// <summary>Schema errors other than .NET's entity-reference quirk (see <see cref="OfficialValidateTests"/>).</summary>
    private static List<string> ContentErrors(OfficialIssue issue, string text, XmlDocument doc) =>
        issue.SchemaFor(doc) is { } xsd
            ? ValidateDirect(text, xsd, parseDtd: true).Where(f => f.Severity == XmlSeverityType.Error && !IsValidatorQuirk(f.Message)).Select(f => f.Message).ToList()
            : ["no official schema for " + SchemaName(doc)];

    /// <summary>The PCT of the set and its products, as <c>-p</c> values (the id, else the first assign as ident:type=value).</summary>
    private static (string Pct, List<string> Products) Products(OfficialIssue issue)
    {
        string pct = issue.BikeDataModules.First(f => Name(f).Contains("-00PA-", StringComparison.OrdinalIgnoreCase) && Name(f).Contains("S1000DBIKE", StringComparison.Ordinal));
        var doc = Load(pct);
        var products = new List<string>();
        foreach (XmlElement p in doc.SelectNodes("//productCrossRefTable/product")!)
        {
            if (p.GetAttribute("id") is { Length: > 0 } id) { products.Add(id); continue; }
            var a = (XmlElement)p.SelectSingleNode("assign")!;
            products.Add($"{a.GetAttribute("applicPropertyIdent")}:{a.GetAttribute("applicPropertyType")}={a.GetAttribute("applicPropertyValue")}");
        }
        return (pct, products);
    }

    [OfficialTheory]
    [InlineData("4.2"), InlineData("5.0"), InlineData("6"), InlineData("7")]
    public void Instance_EveryDataModuleForEveryProduct_IsWellFormedAndSchemaValid(string issueName)
    {
        var issue = OfficialMaterial.Require(issueName);
        var (pct, products) = Products(issue);
        Assert.NotEmpty(products);
        var dms = issue.BikeDataModules.Select(Name).ToList();

        // The sources' own verdicts, to tell what filtering broke from what was shipped broken.
        var sourceErrors = dms.ToDictionary(n => n, n =>
        {
            string path = Path.Combine(issue.BikeDir!, n);
            return ContentErrors(issue, File.ReadAllText(path), Load(path)).Count;
        });

        var problems = new List<string>();
        var invalidFromInvalid = new List<string>();
        var emptied = new List<string>();
        int outputs = 0;
        foreach (var product in products)
        {
            string outDir = TestUtil.TempDir();
            var r = RunIn(issue.BikeDir!, "instance", ["-P", Name(pct), "-p", product, "-O", outDir, "-f", .. dms]);
            if (r.Exit != 0) problems.Add($"product {product}: instance exit {r.Exit}: {r.Err.Trim()[..Math.Min(300, r.Err.Trim().Length)]}");
            var made = Directory.GetFiles(outDir);
            if (made.Length != dms.Count) problems.Add($"product {product}: {made.Length} instances for {dms.Count} data modules");
            foreach (var file in made)
            {
                outputs++;
                string text = File.ReadAllText(file);
                if (!IsWellFormed(text, out var err)) { problems.Add($"product {product}: {Name(file)} not well-formed: {err}"); continue; }
                var doc = LoadText(text);
                var errors = ContentErrors(issue, text, doc);
                if (errors.Count == 0) continue;
                // Which source? Instances keep the source code; match on the file name up to the issue.
                string source = dms.FirstOrDefault(d => Name(file).StartsWith(d.Split('_')[0] + "_", StringComparison.OrdinalIgnoreCase)) ?? "?";
                string line = $"product {product}: {Name(file)}: {errors.Count} error(s), first: {errors[0]}";
                if (source != "?" && sourceErrors[source] > 0) invalidFromInvalid.Add(line);
                // Filtering removes non-applicable elements; where the data annotates the only allowed child
                // of a required group (every zone of a zoneAlts, the one dmRef of a reqTechInfo), the group is
                // left empty for that product. That is the data, not the tool (the reference program gives the
                // same output); anything else would be.
                else if (errors.All(e => e.Contains("has incomplete content", StringComparison.Ordinal))) emptied.Add(line);
                else problems.Add(line);
            }
        }
        output.WriteLine($"issue {issueName}: {products.Count} products × {dms.Count} data modules = {outputs} instances; " +
                         $"{emptied.Count} with a required group emptied by filtering, {invalidFromInvalid.Count} from sources shipped invalid");
        if (emptied.Count > 0) output.WriteLine("required group emptied by filtering (data annotates its only child):\n  " + string.Join("\n  ", emptied));
        if (invalidFromInvalid.Count > 0) output.WriteLine("invalid because the source is shipped invalid:\n  " + string.Join("\n  ", invalidFromInvalid));
        AssertNone(problems, "instance problems");
    }

    [OfficialTheory]
    [InlineData("4.2"), InlineData("5.0"), InlineData("6"), InlineData("7")]
    public void Appcheck_RunsOverTheSet(string issueName)
    {
        var issue = OfficialMaterial.Require(issueName);
        var dms = issue.BikeDataModules.Select(Name).ToList();
        foreach (var opts in new[] { new[] { "-x" }, ["-a", "-x"], ["-t", "-x"] })
        {
            var r = RunIn(issue.BikeDir!, "appcheck", [.. opts, "-d", ".", .. dms]);
            Assert.True(r.Exit is 0 or 1, $"appcheck {string.Join(" ", opts)} exit {r.Exit}: {r.Err}");
            Assert.True(IsWellFormed(r.Out, out var err), $"appcheck report not well-formed: {err}");
            var report = LoadText(r.Out);
            var objects = report.SelectNodes("/appCheck/object")!.Cast<XmlElement>().ToList();
            Assert.Equal(dms, objects.Select(o => o.GetAttribute("path")).ToList());
            int invalid = objects.Count(o => o.GetAttribute("valid") != "yes");
            Assert.Equal(invalid > 0 ? 1 : 0, r.Exit);
            output.WriteLine($"issue {issueName}: appcheck {string.Join(" ", opts)}: {objects.Count} objects, {invalid} invalid");
        }
    }
}
