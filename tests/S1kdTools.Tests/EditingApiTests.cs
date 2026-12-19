// SPDX-License-Identifier: MIT

using System.Text;
using System.Text.Json;
using System.Xml;
using S1kdTools.Editing;
using S1kdTools.Editor.Server;
using static S1kdTools.Tests.EditingExamples;

namespace S1kdTools.Tests;

/// <summary>The editing API through its public surface: the spec's scenarios (editing.md §15) and the consumers.</summary>
public class EditingApiTests
{
    private static string Fixture => Read(Dir("projection", "01-procedure-fixture", "input.xml"));

    private const string HouseHazard = """
        <xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
          <xsl:import href="edit.xsl"/>
          <xsl:template match="houseHazard">
            <xsl:param name="level" select="0"/>
            <xsl:call-template name="container-block">
              <xsl:with-param name="kind" select="'warning'"/>
              <xsl:with-param name="level" select="$level"/>
              <xsl:with-param name="heading" select="'HAZARD'"/>
            </xsl:call-template>
          </xsl:template>
        </xsl:stylesheet>
        """;

    // ----- projection scenarios -----

    [Fact]
    public void ProcedureFixtureHeaderIdentAndSteps()
    {
        var model = EditSession.Parse(Fixture).Model;
        Assert.Equal("dmodule", model.Root);
        Assert.Equal("Procedure", model.ObjectType);
        Assert.Equal("DMC-EX-A-27-81-00-00A-720A-A", model.Code);
        Assert.Equal("Power control unit — Installation", model.Title);
        Assert.Equal(["ident", "content"], model.Sections.Select(s => s.Key));

        var ident = model.Sections[0].Blocks;
        var tech = Assert.Single(ident, b => b.Label == "Technical name");
        Assert.Equal(EditMode.Text, tech.Editable);
        Assert.Equal("Power control unit", tech.Text);
        Assert.DoesNotContain(ident, b => b.Text.Contains("Removal"));
        var issue = Assert.Single(ident, b => b.Label == "Issue number");
        Assert.Equal((EditMode.Attr, "issueNumber", "002"), (issue.Editable, issue.AttrName, issue.Value));

        var steps = model.AllBlocks().Where(b => b.Kind == "step").Select(b => b.Label).ToList();
        Assert.Equal(["1.", "A.", "B.", "2.", "A.", "(1)", "(a)", "a)"], steps);
    }

    [Fact]
    public void InlineRunsOfTheLiftParagraph()
    {
        var model = EditSession.Parse(Fixture).Model;
        var para = model.AllBlocks().Single(b => b.Text.StartsWith("Lift the ", StringComparison.Ordinal));
        var r = para.Runs;
        Assert.Equal(7, r.Count);
        Assert.Equal(("Lift the ", "", 0), (r[0].Text, r[0].Style, r[0].Src));
        Assert.Equal(("unit", "italic", 1), (r[1].Text, r[1].Style, r[1].Src));
        Assert.True(r[3].Atomic);
        Assert.Equal(("internalRef", "Prepare", "first", 2), (r[3].RefKind, r[3].Text, r[3].Target, r[3].Src));
        Assert.Equal(("dmRef", "Power control unit — Removal", "DMC-EX-A-27-81-00-00A-520A-A", 3), (r[5].RefKind, r[5].Text, r[5].Target, r[5].Src));
        Assert.Equal(".", r[6].Text);
    }

    [Fact]
    public void FlagsAndInsertOptions()
    {
        var model = EditSession.Parse(Fixture).Model;
        var top = model.AllBlocks().Where(b => b.Kind == "step" && b.Level == 2).ToList();
        Assert.All(top[0].Blocks.Where(b => b.Kind == "step"), b => Assert.True(b.CanDelete && b.CanMove));
        var single = top[1].Blocks.Single(b => b.Kind == "step");
        Assert.True(single.CanDelete);
        Assert.False(single.CanMove);

        var clean = model.AllBlocks().Single(b => b.Text == "Clean the flange.");
        // F14: a warning goes before the paragraphs of a step, so none is offered after one.
        Assert.DoesNotContain(clean.InsertSiblings, o => o.Element == "warning");
        Assert.Contains(clean.InsertSiblings, o => o.Element == "note");
        Assert.Contains(clean.InsertSiblings, o => o.Element == "proceduralStep");
    }

