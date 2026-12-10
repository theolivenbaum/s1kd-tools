using System.Text;
using System.Text.Json;
using System.Xml;
using S1kdTools.Editing;
using S1kdTools.Glue;

namespace S1kdTools.Tests;

/// <summary>
/// S1kdTools.Interfaces: an application compiled against the interfaces alone finds this library at run time, and
/// every feature behind them behaves as the library's own API does.
/// </summary>
public class S1kdToolsRuntimeTests
{
    private static IS1kdTools Tools() => S1kdToolsRuntime.TryCreate(typeof(EditProfile).Assembly) ?? throw new InvalidOperationException("S1kdTools.Core names no provider");

    [Fact]
    public void Core_names_its_glue_class()
    {
        var tools = Tools();

        Assert.IsType<S1kdToolsGlue>(tools);
        Assert.False(string.IsNullOrEmpty(tools.Version));
    }

    [Fact]
    public void The_loaded_assemblies_are_searched()
    {
        _ = typeof(EditProfile).Assembly;

        Assert.IsType<S1kdToolsGlue>(S1kdToolsRuntime.TryCreate());
        Assert.IsType<S1kdToolsGlue>(S1kdToolsRuntime.Create());
    }

    [Fact]
    public void An_assembly_without_a_provider_has_none()
    {
        Assert.Null(S1kdToolsRuntime.TryCreate(typeof(IS1kdTools).Assembly));
        Assert.Null(S1kdToolsRuntime.TryCreate(new[] { typeof(string).Assembly, typeof(IS1kdTools).Assembly }));
    }

    [Fact]
    public void A_projection_carries_the_model_as_the_editor_reads_it()
    {
        var view = Tools().Editing.Project(Fixtures.DataModule);

        var model = EditSession.Parse(Fixtures.DataModule).Model;

        Assert.Equal(model.Title, view.Title);
        Assert.Equal(model.ObjectType, view.ObjectType);
        Assert.Equal(model.Code, view.Code);

        using var json = JsonDocument.Parse(view.ModelJson);

        Assert.True(json.RootElement.TryGetProperty("sections", out _));
        Assert.Equal(EditSession.Parse(Fixtures.DataModule).Xml, view.Xml);
    }

    [Fact]
    public void Commands_sent_as_json_are_applied()
    {
        var editing = Tools().Editing;
        var session = EditSession.Parse(Fixtures.DataModule);
        var para    = session.Model.AllBlocks().First(b => b.Kind == "para");
        var json    = JsonSerializer.Serialize(new[] { new EditCommand { Op = EditOps.SetText, Path = para.Path, Runs = [new EditRun { Text = "Rewritten through the interface." }] } }, EditJson.Options);

        var edited = editing.Apply(Fixtures.DataModule, json);

        Assert.Contains("Rewritten through the interface.", edited);
        Assert.Equal(EditSession.Label(JsonSerializer.Deserialize<List<EditCommand>>(json, EditJson.Options)!), editing.Describe(json));
    }

    [Fact]
    public void A_command_that_does_not_apply_is_an_edit_command_exception()
    {
        var editing = Tools().Editing;

        Assert.Throws<EditCommandException>(() => editing.Apply(Fixtures.DataModule, """[{"op":"setText","path":"/nowhere[9]"}]"""));
        Assert.Throws<EditCommandException>(() => editing.Apply("<dmodule>", "[]"));
        Assert.Throws<EditCommandException>(() => editing.Apply(Fixtures.DataModule, "{not json"));
    }

    [Fact]
    public void Merging_and_revisions_are_the_librarys_own()
    {
        var editing = Tools().Editing;
        var ours    = Fixtures.DataModule.Replace("Example", "Example unit");
        var theirs  = Fixtures.DataModule.Replace("Description", "Description of operation");

        Assert.Equal(EditRebase.Merge(Fixtures.DataModule, ours, theirs), editing.Merge(Fixtures.DataModule, ours, theirs));
        Assert.Equal(EditRevision.Of(theirs), editing.Revision(theirs));
        Assert.Throws<EditConflictException>(() => editing.Merge(Fixtures.DataModule, Fixtures.DataModule.Replace("Example", "A"), Fixtures.DataModule.Replace("Example", "B")));
    }

    [Fact]
    public void A_house_profile_is_built_from_a_stream_and_used()
    {
        var editing = Tools().Editing;
        var house   = """
                      <xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
                        <xsl:import href="edit.xsl"/>
                      </xsl:stylesheet>
                      """;
        var profile = editing.CreateProfile(new MemoryStream(Encoding.UTF8.GetBytes(house)), "house.xsl", ResourceResolvers.None);

        Assert.Equal("house.xsl", profile.Name);
        Assert.Equal(editing.Project(Fixtures.DataModule).ModelJson, editing.Project(Fixtures.DataModule, profile).ModelJson);

        using var palette = JsonDocument.Parse(editing.PaletteJson(Fixtures.DataModule, profile));

        Assert.Equal(JsonValueKind.Array, palette.RootElement.ValueKind);
    }

    [Fact]
    public void Brex_is_checked_against_the_default_for_the_issue()
    {
        var doc = XmlUtils.ReadMem(Fixtures.DataModule);

        Assert.Equal(BrexCheck.DefaultBrexDmc(doc), Tools().Brex.DefaultBrexCode(doc));
        Assert.Equal("brexCheck", Tools().Brex.CheckDefault(doc).DocumentElement!.Name);
    }

    [Fact]
    public void Render_formats_line_up_with_the_librarys()
    {
        Assert.Equal(Enum.GetNames<RenderFormat>(), Enum.GetNames<S1kdRenderFormat>());
        Assert.All(Enum.GetValues<S1kdRenderFormat>(), f => Assert.Equal(f.ToString(), ((RenderFormat)(int)f).ToString()));
    }

    [Fact]
    public void A_stylesheet_compiles_with_its_imports_from_the_resolver_and_lays_out()
    {
        var sheets = new Dictionary<string, string>
        {
            ["main.xsl"] = """
                           <xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform" xmlns:fo="http://www.w3.org/1999/XSL/Format">
                             <xsl:import href="common.xsl"/>
                             <xsl:template match="/">
                               <fo:root><fo:layout-master-set><fo:simple-page-master master-name="p" page-width="210mm" page-height="297mm"><fo:region-body/></fo:simple-page-master></fo:layout-master-set>
                                 <fo:page-sequence master-reference="p"><fo:flow flow-name="xsl-region-body"><fo:block><xsl:call-template name="title"/></fo:block></fo:flow></fo:page-sequence></fo:root>
                             </xsl:template>
                           </xsl:stylesheet>
                           """,
            ["common.xsl"] = """
                             <xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
                               <xsl:template name="title"><xsl:value-of select="//techName"/></xsl:template>
                             </xsl:stylesheet>
                             """,
        };
        var resolver = ResourceResolvers.FromDelegate(n => sheets.TryGetValue(Path.GetFileName(n), out var s) ? new MemoryStream(Encoding.UTF8.GetBytes(s)) : null);
        var tools    = Tools();
        var xslt     = tools.Rendering.CompileStylesheet("main.xsl", resolver);

        using var fo = new MemoryStream();

        xslt.Transform(XmlUtils.ReadMem(Fixtures.DataModule), null, fo);
        fo.Position = 0;

        using var text = new MemoryStream();

        tools.Rendering.Render(fo, text, S1kdRenderFormat.Text);

        Assert.Contains("Example", Encoding.UTF8.GetString(text.ToArray()));
        Assert.Throws<FileNotFoundException>(() => tools.Rendering.CompileStylesheet("missing.xsl", resolver));
    }
}
