// SPDX-License-Identifier: MIT

using System.Xml;

namespace S1kdTools.Creation;

/// <summary>The components of a data module code.</summary>
public sealed class DmCodeParts
{
    public string ModelIdentCode = "";
    public string SystemDiffCode = "";
    public string SystemCode = "";
    public string SubSystemCode = "";
    public string SubSubSystemCode = "";
    public string AssyCode = "";
    public string DisassyCode = "";
    public string DisassyCodeVariant = "";
    public string InfoCode = "";
    public string InfoCodeVariant = "";
    public string ItemLocationCode = "";
    public string LearnCode = "";
    public string LearnEventCode = "";

    /// <summary>The attribute names, in the order they are written.</summary>
    public static readonly string[] AttributeNames =
    [
        "modelIdentCode", "systemDiffCode", "systemCode", "subSystemCode", "subSubSystemCode", "assyCode",
        "disassyCode", "disassyCodeVariant", "infoCode", "infoCodeVariant", "itemLocationCode", "learnCode", "learnEventCode",
    ];

    /// <summary>The components in attribute order.</summary>
    public string[] Values() =>
    [
        ModelIdentCode, SystemDiffCode, SystemCode, SubSystemCode, SubSubSystemCode, AssyCode,
        DisassyCode, DisassyCodeVariant, InfoCode, InfoCodeVariant, ItemLocationCode, LearnCode, LearnEventCode,
    ];

    /// <summary>Sets a component by attribute name.</summary>
    public void Set(string name, string value)
    {
        switch (name)
        {
            case "modelIdentCode": ModelIdentCode = value; break;
            case "systemDiffCode": SystemDiffCode = value; break;
            case "systemCode": SystemCode = value; break;
            case "subSystemCode": SubSystemCode = value; break;
            case "subSubSystemCode": SubSubSystemCode = value; break;
            case "assyCode": AssyCode = value; break;
            case "disassyCode": DisassyCode = value; break;
            case "disassyCodeVariant": DisassyCodeVariant = value; break;
            case "infoCode": InfoCode = value; break;
            case "infoCodeVariant": InfoCodeVariant = value; break;
            case "itemLocationCode": ItemLocationCode = value; break;
            case "learnCode": LearnCode = value; break;
            case "learnEventCode": LearnEventCode = value; break;
        }
    }

    /// <summary>
    /// Sets the eleven code attributes on <paramref name="dmCode"/>; the learn attributes only when
    /// non-empty (or always, with <paramref name="learnAlways"/>... never used: kept explicit).
    /// </summary>
    public void ApplyTo(XmlElement dmCode)
    {
        var v = Values();
        for (int i = 0; i < 11; i++) dmCode.SetAttribute(AttributeNames[i], v[i]);
        if (LearnCode.Length > 0) dmCode.SetAttribute("learnCode", LearnCode);
        if (LearnEventCode.Length > 0) dmCode.SetAttribute("learnEventCode", LearnEventCode);
    }

    /// <summary><c>MIC-SDC-SYS-SUBSUBSUB-ASSY-DISDISV-INFOINFOV-ILC</c>, with <c>???</c> for empty parts when asked.</summary>
    public string Format(bool unknownAsQuestionMarks)
    {
        string Q(string s) => unknownAsQuestionMarks && s.Length == 0 ? "???" : s;
        return $"{Q(ModelIdentCode)}-{Q(SystemDiffCode)}-{Q(SystemCode)}-{Q(SubSystemCode)}{Q(SubSubSystemCode)}-{Q(AssyCode)}-{Q(DisassyCode)}{Q(DisassyCodeVariant)}-{Q(InfoCode)}{Q(InfoCodeVariant)}-{Q(ItemLocationCode)}";
    }
}

/// <summary>
/// The data module code parsers of the <c>new*</c> tools. They are not uniform (new-common.md §6.3 and
/// each tool spec); each returns null for a code it rejects.
/// </summary>
public static class DmCodeParsers
{
    private static string Cut(string s, int n) => s.Length <= n ? s : s[..n];

    /// <summary>Drops the directory part and a leading <c>DMC-</c>.</summary>
    public static string StripFileName(string code)
    {
        int slash = code.LastIndexOf('/');
        if (slash >= 0) code = code[(slash + 1)..];
        if (code.StartsWith("DMC-", StringComparison.Ordinal)) code = code[4..];
        return code;
    }

