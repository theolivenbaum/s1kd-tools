// SPDX-License-Identifier: MIT

namespace S1kdTools.Tools;

/// <summary>The tool set: name → tool, for the host and for tools that run other tools in-process.</summary>
public static class ToolRegistry
{
    /// <summary>Tools whose messages use the bare tool name as prefix.</summary>
    public static readonly HashSet<string> BarePrefixTools = new(StringComparer.Ordinal)
    {
        "aspp", "brexcheck", "defaults", "dmrl", "flatten", "instance", "ls", "mvref",
        "newdm", "newpm", "newsmc", "ref", "refs", "syncrefs", "upissue", "validate",
    };

    // name, description, --version line
    private static readonly (string Name, string Description, string Version)[] Table =
    [
        ("acronyms", "Manage acronyms in S1000D data modules.", "s1kd-acronyms (s1kd-tools) 2.0.0"),
        ("addicn", "Add entity/notation declarations for an ICN.", "s1kd-addicn (s1kd-tools) 1.5.1"),
        ("appcheck", "Validate the applicability of S1000D CSDB objects.", "s1kd-appcheck (s1kd-tools) 6.9.2"),
        ("aspp", "Applicability statement preprocessor.", "aspp (s1kd-tools) 5.1.0"),
        ("brexcheck", "Check CSDB objects against BREX data modules.", "brexcheck (s1kd-tools) 6.0.0"),
        ("defaults", ".defaults, .dmtypes and .fmtypes files management tool.", "defaults (4.0.0)"),
        ("dmrl", "Create CSDB objects from a DMRL.", "dmrl (1.12.0)"),
        ("flatten", "Flatten a publication module for distribution.", "flatten (s1kd-tools) 4.0.0"),
        ("fmgen", "Generate front matter content for a data module from a publication module.", "s1kd-fmgen (s1kd-tools) 4.0.0"),
        ("icncatalog", "Manage the catalog used to resolve ICNs.", "s1kd-icncatalog (s1kd-tools) 3.3.2"),
        ("index", "Flag index keywords in a data module.", "s1kd-index (s1kd-tools) 1.10.0"),
        ("instance", "Produce filtered instances of S1000D CSDB objects.", "s1kd-instance (s1kd-tools) 14.0.0"),
        ("ls", "List CSDB objects in a directory.", "s1kd-ls (s1kd-tools) 1.16.0"),
        ("metadata", "View and edit S1000D metadata on CSDB objects.", "s1kd-metadata (s1kd-tools) 4.8.0"),
        ("mvref", "Change one reference into another in S1000D CSDB objects.", "s1kd-mvref (s1kd-tools) 2.6.0"),
        ("neutralize", "Generate IETP-neutral metadata for CSDB objects.", "s1kd-neutralize (s1kd-tools) 1.11.0"),
        ("newcom", "Create a new S1000D comment.", "s1kd-newcom (s1kd-tools) 4.0.0"),
        ("newddn", "Create a new data dispatch note.", "s1kd-newddn (s1kd-tools) 4.0.0"),
        ("newdm", "Create a new S1000D data module.", "newdm (s1kd-tools) 6.0.0"),
        ("newdml", "Create a new data management list (DML).", "s1kd-newdml (s1kd-tools) 4.0.0"),
        ("newimf", "Create a new ICN metadata file (IMF).", "s1kd-newimf (s1kd-tools) 4.0.0"),
        ("newpm", "Create a new S1000D publication module.", "newpm (4.0.0)"),
        ("newsmc", "Create a new SCORM content package (SMC).", "s1kd-newsmc (s1kd-tools) 4.0.0"),
        ("newupf", "Create a new data update file.", "s1kd-newupf (s1kd-tools) 4.0.0"),
        ("pdfdiff", "Compare two PDFs and report the differences (for stylesheet work).", "s1kd-pdfdiff (s1kd-tools) 1.0.0"),
        ("pdfdump", "Dump a PDF's page structure and layout measurements.", "s1kd-pdfdump (s1kd-tools) 1.0.0"),
        ("ref", "Generate XML to reference CSDB objects.", "ref (3.8.1)"),
        ("refs", "List references in CSDB objects.", "s1kd-refs (s1kd-tools) 5.2.3"),
        ("render", "Render CSDB objects to PDF, text, Markdown or HTML (via FOP.Sharp).", "s1kd-render (s1kd-tools) 1.0.0"),
        ("repcheck", "Validate CIR references in S1000D CSDB objects.", "s1kd-repcheck (s1kd-tools) 1.10.0"),
        ("sns", "Organize a CSDB into a directory structure based on an SNS.", "s1kd-sns (s1kd-tools) 1.8.0"),
        ("syncrefs", "Synchronize references in a data module.", "s1kd-syncrefs (s1kd-tools) 1.9.0"),
        ("uom", "Convert units of measure in quantity data.", "s1kd-uom (s1kd-tools) 1.20.0"),
        ("upissue", "Create a new issue of a CSDB object.", "s1kd-upissue (s1kd-tools) 5.0.1"),
        ("validate", "Validate S1000D CSDB objects against their schema.", "s1kd-validate (s1kd-tools) 4.3.3"),
    ];

