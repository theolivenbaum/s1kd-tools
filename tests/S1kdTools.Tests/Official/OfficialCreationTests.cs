// SPDX-License-Identifier: MIT

using System.Xml;
using System.Xml.Linq;
using System.Xml.Schema;
using Xunit.Abstractions;
using static S1kdTools.Tests.Official.OfficialSupport;

namespace S1kdTools.Tests.Official;

/// <summary>
/// The creation tools against the official schemas: for each issue, every built-in data module template
/// (newdm -T for each template newdm dumps) and every other object kind (newpm, newcom, newddn, newdml,
/// newimf, newsmc, newupf) is created for that issue and validated against that issue's official schema.
/// </summary>
public class OfficialCreationTests(ITestOutputHelper output)
{
    private static List<string> Errors(OfficialIssue issue, string file, out string? schema)
    {
        var doc = Load(file);
        schema = SchemaName(doc);
        var xsd = issue.SchemaFor(doc);
        if (xsd is null) return [$"no official schema for '{schema}'"];
        return ContentErrors(File.ReadAllText(file), xsd);
    }

    /// <summary>.NET validator quirks in the output (reported: they make the validate tool call the object invalid).</summary>
    private static int Quirks(OfficialIssue issue, string file) =>
        issue.SchemaFor(Load(file)) is { } xsd
            ? ValidateDirect(File.ReadAllText(file), xsd, true).Count(f => f.Severity == XmlSeverityType.Error && IsValidatorQuirk(f.Message))
            : 0;

    private static string Create(string tool, params string[] args)
    {
        string dir = TestUtil.TempDir();
        var r = RunIn(dir, tool, [.. args, "-v"]);
        Assert.True(r.Exit == 0, $"{tool} {string.Join(" ", args)}: exit {r.Exit}: {r.Err}");
        var made = Directory.GetFiles(dir);
        Assert.True(made.Length == 1, $"{tool} {string.Join(" ", args)}: {made.Length} files");
        return made[0];
    }

    public static string[] TemplateTypes()
    {
        string dir = TestUtil.TempDir();
        var r = Run("newdm", "-~", dir);
        Assert.Equal(0, r.Exit);
        return Directory.GetFiles(dir, "*.xml").Select(f => Path.GetFileNameWithoutExtension(f)!).Order(StringComparer.Ordinal).ToArray();
    }

    /// <summary>
    /// A skeleton's placeholder: a required container left empty for the author to fill
    /// (commonRepository, refs, frontMatter, productCrossRefTable, pmEntry, scoEntry, …). Which skeletons
    /// may be such placeholders is asserted exactly by the strict tests below.
    /// </summary>
    private static bool IsPlaceholder(string message) => message.Contains("has incomplete content", StringComparison.Ordinal);

    /// <summary>
    /// The skeletons that stay invalid on purpose, a documented exception (PROGRESS.md, creation tools):
    /// their schema needs a reference, a code or a value that cannot be left empty — container (refs),
    /// prdcrossreftable (assign), frontmatter (title page pmCode, list entries), comrep and techrep
    /// (identified repository entries), and the condcrossreftable of 3.0/4.0 (condType needs an
    /// enumeration with a value list). Every other template must be strictly valid.
    /// </summary>
    private static bool InvalidSkeleton(string issue, string type) =>
        type is "container" or "prdcrossreftable" or "frontmatter" or "comrep" or "techrep" ||
        (type == "condcrossreftable" && issue is "3.0" or "4.0");