    [Fact]
    public void ElementsWithNoTemplateFallThrough()
    {
        var model = EditSession.Parse(
            "<dmodule><content><description><houseSpecificThing>words</houseSpecificThing><houseBox><para>in</para></houseBox></description></content></dmodule>").Model;
        var field = model.AllBlocks().Single(b => b.Element == "houseSpecificThing");
        Assert.Equal(("field", EditMode.Text, "House specific thing"), (field.Kind, field.Editable, field.Label));
        var box = model.AllBlocks().Single(b => b.Element == "houseBox");
        Assert.Equal("unknown", box.Kind);
        Assert.Equal("para", Assert.Single(box.Blocks).Kind);
    }

    [Fact]
    public void ParseReadsTheVocabularyAsSpecified()
    {
        var projected = XmlUtils.ReadMem(
            "<anything root=\"r\"><section key=\"k\"><blocks><block level=\"x\" editable=\"weird\" options=\" a, ,b \" canDelete=\"true\" canMove=\"1\">" +
            "<runs><run atomic=\"true\" src=\"q\"/></runs><attrs><attr name=\"n\"/></attrs><blocks><block path=\"/p\"/></blocks></block></blocks><blocks><block/></blocks></section><other/></anything>");
        var model = EditProjection.Parse(projected);
        Assert.Equal(("r", "", ""), (model.Root, model.Schema, model.Title));
        var b = Assert.Single(Assert.Single(model.Sections).Blocks);
        Assert.Equal((0, EditMode.None, false, true), (b.Level, b.Editable, b.CanDelete, b.CanMove));
        Assert.Equal(["a", "b"], b.Options);
        Assert.False(b.Runs[0].Atomic);
        Assert.Equal(0, b.Runs[0].Src);
        Assert.Equal("text", b.Attributes[0].Type);
        Assert.Equal("/p", Assert.Single(b.Blocks).Path);
        Assert.Throws<InvalidOperationException>(() => EditProjection.Parse(new XmlDocument()));
        Assert.Throws<ArgumentNullException>(() => EditProjection.Transform(null!));
    }

    [Fact]
    public void InsertOptionsPathHelpers()
    {
        Assert.Equal("row", EditInsertOptions.ParentElement("/a[1]/row[1]/entry[2]"));
        Assert.Equal("entry", EditInsertOptions.LeafElement("/a[1]/row[1]/entry[2]"));
        Assert.Equal("", EditInsertOptions.ParentElement("/a[1]"));
        Assert.Equal("", EditInsertOptions.ParentElement(""));
        Assert.Equal("", EditInsertOptions.LeafElement(null!));
    }

    // ----- commands scenarios -----

    [Fact]
    public void InsertedStepRenumbersAndHoldsTheText()
    {
        var session = EditSession.Parse(Fixture);
        var first = session.Model.AllBlocks().First(b => b.Kind == "step");
        var model = session.Apply(new EditCommand { Op = EditOps.Insert, Path = first.Path, Element = "proceduralStep", Text = "Inserted." });
        var top = model.AllBlocks().Where(b => b.Kind == "step" && b.Level == 2).ToList();
        Assert.Equal(["1.", "2.", "3."], top.Select(b => b.Label));
        var only = Assert.Single(top[1].Blocks);
        Assert.Equal((EditMode.Text, "Inserted."), (only.Editable, only.Text));
        Assert.Equal("Insert proceduralStep", session.UndoLabel);
    }

    [Fact]
    public void FailedBatchLeavesTheSessionAsItWas()
    {
        var session = EditSession.Parse(Fixture);
        string before = session.Xml;
        var e = Assert.Throws<EditCommandException>(() => session.Apply([
            new EditCommand { Op = EditOps.Delete, Path = "//warning" },
            new EditCommand { Op = EditOps.Delete, Path = "/dmodule[1]/nowhere[1]" },
        ]));
        Assert.Contains("Nothing is at", e.Message);
        Assert.Equal(before, session.Xml);
        Assert.Equal(0, session.UndoDepth);
    }

