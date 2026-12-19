// SPDX-License-Identifier: MIT

using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Schema;
using Xunit.Abstractions;
using static S1kdTools.Tests.Official.OfficialSupport;

namespace S1kdTools.Tests.Official;

/// <summary>
/// The locator itself, and schema validation of every Bike sample object against its issue's official
/// XML Schema Package.
///
/// <para>Every Bike object has a DOCTYPE. The validate tool parses the internal subset (PROGRESS.md
/// "validate"; the reference program fails every such object with "DTD is prohibited"), so it is run on the
/// files as shipped and compared with the .NET validator run directly on them with the internal subset
/// processed (verdict, the multiset of error messages and of warning messages). The direct run's validator
/// quirks are mapped as the tool maps them: "Reference to an unparsed entity" for a declared ICN entity is
/// dropped, and an xlink default that cannot be applied is a warning. Files the official set ships invalid
/// are therefore detected, not assumed away.</para>
/// </summary>
public class OfficialValidateTests(ITestOutputHelper output)
{
    [Fact]
    public void Locator_EnvironmentVariableIsAuthoritative()
    {
        string empty = TestUtil.TempDir();
        Assert.Null(OfficialMaterial.Locate(empty, empty));
        Assert.Null(OfficialMaterial.Locate(Path.Combine(empty, "missing"), empty));

        static void MakeMaterial(string dir)
        {
            Directory.CreateDirectory(Path.Combine(dir, "issue-7"));
            Directory.CreateDirectory(Path.Combine(dir, "text"));
            File.WriteAllText(Path.Combine(dir, OfficialMaterial.Marker), "");
        }

        // issue-*/ without text/S1000D_Issue_7.txt (an older zipped copy) does not count.
        string zipped = TestUtil.TempDir();
        Directory.CreateDirectory(Path.Combine(zipped, "issue-7"));
        Assert.Null(OfficialMaterial.Locate(zipped, empty));

        string fake = TestUtil.TempDir();
        MakeMaterial(fake);
        Assert.Equal(Path.GetFullPath(fake), OfficialMaterial.Locate(fake, empty));

        // Without the variable: specs/s1000d/spec, then specs/s1000d/spec-unpacked.
        string repo = TestUtil.TempDir();
        string unpacked = Path.Combine(repo, "specs", "s1000d", "spec-unpacked");
        MakeMaterial(unpacked);
        Directory.CreateDirectory(Path.Combine(repo, "specs", "s1000d", "spec", "issue-7")); // no marker: skipped
        Assert.Equal(Path.GetFullPath(unpacked), OfficialMaterial.Locate(null, repo));
        string spec = Path.Combine(repo, "specs", "s1000d", "spec");
        MakeMaterial(spec);
        Assert.Equal(Path.GetFullPath(spec), OfficialMaterial.Locate(null, repo));
    }

    [OfficialTheory]
    [InlineData("4.2"), InlineData("5.0"), InlineData("6"), InlineData("7")]
    public void Material_EveryPartIsFound(string issueName)
    {
        var issue = OfficialMaterial.Require(issueName);
        Assert.NotNull(issue.BikeDir);
        Assert.NotNull(issue.SchemaDir);
        Assert.NotNull(issue.DefaultBrex);
        Assert.NotNull(issue.Units);
        Assert.True(issue.BikeXml.Count >= 90, $"only {issue.BikeXml.Count} Bike XML files in {issue.BikeDir}");
        Assert.NotNull(issue.Schema("descript.xsd"));
        output.WriteLine($"issue {issueName}: {issue.BikeXml.Count} Bike XML, {issue.FrontMatterFiles.Count} front-matter XML");
        output.WriteLine($"  bike   {issue.BikeDir}\n  schema {issue.SchemaDir}\n  brex   {issue.DefaultBrex}\n  units  {issue.Units}");
    }

    private static bool IsUnparsedEntityQuirk(string m) => m.StartsWith("Reference to an unparsed entity", StringComparison.Ordinal);

    private static bool IsXlinkDefaultQuirk(string m) =>
        m.StartsWith("Default attribute '", StringComparison.Ordinal) && m.Contains("could not be applied as the attribute namespace is not mapped to a prefix", StringComparison.Ordinal);

