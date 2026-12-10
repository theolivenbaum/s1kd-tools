using S1kdTools.Editing;

namespace S1kdTools.Tests;

/// <summary>
/// The three-way merge a collaborative host puts a WYSIWYG edit through: the edit is
/// applied to the revision its author saw, and the difference is merged into what the
/// document became meanwhile.
/// </summary>
public class TextMergeTests
{
    private const string Module =
        """
        <dmodule>
          <content>
            <procedure>
              <mainProcedure>
                <proceduralStep><para>Clean the flange.</para></proceduralStep>
                <proceduralStep><para>Fit the packing.</para></proceduralStep>
                <proceduralStep><para>Lift the unit.</para></proceduralStep>
              </mainProcedure>
            </procedure>
          </content>
        </dmodule>
        """;

    [Fact]
    public void Disjoint_edits_are_both_kept()
    {
        string ours = Module.Replace("Lift the unit.", "Lift the unit with care.");
        string theirs = Module.Replace("Clean the flange.", "Clean and dry the flange.");

        Assert.True(TextMerge.TryMerge(Module, ours, theirs, out string? merged));
        Assert.Equal(Module.Replace("Lift the unit.", "Lift the unit with care.").Replace("Clean the flange.", "Clean and dry the flange."), merged);
    }

    [Fact]
    public void A_change_both_sides_made_is_kept_once()
    {
        // Each side re-serialized the document (as the editor does on its first edit)
        // and then changed a different step: the shared rewrite is not a conflict.
        string Reformat(string xml) => xml.Replace("encoding=\"UTF-8\"", "encoding=\"utf-8\"");
        string withDeclaration = "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n" + Module;

        string ours = Reformat(withDeclaration).Replace("Lift the unit.", "Lift the unit with care.");
        string theirs = Reformat(withDeclaration).Replace("Clean the flange.", "Clean and dry the flange.");

        Assert.True(TextMerge.TryMerge(withDeclaration, ours, theirs, out string? merged));
        Assert.Equal(Reformat(withDeclaration).Replace("Lift the unit.", "Lift the unit with care.").Replace("Clean the flange.", "Clean and dry the flange."), merged);
    }

    [Fact]
    public void An_edit_to_the_same_sentence_is_a_conflict()
    {
        string ours = Module.Replace("Fit the packing.", "Fit the gasket.");
        string theirs = Module.Replace("Fit the packing.", "Fit the seal.");

        Assert.False(TextMerge.TryMerge(Module, ours, theirs, out string? merged));
        Assert.Null(merged);
    }

    [Fact]
    public void Edits_to_different_words_of_one_sentence_are_both_kept()
    {
        string ours = Module.Replace("Fit the packing.", "Fit the new packing.");
        string theirs = Module.Replace("Fit the packing.", "Fit the packing ring.");

        Assert.True(TextMerge.TryMerge(Module, ours, theirs, out string? merged));
        Assert.Contains("Fit the new packing ring.", merged);
    }

    [Fact]
    public void Insertions_at_one_point_keep_theirs_first()
    {
        Assert.True(TextMerge.TryMerge("ab", "aXb", "aYb", out string? merged));
        Assert.Equal("aYXb", merged);
    }

    [Fact]
    public void Edits_on_adjacent_lines_both_land()
    {
        const string text = "one\ntwo\nthree\n";
        Assert.True(TextMerge.TryMerge(text, "one\nTWO\nthree\n", "one\ntwo\nTHREE\n", out string? merged));
        Assert.Equal("one\nTWO\nTHREE\n", merged);
    }

    [Fact]
    public void Diff_hunks_rebuild_the_target()
    {
        string a = Module;
        string b = Module.Replace("Clean", "Wipe").Replace("<proceduralStep><para>Fit the packing.</para></proceduralStep>\n", "");

        string rebuilt = a;
        foreach (TextMerge.Hunk h in Enumerable.Reverse(TextMerge.Diff(a, b)))
        {
            rebuilt = rebuilt.Substring(0, h.Start) + h.Text + rebuilt.Substring(h.End);
        }

        Assert.Equal(b, rebuilt);
    }

    /// <summary>
    /// The case the merge exists for: an author edits step 3 by its path while somebody
    /// else inserts a step before it, which renumbers that path. Replaying the command
    /// would edit the wrong step; merging the text it produced edits the right one.
    /// </summary>
    [Fact]
    public void A_block_edit_lands_on_its_element_after_a_concurrent_insert_renumbers_it()
    {
        EditSession alice = EditSession.Parse(Module);
        string baseXml = alice.Xml;
        EditBlock lift = alice.Model.AllBlocks().First(b => b.Text == "Lift the unit.");

        EditSession bob = EditSession.Parse(baseXml);
        EditBlock clean = bob.Model.AllBlocks().First(b => b.Kind == "step");
        bob.Apply(new EditCommand { Op = EditOps.Insert, Path = clean.Path, Position = EditPositions.Before, Element = "proceduralStep" });
        string theirs = bob.Xml;

        alice.Apply(new EditCommand { Op = EditOps.SetText, Path = lift.Path, Runs = [EditRun.Plain("Lift the unit slowly.")] });
        string ours = alice.Xml;

        Assert.True(TextMerge.TryMerge(baseXml, ours, theirs, out string? merged));

        EditSession result = EditSession.Parse(merged!);
        Assert.Contains(result.Model.AllBlocks(), b => b.Text == "Lift the unit slowly.");
        Assert.Contains(result.Model.AllBlocks(), b => b.Text == "Fit the packing.");
        Assert.Equal(4, result.Document.SelectNodes("//mainProcedure/proceduralStep")!.Count);
    }

    [Fact]
    public void A_revision_names_the_text()
    {
        Assert.Equal(EditRevision.Of(Module), EditRevision.Of(Module));
        Assert.NotEqual(EditRevision.Of(Module), EditRevision.Of(Module + " "));
        Assert.Equal(16, EditRevision.Of("").Length);
    }
}
