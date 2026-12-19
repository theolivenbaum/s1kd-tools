// SPDX-License-Identifier: MIT

using System.Xml;

namespace S1kdTools;

/// <summary>What a BREX check covers.</summary>
[Flags]
public enum BrexCheckOptions
{
    None = 0,
    Values = 1,
    Sns = 2,
    StrictSns = 4,
    UnstrictSns = 8,
    Notations = 16,
    NormalLog = 32,
    VerboseLog = 64,
}

/// <summary>A parsed <c>.brseveritylevels</c> document.</summary>
public sealed class BrexSeverityLevels
{
    public BrexSeverityLevels(XmlDocument doc) => Document = doc;

    public XmlDocument Document { get; }

    private XmlElement? Find(string severity)
    {
        foreach (XmlElement e in Document.GetElementsByTagName("brSeverityLevel"))
            if (e.GetAttribute("value") == severity && e.HasAttribute("value")) return e;
        return null;
    }

    public bool IsFailure(string severity) => Find(severity)?.GetAttributeNode("fail")?.Value != "no";

    public string? Type(string severity) => Find(severity)?.InnerText;
}

/// <summary>A BREX data module and the path recorded for it in a report.</summary>
public readonly struct BrexModule
{
    public BrexModule(XmlDocument document, string path)
    {
        Document = document;
        Path = path;
    }

    public XmlDocument Document { get; }
    public string Path { get; }
}

/// <summary>Checking CSDB objects against BREX data modules.</summary>
public static class BrexCheck
{
    private const string XsiNamespace = "http://www.w3.org/2001/XMLSchema-instance";

    private static readonly Dictionary<string, string> DefaultBrexFiles = new(StringComparer.Ordinal)
    {
        ["DMC-S1000D-J-04-10-0301-00A-022A-D"] = "DMC-S1000D-J-04-10-0301-00A-022A-D_001-00_EN-US.XML",
        ["DMC-S1000D-H-04-10-0301-00A-022A-D"] = "DMC-S1000D-H-04-10-0301-00A-022A-D_001-00_EN-US.XML",
        ["DMC-S1000D-G-04-10-0301-00A-022A-D"] = "DMC-S1000D-G-04-10-0301-00A-022A-D_001-00_EN-US.XML",
        ["DMC-S1000D-F-04-10-0301-00A-022A-D"] = "DMC-S1000D-F-04-10-0301-00A-022A-D_001-00_EN-US.XML",
        ["DMC-S1000D-E-04-10-0301-00A-022A-D"] = "DMC-S1000D-E-04-10-0301-00A-022A-D_012-00_EN-US.XML",
        ["DMC-S1000D-D-04-10-0301-00A-022A-D"] = "DMC-S1000D-D-04-10-0301-00A-022A-D_006-00_EN-US.XML",
        ["DMC-S1000D-A-04-10-0301-00A-022A-D"] = "DMC-S1000D-A-04-10-0301-00A-022A-D_005-00_EN-US.XML",
        ["DMC-AE-A-04-10-0301-00A-022A-D"] = "DMC-AE-A-04-10-0301-00A-022A-D_003-00.XML",
    };

    /// <summary>The code of the S1000D-issued default BREX for the document's issue.</summary>
    public static string DefaultBrexDmc(XmlDocument doc)
    {
        string url = doc.DocumentElement?.GetAttribute("noNamespaceSchemaLocation", XsiNamespace) ?? "";

        if (url.Length == 0 || url.Contains("S1000D_7", StringComparison.Ordinal)) return "DMC-S1000D-J-04-10-0301-00A-022A-D";
        if (url.Contains("S1000D_6", StringComparison.Ordinal)) return "DMC-S1000D-H-04-10-0301-00A-022A-D";
        if (url.Contains("S1000D_5-0", StringComparison.Ordinal)) return "DMC-S1000D-G-04-10-0301-00A-022A-D";
        if (url.Contains("S1000D_4-2", StringComparison.Ordinal)) return "DMC-S1000D-F-04-10-0301-00A-022A-D";
        if (url.Contains("S1000D_4-1", StringComparison.Ordinal)) return "DMC-S1000D-E-04-10-0301-00A-022A-D";
        if (url.Contains("S1000D_4-0", StringComparison.Ordinal)) return "DMC-S1000D-D-04-10-0301-00A-022A-D";
        return "DMC-AE-A-04-10-0301-00A-022A-D";
    }

    /// <summary>A fresh copy of the built-in BREX for <paramref name="code"/>, or null.</summary>
    public static XmlDocument? LoadDefaultBrex(string code)
    {
        if (!DefaultBrexFiles.TryGetValue(code, out var file)) return null;
        return EmbeddedResources.LoadXml("brexcheck/" + file);
    }

    public static int CheckDefault(XmlDocument doc, BrexCheckOptions opts, out XmlDocument report)
    {
        string code = DefaultBrexDmc(doc);
        var brex = LoadDefaultBrex(code) ?? throw new InvalidOperationException($"No default BREX found for {code}.");
        return Check(doc, brex, opts, doc.BaseURI, code, out report);
    }

    public static int Check(XmlDocument doc, XmlDocument brex, BrexCheckOptions opts, out XmlDocument report) =>
        Check(doc, brex, opts, doc.BaseURI, brex.BaseURI, out report);

    public static int Check(XmlDocument doc, XmlDocument brex, BrexCheckOptions opts, string docPath, string brexPath, out XmlDocument report) =>
        Check(doc, [new BrexModule(brex, brexPath)], opts, docPath, false, null, out report);

    public static int Check(XmlDocument doc, IReadOnlyList<BrexModule> brexChain, BrexCheckOptions opts, string docPath, out XmlDocument report) =>
        Check(doc, brexChain, opts, docPath, false, null, out report);

    public static int Check(XmlDocument doc, IReadOnlyList<BrexModule> brexChain, BrexCheckOptions opts, string docPath, bool layered, out XmlDocument report) =>
        Check(doc, brexChain, opts, docPath, layered, null, out report);

    public static int Check(XmlDocument doc, IReadOnlyList<BrexModule> brexChain, BrexCheckOptions opts, string docPath, bool layered,
                            BrexSeverityLevels? brsl, out XmlDocument report) =>
        throw new NotImplementedException("BREX checking is not implemented yet (wave 2).");
}