    private static readonly string[] IdRefAttributes =
    [
        "applicMapRefId", "applicRefId", "condRefId", "condTypeRefId", "conditionidref", "condtyperef", "dependencyTest",
        "derivativeClassificationRefId", "internalRefId", "nextActionRefId", "refapplic", "refid", "xrefid",
    ];

    private static readonly string[] IdRefsAttributes = ["applicRefIds", "cautionRefs", "controlAuthorityRefs", "reasonForUpdateRefIds", "warningRefs"];

    /// <summary>The validate tool's own ID/IDREF check, computed directly (validate.md §4.3): the dangling values.</summary>
    private static List<string> DanglingIdRefs(XmlDocument doc)
    {
        var attrIds = new HashSet<string>(doc.SelectNodes("//@id")!.Cast<XmlAttribute>().Select(a => a.Value));
        var result = new List<string>();
        foreach (XmlAttribute a in doc.SelectNodes("//@*")!)
        {
            if (IdRefAttributes.Contains(a.LocalName) && a.NamespaceURI == "" && !attrIds.Contains(a.Value)) result.Add(a.Value);
            else if (IdRefsAttributes.Contains(a.LocalName) && a.NamespaceURI == "")
                result.AddRange(a.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(t => !attrIds.Contains(t)));
        }
        return result;
    }

