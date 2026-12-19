// SPDX-License-Identifier: MIT

using System.Xml;
using Xunit.Abstractions;
using static S1kdTools.Tests.Official.OfficialSupport;

namespace S1kdTools.Tests.Official;

/// <summary>
/// The CSDB-wide tools over each Bike sample set: refs (references to objects in the set resolve), ls
/// (every object listed under its kind) and metadata (every file readable; codes equal those computed
/// directly from the identification elements).
/// </summary>
public class OfficialCsdbTests(ITestOutputHelper output)
{
    /// <summary>The code part of a printed reference: before the first '_' (issue/language follow it).</summary>
    private static (string Code, string? Language) SplitRef(string reference)
    {
        var parts = reference.Split('_');
        string? lang = parts.Skip(1).FirstOrDefault(p => System.Text.RegularExpressions.Regex.IsMatch(p, "^[A-Za-z]{2,3}-[A-Za-z]{2}$"));
        return (parts[0], lang);
    }

    /// <summary>Whether a file of the set has this code (and language, when given), any issue.</summary>
    private static bool Present(IReadOnlyCollection<string> names, string code, string? language) =>
        names.Any(n => (n.StartsWith(code + "_", StringComparison.OrdinalIgnoreCase) || n.StartsWith(code + ".", StringComparison.OrdinalIgnoreCase)) &&
                       (language is null || n.Contains("_" + language, StringComparison.OrdinalIgnoreCase)));

    [OfficialTheory]
    [InlineData("4.2"), InlineData("5.0"), InlineData("6"), InlineData("7")]
    public void Refs_ReferencesToObjectsInTheSetResolve(string issueName)
    {
        var issue = OfficialMaterial.Require(issueName);
        var names = Directory.GetFiles(issue.BikeDir!).Select(Name).ToList();
        var xml = issue.BikeXml.Select(Name).ToList();

        // Unmatched references, ignoring issue numbers (-i), with their source file (-f).
        var r = RunIn(issue.BikeDir!, "refs", ["-a", "-u", "-i", "-f", .. xml]);
        Assert.True(r.Exit is 0 or 1, $"refs exit {r.Exit}: {r.Err}");
        var problems = new List<string>();
        var unmatchedOutside = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (var line in r.Out.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            int colon = line.IndexOf(": ", StringComparison.Ordinal);
            Assert.True(colon > 0, $"unexpected refs line: {line}");
            string reference = line[(colon + 2)..];
            var (code, lang) = SplitRef(reference);
            // A DDN's dispatchFileName names an exact file (issue included), which -i does not loosen.
            bool literalFile = Path.HasExtension(reference);
            if (literalFile ? names.Contains(reference, StringComparer.OrdinalIgnoreCase) : Present(names, code, lang)) problems.Add($"{line}: reported unmatched, but the set has {code}{(lang is null ? "" : " " + lang)}");
            else
            {
                var p = code.Split('-');
                string key = p[0] + "-" + p.ElementAtOrDefault(1);
                unmatchedOutside[key] = unmatchedOutside.GetValueOrDefault(key) + 1;
            }
        }

        // All references: the tool's matched list (no -u) names existing files only.
        var all = RunIn(issue.BikeDir!, "refs", ["-i", .. xml]);
        Assert.True(all.Exit is 0 or 1, $"refs exit {all.Exit}: {all.Err}");
        int matched = 0;
        foreach (var line in all.Out.Split('\n', StringSplitOptions.RemoveEmptyEntries).Distinct())
        {
            matched++;
            string file = line.Split('#')[0]; // ICN hotspot references: <file>#<hotspot id>
            if (!File.Exists(Path.Combine(issue.BikeDir!, file))) problems.Add($"matched reference names a missing file: {line}");
        }

        // The XML report is well-formed.
        var x = RunIn(issue.BikeDir!, "refs", ["-x", "-a", .. xml]);
        Assert.True(x.Exit is 0 or 1, $"refs -x exit {x.Exit}: {x.Err}");
        Assert.True(IsWellFormed(x.Out, out var err), $"refs -x output not well-formed: {err}");

        output.WriteLine($"issue {issueName}: {matched} distinct objects matched; unmatched references to objects outside the set, by prefix: " +
                         string.Join(", ", unmatchedOutside.Select(kv => $"{kv.Key} {kv.Value}")));
        AssertNone(problems, "reference resolution problems");
    }

