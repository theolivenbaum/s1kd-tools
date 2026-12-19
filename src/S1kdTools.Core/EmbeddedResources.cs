// SPDX-License-Identifier: MIT

using System.Reflection;
using System.Xml;

namespace S1kdTools;

/// <summary>The library's own data files, addressed by their path under <c>Resources/</c>.</summary>
public static class EmbeddedResources
{
    private const string Prefix = "S1kdTools.Resources/";
    private static readonly Assembly Assembly = typeof(EmbeddedResources).Assembly;

    private static string Normalize(string relativePath) =>
        relativePath.Replace('\\', '/').TrimStart('/');

    /// <summary>Opens a resource, or null if there is none of that name.</summary>
    public static Stream? Open(string relativePath) =>
        Assembly.GetManifestResourceStream(Prefix + Normalize(relativePath));

    /// <summary>Whether the resource exists.</summary>
    public static bool Exists(string relativePath)
    {
        using var s = Open(relativePath);
        return s is not null;
    }

    /// <summary>The resource as UTF-8 text.</summary>
    public static string ReadText(string relativePath)
    {
        using var s = Open(relativePath) ?? throw new FileNotFoundException($"No embedded resource '{relativePath}'.", relativePath);
        using var reader = new StreamReader(s, new System.Text.UTF8Encoding(false), detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd();
    }

    /// <summary>The resource's bytes.</summary>
    public static byte[] ReadBytes(string relativePath)
    {
        using var s = Open(relativePath) ?? throw new FileNotFoundException($"No embedded resource '{relativePath}'.", relativePath);
        using var ms = new MemoryStream();
        s.CopyTo(ms);
        return ms.ToArray();
    }

    /// <summary>The resource parsed as XML.</summary>
    public static XmlDocument LoadXml(string relativePath)
    {
        using var s = Open(relativePath) ?? throw new FileNotFoundException($"No embedded resource '{relativePath}'.", relativePath);
        return XmlUtils.ReadStream(s);
    }

    /// <summary>
    /// The names of the resources starting with <paramref name="prefix"/>, dot-separated
    /// (<c>newdm.templates.descript.xml</c>).
    /// </summary>
    public static IEnumerable<string> List(string prefix)
    {
        string p = Normalize(prefix);
        foreach (var name in Assembly.GetManifestResourceNames())
        {
            if (!name.StartsWith(Prefix, StringComparison.Ordinal)) continue;
            string rel = name[Prefix.Length..];
            if (rel.StartsWith(p, StringComparison.Ordinal)) yield return rel.Replace('/', '.');
        }
    }

    /// <summary>The names of the resources under <paramref name="prefix"/>, slash-separated.</summary>
    internal static IEnumerable<string> ListPaths(string prefix)
    {
        string p = Normalize(prefix);
        foreach (var name in Assembly.GetManifestResourceNames())
        {
            if (!name.StartsWith(Prefix, StringComparison.Ordinal)) continue;
            string rel = name[Prefix.Length..];
            if (rel.StartsWith(p, StringComparison.Ordinal)) yield return rel;
        }
    }
}
