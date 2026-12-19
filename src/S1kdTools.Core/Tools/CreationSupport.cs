// SPDX-License-Identifier: MIT

using System.Xml;
using S1kdTools.Creation;

using S1kdTools.IO;

namespace S1kdTools.Tools;

/// <summary>What the object-creation tools share on the command-line side (new-common.md §8).</summary>
internal static class CreationSupport
{
    /// <summary>Whether a string is null or empty: the <c>new*</c> tools treat both as "not set".</summary>
    public static bool Unset(string? s) => string.IsNullOrEmpty(s);

    /// <summary>Fills <paramref name="field"/> from <paramref name="value"/> when it is still unset.</summary>
    public static void Fill(ref string? field, string? value)
    {
        if (Unset(field)) field = value;
    }

    /// <summary>
    /// Fills <paramref name="field"/> only when it was not given at all: for the fields where the
    /// reference treats an empty command-line value as a value (remarks, issue type, skill level,
    /// info name variant, ACT, template directory).
    /// </summary>
    public static void FillNull(ref string? field, string? value) => field ??= value;

    /// <summary>C <c>atoi</c>: optional leading whitespace and sign, then leading digits; anything else 0.</summary>
    public static int Atoi(string s)
    {
        int i = 0;
        while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
        bool neg = false;
        if (i < s.Length && (s[i] == '+' || s[i] == '-')) { neg = s[i] == '-'; i++; }
        long v = 0;
        while (i < s.Length && s[i] is >= '0' and <= '9')
        {
            v = v * 10 + (s[i] - '0');
            if (v > int.MaxValue) v = int.MaxValue;
            i++;
        }
        return (int)(neg ? -v : v);
    }

    /// <summary>The outcome of <see cref="Write"/>.</summary>
    public enum WriteOutcome { Written, ExistsQuiet, Exists, Failed }

    /// <summary>
    /// The common end of every <c>new*</c> tool: refuse an existing file unless overwriting (silently
    /// with <paramref name="quiet"/>), write, print the name with <paramref name="verbose"/>.
    /// </summary>
    public static WriteOutcome Write(Tool tool, ToolIO io, XmlDocument doc, string path, bool overwrite, bool quiet, bool verbose)
    {
        if (!overwrite && io.FileSystem.FileExists(path))
        {
            if (quiet) return WriteOutcome.ExistsQuiet;
            io.Err.WriteLine($"{tool.Prefix}: ERROR: {path} already exists. Use -f to overwrite.");
            return WriteOutcome.Exists;
        }
        try
        {
            XmlUtils.SaveDoc(doc, io.FileSystem, path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            io.Err.WriteLine($"{tool.Prefix}: ERROR: Could not write {path}: {e.Message}");
            return WriteOutcome.Failed;
        }
        if (verbose) io.Out.WriteLine(path);
        if (!quiet && HasEmptyResponsiblePartner(doc))
            io.Err.WriteLine($"{tool.Prefix}: WARNING: {path}: no responsible partner company given (-R/-r or .defaults); " +
                "S1000D requires its name or CAGE code.");
        return WriteOutcome.Written;
    }

    /// <summary>
    /// Whether the object's status section names no responsible partner company. Chap 3.9.5.1
    /// (Para 2.2.8 in Issue 7) requires the company's name and/or CAGE code, and every default BREX
    /// checks it (BREX-S1-00035); the tools invent no company, so they warn instead (review F18).
    /// </summary>
    public static bool HasEmptyResponsiblePartner(XmlDocument doc)
    {
        foreach (XmlNode n in doc.SelectNodes("//*[contains(local-name(), 'tatus')]/*[self::responsiblePartnerCompany or self::rpc]")!)
        {
            var e = (XmlElement)n;
            bool code = e.GetAttribute("enterpriseCode").Length > 0 || (e.Name == "rpc" && e.InnerText.Trim().Length > 0);
            bool name = (e.SelectSingleNode("enterpriseName") is { } en && en.InnerText.Trim().Length > 0) || e.GetAttribute("rpcname").Length > 0;
            if (!code && !name) return true;
        }
        return false;
    }

    /// <summary>
    /// The exit code reported for a write failure by tools whose reference crashes there (exit 134).
    /// This build reports the failure cleanly and keeps the reference's exit status.
    /// </summary>
    public const int CrashExit = 134;

    /// <summary>A referenced object: the parsed file, or null when it does not exist or is not XML.</summary>
    public static XmlDocument? TryLoad(string path, ToolIO io)
    {
        if (!io.FileSystem.FileExists(path)) return null;
        try { return XmlUtils.ReadDoc(io.FileSystem, path); }
        catch (Exception e) when (CliCommon.IsReadError(e)) { return null; }
    }

    private static XmlNode? Copy(XmlDocument into, XmlDocument from, string xpath) =>
        from.SelectSingleNode(xpath) is XmlElement el ? into.ImportNode(el, true) : null;

    /// <summary>
    /// A <c>dmRef</c> to a data module (newpm.md §4.4): identExtension and dmCode, issueInfo and language
    /// if asked, and an address-items element with the title and date if either is asked.
    /// </summary>
    public static XmlElement DmRefTo(XmlDocument doc, XmlDocument dm, bool issue, bool lang, bool title, bool date)
    {
        var dmRef = doc.CreateElement("dmRef");
        var ident = doc.CreateElement("dmRefIdent");
        dmRef.AppendChild(ident);
        void Add(XmlElement parent, string xpath)
        {
            if (Copy(doc, dm, xpath) is { } n) parent.AppendChild(n);
        }
        Add(ident, "//dmIdent/identExtension");
        Add(ident, "//dmIdent/dmCode");
        if (issue) Add(ident, "//dmIdent/issueInfo");
        if (lang) Add(ident, "//dmIdent/language");
        if (title || date)
        {
            var items = doc.CreateElement("dmRefAddressItems");
            dmRef.AppendChild(items);
            if (title) Add(items, "//dmAddressItems/dmTitle");
            if (date) Add(items, "//dmAddressItems/issueDate");
        }
        return dmRef;
    }

    /// <summary>Handles <c>-~</c>: dump templates into an existing directory.</summary>
    public static bool DumpTemplates(ToolIO io, string dir, params string[] names) => Templates.Dump(io.FileSystem, dir, names);
}
