// SPDX-License-Identifier: MIT

using System.Text;
using System.Text.Json;
using System.Xml;
using S1kdTools.Editing;
using static S1kdTools.Tests.EditingExamples;

namespace S1kdTools.Tests;

/// <summary>Every captured case under specs/examples/editing.</summary>
public class EditingExampleTests
{
    // ----- projection -----

    public static IEnumerable<object[]> ProjectionCases => Cases("projection");

    [Theory]
    [MemberData(nameof(ProjectionCases))]
    public void ProjectionRawOutputMatches(string name)
    {
        string input = Read(Dir("projection", name, "input.xml"));
        var raw = EditProjection.Transform(XmlUtils.ReadMem(input));
        AssertXmlEquivalent(Read(Dir("projection", name, "projection.xml")), raw.OuterXml, name);
    }

    [Theory]
    [MemberData(nameof(ProjectionCases))]
    public void ProjectionModelMatches(string name)
    {
        string input = Read(Dir("projection", name, "input.xml"));
        var session = EditSession.Parse(input);
        AssertModel("projection/" + name, Read(Dir("projection", name, "model.json")), Json(session.Model));
    }

    [Theory]
    [MemberData(nameof(ProjectionCases))]
    public void ProjectionNormalisedTextMatches(string name)
    {
        string input = Read(Dir("projection", name, "input.xml"));
        Assert.Equal(Read(Dir("projection", name, "normalized.xml")), EditSession.Parse(input).Xml);
    }

    [Theory]
    [MemberData(nameof(ProjectionCases))]
    public void EveryBlockPathResolvesBackToItself(string name)
    {
        var session = EditSession.Parse(Read(Dir("projection", name, "input.xml")));
        foreach (var block in session.Model.AllBlocks())
        {
            if (block.Path.Contains(':')) continue; // B6: prefixed paths cannot be resolved
            Assert.Equal(block.Path, XmlUtils.XPathOf(EditCommands.Resolve(session.Document, block.Path)));
        }
    }

    // ----- commands -----

    public static IEnumerable<object[]> CommandCases => Cases("commands");

    /// <summary>
    /// Cases where this implementation deliberately differs from the captured result (PROGRESS.md,
    /// editing decisions): B1 keeps attributes on setText, B5 wraps the exceptions that escaped.
    /// </summary>
    private static readonly Dictionary<string, string> CommandDeviations = new()
    {
        ["08-settext-strips-attributes-bug"] =
            "<?xml version=\"1.0\" encoding=\"utf-8\"?><dmodule><content><description><para id=\"p1\" applicRefId=\"a1\" changeMark=\"1\">Hi <emphasis id=\"e1\" emphasisType=\"em02\" changeMark=\"1\">there</emphasis> x<subScript id=\"s\">2</subScript></para></description></content></dmodule>\n",
        ["17-setattr-invalid-name"] =
            "S1kdTools.Editing.EditCommandException: Invalid name character in '1bad'. The '1' character, hexadecimal value 0x31, cannot be included in a name.",
        ["60-insert-invalid-element-name"] =
            "S1kdTools.Editing.EditCommandException: The ' ' character, hexadecimal value 0x20, cannot be included in a name.",
        ["61-insert-beside-root"] =
            "S1kdTools.Editing.EditCommandException: This document already has a 'DocumentElement' node.",
    };