    /// <summary>The tools implemented in this build, by name.</summary>
    private static readonly Dictionary<string, Func<Tool>> Implemented = new(StringComparer.Ordinal)
    {
        ["addicn"] = () => new AddicnTool(),
        ["appcheck"] = () => new AppcheckTool(),
        ["brexcheck"] = () => new BrexcheckTool(),
        ["ls"] = () => new LsTool(),
        ["neutralize"] = () => new NeutralizeTool(),
        ["metadata"] = () => new MetadataTool(),
        ["ref"] = () => new RefTool(),
        ["render"] = () => new RenderTool(),
        ["pdfdump"] = () => new PdfDumpTool(),
        ["pdfdiff"] = () => new PdfDiffTool(),
        ["repcheck"] = () => new RepcheckTool(),
        ["upissue"] = () => new UpissueTool(),
        ["validate"] = () => new ValidateTool(),
        ["instance"] = () => new InstanceTool(),
        ["aspp"] = () => new AsppTool(),
        ["flatten"] = () => new FlattenTool(),
        ["fmgen"] = () => new FmgenTool(),
        ["refs"] = () => new RefsTool(),
        ["mvref"] = () => new MvrefTool(),
        ["syncrefs"] = () => new SyncrefsTool(),
        ["sns"] = () => new SnsTool(),
        ["index"] = () => new IndexTool(),
        ["icncatalog"] = () => new IcnCatalogTool(),
        ["uom"] = () => new UomTool(),
        ["acronyms"] = () => new AcronymsTool(),
    };

    /// <summary>Every tool, ordered by name.</summary>
    public static IReadOnlyList<Tool> All { get; } = Table
        .OrderBy(t => t.Name, StringComparer.Ordinal)
        .Select(t => Implemented.TryGetValue(t.Name, out var make) ? make() : new PendingTool(t.Name, t.Description, t.Version))
        .ToList();

    /// <summary>Whether <paramref name="name"/> names a tool implemented in this build.</summary>
    public static bool IsImplemented(string name) => Implemented.ContainsKey(name);

    /// <summary>The tool <paramref name="name"/> names (one leading <c>s1kd-</c> stripped), or null.</summary>
    public static Tool? Find(string name)
    {
        if (name.StartsWith("s1kd-", StringComparison.Ordinal)) name = name[5..];
        foreach (var tool in All)
            if (tool.Name == name) return tool;
        return null;
    }

    /// <summary>Runs the tool <paramref name="name"/> in-process; null when there is no such tool.</summary>
    public static int? Run(string name, IReadOnlyList<string> args, ToolIO io) => Find(name)?.Run(args, io);
}
