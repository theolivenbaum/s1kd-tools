// SPDX-License-Identifier: MIT

using System.Xml;

namespace S1kdTools.Creation;

/// <summary>Standard numbering system lookups for tech names (newdm.md §4.6, §7.3).</summary>
public static class SnsTitles
{
    /// <summary>The eight maintained SNS, by <c>-M</c> name (matched case-insensitively).</summary>
    public static readonly string[] MaintainedNames =
    [
        "Generic", "Support and training equipment", "Ordnance", "General communications",
        "Air vehicle, engines and equipment", "Tactical missiles", "General surface vehicles", "General sea vehicles",
    ];

    /// <summary>The built-in maintained SNS data module named <paramref name="name"/>, or null.</summary>
    public static XmlDocument? LoadMaintained(string name)
    {
        for (int i = 0; i < MaintainedNames.Length; i++)
            if (string.Equals(MaintainedNames[i], name, StringComparison.OrdinalIgnoreCase))
                return EmbeddedResources.LoadXml($"new/sns/{i + 1}.xml");
        return null;
    }

    private static string? CodeOf(XmlElement el) => (el.SelectSingleNode("snsCode") as XmlElement)?.InnerText;

    private static string TitleOf(XmlElement el) => (el.SelectSingleNode("snsTitle") as XmlElement)?.InnerText ?? "";

    private static XmlElement? Child(XmlElement parent, string name, string code)
    {
        foreach (XmlNode n in parent.ChildNodes)
            if (n is XmlElement e && e.Name == name && CodeOf(e) == code) return e;
        return null;
    }

    /// <summary>
    /// The deepest SNS level matching system, sub-system, sub-sub-system and assembly (in that
    /// order of preference: assembly first), as the chain from the system down; null if no system matches.
    /// </summary>
    public static List<XmlElement>? FindChain(XmlDocument doc, string system, string subSystem, string subSubSystem, string assy)
    {
        List<XmlElement>? best = null;
        foreach (XmlElement sys in doc.GetElementsByTagName("snsSystem"))
        {
            if (CodeOf(sys) != system) continue;
            var chain = new List<XmlElement> { sys };
            if (Child(sys, "snsSubSystem", subSystem) is { } sub)
            {
                chain.Add(sub);
                if (Child(sub, "snsSubSubSystem", subSubSystem) is { } subsub)
                {
                    chain.Add(subsub);
                    if (Child(subsub, "snsAssy", assy) is { } a) chain.Add(a);
                }
            }
            if (best is null || chain.Count > best.Count) best = chain;
            if (best.Count == 4) break;
        }
        return best;
    }

    /// <summary>
    /// The tech name: the title of the deepest matching level, prefixed by up to
    /// <paramref name="levels"/>−1 ancestor titles (nearest last, <c> - </c> between), an ancestor whose
    /// title equals the one below it skipped. Null when nothing matches.
    /// </summary>
    public static string? TechName(XmlDocument doc, DmCodeParts code, int levels)
    {
        var chain = FindChain(doc, code.SystemCode, code.SubSystemCode, code.SubSubSystemCode, code.AssyCode);
        if (chain is null) return null;
        if (levels < 1) levels = 1;
        var titles = new List<string> { TitleOf(chain[^1]) };
        for (int i = chain.Count - 2, n = 1; i >= 0 && n < levels; i--, n++)
        {
            string t = TitleOf(chain[i]);
            if (t != TitleOf(chain[i + 1])) titles.Insert(0, t);
        }
        return string.Join(" - ", titles);
    }

    /// <summary>
    /// Finds a data module file by code under <paramref name="dir"/>, recursively: names starting with
    /// <c>DMC-</c>+code (or the code, if it starts with <c>DMC-</c>), case-insensitively, <c>?</c> matching any
    /// character; the greatest file name (ordinal, case-insensitive) wins. Null if none.
    /// </summary>
    public static string? FindByCode(string dir, string code)
    {
        string pattern = code.StartsWith("DMC-", StringComparison.Ordinal) ? code : "DMC-" + code;
        string? best = null;
        string? bestName = null;
        IEnumerable<string> files;
        try
        {
            files = Directory.EnumerateFiles(dir, "*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0, IgnoreInaccessible = true });
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
        foreach (var f in files)
        {
            string name = Path.GetFileName(f);
            if (!Csdb.StrMatch(pattern, name)) continue;
            if (bestName is null || string.Compare(name, bestName, StringComparison.OrdinalIgnoreCase) > 0)
            {
                best = f;
                bestName = name;
            }
        }
        return best;
    }
}