    [Fact]
    public void B1FixKeepsAttributesAndParityIsReproducible()
    {
        string dir = Dir("commands", "08-settext-strips-attributes-bug");
        var commands = Commands(Path.Combine(dir, "commands.json"));

        var doc = XmlUtils.ReadMem(Read(Path.Combine(dir, "input.xml")));
        foreach (var c in commands) EditCommands.Apply(doc, c, null, reproduceB1: true);
        Assert.Equal(Read(Path.Combine(dir, "expected.xml")), XmlUtils.ToXmlString(doc));
    }

    [Fact]
    public void B5ExceptionsAreEditCommandExceptions()
    {
        var doc = XmlUtils.ReadMem("<a><b/></a>");
        Assert.Throws<EditCommandException>(() => EditCommands.Apply(doc, new EditCommand { Op = EditOps.SetAttr, Path = "/a[1]/b[1]", Name = "1bad", Value = "x" }));
        Assert.Throws<EditCommandException>(() => EditCommands.Apply(doc, new EditCommand { Op = EditOps.Insert, Path = "/a[1]/b[1]", Element = "a b" }));
        Assert.Throws<EditCommandException>(() => EditCommands.Apply(doc, new EditCommand { Op = EditOps.Insert, Path = "/a[1]", Element = "c", Position = "before" }));
        Assert.Equal("<?xml version=\"1.0\" encoding=\"utf-8\"?><a><b /></a>", XmlUtils.ToXmlString(doc));
        EditCommands.Apply(doc, new EditCommand { Op = EditOps.SetAttr, Path = "/a[1]/b[1]", Name = "xml:lang", Value = "en" });
        EditCommands.Apply(doc, new EditCommand { Op = EditOps.SetAttr, Path = "/a[1]/b[1]", Name = "1bad", Value = "" });
        Assert.Equal("<?xml version=\"1.0\" encoding=\"utf-8\"?><a><b xml:lang=\"en\" /></a>", XmlUtils.ToXmlString(doc));
    }

    [Fact]
    public void HistoryKeepsTheLatestHundred()
    {
        var session = EditSession.Parse("<a><b/></a>");
        for (int i = 0; i < 103; i++)
            session.Apply(new EditCommand { Op = EditOps.SetAttr, Path = "/a[1]/b[1]", Name = "n", Value = i.ToString() });
        Assert.Equal(100, session.UndoDepth);
        while (session.Undo()) { }
        Assert.Contains("n=\"2\"", session.Xml);
        Assert.Equal(100, session.RedoDepth);
        Assert.Equal("Set n", session.RedoLabel);
    }

    // ----- profiles, stylesheets, house -----

    [Fact]
    public void ProfileDefaultsAreTheSameInstances()
    {
        Assert.Same(EditTemplateCatalogue.Default, new EditProfile(EditStylesheet.Default).Templates);
        Assert.Same(EditStylesheet.Default, new EditProfile(templates: EditTemplateCatalogue.Default).Stylesheet);
        Assert.Equal("editing/edit.xsl", EditProfile.Default.Name);
        var house = new HouseCatalogue();
        Assert.Same(house, EditProfile.Default.With(house).Templates);
    }

    [Fact]
    public void MissingFileStylesheetFailsAtFirstUse()
    {
        string dir = TestUtil.TempDir();
        var sheet = EditStylesheet.FromFile(TestUtil.Disk, Path.Combine(dir, "house.xsl"));
        Assert.Equal(Path.Combine(dir, "house.xsl"), sheet.Name);
        var e = Assert.Throws<FileNotFoundException>(() => EditSession.Parse(Fixture, new EditProfile(sheet)).Model);
        Assert.Contains("house.xsl", e.Message);
    }

    [Fact]
    public void StreamStylesheetIsReadAndClosedAtOnce()
    {
        var stream = new TrackingStream(Encoding.UTF8.GetBytes(HouseHazard));
        var sheet = EditStylesheet.FromStream(stream, "house.xsl");
        Assert.True(stream.Disposed);
        Assert.Equal("house.xsl", sheet.ToString());
        var model = EditSession.Parse(
            "<dmodule><content><description><houseHazard><warningAndCautionPara>x</warningAndCautionPara></houseHazard><note><notePara>n</notePara></note></description></content></dmodule>",
            new EditProfile(sheet)).Model;
        var hazard = model.AllBlocks().Single(b => b.Element == "houseHazard");
        Assert.Equal(("warning", "HAZARD"), (hazard.Kind, hazard.Heading));
        Assert.Equal("NOTE", model.AllBlocks().Single(b => b.Element == "note").Heading);
    }