    [OfficialTheory]
    [InlineData("4.2"), InlineData("5.0"), InlineData("6"), InlineData("7")]
    public void Ls_ListsEveryObjectUnderItsKind(string issueName)
    {
        var issue = OfficialMaterial.Require(issueName);
        var names = Directory.GetFiles(issue.BikeDir!).Select(Name).Where(n => !n.StartsWith('.')).ToList();
        List<string> Listed(params string[] opts)
        {
            var r = RunIn(issue.BikeDir!, "ls", [.. opts, "."]);
            Assert.Equal(0, r.Exit);
            return r.Out.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(Name).Order(StringComparer.Ordinal).ToList();
        }
        List<string> Named(string prefix) => names.Where(n => n.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).Order(StringComparer.Ordinal).ToList();

        // DME-/PME- (extended codes) are data/publication modules (Chap 7.5.1 Para 2.3.3; REVIEW-samples B12).
        Assert.Equal(Named("DMC-").Concat(Named("DME-")).Order(StringComparer.Ordinal), Listed("-D"));
        Assert.Equal(Named("PMC-").Concat(Named("PME-")).Order(StringComparer.Ordinal), Listed("-P"));
        Assert.Equal(Named("DML-"), Listed("-L"));
        Assert.Equal(Named("DDN-"), Listed("-X"));
        Assert.Equal(Named("ICN-"), Listed("-G"));
        Assert.Equal(Named("IMF-"), Listed("-M"));
        Assert.Equal(Named("UPF-"), Listed("-U"));
        // Everything is listed by something: the kinds above (default) plus -n (other files).
        var everything = Listed().Concat(Listed("-n")).Distinct().Order(StringComparer.Ordinal).ToList();
        Assert.Equal(names.Order(StringComparer.Ordinal).ToList(), everything);
    }

    [OfficialTheory]
    [InlineData("6"), InlineData("7")]
    public void Ls_ListsExtendedCodeDataModulesAsDataModules(string issueName)
    {
        var issue = OfficialMaterial.Require(issueName);
        var dme = Directory.GetFiles(issue.BikeDir!, "DME-*").Select(Name).ToList();
        Assert.NotEmpty(dme);
        var r = RunIn(issue.BikeDir!, "ls", "-D", ".");
        foreach (var n in dme) Assert.Contains(n, r.Out);
    }

    /// <summary>The code of an object, computed from its identification element.</summary>
    private static string? DirectCode(XmlDocument doc)
    {
        string A(XmlElement e, string n) => e.GetAttribute(n);
        if (doc.SelectSingleNode("//dmIdent/dmCode") is XmlElement d)
        {
            string code = $"{A(d, "modelIdentCode")}-{A(d, "systemDiffCode")}-{A(d, "systemCode")}-{A(d, "subSystemCode")}{A(d, "subSubSystemCode")}-" +
                          $"{A(d, "assyCode")}-{A(d, "disassyCode")}{A(d, "disassyCodeVariant")}-{A(d, "infoCode")}{A(d, "infoCodeVariant")}-{A(d, "itemLocationCode")}";
            if (A(d, "learnCode").Length > 0) code += $"-{A(d, "learnCode")}{A(d, "learnEventCode")}";
            return code;
        }
        if (doc.SelectSingleNode("//pmIdent/pmCode") is XmlElement p)
            return $"{A(p, "modelIdentCode")}-{A(p, "pmIssuer")}-{A(p, "pmNumber")}-{A(p, "pmVolume")}";
        if (doc.SelectSingleNode("//dmlIdent/dmlCode") is XmlElement l)
            return $"{A(l, "modelIdentCode")}-{A(l, "senderIdent")}-{A(l, "dmlType")}-{A(l, "yearOfDataIssue")}-{A(l, "seqNumber")}";
        if (doc.SelectSingleNode("//ddnIdent/ddnCode") is XmlElement n)
            return $"{A(n, "modelIdentCode")}-{A(n, "senderIdent")}-{A(n, "receiverIdent")}-{A(n, "yearOfDataIssue")}-{A(n, "seqNumber")}";
        return null;
    }