    [Theory]
    [MemberData(nameof(CommandCases))]
    public void CommandCaseMatches(string name)
    {
        string dir = Dir("commands", name);
        var commands = Commands(Path.Combine(dir, "commands.json"));
        Assert.Equal(Read(Path.Combine(dir, "label.txt")).TrimEnd('\n'), EditSession.Label(commands));

        var session = EditSession.Parse(Read(Path.Combine(dir, "input.xml")));
        string before = session.Xml;
        string expectedPath = Path.Combine(dir, "expected.xml");
        string errorPath = Path.Combine(dir, "expected.error");

        if (File.Exists(expectedPath))
        {
            session.Apply(commands);
            string expected = CommandDeviations.TryGetValue(name, out var dev) ? dev : Read(expectedPath);
            if (TestUtil.IsDeliberateDeviation("editing", "commands/" + name) && name == "43-insert-figure-with-text")
            {
                // F14: a new figure's graphic carries a placeholder ICN, which the document declares.
                expected = expected
                    .Replace("<graphic />", $"<graphic infoEntityIdent=\"{EditTemplateCatalogue.PlaceholderIcn}\" />", StringComparison.Ordinal)
                    .Replace("?><dmodule>", "?><!DOCTYPE dmodule [\n<!NOTATION cgm SYSTEM \"cgm\">\n" +
                        $"<!ENTITY {EditTemplateCatalogue.PlaceholderIcn} SYSTEM \"{EditTemplateCatalogue.PlaceholderIcn}.CGM\" NDATA cgm>\n]><dmodule>", StringComparison.Ordinal);
            }
            Assert.Equal(expected, session.Xml);
            Assert.Equal(commands.Count == 0 ? 0 : 1, session.UndoDepth);
            string modelAfter = Path.Combine(dir, "model-after.json");
            if (File.Exists(modelAfter)) AssertModel("commands/" + name, Read(modelAfter), Json(session.Model));
        }
        else
        {
            string expected = CommandDeviations.TryGetValue(name, out var dev) ? dev : Read(errorPath).TrimEnd('\n');
            var e = Record.Exception(() => session.Apply(commands));
            Assert.NotNull(e);
            Assert.Equal(expected, Describe(e));
            Assert.Equal(before, session.Xml);
            Assert.Equal(0, session.UndoDepth);
        }
    }

    // ----- palette -----

    [Fact]
    public void WholeCatalogueMatches()
    {
        AssertPalette("palette/catalogue.json", Read(Dir("palette", "catalogue.json")), Json(EditPalette.Build()), "randomList", "sequentialList");
        Assert.Equal(15, EditPalette.Build().Count);
    }

    public static IEnumerable<object[]> PaletteCases => Cases("palette");

    [Theory]
    [MemberData(nameof(PaletteCases))]
    public void OfferedPaletteMatches(string name)
    {
        var session = EditSession.Parse(Read(Dir("palette", name, "input.xml")));
        AssertPalette("palette/" + name, Read(Dir("palette", name, "offered.json")), Json(EditPalette.Build(session.Model)));
    }

    // ----- house stylesheet -----

    [Fact]
    public void HouseStylesheetMatches()
    {
        string dir = Dir("house", "01-import-and-override");
        var profile = new EditProfile(EditStylesheet.FromFile(TestUtil.Disk, Path.Combine(dir, "house.xsl")));
        var doc = XmlUtils.ReadMem(Read(Path.Combine(dir, "input.xml")));

        AssertXmlEquivalent(Read(Path.Combine(dir, "projection.xml")), EditProjection.Transform(doc, profile).OuterXml, "house");
        AssertXmlEquivalent(Read(Path.Combine(dir, "default-projection.xml")), EditProjection.Transform(doc).OuterXml, "default");
        var session = EditSession.Parse(Read(Path.Combine(dir, "input.xml")), profile);
        AssertModel("house/01-import-and-override", Read(Path.Combine(dir, "model.json")), Json(session.Model));
    }

    // ----- revision -----

    [Fact]
    public void RevisionStringsMatch()
    {
        foreach (string line in File.ReadAllLines(Dir("revision", "strings.tsv")))
        {
            if (line.Length == 0) continue;
            var parts = line.Split('\t');
            var bytes = new List<byte>();
            foreach (string token in parts[1].Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                if (token.Length == 3 && token.All(c => c is >= '0' and <= '7'))
                    bytes.Add(Convert.ToByte(token, 8));
                else if (token == "\\n") bytes.Add((byte)'\n');
                else if (token == "\\t") bytes.Add((byte)'\t');
                else if (token == "\\r") bytes.Add((byte)'\r');
                else bytes.AddRange(Encoding.UTF8.GetBytes(token));
            }
            Assert.Equal(parts[0], EditRevision.Of(Encoding.UTF8.GetString(bytes.ToArray())));
        }

        foreach (string line in File.ReadAllLines(Dir("revision", "procedure-fixture.txt")))
        {
            var parts = line.Split(' ');
            string folder = Dir("projection", "01-procedure-fixture");
            Assert.Equal(parts[1], EditRevision.Of(Read(Path.Combine(folder, parts[0]))));
        }
    }

    // ----- session -----

