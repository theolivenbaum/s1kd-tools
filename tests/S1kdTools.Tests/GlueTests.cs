// SPDX-License-Identifier: MIT

using System.Reflection;
using System.Xml;
using S1kdTools.Editing;

namespace S1kdTools.Tests;

public class GlueTests
{
    [Fact]
    public void RuntimeFindsCore()
    {
        _ = typeof(XmlUtils); // make sure Core is loaded
        var tools = S1kdToolsRuntime.TryCreate();
        Assert.NotNull(tools);
        Assert.Equal("0.1.0", tools!.Version);
        Assert.Null(S1kdToolsRuntime.TryCreate([typeof(IS1kdTools).Assembly]));
        Assert.Single(typeof(XmlUtils).Assembly.GetCustomAttributes<S1kdToolsProviderAttribute>());
    }

    [Fact]
    public void ApplyWithNoCommandsReserialises()
    {
        var tools = S1kdToolsRuntime.Create();
        Assert.Equal("<?xml version=\"1.0\" encoding=\"utf-8\"?><a><b /></a>", tools.Editing.Apply("<a><b/></a>", []));
        var e = Assert.Throws<EditCommandException>(() => tools.Editing.Apply("<a>", []));
        Assert.StartsWith("The source is not well-formed XML, so blocks cannot be edited until it is: ", e.Message);
        Assert.Throws<ArgumentNullException>(() => tools.Editing.Apply("<a/>", null!));
    }

    private sealed class ForeignProfile : IS1kdEditProfile
    {
        public string Name => "foreign";
    }

    [Fact]
    public void ForeignProfilesAreRefused()
    {
        var tools = S1kdToolsRuntime.Create();
        Assert.Throws<ArgumentException>(() => tools.Editing.Apply("<a/>", [], new ForeignProfile()));
        Assert.Same(EditProfile.Default, tools.Editing.DefaultProfile);
        Assert.Equal("editing/edit.xsl", tools.Editing.DefaultProfile.Name);
    }

    [Theory]
    [InlineData("http://www.s1000d.org/S1000D_4-2/xml_schema_flat/descript.xsd", "DMC-S1000D-F-04-10-0301-00A-022A-D")]
    [InlineData("", "DMC-S1000D-J-04-10-0301-00A-022A-D")]
    [InlineData("http://www.s1000d.org/S1000D_3-0/xml_schema_flat/descript.xsd", "DMC-AE-A-04-10-0301-00A-022A-D")]
    [InlineData("http://www.s1000d.org/S1000D_4-0-1/xml_schema_flat/descript.xsd", "DMC-S1000D-A-04-10-0301-00A-022A-D")]
    [InlineData("http://www.s1000d.org/S1000D_4-0/xml_schema_flat/descript.xsd", "DMC-S1000D-A-04-10-0301-00A-022A-D")]
    [InlineData("http://www.s1000d.org/S1000D_4-0-2/xml_schema_flat/descript.xsd", "DMC-S1000D-D-04-10-0301-00A-022A-D")]
    [InlineData("http://www.s1000d.org/S1000D_6/xml_schema_flat/descript.xsd", "DMC-S1000D-H-04-10-0301-00A-022A-D")]
    public void DefaultBrexCode(string url, string expected)
    {
        var doc = XmlUtils.ReadMem(url.Length == 0 ? "<dmodule/>" :
            $"<dmodule xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" xsi:noNamespaceSchemaLocation=\"{url}\"/>");
        Assert.Equal(expected, S1kdToolsRuntime.Create().Brex.DefaultBrexCode(doc));
        Assert.NotNull(BrexCheck.LoadDefaultBrex(expected));
    }

    [Fact]
    public void LoadDefaultBrexKnowsEightCodes()
    {
        Assert.NotNull(BrexCheck.LoadDefaultBrex("DMC-S1000D-A-04-10-0301-00A-022A-D"));
        Assert.Null(BrexCheck.LoadDefaultBrex("DMC-S1000D-F-04-10-0301-00A-022A-D_001-00"));
    }

    [Fact]
    public void CompileStylesheet()
    {
        var rendering = S1kdToolsRuntime.Create().Rendering;
        var e = Assert.Throws<FileNotFoundException>(() => rendering.CompileStylesheet("missing.xsl", ResourceResolvers.None));
        Assert.Equal("There is no stylesheet called 'missing.xsl'.", e.Message);
        Assert.Throws<ArgumentNullException>(() => rendering.CompileStylesheet("x", null!));

        string main = "<xsl:stylesheet version=\"1.0\" xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"><xsl:import href=\"common.xsl\"/></xsl:stylesheet>";
        string common = "<xsl:stylesheet version=\"1.0\" xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"/>";
        var all = ResourceResolvers.FromDelegate(n => n switch
        {
            "main.xsl" => new MemoryStream(System.Text.Encoding.UTF8.GetBytes(main)),
            "common.xsl" => new MemoryStream(System.Text.Encoding.UTF8.GetBytes(common)),
            _ => null,
        });
        Assert.NotNull(rendering.CompileStylesheet("main.xsl", all));

        var onlyMain = ResourceResolvers.FromDelegate(n => n == "main.xsl" ? new MemoryStream(System.Text.Encoding.UTF8.GetBytes(main)) : null);
        Assert.ThrowsAny<Exception>(() => rendering.CompileStylesheet("main.xsl", onlyMain));
    }

    [Fact]
    public void RenderFormatsLineUp()
    {
        foreach (var name in Enum.GetNames<S1kdRenderFormat>())
            Assert.Equal((int)Enum.Parse<S1kdRenderFormat>(name), (int)Enum.Parse<RenderFormat>(name));
    }

    [Fact]
    public void EditRevisionAndLabels()
    {
        Assert.Equal("e3b0c44298fc1c14", EditRevision.Of(""));
        Assert.Equal("e3b0c44298fc1c14", EditRevision.Of(null));
        Assert.Equal("2 edits", EditSession.Label([new EditCommand(), new EditCommand()]));
        Assert.Equal("0 edits", EditSession.Label([]));
    }

    [Fact]
    public void SessionSetXmlUndoRedo()
    {
        var session = EditSession.Parse("<a/>");
        Assert.Throws<EditCommandException>(() => session.SetXml("<a>"));
        Assert.Equal(0, session.UndoDepth);
        Assert.Equal("b", session.SetXml("<b/>").Root);
        Assert.Equal(1, session.UndoDepth);
        Assert.Equal("Edit source", session.UndoLabel);
        Assert.Contains("<b />", session.Xml);
        Assert.True(session.Undo());
        Assert.Contains("<a />", session.Xml);
        Assert.Equal("Edit source", session.RedoLabel);
        Assert.True(session.Redo());
        Assert.False(session.Redo());
    }
}