    /// <summary>
    /// newdm (newdm.md §4.2): fields taken in turn with width limits, stopping at the first missing
    /// or too short field; valid with exactly 8 or 10 fields taken.
    /// </summary>
    public static DmCodeParts? ParseNewdm(string code)
    {
        if (code.StartsWith("DMC-", StringComparison.Ordinal)) code = code[4..];
        var f = code.Split('-');
        var p = new DmCodeParts();
        int taken = 0;
        bool Has(int i, int min) => i < f.Length && f[i].Length >= min;
        if (Has(0, 1)) { p.ModelIdentCode = Cut(f[0], 14); taken++; } else goto done;
        if (Has(1, 1)) { p.SystemDiffCode = Cut(f[1], 4); taken++; } else goto done;
        if (Has(2, 1)) { p.SystemCode = Cut(f[2], 3); taken++; } else goto done;
        if (Has(3, 2)) { p.SubSystemCode = f[3][..1]; p.SubSubSystemCode = f[3][1..2]; taken++; } else goto done;
        if (Has(4, 1)) { p.AssyCode = Cut(f[4], 4); taken++; } else goto done;
        if (Has(5, 2)) { p.DisassyCode = f[5][..2]; p.DisassyCodeVariant = Cut(f[5][2..], 3); taken++; } else goto done;
        if (Has(6, 4)) { p.InfoCode = f[6][..3]; p.InfoCodeVariant = f[6][3..4]; taken++; } else goto done;
        if (Has(7, 1)) { p.ItemLocationCode = f[7][..1]; taken++; } else goto done;
        if (Has(8, 3)) { p.LearnCode = f[8][..3]; taken++; } else goto done;
        if (Has(9, 1)) { p.LearnEventCode = f[9][..1]; taken++; }
    done:
        if (taken != 8 && taken != 10) return null;
        if (taken == 8) { p.LearnCode = ""; p.LearnEventCode = ""; }
        return p;
    }

    /// <summary>
    /// newdm's own code (<c>-#</c>): 8 fields, or 9 whose last is a combined learn segment
    /// <c>LLLE</c> (S1000D Chap 4.3.9), or 10 with learn code and event apart. Fields 1, 2, 3 and 5
    /// are taken whole; field 4 must have exactly 2 characters, field 6 at least 2 (disassembly code
    /// and variant), field 7 exactly 4, field 8 exactly 1, and the learn parts 3 and 1. A code whose
    /// characters cannot all be placed in a component is rejected (null), so nothing is truncated;
    /// length and character rules are checked separately (<see cref="CodeRules"/>).
    /// </summary>
    public static DmCodeParts? ParseNewdmCode(string code)
    {
        if (code.StartsWith("DMC-", StringComparison.Ordinal)) code = code[4..];
        var f = code.Split('-');
        if (f.Length is < 8 or > 10) return null;
        if (f[0].Length == 0 || f[1].Length == 0 || f[2].Length == 0 || f[3].Length != 2 || f[4].Length == 0
            || f[5].Length < 2 || f[6].Length != 4 || f[7].Length != 1) return null;
        var p = Common(f, int.MaxValue);
        if (f.Length > 8)
        {
            if (!IdentCodes.TryReadLearn(f, 8, out string learn, out string ev) || learn.Length != 3 || ev.Length != 1) return null;
            p.LearnCode = learn;
            p.LearnEventCode = ev;
        }
        return p;
    }

    /// <summary>
    /// newpm (newpm.md §4.3): directory and <c>DMC-</c> dropped; 8 fields, or 9 whose 9th has ≥ 4
    /// characters; field 4 ≥ 2, 6 ≥ 3, 7 ≥ 4, 8 ≥ 1; no truncation.
    /// </summary>
    public static DmCodeParts? ParseNewpm(string code)
    {
        var f = StripFileName(code).Split('-');
        if (f.Length != 8 && f.Length != 9) return null;
        if (f[3].Length < 2 || f[5].Length < 3 || f[6].Length < 4 || f[7].Length < 1) return null;
        if (f.Length == 9 && f[8].Length < 4) return null;
        var p = Common(f, int.MaxValue);
        if (f.Length == 9) { p.LearnCode = f[8][..3]; p.LearnEventCode = f[8][3..4]; }
        return p;
    }

    /// <summary>
    /// newcom (newcom.md §4.4): as given; exactly 8 or 10 fields; field 4 ≥ 2, 6 ≥ 3, 7 ≥ 4, 8 ≥ 1;
    /// learn code and event = the whole 9th and 10th fields.
    /// </summary>
    public static DmCodeParts? ParseNewcom(string code)
    {
        var f = code.Split('-');
        if (f.Length != 8 && f.Length != 10) return null;
        if (f[3].Length < 2 || f[5].Length < 3 || f[6].Length < 4 || f[7].Length < 1) return null;
        var p = Common(f, int.MaxValue);
        if (f.Length == 10) { p.LearnCode = f[8]; p.LearnEventCode = f[9]; }
        return p;
    }

    /// <summary>
    /// newddn (newddn.md §4.3): as given; exactly 8 or 10 fields; widths truncated (14, 4, 3, -, 4,
    /// variant 3); learn code ≥ 1 truncated to 3, event = first character.
    /// </summary>
    public static DmCodeParts? ParseNewddn(string code)
    {
        var f = code.Split('-');
        if (f.Length != 8 && f.Length != 10) return null;
        if (f[0].Length < 1 || f[1].Length < 1 || f[2].Length < 1 || f[3].Length < 2 || f[4].Length < 1
            || f[5].Length < 3 || f[6].Length < 4 || f[7].Length < 1) return null;
        var p = Common(f, 0);
        if (f.Length == 10)
        {
            if (f[8].Length < 1 || f[9].Length < 1) return null;
            p.LearnCode = Cut(f[8], 3);
            p.LearnEventCode = f[9][..1];
        }
        return p;
    }

