// SPDX-License-Identifier: MIT

namespace S1kdTools.Tests.Official;

/// <summary>
/// Finds the official S1000D material (Bike sample data sets, schema packages, default BREX, units of
/// measure, front-matter samples) at run time. The material is copyright the S1000D organisation and is
/// never part of this repository: tests that need it are skipped when it is absent.
///
/// <para>Location, first match wins:</para>
/// <list type="number">
/// <item>the environment variable <c>S1KD_SPECS</c>. When the variable is set (non-empty) it is the
/// <b>only</b> place looked at, so pointing it at an empty directory turns every official test into a skip;</item>
/// <item><c>specs/s1000d/spec</c> under the repository root;</item>
/// <item><c>specs/s1000d/spec-unpacked</c> under the repository root;</item>
/// <item><c>/home/user/s1kd-specs</c> (a clone of the private specs repository, stored unpacked).</item>
/// </list>
/// A candidate counts only if it holds <c>text/S1000D_Issue_7.txt</c> (the unpacked layout:
/// <c>issue-*/&lt;component&gt;/…</c> plus <c>text/S1000D_Issue_&lt;issue&gt;.txt</c>), so an older zipped copy is skipped.
///
/// The packages are unpacked as the S1000D organisation ships them, so folder names differ between
/// issues; each part is found by content (a folder named <c>xml_schema_flat</c> holding
/// <c>descript.xsd</c>, the folder with "Bike" in its path holding the most data modules, …) and patches
/// and data dictionaries are never used.
/// </summary>
public static class OfficialMaterial
{
    public const string EnvVar = "S1KD_SPECS";

    /// <summary>The issues the tests cover, as the creation tools name them.</summary>
    public static readonly string[] IssueNames = ["4.2", "5.0", "6", "7"];

    private static readonly Lazy<string?> RootLazy = new(() => Locate(Environment.GetEnvironmentVariable(EnvVar), TestUtil.Root));
    private static readonly Dictionary<string, OfficialIssue?> Issues = new();

    /// <summary>The directory holding <c>issue-*/</c>, or null.</summary>
    public static string? Root => RootLazy.Value;

    public static bool Available => Root is not null;

    public static string SkipReason =>
        $"Official S1000D material not found (set {EnvVar} to the unpacked specs repository, or place it at " +
        "specs/s1000d/spec, specs/s1000d/spec-unpacked or /home/user/s1kd-specs; it must hold " +
        "text/S1000D_Issue_7.txt). It is copyright the S1000D organisation and never committed.";

    /// <summary>The file whose presence marks a usable (unpacked) copy of the material.</summary>
    public static readonly string Marker = Path.Combine("text", "S1000D_Issue_7.txt");

    /// <summary>The lookup itself: <paramref name="env"/> is the variable's value, <paramref name="repoRoot"/> the repository root.</summary>
    public static string? Locate(string? env, string repoRoot)
    {
        if (!string.IsNullOrEmpty(env)) return IsMaterial(env) ? Path.GetFullPath(env) : null;
        foreach (var candidate in new[]
                 {
                     Path.Combine(repoRoot, "specs", "s1000d", "spec"),
                     Path.Combine(repoRoot, "specs", "s1000d", "spec-unpacked"),
                     "/home/user/s1kd-specs",
                 })
            if (IsMaterial(candidate)) return Path.GetFullPath(candidate);
        return null;
    }

    private static bool IsMaterial(string dir)
    {
        try { return File.Exists(Path.Combine(dir, Marker)); }
        catch (Exception) { return false; }
    }

    /// <summary>The material of one issue ("4.2", "5.0", "6", "7"), or null when it is not there.</summary>
    public static OfficialIssue? Issue(string name)
    {
        lock (Issues)
        {
            if (!Issues.TryGetValue(name, out var issue))
            {
                string? dir = Root is null ? null : Path.Combine(Root, "issue-" + name);
                issue = dir is not null && Directory.Exists(dir) ? new OfficialIssue(name, dir) : null;
                Issues[name] = issue;
            }
            return issue;
        }
    }