    [Fact]
    public void SessionTranscriptMatches()
    {
        string dir = Dir("session", "01-history");
        var session = EditSession.Parse(Read(Path.Combine(dir, "input.xml")));
        var output = new StringBuilder();

        string State() =>
            $"undo={session.UndoDepth}/{session.UndoLabel ?? "null"} redo={session.RedoDepth}/{session.RedoLabel ?? "null"} rev={EditRevision.Of(session.Xml)}";

        foreach (string step in File.ReadAllLines(Path.Combine(dir, "script.txt")))
        {
            if (step.Length == 0) continue;
            try
            {
                if (step == "undo") output.Append("undo -> ").Append(session.Undo() ? "True" : "False").Append('\n');
                else if (step == "redo") output.Append("redo -> ").Append(session.Redo() ? "True" : "False").Append('\n');
                else if (step.StartsWith("apply:", StringComparison.Ordinal))
                    session.Apply(Commands(Path.Combine(dir, step["apply:".Length..])));
                else if (step.StartsWith("setxml:", StringComparison.Ordinal))
                    session.SetXml(Read(Path.Combine(dir, step["setxml:".Length..])));
                _ = session.Model;
            }
            catch (Exception e)
            {
                output.Append(step).Append(" !! ").Append(e.GetType().Name).Append(": ").Append(e.Message).Append('\n');
            }
            output.Append(step).Append(": ").Append(State()).Append('\n');
        }

        Assert.Equal(Read(Path.Combine(dir, "transcript.txt")), output.ToString());
    }

    // ----- merge -----

    public static IEnumerable<object[]> MergeCases => Cases("merge");

    /// <summary>The bugs fixed in the merge (B3: a crash; B4: a silent mis-merge).</summary>
    private static readonly Dictionary<string, (string TextMerge, string Rebase)> MergeDeviations = new()
    {
        ["11-ours-inserts-at-start-of-their-replacement-bug"] =
            ("abXZZef", "S1kdTools.Editing.EditConflictException: This change and one made at the same time by somebody else do not combine into a well-formed document. Their version is shown; make the change again if it still applies."),
        ["18-delete-vs-edit-same-line"] =
            ("CONFLICT", "S1kdTools.Editing.EditConflictException: Somebody else changed this part of the document at the same time. Their version is shown; make the change again if it still applies."),
    };

    [Theory]
    [MemberData(nameof(MergeCases))]
    public void MergeCaseMatches(string name)
    {
        string dir = Dir("merge", name);
        string b = Read(Path.Combine(dir, "base.txt"));
        string ours = Read(Path.Combine(dir, "ours.txt"));
        string theirs = Read(Path.Combine(dir, "theirs.txt"));

        Assert.Equal(HunkLines(Path.Combine(dir, "hunks-ours.jsonl")), TextMerge.Diff(b, ours).Select(HunkJson).ToList());
        Assert.Equal(HunkLines(Path.Combine(dir, "hunks-theirs.jsonl")), TextMerge.Diff(b, theirs).Select(HunkJson).ToList());

        string expectedMerge, expectedRebase;
        if (MergeDeviations.TryGetValue(name, out var dev))
            (expectedMerge, expectedRebase) = dev;
        else
        {
            expectedMerge = File.Exists(Path.Combine(dir, "textmerge.txt"))
                ? Read(Path.Combine(dir, "textmerge.txt"))
                : Read(Path.Combine(dir, "textmerge.error")).TrimEnd('\n');
            expectedRebase = File.Exists(Path.Combine(dir, "rebase-merge.txt"))
                ? Read(Path.Combine(dir, "rebase-merge.txt"))
                : Read(Path.Combine(dir, "rebase-merge.error")).TrimEnd('\n');
        }

        string actualMerge;
        try
        {
            actualMerge = TextMerge.TryMerge(b, ours, theirs, out string? merged) ? merged! : "CONFLICT";
        }
        catch (Exception e)
        {
            actualMerge = Describe(e);
        }
        Assert.Equal(expectedMerge, actualMerge);

        string actualRebase;
        try
        {
            actualRebase = EditRebase.Merge(b, ours, theirs);
        }
        catch (Exception e)
        {
            actualRebase = Describe(e);
        }
        Assert.Equal(expectedRebase, actualRebase);
    }

    private static List<string> HunkLines(string path) =>
        File.ReadAllLines(path).Where(l => l.Length > 0)
            .Select(l => JsonSerializer.Serialize(JsonSerializer.Deserialize<JsonElement>(l)))
            .ToList();

    private static string HunkJson(TextMerge.Hunk h) =>
        JsonSerializer.Serialize(JsonSerializer.Deserialize<JsonElement>(
            JsonSerializer.Serialize(new { h.Start, h.Length, h.Text, h.End })));
}