    [OfficialTheory]
    [InlineData("4.2"), InlineData("5.0"), InlineData("6"), InlineData("7")]
    public void Metadata_EveryFileReads_AndCodesParse(string issueName)
    {
        var issue = OfficialMaterial.Require(issueName);
        var problems = new List<string>();
        var nameMismatch = new List<string>();
        var files = Directory.GetFiles(issue.BikeDir!).Where(f => !Name(f).StartsWith('.'))
            .Concat(issue.FrontMatterFiles).Append(issue.DefaultBrex!).Order(StringComparer.Ordinal).ToList();
        int checkedCodes = 0;
        foreach (var file in files)
        {
            string name = Name(file);
            bool xml = name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase);
            bool csdbName = name.Length > 4 && name[3] == '-' && name[..3].ToUpperInvariant() is "DMC" or "PMC" or "DML" or "DDN" or "ICN" or "IMF" or "UPF" or "DME";
            if (!csdbName) continue; // e.g. a safety-sheet PDF: not a CSDB object

            // Every key the tool has for the object.
            var all = Run("metadata", file);
            if (all.Exit != 0 || all.Err.Length > 0) problems.Add($"{name}: metadata exit {all.Exit}: {all.Err.Trim()}");
            if (!xml) continue;

            XmlDocument doc;
            try { doc = Load(file); }
            catch (XmlException e) { problems.Add($"{name}: not well-formed: {e.Message}"); continue; }
            string? direct = DirectCode(doc);
            if (direct is null) continue; // IMF, UPF: identification the code key does not cover (see PROGRESS.md)

            var code = Run("metadata", "-n", "code", file);
            if (code.Exit != 0) { problems.Add($"{name}: metadata -n code exit {code.Exit}: {code.Err.Trim()}"); continue; }
            checkedCodes++;
            if (code.Out.TrimEnd('\n') != direct) problems.Add($"{name}: metadata code '{code.Out.TrimEnd('\n')}', identification gives '{direct}'");

            if (name.StartsWith("DDN-", StringComparison.OrdinalIgnoreCase)) continue; // no issue info
            var info = Run("metadata", "-n", "issueInfo", "-n", "language", file);
            var lines = info.Out.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            if (info.Exit != 0 || lines.Length != 2) { problems.Add($"{name}: metadata -n issueInfo -n language exit {info.Exit}: {info.Err.Trim()}"); continue; }
            string prefix = name[..3].ToUpperInvariant();
            string expectedName = prefix == "DML" ? $"{prefix}-{direct}_{lines[0]}" : $"{prefix}-{direct}_{lines[0]}_{lines[1]}";
            if (!Path.GetFileNameWithoutExtension(name).Equals(expectedName, StringComparison.OrdinalIgnoreCase)) nameMismatch.Add($"{name} (contents: {expectedName})");
        }
        output.WriteLine($"issue {issueName}: {files.Count} files read, {checkedCodes} codes compared with their identification");
        if (nameMismatch.Count > 0) output.WriteLine("file names that do not match the object's identification (data, not tool):\n  " + string.Join("\n  ", nameMismatch));
        AssertNone(problems, "metadata problems");
    }
}
