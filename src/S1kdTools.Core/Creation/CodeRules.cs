// SPDX-License-Identifier: MIT

namespace S1kdTools.Creation;

/// <summary>
/// The S1000D length and character rules for the parts of the identification codes the creation
/// tools write. Each check returns one message per non-conforming part; the tools print them as
/// warnings and write the value as given (nothing is truncated).
/// </summary>
/// <remarks>
/// The rules are those of the code chapters (data module code Chap 4.3, publication module code
/// Chap 4.9.2, comment code Chap 4.6.1, data management list Chap 4.5, data dispatch note Chap 4.8,
/// learn codes Chap 4.3.9) as the Issue 4.0 – 7 schemas state them. Issues up to 3.0 also allow
/// lower-case letters in a data module code; Issue 4.0 allows any letter or digit as item location
/// code (the set A, B, C, D, T applies from 4.1).
/// </remarks>
public static class CodeRules
{
    private delegate bool Rule(string value, bool lower);

    private static bool Chars(string v, bool lower) =>
        v.All(c => c is >= 'A' and <= 'Z' or >= '0' and <= '9' || lower && c is >= 'a' and <= 'z');

    private static Rule Alnum(int min, int max) => (v, lower) => v.Length >= min && v.Length <= max && Chars(v, lower);

    private static Rule Digits(int n) => (v, _) => v.Length == n && v.All(char.IsAsciiDigit);

    private static Rule OneOf(params string[] set) => (v, _) => set.Contains(v);

    private static string Describe(int min, int max) =>
        (min == max ? $"{min}" : $"{min} to {max}") + (max == 1 ? " letter or digit" : " letters or digits");

    private static readonly (string Name, Rule Rule, string Text)[] DmRules =
    [
        ("modelIdentCode", Alnum(2, 14), Describe(2, 14)),
        ("systemDiffCode", Alnum(1, 4), Describe(1, 4)),
        ("systemCode", Alnum(2, 3), Describe(2, 3)),
        ("subSystemCode", Alnum(1, 1), Describe(1, 1)),
        ("subSubSystemCode", Alnum(1, 1), Describe(1, 1)),
        ("assyCode", (v, l) => (v.Length == 2 || v.Length == 4) && Chars(v, l), "2 or 4 letters or digits"),
        ("disassyCode", Alnum(2, 2), Describe(2, 2)),
        ("disassyCodeVariant", Alnum(1, 3), Describe(1, 3)),
        ("infoCode", Alnum(3, 3), Describe(3, 3)),
        ("infoCodeVariant", Alnum(1, 1), Describe(1, 1)),
    ];

    /// <summary>The messages for a data module code written for <paramref name="issue"/>.</summary>
    public static IEnumerable<string> CheckDataModuleCode(DmCodeParts p, S1000dIssue issue)
    {
        bool lower = issue <= S1000dIssue.Issue30;
        var v = p.Values();
        for (int i = 0; i < DmRules.Length; i++)
            if (!DmRules[i].Rule(v[i], lower)) yield return Message(DmRules[i].Name, v[i], DmRules[i].Text, lower);

        if (issue >= S1000dIssue.Issue41)
        {
            if (!OneOf("A", "B", "C", "D", "T")(p.ItemLocationCode, false))
                yield return Message("itemLocationCode", p.ItemLocationCode, "one of A, B, C, D, T");
        }
        else if (!Alnum(1, 1)(p.ItemLocationCode, lower))
        {
            yield return Message("itemLocationCode", p.ItemLocationCode, Describe(1, 1), lower);
        }

        if (p.LearnCode.Length > 0 || p.LearnEventCode.Length > 0)
        {
            if (!(p.LearnCode.Length == 3 && p.LearnCode[0] is 'H' or 'T' && Chars(p.LearnCode[1..], false)))
                yield return Message("learnCode", p.LearnCode, "H or T followed by 2 letters or digits");
            if (!OneOf("A", "B", "C", "D", "E")(p.LearnEventCode, false))
                yield return Message("learnEventCode", p.LearnEventCode, "one of A, B, C, D, E");
        }
    }

    /// <summary>The messages for a publication module (or SCORM content package) code.</summary>
    public static IEnumerable<string> CheckPublicationModuleCode(string mic, string issuer, string number, string volume,
        S1000dIssue issue, string issuerName = "pmIssuer", string numberName = "pmNumber", string volumeName = "pmVolume")
    {
        bool lower = issue <= S1000dIssue.Issue30;
        if (!Alnum(2, 14)(mic, lower)) yield return Message("modelIdentCode", mic, Describe(2, 14), lower);
        if (!Alnum(5, 5)(issuer, lower)) yield return Message(issuerName, issuer, Describe(5, 5), lower);
        if (!Alnum(5, 5)(number, lower)) yield return Message(numberName, number, Describe(5, 5), lower);
        if (!Digits(2)(volume, lower)) yield return Message(volumeName, volume, "2 digits");
    }

    /// <summary>The messages for a comment code; <paramref name="type"/> as written (lower case).</summary>
    public static IEnumerable<string> CheckCommentCode(string mic, string sender, string year, string seq, string type, S1000dIssue issue)
    {
        foreach (var m in CheckSenderYearSeq(mic, [("senderIdent", sender)], year, seq, issue)) yield return m;
        if (!OneOf("q", "i", "r")(type, false)) yield return Message("commentType", type, "one of q, i, r");
    }

    /// <summary>The messages for a data management list code; <paramref name="type"/> as written (lower case).</summary>
    public static IEnumerable<string> CheckDmlCode(string mic, string sender, string type, string year, string seq, S1000dIssue issue)
    {
        foreach (var m in CheckSenderYearSeq(mic, [("senderIdent", sender)], year, seq, issue)) yield return m;
        if (!OneOf("c", "p", "s")(type, false)) yield return Message("dmlType", type, "one of c, p, s");
    }

    /// <summary>The messages for a data dispatch note code.</summary>
    public static IEnumerable<string> CheckDdnCode(string mic, string sender, string receiver, string year, string seq, S1000dIssue issue) =>
        CheckSenderYearSeq(mic, [("senderIdent", sender), ("receiverIdent", receiver)], year, seq, issue);

    private static IEnumerable<string> CheckSenderYearSeq(string mic, (string Name, string Value)[] parties, string year, string seq, S1000dIssue issue)
    {
        bool lower = issue <= S1000dIssue.Issue30;
        if (!Alnum(2, 14)(mic, lower)) yield return Message("modelIdentCode", mic, Describe(2, 14), lower);
        foreach (var (name, value) in parties)
            if (!Alnum(5, 5)(value, lower)) yield return Message(name, value, Describe(5, 5), lower);
        if (!Digits(4)(year, lower)) yield return Message("yearOfDataIssue", year, "4 digits");
        if (!Digits(5)(seq, lower)) yield return Message("seqNumber", seq, "5 digits");
    }

    /// <summary>The warning text; <paramref name="lower"/> false says that letters must be capitals.</summary>
    private static string Message(string name, string value, string rule, bool lower = true) =>
        $"{name} \"{value}\" does not conform to S1000D: {(lower ? rule : rule.Replace("letter", "capital letter"))}.";
}