    [Fact]
    public void MissingImportNamesTheFile()
    {
        var sheet = EditStylesheet.FromXml(HouseHazard.Replace("edit.xsl", "nowhere-rules.xsl"));
        var e = Record.Exception(() => EditSession.Parse(Fixture, new EditProfile(sheet)).Model);
        Assert.NotNull(e);
        Assert.Contains("nowhere-rules.xsl", e.ToString());
    }

    [Fact]
    public void ImportsResolverIsAskedBeforeTheFileBeside()
    {
        string dir = TestUtil.TempDir();
        File.WriteAllText(Path.Combine(dir, "rules.xsl"), RulesSheet("BESIDE"));
        File.WriteAllText(Path.Combine(dir, "house.xsl"),
            "<xsl:stylesheet version=\"1.0\" xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"><xsl:import href=\"edit.xsl\"/><xsl:import href=\"rules.xsl\"/></xsl:stylesheet>");
        const string input = "<dmodule><content><description><note><notePara>n</notePara></note></description></content></dmodule>";

        string Heading(EditStylesheet s) => EditSession.Parse(input, new EditProfile(s)).Model.AllBlocks().Single(b => b.Element == "note").Heading;

        Assert.Equal("BESIDE", Heading(EditStylesheet.FromFile(TestUtil.Disk, Path.Combine(dir, "house.xsl"))));
        var resolver = ResourceResolvers.FromDelegate(n => n == "rules.xsl" ? new MemoryStream(Encoding.UTF8.GetBytes(RulesSheet("RESOLVER"))) : null);
        Assert.Equal("RESOLVER", Heading(EditStylesheet.FromFile(TestUtil.Disk, Path.Combine(dir, "house.xsl"), resolver)));

        // FromXml finds its imports in the base directory.
        string text = File.ReadAllText(Path.Combine(dir, "house.xsl"));
        Assert.Equal("BESIDE", Heading(EditStylesheet.FromXml(text, dir)));
    }

    private static string RulesSheet(string heading) =>
        "<xsl:stylesheet version=\"1.0\" xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"><xsl:template match=\"note\"><xsl:param name=\"level\" select=\"0\"/>" +
        "<xsl:call-template name=\"container-block\"><xsl:with-param name=\"kind\" select=\"'note'\"/><xsl:with-param name=\"level\" select=\"$level\"/>" +
        $"<xsl:with-param name=\"heading\" select=\"'{heading}'\"/></xsl:call-template></xsl:template></xsl:stylesheet>";

    [Fact]
    public void EmbeddedAndCompiledStylesheets()
    {
        Assert.Throws<FileNotFoundException>(() => EditProjection.Transform(XmlUtils.ReadMem("<a/>"), new EditProfile(EditStylesheet.Embedded("editing/none.xsl"))));
        var common = EditStylesheet.Embedded("editing/edit-common.xsl");
        Assert.Equal("editing/edit-common.xsl", common.Name);

        var compiled = new System.Xml.Xsl.XslCompiledTransform();
        compiled.Load(XmlReader.Create(new StringReader(
            "<xsl:stylesheet version=\"1.0\" xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"><xsl:template match=\"/\"><editDocument root=\"x\"/></xsl:template></xsl:stylesheet>")));
        var model = EditProjection.Project(XmlUtils.ReadMem("<a/>"), new EditProfile(EditStylesheet.FromTransform(compiled)));
        Assert.Equal("x", model.Root);
        Assert.Empty(model.Sections);
    }

    private sealed class HouseCatalogue : EditTemplateCatalogue
    {
        private static readonly InsertOption Hazard = new("houseHazard", "Hazard notice", "warning");

        public override IReadOnlyList<InsertOption> SiblingOptions(string parent) =>
            parent == "proceduralStep" ? [.. base.SiblingOptions(parent), Hazard] : base.SiblingOptions(parent);