    [OfficialTheory]
    [InlineData("3.0"), InlineData("4.0"), InlineData("4.1"), InlineData("4.2"), InlineData("5.0"), InlineData("6"), InlineData("7")]
    public void Newdm_EveryTemplate_IsStrictlyValid(string issueName)
    {
        var issue = OfficialMaterial.Require(issueName);
        var problems = new List<string>();
        int strict = 0;
        foreach (var type in TemplateTypes().Where(t => issue.Schema(t + ".xsd") is not null))
        {
            var errors = Errors(issue, Create("newdm", "-$", issueName, "-T", type, "-#", "EX-A-00-00-00-00A-040A-D"), out _);
            if (InvalidSkeleton(issueName, type))
            {
                // The exception list stays exact: a skeleton that becomes valid must leave it.
                if (errors.Count == 0) problems.Add($"-T {type}: valid now, remove it from the documented exceptions");
                else output.WriteLine($"-T {type}: invalid skeleton (documented): {errors[0]}");
            }
            else if (errors.Count > 0) problems.Add($"-T {type}: {string.Join(" | ", errors.Distinct().Take(3))}");
            else strict++;
        }
        output.WriteLine($"issue {issueName}: {strict} templates strictly valid");
        Assert.True(strict > 0);
        AssertNone(problems, "templates");
    }

    /// <summary>newpm, newdml and newsmc without objects: their empty entry needs a reference (documented exception).</summary>
    [OfficialTheory]
    [InlineData("4.2"), InlineData("5.0"), InlineData("6"), InlineData("7")]
    public void ObjectsWithoutEntries_AreTheDocumentedInvalidSkeletons(string issueName)
    {
        var issue = OfficialMaterial.Require(issueName);
        foreach (var (tool, code) in new[] { ("newpm", "EX-12345-00001-00"), ("newdml", "EX-12345-C-2026-00001"), ("newsmc", "EX-12345-00001-00") })
        {
            var errors = Errors(issue, Create(tool, "-$", issueName, "-#", code), out _);
            Assert.True(errors.Count > 0 && errors.All(IsPlaceholder), $"{tool}: {string.Join(" | ", errors.Take(3))}");
        }
    }

    [OfficialTheory]
    [InlineData("4.2"), InlineData("5.0"), InlineData("6"), InlineData("7")]
    public void Newdm_EveryTemplate_ValidatesAgainstTheIssueSchema(string issueName)
    {
        var issue = OfficialMaterial.Require(issueName);
        var problems = new List<string>();
        var skeletons = new List<string>();
        var types = TemplateTypes();
        Assert.NotEmpty(types);
        int valid = 0;
        foreach (var type in types)
        {
            if (issue.Schema(type + ".xsd") is null)
            {
                // A template whose schema the issue does not have (techrep: 2.3–4.0 only) must be refused.
                var refused = RunIn(TestUtil.TempDir(), "newdm", "-$", issueName, "-T", type, "-#", "EX-A-00-00-00-00A-040A-D");
                if (refused.Exit == 0) problems.Add($"-T {type}: created, but issue {issueName} has no {type}.xsd");
                else output.WriteLine($"-T {type}: refused for issue {issueName} ({refused.Err.Trim()}), which has no {type}.xsd");
                continue;
            }
            string file = Create("newdm", "-$", issueName, "-T", type, "-#", "EX-A-00-00-00-00A-040A-D");
            var errors = Errors(issue, file, out var schema);
            if (!string.Equals(schema, type + ".xsd", StringComparison.OrdinalIgnoreCase))
                output.WriteLine($"-T {type}: schema {schema}");
            if (errors.Count == 0) valid++;
            else if (errors.All(IsPlaceholder)) skeletons.Add($"-T {type}: {errors[0]}");
            else problems.Add($"-T {type} ({schema}): {errors.Count} error(s): {string.Join(" | ", errors.Distinct().Take(3))}");
        }
        output.WriteLine($"issue {issueName}: {valid}/{types.Length} data module templates valid, {skeletons.Count} with an empty required container (documented exceptions: see the strict test)");
        foreach (var s in skeletons) output.WriteLine("  " + s);
        AssertNone(problems, "invalid new data modules");
    }