    [OfficialTheory]
    [InlineData("4.2"), InlineData("5.0"), InlineData("6"), InlineData("7")]
    public void BikeObjects_ValidateAgainstOfficialSchema_AsTheValidatorDirectly(string issueName)
    {
        var issue = OfficialMaterial.Require(issueName);
        string work = TestUtil.TempDir();
        var problems = new List<string>();
        var shippedInvalid = new List<string>();
        var bySchema = new Dictionary<string, List<string>>();
        var expected = new Dictionary<string, (bool Valid, List<string> Messages, List<string> Warnings, List<string> IdRefs)>();

        var objects = issue.BikeXml.Concat(issue.FrontMatterFiles).ToList();
        int index = 0;
        foreach (var file in objects)
        {
            string name = Name(file);
            string text = File.ReadAllText(file);
            XmlDocument doc;
            try { doc = Load(file); }
            catch (XmlException e) { problems.Add($"{name}: not well-formed: {e.Message}"); continue; }
            string? xsd = issue.SchemaFor(doc);
            if (xsd is null) { problems.Add($"{name}: schema {SchemaName(doc) ?? "(none)"} not in the official package"); continue; }

            // The file as shipped, internal subset processed. (.NET reports every xs:ENTITY attribute that names
            // a declared NDATA entity as "Reference to an unparsed entity" — a quirk of its validator, not of
            // the data — so entity-reference messages are set apart.)
            var shipped = ValidateDirect(text, xsd, parseDtd: true);
            var shippedContent = shipped.Where(f => f.Severity == XmlSeverityType.Error && !IsValidatorQuirk(f.Message)).ToList();
            if (shippedContent.Count > 0) shippedInvalid.Add($"{name}: {shippedContent.Count} error(s), first: {shippedContent[0].Message}");

            // The tool is given a byte copy of the file as shipped, DOCTYPE included.
            string copy = Path.Combine((index++).ToString("D3"), name); // relative to work: names repeat across sample folders
            Directory.CreateDirectory(Path.Combine(work, Path.GetDirectoryName(copy)!));
            File.Copy(file, Path.Combine(work, copy));

            var errors = shipped.Where(f => f.Severity == XmlSeverityType.Error && !IsUnparsedEntityQuirk(f.Message) && !IsXlinkDefaultQuirk(f.Message))
                .Select(f => f.Message).ToList();
            var warnings = shipped.Where(f => f.Severity == XmlSeverityType.Warning || IsXlinkDefaultQuirk(f.Message)).Select(f => f.Message).ToList();
            var dangling = DanglingIdRefs(doc);
            bool valid = errors.Count == 0 && dangling.Count == 0;
            expected[copy] = (valid, errors, warnings, dangling);
            (bySchema.TryGetValue(xsd, out var list) ? list : bySchema[xsd] = []).Add(copy);
        }

        var xsdLine = new Regex(@"^validate: ERROR: \((\d+)\): (.*)$");
        var warnLine = new Regex(@"^validate: WARNING: \((\d+)\): (.*)$");
        var idLine = new Regex(@"^validate: ERROR: .* \(\d+\): No matching ID for '(.*)'\.$");
        int toolValid = 0, toolInvalid = 0;
        foreach (var (xsd, files) in bySchema)
        {
            var r = RunIn(work, "validate", ["-v", "-s", xsd, .. files]);
            Assert.True(r.Exit is 0 or 1, $"validate exit {r.Exit}: {r.Err}");
            var messages = new List<string>();
            var warnings = new List<string>();
            var ids = new List<string>();
            var seen = new HashSet<string>();
            foreach (var line in r.Err.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                Match m;
                if ((m = idLine.Match(line)).Success) ids.Add(m.Groups[1].Value);
                else if ((m = xsdLine.Match(line)).Success) messages.Add(m.Groups[2].Value);
                else if ((m = warnLine.Match(line)).Success) warnings.Add(m.Groups[2].Value);
                else if (line.StartsWith("validate: SUCCESS: ", StringComparison.Ordinal) || line.StartsWith("validate: FAILED: ", StringComparison.Ordinal))
                {
                    bool ok = line.StartsWith("validate: SUCCESS: ", StringComparison.Ordinal);
                    string rest = line[(ok ? "validate: SUCCESS: " : "validate: FAILED: ").Length..];
                    string file = files.First(f => rest.StartsWith(f + " ", StringComparison.Ordinal));
                    seen.Add(file);
                    var want = expected[file];
                    if (ok) toolValid++; else toolInvalid++;
                    if (ok != want.Valid) problems.Add($"{Name(file)}: validate says {(ok ? "valid" : "invalid")}, the .NET validator {(want.Valid ? "valid" : "invalid")}");
                    var extra = Minus(messages, want.Messages);
                    var missing = Minus(want.Messages, messages);
                    if (extra.Count + missing.Count > 0)
                        problems.Add($"{Name(file)}: messages differ: tool-only [{string.Join("; ", extra.Take(3))}] direct-only [{string.Join("; ", missing.Take(3))}]");
                    var wExtra = Minus(warnings, want.Warnings);
                    var wMissing = Minus(want.Warnings, warnings);
                    if (wExtra.Count + wMissing.Count > 0)
                        problems.Add($"{Name(file)}: warnings differ: tool-only [{string.Join("; ", wExtra.Take(3))}] direct-only [{string.Join("; ", wMissing.Take(3))}]");
                    if (!ids.OrderBy(x => x).SequenceEqual(want.IdRefs.OrderBy(x => x)))
                        problems.Add($"{Name(file)}: dangling IDREFs differ: tool [{string.Join(",", ids)}] direct [{string.Join(",", want.IdRefs)}]");
                    messages.Clear();
                    warnings.Clear();
                    ids.Clear();
                }
                else problems.Add($"unexpected validate output: {line}");
            }
            foreach (var f in files.Where(f => !seen.Contains(f))) problems.Add($"{Name(f)}: no SUCCESS/FAILED line");
        }

        output.WriteLine($"issue {issueName}: {issue.BikeXml.Count} Bike + {issue.FrontMatterFiles.Count} front-matter objects; validate (as shipped): {toolValid} valid, {toolInvalid} invalid");
        output.WriteLine($"shipped invalid against the official schema (internal subset processed): {shippedInvalid.Count}");
        foreach (var s in shippedInvalid) output.WriteLine("  " + s);
        AssertNone(problems, "disagreements");
    }

    [OfficialTheory]
    [InlineData("4.2"), InlineData("5.0"), InlineData("6"), InlineData("7")]
    public void BikeObjects_WithDoctype_AreValidated(string issueName)
    {
        // Deliberate deviation (REVIEW-data F13, REVIEW-samples B1): the internal subset is parsed, so an object
        // with a DOCTYPE is validated (the reference program: "DTD is prohibited", validate.md §4.5).
        var issue = OfficialMaterial.Require(issueName);
        var file = issue.BikeDataModules.First(f => File.ReadAllText(f).Contains("<!DOCTYPE", StringComparison.Ordinal)
                                                    && ContentErrors(File.ReadAllText(f), issue.SchemaFor(Load(f))!).Count == 0
                                                    && DanglingIdRefs(Load(f)).Count == 0);
        var xsd = issue.Schema(SchemaName(Load(file))!)!;
        var r = RunIn(issue.BikeDir!, "validate", "-s", xsd, Path.GetFileName(file));
        Assert.DoesNotContain("DTD is prohibited", r.Err);
        Assert.Equal(0, r.Exit);
    }
}
