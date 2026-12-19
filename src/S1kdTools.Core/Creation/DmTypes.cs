// SPDX-License-Identifier: MIT

using System.Xml;
using S1kdTools.IO;

namespace S1kdTools.Creation;

/// <summary>One <c>.dmtypes</c> entry: a key, a schema, an optional info name and variant.</summary>
public sealed record DmTypeEntry(string Key, string Schema, string? InfoName, string? InfoNameVariant);

/// <summary>A <c>.dmtypes</c> table (newdm.md §4.4).</summary>
public sealed class DmTypes
{
    private DmTypes(List<DmTypeEntry> entries) => Entries = entries;

    /// <summary>The entries in file order.</summary>
    public IReadOnlyList<DmTypeEntry> Entries { get; }

    /// <summary>The built-in table.</summary>
    public static DmTypes BuiltIn { get; } = Parse(Templates.DmTypesXml);

    /// <summary>The table in a file, or the built-in table when <paramref name="path"/> is null or does not exist.</summary>
    public static DmTypes Load(IS1kdFileSystem fileSystem, string? path)
    {
        ArgumentNullException.ThrowIfNull(fileSystem);
        if (path is null || !fileSystem.FileExists(path)) return BuiltIn;
        try { return Parse(fileSystem.ReadAllBytes(path)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return BuiltIn; }
    }

    /// <summary>Parses the XML form if the bytes are XML, else the text form.</summary>
    public static DmTypes Parse(byte[] bytes)
    {
        var list = new List<DmTypeEntry>();
        if (ConfigText.TryParseXml(bytes) is { DocumentElement: { } root })
        {
            foreach (XmlNode n in root.ChildNodes)
            {
                if (n is XmlElement e && e.HasAttribute("infoCode") && e.HasAttribute("schema"))
                {
                    list.Add(new DmTypeEntry(e.GetAttribute("infoCode"), e.GetAttribute("schema"),
                        e.HasAttribute("infoName") ? e.GetAttribute("infoName") : null,
                        e.HasAttribute("infoNameVariant") ? e.GetAttribute("infoNameVariant") : null));
                }
            }
            return new DmTypes(list);
        }
        foreach (var line in ConfigText.Lines(bytes))
        {
            var (key, rest) = ConfigText.KeyAndRest(line);
            if (key.Length == 0) continue;
            var (schema, name) = ConfigText.KeyAndRest(rest);
            if (schema.Length == 0) continue;
            list.Add(new DmTypeEntry(key, schema, name.Length > 0 ? name : null, null));
        }
        return new DmTypes(list);
    }

    /// <summary>Whether an entry's key matches the data module's components (wildcards <c>*</c>, <c>***</c>).</summary>
    public static bool Matches(string key, DmCodeParts code)
    {
        var parts = key.Split('-');
        string first = parts[0];
        string info = first.Length >= 3 ? first[..3] : first;
        if (info != code.InfoCode) return false;
        if (first.Length >= 4)
        {
            string v = first[3..4];
            if (v != "*" && v != code.InfoCodeVariant) return false;
        }
        if (parts.Length > 1 && parts[1].Length > 0)
        {
            string ilc = parts[1][..1];
            if (ilc != "*" && ilc != code.ItemLocationCode) return false;
        }
        if (parts.Length > 2 && parts[2].Length > 0)
        {
            string p = parts[2];
            string learn = p.Length >= 3 ? p[..3] : p;
            if (learn != "***" && learn != code.LearnCode) return false;
            if (p.Length >= 4)
            {
                string ev = p[3..4];
                if (ev != "*" && ev != code.LearnEventCode) return false;
            }
        }
        return true;
    }
}
