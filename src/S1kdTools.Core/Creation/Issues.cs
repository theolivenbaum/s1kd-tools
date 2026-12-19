// SPDX-License-Identifier: MIT

namespace S1kdTools.Creation;

/// <summary>The issues of S1000D the object-creation tools can write, oldest first.</summary>
public enum S1000dIssue
{
    Issue20,
    Issue21,
    Issue22,
    Issue23,
    Issue30,
    Issue40,
    Issue41,
    Issue42,
    Issue50,
    Issue60,
    Issue70,
}

/// <summary>Names, default BREX modules and schema locations of the S1000D issues (new-common.md §6).</summary>
public static class S1000dIssues
{
    private static readonly (S1000dIssue Issue, string Name, string? Brex, string Prefix)[] Table =
    [
        (S1000dIssue.Issue20, "2.0", null, "http://www.s1000d.org/S1000D_2-0/xml_schema/"),
        (S1000dIssue.Issue21, "2.1", null, "http://www.s1000d.org/S1000D_2-1/xml_schema/"),
        (S1000dIssue.Issue22, "2.2", "AE-A-04-10-0301-00A-022A-D", "http://www.s1000d.org/S1000D_2-2/xml_schema/"),
        (S1000dIssue.Issue23, "2.3", "AE-A-04-10-0301-00A-022A-D", "http://www.s1000d.org/S1000D_2-3/xml_schema_flat/"),
        (S1000dIssue.Issue30, "3.0", "AE-A-04-10-0301-00A-022A-D", "http://www.s1000d.org/S1000D_3-0/xml_schema_flat/"),
        (S1000dIssue.Issue40, "4.0", "S1000D-A-04-10-0301-00A-022A-D", "http://www.s1000d.org/S1000D_4-0/xml_schema_flat/"),
        (S1000dIssue.Issue41, "4.1", "S1000D-E-04-10-0301-00A-022A-D", "http://www.s1000d.org/S1000D_4-1/xml_schema_flat/"),
        (S1000dIssue.Issue42, "4.2", "S1000D-F-04-10-0301-00A-022A-D", "http://www.s1000d.org/S1000D_4-2/xml_schema_flat/"),
        (S1000dIssue.Issue50, "5.0", "S1000D-G-04-10-0301-00A-022A-D", "http://www.s1000d.org/S1000D_5-0/xml_schema_flat/"),
        (S1000dIssue.Issue60, "6", "S1000D-H-04-10-0301-00A-022A-D", "http://www.s1000d.org/S1000D_6/xml_schema_flat/"),
        // Issue 7: the module published with Issue 7 is DMC-S1000D-J-… (Chap 4.10.3 says "I", which no code uses).
        (S1000dIssue.Issue70, "7", "S1000D-J-04-10-0301-00A-022A-D","http://www.s1000d.org/S1000D_7/xml_schema_flat/"),
    ];

    /// <summary>The issue a <c>-$</c> value names (exactly one of the eleven strings), or false.</summary>
    public static bool TryParse(string? value, out S1000dIssue issue)
    {
        foreach (var t in Table)
        {
            if (t.Name == value)
            {
                issue = t.Issue;
                return true;
            }
        }
        issue = S1000dIssue.Issue70;
        return false;
    }

    /// <summary>The <c>-$</c> spelling of an issue.</summary>
    public static string Name(this S1000dIssue issue) => Table[(int)issue].Name;

    /// <summary>The issue's default BREX data module code, or null when the tools set none (2.1, 2.0).</summary>
    public static string? DefaultBrex(this S1000dIssue issue) => Table[(int)issue].Brex;

    /// <summary>The schema location prefix the down-issue step writes.</summary>
    public static string SchemaPrefix(this S1000dIssue issue) => Table[(int)issue].Prefix;

    /// <summary>The issue's default BREX code by <c>-$</c> spelling (null for 2.1, 2.0 and unknown strings).</summary>
    public static string? DefaultBrexFor(string issueName) =>
        TryParse(issueName, out var i) ? i.DefaultBrex() : null;
}