        public override XmlElement Create(XmlDocument doc, string element, string text = "", System.Xml.Schema.XmlSchemaSet? schema = null) =>
            element == "houseHazard" ? Wrap(doc, element, Text(doc, "warningAndCautionPara", text)) : base.Create(doc, element, text, schema);

        public override string Summary(string element) => element == "houseHazard" ? "A house hazard." : base.Summary(element);
    }

    [Fact]
    public void HouseCatalogueGetsAPaletteCard()
    {
        var profile = new EditProfile(EditStylesheet.FromXml(HouseHazard), new HouseCatalogue());
        var palette = EditPalette.Build(profile);
        var card = Assert.Single(palette, e => e.Element == "houseHazard");
        Assert.Equal(("Hazard notice", "warning", "A house hazard.", "proceduralStep"), (card.Label, card.Kind, card.Summary, card.PreviewedIn));
        Assert.Equal("HAZARD", card.Preview.Heading);

        // Without the house stylesheet the default projection still draws it (fall-through).
        Assert.Equal("unknown", EditPalette.Build(EditProfile.Default.With(new HouseCatalogue())).Single(e => e.Element == "houseHazard").Preview.Kind);
    }

    [Fact]
    public void PaletteSizesAndNarrowing()
    {
        var whole = EditPalette.Build();
        Assert.Equal(15, whole.Count); // F14: no list cards (lists live inside a paragraph)
        var procedure = EditSession.Parse(Fixture).Model;
        var pm = EditSession.Parse(Read(Dir("palette", "17-publication-module", "input.xml"))).Model;
        var forProcedure = EditPalette.Build(procedure);
        var forPm = EditPalette.Build(pm);
        Assert.True(forProcedure.Count > forPm.Count);
        Assert.True(forProcedure.Count < whole.Count);
        var accepted = procedure.AllBlocks().SelectMany(b => b.InsertSiblings.Concat(b.InsertChildren)).Select(o => o.Element).ToHashSet();
        Assert.All(forProcedure, e => Assert.Contains(e.Element, accepted));
        Assert.All(forPm, e => Assert.Contains(whole, w => w.Element == e.Element));
        Assert.Throws<ArgumentNullException>(() => EditPalette.Build((EditDocument)null!));
        Assert.Throws<ArgumentNullException>(() => EditPalette.Offered(null!, procedure));
    }

    private sealed class SlotlessCatalogue : EditTemplateCatalogue
    {
        public override IReadOnlyList<PaletteContext> PaletteContexts => [new("description", "<content><description/></content>")];
    }

    [Fact]
    public void ScaffoldWithoutSlotIsRefused()
    {
        var e = Assert.Throws<InvalidOperationException>(() => EditPalette.Build(EditProfile.Default.With(new SlotlessCatalogue())));
        Assert.Equal("The scaffold for 'para' has no slot.", e.Message);
    }

    [Fact]
    public void CatalogueCreateAndWords()
    {
        var doc = new XmlDocument();
        var cat = EditTemplateCatalogue.Default;
        Assert.Equal("<warning><warningAndCautionPara>Mind the edge.</warningAndCautionPara></warning>", cat.Create(doc, "warning", "Mind the edge.").OuterXml);
        Assert.Equal("<row><entry /><entry /></row>", cat.Create(doc, "row", "ignored").OuterXml);
        Assert.Throws<EditCommandException>(() => cat.Create(doc, " "));
        Assert.Equal(new InsertOption("checkListItem", "Check list item", "unknown"), cat.Another("checkListItem", ""));
        Assert.Equal(new InsertOption("", "Item", "x"), cat.Another("", "x"));
        Assert.Equal([new InsertOption("para", "Paragraph", "para")], cat.ChildOptions("graphic"));
        Assert.Empty(cat.SiblingOptions("dmTitle"));
        Assert.Equal("", cat.Summary("houseThing"));
    }

    // ----- merge and rebase -----