    /// <summary>
    /// newsmc (newsmc.md §4.4): directory and <c>DMC-</c> dropped; at least 8 fields; truncated widths;
    /// a 9th field of ≥ 4 characters gives the learn code and event.
    /// </summary>
    public static DmCodeParts? ParseNewsmc(string code)
    {
        var f = StripFileName(code).Split('-');
        if (f.Length < 8) return null;
        if (f[3].Length < 2 || f[5].Length < 3 || f[6].Length < 4 || f[7].Length < 1) return null;
        var p = Common(f, 0);
        if (f.Length >= 9 && f[8].Length >= 4) { p.LearnCode = f[8][..3]; p.LearnEventCode = f[8][3..4]; }
        return p;
    }

    /// <summary>
    /// newdml (newdml.md §4.5): as given; exactly 8 or 9 fields; disassy/info variants are the last
    /// character of their field, learn event the last character of the 9th.
    /// </summary>
    public static DmCodeParts? ParseNewdml(string code)
    {
        var f = code.Split('-');
        if (f.Length != 8 && f.Length != 9) return null;
        if (f[3].Length < 2 || f[5].Length < 2 || f[6].Length < 2 || f[7].Length < 1) return null;
        if (f.Length == 9 && f[8].Length < 1) return null;
        var p = new DmCodeParts
        {
            ModelIdentCode = f[0],
            SystemDiffCode = f[1],
            SystemCode = f[2],
            SubSystemCode = f[3][..1],
            SubSubSystemCode = f[3][1..2],
            AssyCode = f[4],
            DisassyCode = f[5][..^1],
            DisassyCodeVariant = f[5][^1..],
            InfoCode = f[6][..^1],
            InfoCodeVariant = f[6][^1..],
            ItemLocationCode = f[7][..1],
        };
        if (f.Length == 9) { p.LearnCode = f[8][..^1]; p.LearnEventCode = f[8][^1..]; }
        return p;
    }

    /// <summary>
    /// newimf (newimf.md §4.4): a scanf-like match of
    /// <c>MIC-SDC-SYS-ss-ASSY-DISDISV-INFOIV-ILC[-LEARNEV]</c>; anything after is ignored.
    /// </summary>
    public static DmCodeParts? ParseNewimf(string code)
    {
        int i = 0;
        string? Run(int max)
        {
            int s = i;
            while (i < code.Length && i - s < max && code[i] != '-') i++;
            return i > s ? code[s..i] : null;
        }
        string? One()
        {
            if (i >= code.Length) return null;
            return code[i++].ToString();
        }
        bool Dash()
        {
            if (i < code.Length && code[i] == '-') { i++; return true; }
            return false;
        }
        var p = new DmCodeParts();
        string? v;
        if ((v = Run(14)) is null || !Dash()) return null;
        p.ModelIdentCode = v;
        if ((v = Run(4)) is null || !Dash()) return null;
        p.SystemDiffCode = v;
        if ((v = Run(3)) is null || !Dash()) return null;
        p.SystemCode = v;
        if ((v = One()) is null) return null;
        p.SubSystemCode = v;
        if ((v = One()) is null || !Dash()) return null;
        p.SubSubSystemCode = v;
        if ((v = Run(4)) is null || !Dash()) return null;
        p.AssyCode = v;
        if ((v = Run(2)) is null) return null;
        p.DisassyCode = v;
        if ((v = Run(3)) is null || !Dash()) return null;
        p.DisassyCodeVariant = v;
        if ((v = Run(3)) is null) return null;
        p.InfoCode = v;
        if ((v = One()) is null || !Dash()) return null;
        p.InfoCodeVariant = v;
        if ((v = One()) is null) return null;
        p.ItemLocationCode = v;
        if (Dash())
        {
            string? learn = Run(3);
            if (learn is not null)
            {
                int save = i;
                string? ev = i < code.Length && code[i] != '-' ? One() : null;
                if (ev is null) { i = save; return null; }
                p.LearnCode = learn;
                p.LearnEventCode = ev;
            }
        }
        return p;
    }

    /// <summary>The eight common fields; with <paramref name="noCut"/> = <see cref="int.MaxValue"/> nothing is truncated.</summary>
    private static DmCodeParts Common(string[] f, int noCut)
    {
        bool cut = noCut != int.MaxValue;
        string C(string s, int n) => cut ? Cut(s, n) : s;
        return new DmCodeParts
        {
            ModelIdentCode = C(f[0], 14),
            SystemDiffCode = C(f[1], 4),
            SystemCode = C(f[2], 3),
            SubSystemCode = f[3][..1],
            SubSubSystemCode = f[3][1..2],
            AssyCode = C(f[4], 4),
            DisassyCode = f[5][..2],
            DisassyCodeVariant = C(f[5][2..], 3),
            InfoCode = f[6][..3],
            InfoCodeVariant = f[6][3..4],
            ItemLocationCode = f[7][..1],
        };
    }
}
