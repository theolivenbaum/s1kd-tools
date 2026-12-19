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

    /// <summary>Every tool's constructor.</summary>
    private static readonly Func<Tool>[] Factories =
    [
        () => new AddicnTool(),
        () => new AppcheckTool(),
        () => new BrexcheckTool(),
        () => new LsTool(),
        () => new NeutralizeTool(),
        () => new MetadataTool(),
        () => new RefTool(),
        () => new NewdmTool(),
        () => new NewpmTool(),
        () => new DmrlTool(),
        () => new DefaultsTool(),
        () => new NewupfTool(),
        () => new NewimfTool(),
        () => new NewdmlTool(),
        () => new NewddnTool(),
        () => new NewcomTool(),
        () => new NewsmcTool(),
        () => new RenderTool(),
        () => new PdfDumpTool(),
        () => new PdfDiffTool(),
        () => new RepcheckTool(),
        () => new UpissueTool(),
        () => new ValidateTool(),
        () => new InstanceTool(),
        () => new AsppTool(),
        () => new FlattenTool(),
        () => new FmgenTool(),
        () => new RefsTool(),
        () => new MvrefTool(),
        () => new SyncrefsTool(),
        () => new SnsTool(),
        () => new IndexTool(),
        () => new IcnCatalogTool(),
        () => new UomTool(),
        () => new AcronymsTool(),
    ];

    /// <summary>Every tool, ordered by name.</summary>
    public static IReadOnlyList<Tool> All { get; } = Factories
        .Select(make => make())
        .OrderBy(t => t.Name, StringComparer.Ordinal)
        .ToList();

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