    [Fact]
    public void DiffHunksReproduceTheTarget()
    {
        var rnd = new Random(5);
        string[] pieces = ["a", "b", "\n", "<x>", " ", "é", "\U0001F600"];
        for (int i = 0; i < 400; i++)
        {
            string a = string.Concat(Enumerable.Range(0, rnd.Next(0, 30)).Select(_ => pieces[rnd.Next(pieces.Length)]));
            string b = string.Concat(Enumerable.Range(0, rnd.Next(0, 30)).Select(_ => pieces[rnd.Next(pieces.Length)]));
            var hunks = TextMerge.Diff(a, b);
            var sb = new StringBuilder(a);
            for (int k = hunks.Count - 1; k >= 0; k--)
            {
                if (k > 0) Assert.True(hunks[k - 1].End <= hunks[k].Start);
                sb.Remove(hunks[k].Start, hunks[k].Length).Insert(hunks[k].Start, hunks[k].Text);
            }
            Assert.Equal(b, sb.ToString());

            // a merge with an unchanged side is the other side
            Assert.True(TextMerge.TryMerge(a, b, a, out var m1));
            Assert.Equal(b, m1);
        }
    }

    [Fact]
    public void RebaseCarriesAnEditOverARenumbering()
    {
        const string base0 = """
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
        string normalised = EditSession.Parse(base0).Xml;

        // Bob inserts a step before step 1; every path renumbers.
        var bob = EditSession.Parse(normalised);
        bob.Apply(new EditCommand { Op = EditOps.Insert, Path = "/dmodule[1]/content[1]/procedure[1]/mainProcedure[1]/proceduralStep[1]", Position = "before", Element = "proceduralStep", Text = "Isolate." });

        // Alice edits step 3's paragraph by the path she saw.
        var alice = EditSession.Parse(normalised).Model.AllBlocks().Single(b => b.Text == "Lift the unit.");
        string merged = EditRebase.Apply(normalised,
            [new EditCommand { Op = EditOps.SetText, Path = alice.Path, Runs = [EditRun.Plain("Lift the unit slowly.")] }],
            bob.Xml);

        var steps = EditSession.Parse(merged).Model.AllBlocks().Where(b => b.Kind == "step").ToList();
        Assert.Equal(4, steps.Count);
        Assert.Equal("Isolate.", steps[0].Blocks[0].Text);
        Assert.Equal("Lift the unit slowly.", steps[3].Blocks[0].Text);

        Assert.Throws<EditConflictException>(() => EditRebase.Merge("one two", "one TWO", "one 2"));
    }

    [Fact]
    public void RevisionNamesExactText()
    {
        Assert.Equal(EditRevision.Of("x"), EditRevision.Of("x"));
        Assert.NotEqual(EditRevision.Of("x"), EditRevision.Of("x "));
        Assert.Equal(16, EditRevision.Of("").Length);
        Assert.Equal("ba7816bf8f01cfea", EditRevision.Of("abc"));
    }

    // ----- the glue -----

    [Fact]
    public void GlueEditingMembers()
    {
        var tools = S1kdToolsRuntime.Create();
        var view = tools.Editing.Project(Fixture);
        var session = EditSession.Parse(Fixture);
        Assert.Equal(Json(session.Model), Json(view.Model));
        Assert.Contains("\"sections\"", Json(view.Model));
        Assert.Equal(session.Xml, view.Xml);

        var para = view.Model.AllBlocks().First(b => b.Kind == "para");
        string applied = tools.Editing.Apply(Fixture, [new EditCommand { Op = EditOps.SetText, Path = para.Path, Runs = [EditRun.Plain("Brand new words.")] }]);
        Assert.Contains("Brand new words.", applied);
        Assert.Throws<EditCommandException>(() => tools.Editing.Apply(Fixture, [new EditCommand { Op = EditOps.Delete, Path = "/nowhere[9]" }]));
        Assert.Throws<EditCommandException>(() => tools.Editing.Apply("<dmodule>", []));

        Assert.Equal("<a>a B C</a>", tools.Editing.Merge("<a>a b c</a>", "<a>a B c</a>", "<a>a b C</a>"));
        Assert.Throws<EditConflictException>(() => tools.Editing.Merge("<a>word</a>", "<a>WORD</a>", "<a>Word</a>"));
        Assert.Equal("2 edits", tools.Editing.Describe([new EditCommand(), new EditCommand()]));
        Assert.Equal(EditPalette.Build(session.Model).Count, tools.Editing.Palette(Fixture).Count);

        var profile = tools.Editing.CreateProfile(new MemoryStream(Encoding.UTF8.GetBytes(
            "<xsl:stylesheet version=\"1.0\" xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"><xsl:import href=\"edit.xsl\"/></xsl:stylesheet>")),
            "house.xsl", ResourceResolvers.None);
        Assert.Equal("house.xsl", profile.Name);
        Assert.Equal(Json(view.Model), Json(tools.Editing.Project(Fixture, profile).Model));
        Assert.NotEmpty(tools.Editing.Palette(Fixture, profile));
    }

    // ----- Editor.Server over the sample CSDB -----

    [Fact]
    public void EditorServerDocumentOperations()
    {
        string csdb = TestUtil.TempDir();
        foreach (string f in Directory.GetFiles(TestUtil.Sample("samples", "editor", "csdb")))
            File.Copy(f, Path.Combine(csdb, Path.GetFileName(f)));
        string work = TestUtil.TempDir();

        var library = new CsdbLibrary(csdb, work);
        var ops = new EditorOperations(library, new DocumentCheck(null));

        var list = ops.List();
        Assert.NotEmpty(list);
        Assert.All(list, d => Assert.False(string.IsNullOrEmpty(d.Code)));
        var proc = list.First(d => d.ObjectType == "Procedure");

        var state = ops.Read(proc.Id);
        Assert.Equal(EditRevision.Of(state.Xml), state.Revision);
        var steps = state.Model.AllBlocks().Where(b => b.Kind == "step").ToList();
        Assert.NotEmpty(steps);

        var after = ops.Apply(proc.Id, [new EditCommand { Op = EditOps.Insert, Path = steps[0].Path, Position = "before", Element = "proceduralStep", Text = "Server step." }], state.Revision);
        Assert.Contains("Server step.", after.Xml);
        Assert.Equal(new HistoryState(1, "Insert proceduralStep"), after.Undo);
        Assert.True(after.Dirty);

        // An edit made against the earlier revision is rebased over the insert.
        var firstPara = state.Model.AllBlocks().First(b => b.Kind == "para" && b.Editable == EditMode.Text && b.Text.Length > 0);
        var rebased = ops.Apply(proc.Id, [new EditCommand { Op = EditOps.SetText, Path = firstPara.Path, Runs = [EditRun.Plain("Rebased words.")] }], state.Revision);
        Assert.Contains("Rebased words.", rebased.Xml);
        Assert.Contains("Server step.", rebased.Xml);

        var undone = ops.Undo(proc.Id);
        Assert.DoesNotContain("Rebased words.", undone.Xml);
        Assert.Contains("Rebased words.", ops.Redo(proc.Id).Xml);

        Assert.NotEmpty(ops.Palette());
        Assert.NotEmpty(ops.Palette(proc.Id));
        Assert.True(ops.Palette(proc.Id).Count <= ops.Palette().Count);

        var saved = ops.Save(proc.Id);
        Assert.False(saved.Dirty);
        Assert.True(File.Exists(Path.Combine(work, proc.FileName)));

        var reverted = ops.Revert(proc.Id);
        Assert.DoesNotContain("Server step.", reverted.Xml);

        Assert.Throws<EditCommandException>(() => ops.SetXml(proc.Id, "<dmodule>"));
        Assert.Throws<KeyNotFoundException>(() => ops.Read("no-such-object"));

        // Every object in the sample CSDB opens, and every block path resolves.
        foreach (var d in list)
        {
            var s = ops.Read(d.Id);
            var doc = XmlUtils.ReadMem(s.Xml);
            foreach (var b in s.Model.AllBlocks().Where(b => !b.Path.Contains(':')))
                Assert.Equal(b.Path, XmlUtils.XPathOf(EditCommands.Resolve(doc, b.Path)));
        }
    }

    private sealed class TrackingStream(byte[] bytes) : MemoryStream(bytes)
    {
        public bool Disposed { get; private set; }

        protected override void Dispose(bool disposing)
        {
            Disposed = true;
            base.Dispose(disposing);
        }
    }
}