    [OfficialTheory]
    [InlineData("4.2"), InlineData("5.0"), InlineData("6"), InlineData("7")]
    public void OtherCreationTools_ValidateAgainstTheIssueSchema(string issueName)
    {
        var issue = OfficialMaterial.Require(issueName);
        var problems = new List<string>();
        // PMs and DMLs need entries to be valid: give them a data module (without one, the skeleton's empty
        // pmEntry/dmlContent is invalid by design, as the reference program's is).
        string src = Create("newdm", "-$", issueName, "-T", "descript", "-#", "EX-A-00-00-00-00A-040A-D", "-n", "001", "-w", "00");
        var made = new List<(string What, string File)>
        {
            ("newpm", Create("newpm", "-$", issueName, "-#", "EX-12345-00001-00", src)),
            ("newcom", Create("newcom", "-$", issueName, "-#", "EX-12345-2026-00001-Q")),
            ("newddn", Create("newddn", "-$", issueName, "-#", "EX-12345-54321-2026-00001")),
            ("newdml", Create("newdml", "-$", issueName, "-#", "EX-12345-C-2026-00001", src)),
            ("newimf", Create("newimf", "-$", issueName, "ICN-EX-A-000000-A-12345-00001-A-01-1.PNG")),
            ("newsmc", Create("newsmc", "-$", issueName, "-#", "EX-12345-00001-00")),
        };

        // newupf: from two issues of a CIR. A comrep skeleton gets a tool repository; the target copy adds a
        // tool, so there is a real change (identical inputs are refused: REVIEW-rules F17).
        string cirSrc = Create("newdm", "-$", issueName, "-T", "comrep", "-#", "EX-A-00-00-00-00A-00ZA-D", "-n", "001", "-w", "00");
        string cirTgt = Path.Combine(TestUtil.TempDir(), Path.GetFileName(cirSrc).Replace("_001-00_", "_002-00_"));
        WithTools(cirSrc, cirSrc, "T1");
        WithTools(cirSrc, cirTgt, "T1", "T2");
        string upfDir = TestUtil.TempDir();
        var upf = RunIn(upfDir, "newupf", "-$", issueName, cirSrc, cirTgt);
        if (upf.Exit != 0) problems.Add($"newupf: exit {upf.Exit}: {upf.Err.Trim()}");
        else made.AddRange(Directory.GetFiles(upfDir).Select(f => ("newupf", f)));

        foreach (var (what, file) in made)
        {
            var errors = Errors(issue, file, out var schema);
            int quirks = Quirks(issue, file);
            output.WriteLine($"{what}: {Name(file)} ({schema}): {(errors.Count == 0 ? "valid" : errors.Count + " error(s)")}" +
                             (quirks > 0 ? $"; {quirks} .NET default-xlink-attribute message(s) (no xmlns:xlink on the root)" : ""));
            if (errors.Count > 0 && errors.All(IsPlaceholder)) output.WriteLine($"  empty required container: {errors[0]}");
            else if (errors.Count > 0) problems.Add($"{what} ({schema}): {string.Join(" | ", errors.Distinct().Take(3))}");
        }
        AssertNone(problems, "invalid new objects");
    }

    /// <summary>Writes <paramref name="to"/>: the CIR skeleton <paramref name="from"/> with a tool repository of the given tools.</summary>
    private static void WithTools(string from, string to, params string[] tools)
    {
        var doc = XDocument.Load(from);
        var repo = doc.Descendants("commonRepository").Single();
        repo.RemoveNodes();
        repo.Add(new XElement("toolRepository", tools.Select(t =>
            new XElement("toolSpec",
                new XElement("toolIdent", new XAttribute("toolNumber", t), new XAttribute("manufacturerCodeValue", "12345")),
                new XElement("itemIdentData", new XElement("descrForPart", "Tool " + t))))));
        if (to != from) doc.Descendants("issueInfo").FirstOrDefault()?.SetAttributeValue("issueNumber", "002");
        doc.Save(to);
    }
}