    /// <summary>The issue, or a failure naming what is missing (used once material was found).</summary>
    public static OfficialIssue Require(string name) =>
        Issue(name) ?? throw new InvalidOperationException($"issue-{name} is missing from {Root}.");
}

/// <summary>The parts of one issue's package that the tests use.</summary>
public sealed class OfficialIssue
{
    public OfficialIssue(string name, string dir)
    {
        Name = name;
        Dir = dir;
        var all = SafeEnumerate(dir).Where(p => !Excluded(p)).ToList();
        AllDirs = all.Where(Directory.Exists).ToList();
        AllFiles = all.Where(File.Exists).ToList();

        BikeDir = AllDirs
            .Where(d => d.Contains("Bike", StringComparison.OrdinalIgnoreCase))
            .Select(d => (d, n: CsdbFiles(d).Count(f => Path.GetFileName(f).StartsWith("DMC-", StringComparison.OrdinalIgnoreCase))))
            .Where(x => x.n > 0)
            .OrderByDescending(x => x.n).ThenBy(x => x.d.Length)
            .Select(x => x.d).FirstOrDefault();

        SchemaDir = AllDirs
            .Where(d => Path.GetFileName(d) == "xml_schema_flat" && File.Exists(Path.Combine(d, "descript.xsd")))
            .OrderBy(d => d.Length).FirstOrDefault();

        // Default BREX modules, patches included (the rest of the material leaves patches out).
        var brexes = SafeEnumerate(dir).Where(p => !p.Contains("Dictionary", StringComparison.OrdinalIgnoreCase) && File.Exists(p))
            .Where(f => System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(f),
                @"^DMC-S1000D-[A-Z]-04-10-0301-00A-022A-D_\d{3}-\d{2}_EN-US\.XML$", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            .OrderBy(f => Excluded(f) ? 1 : 0)
            .ThenBy(f => f.Contains("Bike", StringComparison.OrdinalIgnoreCase) ? 1 : 0).ThenBy(f => f.Length)
            .ToList();
        BaseDefaultBrex = brexes.FirstOrDefault();
        // The tools build in the latest patched issue (PROGRESS.md "Default BREX"): its official copy, when the
        // package (patches included) has it, is the module the tools' results are compared with.
        DefaultBrex = brexes.FirstOrDefault(f => EmbeddedResources.Exists("brexcheck/" + Path.GetFileName(f))) ?? BaseDefaultBrex;

        Units = AllFiles.Where(f => Path.GetFileName(f).Equals("S1000DUnits.xml", StringComparison.OrdinalIgnoreCase))
            .OrderBy(f => f.Length).FirstOrDefault();

        FrontMatterFiles = AllFiles
            .Where(f => f.Contains("Front Matter", StringComparison.OrdinalIgnoreCase) && IsXml(f))
            .Order(StringComparer.Ordinal).ToList();
    }

    public string Name { get; }
    public string Dir { get; }
    public IReadOnlyList<string> AllDirs { get; }
    public IReadOnlyList<string> AllFiles { get; }

    /// <summary>The Bike sample CSDB (flat folder), or null.</summary>
    public string? BikeDir { get; }

    /// <summary>The flat schema folder of the issue's XML Schema Package, or null.</summary>
    public string? SchemaDir { get; }

    /// <summary>
    /// The S1000D-issued default BREX data module the tools use: the official copy of the built-in (latest
    /// patched) issue when the package has it, else <see cref="BaseDefaultBrex"/>; or null.
    /// </summary>
    public string? DefaultBrex { get; }

    /// <summary>The default BREX data module found first (the issue's own, not a patch's), or null.</summary>
    public string? BaseDefaultBrex { get; }

    /// <summary>The official unit-of-measure list, or null.</summary>
    public string? Units { get; }

    /// <summary>XML files of the front-matter sample set.</summary>
    public IReadOnlyList<string> FrontMatterFiles { get; }

    /// <summary>Every XML file of the Bike set, sorted by name.</summary>
    public IReadOnlyList<string> BikeXml => _bikeXml ??= BikeDir is null ? [] : CsdbFiles(BikeDir).Order(StringComparer.Ordinal).ToList();
    private IReadOnlyList<string>? _bikeXml;

    /// <summary>The Bike set's data modules (DMC-*).</summary>
    public IEnumerable<string> BikeDataModules => BikeXml.Where(f => Path.GetFileName(f).StartsWith("DMC-", StringComparison.OrdinalIgnoreCase));

    /// <summary>The Bike set's publication modules (PMC-*).</summary>
    public IEnumerable<string> BikePublicationModules => BikeXml.Where(f => Path.GetFileName(f).StartsWith("PMC-", StringComparison.OrdinalIgnoreCase));

    /// <summary>The schema file of the official package with this name (case-insensitive), or null.</summary>
    public string? Schema(string fileName)
    {
        if (SchemaDir is null) return null;
        return Directory.GetFiles(SchemaDir).FirstOrDefault(f => Path.GetFileName(f).Equals(fileName, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// The official schema for a document: the file named by its <c>xsi:noNamespaceSchemaLocation</c>, from the
    /// package of the issue the URL names (<c>…/S1000D_5-0/…</c> → issue 5.0, when present), else from this issue.
    /// </summary>
    public string? SchemaFor(System.Xml.XmlDocument doc)
    {
        // Some front-matter samples cite "…/pm.xsd " or "xml_schema_flat\descript.xsd": tolerated here.
        string url = (doc.DocumentElement?.GetAttribute("noNamespaceSchemaLocation", "http://www.w3.org/2001/XMLSchema-instance") ?? "").Trim().Replace('\\', '/');
        if (url.Length == 0) return null;
        string file = url[(url.LastIndexOf('/') + 1)..];
        var m = System.Text.RegularExpressions.Regex.Match(url, @"/S1000D_(\d+)(?:-(\d+))?[/-]");
        if (m.Success)
        {
            string named = m.Groups[2].Success && m.Groups[1].Value is "4" or "5" ? $"{m.Groups[1].Value}.{m.Groups[2].Value}" : m.Groups[1].Value;
            if (named != Name && OfficialMaterial.Issue(named) is { } other && other.Schema(file) is { } x) return x;
        }
        return Schema(file);
    }

    /// <summary>The extracted text of the issue's specification (<c>text/S1000D_Issue_&lt;issue&gt;.txt</c>), or null.</summary>
    public string? SpecText => Path.Combine(Path.GetDirectoryName(Dir)!, "text", $"S1000D_Issue_{Name}.txt") is var p && File.Exists(p) ? p : null;

    /// <summary>The Example SNS documents (PDF) shipped with the issue.</summary>
    public IReadOnlyList<string> ExampleSnsPdfs => AllFiles
        .Where(f => f.Contains("Example SNS", StringComparison.OrdinalIgnoreCase) && f.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
        .Order(StringComparer.Ordinal).ToList();

    /// <summary>The URL prefix objects of this issue cite (<c>…/S1000D_5-0/xml_schema_flat/</c>).</summary>
    public string SchemaUrlPrefix => $"http://www.s1000d.org/S1000D_{Name.Replace('.', '-')}/xml_schema_flat/";

    private static bool IsXml(string f) => f.EndsWith(".xml", StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<string> CsdbFiles(string dir) =>
        Directory.EnumerateFiles(dir).Where(IsXml);

    private static bool Excluded(string path) =>
        path.Contains("Patch", StringComparison.OrdinalIgnoreCase) ||
        path.Contains("Dictionary", StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<string> SafeEnumerate(string dir)
    {
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = 0 };
        return Directory.EnumerateFileSystemEntries(dir, "*", options);
    }
}

/// <summary>A fact that is skipped when the official S1000D material is absent.</summary>
public sealed class OfficialFactAttribute : FactAttribute
{
    public OfficialFactAttribute()
    {
        if (!OfficialMaterial.Available) Skip = OfficialMaterial.SkipReason;
    }
}

/// <summary>A theory that is skipped when the official S1000D material is absent.</summary>
public sealed class OfficialTheoryAttribute : TheoryAttribute
{
    public OfficialTheoryAttribute()
    {
        if (!OfficialMaterial.Available) Skip = OfficialMaterial.SkipReason;
    }
}
