// SPDX-License-Identifier: MIT

using System.Text;
using System.Xml;

namespace S1kdTools;

/// <summary>
/// The text forms of S1000D identification codes shared by the tools that read, build or look up
/// codes (ref, refs, flatten, newdm, dmrl, metadata, ls): learn codes and extended (DME/PME) codes.
/// </summary>
/// <remarks>
/// A learn code (three characters) and its learn event code (one character) form a single
/// hyphen-separated segment after the item location code, <c>…-A-H18A</c> (S1000D Chap 4.3.9,
/// Chap 4.3.10, Chap 7.5.1). The older two-segment spelling <c>…-A-H18-A</c> is still read.
/// An extended identification is the <c>identExtension</c> producer and code put in front of the
/// code with the prefix <c>DME-</c>/<c>PME-</c> (Chap 7.5.1 Para 2.3.3).
/// </remarks>
public static class IdentCodes
{
    /// <summary>Splits a combined learn segment <c>LLLE</c> (exactly four characters).</summary>
    public static bool TrySplitLearn(string segment, out string learnCode, out string learnEventCode)
    {
        if (segment.Length == 4)
        {
            learnCode = segment[..3];
            learnEventCode = segment[3..];
            return true;
        }
        learnCode = learnEventCode = "";
        return false;
    }

    /// <summary>
    /// Reads the learn code from the segments that follow the item location code
    /// (<paramref name="fields"/> from <paramref name="start"/> on): one combined four-character
    /// segment, or the two-segment form. False when there are none or they do not form a learn code.
    /// </summary>
    public static bool TryReadLearn(IReadOnlyList<string> fields, int start, out string learnCode, out string learnEventCode)
    {
        int n = fields.Count - start;
        if (n >= 2)
        {
            learnCode = fields[start];
            learnEventCode = fields[start + 1];
            return true;
        }
        if (n == 1) return TrySplitLearn(fields[start], out learnCode, out learnEventCode);
        learnCode = learnEventCode = "";
        return false;
    }

    /// <summary><c>-LLLE</c> when a 4.x <c>dmCode</c> has a <c>learnCode</c> attribute, else empty.</summary>
    public static string LearnSuffix(XmlElement dmCode) =>
        dmCode.HasAttribute("learnCode") ? $"-{dmCode.GetAttribute("learnCode")}{dmCode.GetAttribute("learnEventCode")}" : "";

    /// <summary>
    /// The code text of a 4.x <c>dmCode</c> (attributes, learn segment included) or a 3.0 <c>avee</c>
    /// (child elements): <c>MIC-SDC-SYS-SUBSUBSUB-ASSY-DISDISV-INFOINFOV-ILC[-LLLE]</c>.
    /// </summary>
    public static string DmCodeText(XmlElement code)
    {
        if (code.Name == "avee")
        {
            string C(string n) => ChildText(code, n);
            return $"{C("modelic")}-{C("sdc")}-{C("chapnum")}-{C("section")}{C("subsect")}-{C("subject")}-{C("discode")}{C("discodev")}-{C("incode")}{C("incodev")}-{C("itemloc")}";
        }
        string A(string n) => code.GetAttribute(n);
        return $"{A("modelIdentCode")}-{A("systemDiffCode")}-{A("systemCode")}-{A("subSystemCode")}{A("subSubSystemCode")}-{A("assyCode")}-{A("disassyCode")}{A("disassyCodeVariant")}-{A("infoCode")}{A("infoCodeVariant")}-{A("itemLocationCode")}"
            + LearnSuffix(code);
    }

    /// <summary>The code text of a 4.x <c>pmCode</c> or a 3.0 <c>pmc</c>: <c>MIC-ISSUER-NUMBER-VOLUME</c>.</summary>
    public static string PmCodeText(XmlElement code)
    {
        if (code.Name == "pmc")
            return $"{ChildText(code, "modelic")}-{ChildText(code, "pmissuer")}-{ChildText(code, "pmnumber")}-{ChildText(code, "pmvolume")}";
        return $"{code.GetAttribute("modelIdentCode")}-{code.GetAttribute("pmIssuer")}-{code.GetAttribute("pmNumber")}-{code.GetAttribute("pmVolume")}";
    }

    /// <summary>
    /// <c>DMC-</c>, or <c>DME-&lt;producer&gt;-&lt;code&gt;-</c> when the identification that holds
    /// <paramref name="code"/> (its parent, or for a 3.0 <c>dmc/avee</c> its grandparent) has an
    /// <c>identExtension</c> (3.0: <c>dmcextension</c>).
    /// </summary>
    public static string DmPrefix(XmlElement code) => Prefix(code, "DM", "dmcextension", "dmeproducer", "dmecode");

    /// <summary><c>PMC-</c>, or <c>PME-&lt;producer&gt;-&lt;code&gt;-</c> (as <see cref="DmPrefix"/>; 3.0: <c>pmcextension</c>).</summary>
    public static string PmPrefix(XmlElement code) => Prefix(code, "PM", "pmcextension", "pmeproducer", "pmecode");

    /// <summary>Prefix and code text of a data module code element: <c>DMC-…</c> or <c>DME-…</c>.</summary>
    public static string DmName(XmlElement code) => DmPrefix(code) + DmCodeText(code);

    /// <summary>Prefix and code text of a publication module code element: <c>PMC-…</c> or <c>PME-…</c>.</summary>
    public static string PmName(XmlElement code) => PmPrefix(code) + PmCodeText(code);

    /// <summary>Whether a base name is a data module file: <c>DMC-</c> or extended <c>DME-</c>, ending <c>.XML</c>.</summary>
    public static bool IsDataModuleFile(string name) =>
        (name.StartsWith("DMC-", StringComparison.Ordinal) || name.StartsWith("DME-", StringComparison.Ordinal)) && IsXml(name);

    /// <summary>Whether a base name is a publication module file: <c>PMC-</c> or extended <c>PME-</c>, ending <c>.XML</c>.</summary>
    public static bool IsPublicationModuleFile(string name) =>
        (name.StartsWith("PMC-", StringComparison.Ordinal) || name.StartsWith("PME-", StringComparison.Ordinal)) && IsXml(name);

    private static bool IsXml(string name) => name.EndsWith(".XML", StringComparison.OrdinalIgnoreCase);

    private static string Prefix(XmlElement code, string kind, string legacyExt, string legacyProducer, string legacyCode)
    {
        XmlElement? ident = code.ParentNode as XmlElement;
        if (ident is { Name: "dmc" }) ident = ident.ParentNode as XmlElement;
        if (ident is null) return kind + "C-";

        var sb = new StringBuilder();
        if (Child(ident, "identExtension") is { } x)
            sb.Append(kind).Append("E-").Append(x.GetAttribute("extensionProducer")).Append('-').Append(x.GetAttribute("extensionCode")).Append('-');
        else if (Child(ident, legacyExt) is { } x3)
            sb.Append(kind).Append("E-").Append(ChildText(x3, legacyProducer)).Append('-').Append(ChildText(x3, legacyCode)).Append('-');
        else
            sb.Append(kind).Append("C-");
        return sb.ToString();
    }

    private static XmlElement? Child(XmlElement e, string name)
    {
        for (var c = e.FirstChild; c is not null; c = c.NextSibling)
            if (c is XmlElement x && x.Name == name) return x;
        return null;
    }

    private static string ChildText(XmlElement e, string name) => Child(e, name)?.InnerText ?? "";
}
