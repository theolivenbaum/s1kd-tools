// SPDX-License-Identifier: MIT

using System.Xml;
using System.Xml.Xsl;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace S1kdTools.Tests;

public class XmlUtilsTests
{
    [Fact]
    public void NewDocumentPreservesWhitespace() => Assert.True(XmlUtils.NewDocument().PreserveWhitespace);

    [Fact]
    public void SerialisationFollowsTheSharedRules()
    {
        string src = "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n" +
                     "<!DOCTYPE dmodule SYSTEM \"x.dtd\" [\n<!ENTITY e \"E\">\n]>\n" +
                     "<dmodule\n  a=\"1\"\n  b=\"x&#10;y&#9;&apos;q&quot;\">\n" +
                     "<para>&e; &#233; &apos; &gt; <![CDATA[ <x> ]]><a></a><b/><c /></para></dmodule>\n";
        var doc = XmlUtils.ReadMem(src);
        string expected = "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n" +
                          "<!DOCTYPE dmodule SYSTEM \"x.dtd\"[\n<!ENTITY e \"E\">\n]>\n" +
                          "<dmodule a=\"1\" b=\"x&#xA;y&#x9;'q&quot;\">\n" +
                          "<para>&e; \u00e9 ' &gt; <![CDATA[ <x> ]]><a></a><b /><c /></para></dmodule>\n";
        Assert.Equal(expected, XmlUtils.ToXmlString(doc));
    }

    [Fact]
    public void ADocumentWithoutDeclarationGainsOneWithNoNewline()
    {
        var doc = XmlUtils.ReadMem("<dmodule><x/></dmodule>");
        Assert.Equal("<?xml version=\"1.0\" encoding=\"utf-8\"?><dmodule><x /></dmodule>", XmlUtils.ToXmlString(doc));
    }

    [Fact]
    public void StandaloneIsKeptAndNoBomIsWritten()
    {
        var doc = XmlUtils.ReadMem("<?xml version=\"1.0\" standalone=\"yes\"?><a/>");
        using var ms = new MemoryStream();
        XmlUtils.SaveDoc(doc, ms);
        var bytes = ms.ToArray();
        Assert.Equal((byte)'<', bytes[0]);
        Assert.StartsWith("<?xml version=\"1.0\" encoding=\"utf-8\" standalone=\"yes\"?>", TestUtil.Utf8(bytes));
    }

    [Fact]
    public void ADoctypeWithoutSubsetIsWrittenWithBrackets()
    {
        var doc = XmlUtils.ReadMem("<!DOCTYPE dmodule><dmodule/>");
        Assert.Contains("<!DOCTYPE dmodule []>", XmlUtils.ToXmlString(doc));
    }

    [Fact]
    public void AnEntityDeclaredOnlyExternallyFailsToLoad()
    {
        var e = Assert.Throws<XmlException>(() => XmlUtils.ReadMem("<!DOCTYPE d SYSTEM \"x.dtd\"><d>&ext;</d>"));
        Assert.Contains("ext", e.Message);
    }

    [Fact]
    public void InternalSubsetDefaultsAreReadButNotWritten()
    {
        var doc = XmlUtils.ReadMem("<!DOCTYPE d [<!ATTLIST d inWork CDATA \"07\">]><d/>");
        Assert.Equal("07", doc.DocumentElement!.GetAttribute("inWork"));
        Assert.DoesNotContain("inWork=", XmlUtils.ToXmlString(doc));
    }

    [Fact]
    public void XPathHelpers()
    {
        var doc = XmlUtils.ReadMem("<a x='1'><b>one<c>two</c></b><b>three</b></a>");
        Assert.Equal("onetwo", XmlUtils.XPathFirstValue(doc, null, "//b"));
        Assert.Equal("1", XmlUtils.XPathFirstValue(doc, null, "/a/@x"));
        Assert.Null(XmlUtils.XPathFirstValue(doc, null, "//z"));
        Assert.Null(XmlUtils.XPathFirstNode(null, null, "//b"));
        var b2 = doc.DocumentElement!.ChildNodes[1]!;
        Assert.Equal("three", XmlUtils.XPathFirstValue(null, b2, "text()"));
    }

    [Fact]
    public void XPathOfElementsAndAttributes()
    {
        var doc = XmlUtils.ReadMem(
            "<dmodule>\n<identAndStatusSection><dmAddress><dmIdent><dmCode infoCode=\"040\"/></dmIdent></dmAddress></identAndStatusSection>\n" +
            "<content><description><levelledPara/><!--c--><levelledPara><para/>text<para/><x:foo xmlns:x='urn:x'/><para/></levelledPara></description></content></dmodule>");
        var para3 = doc.SelectNodes("//levelledPara[2]/para")![2]!;
        Assert.Equal("/dmodule[1]/content[1]/description[1]/levelledPara[2]/para[3]", XmlUtils.XPathOf(para3));
        Assert.Same(para3, doc.SelectSingleNode(XmlUtils.XPathOf(para3)));

        var attr = doc.SelectSingleNode("//dmCode/@infoCode")!;
        Assert.Equal("/dmodule[1]/identAndStatusSection[1]/dmAddress[1]/dmIdent[1]/dmCode[1]/@infoCode", XmlUtils.XPathOf(attr));
        Assert.Same(attr, doc.SelectSingleNode(XmlUtils.XPathOf(attr)));

        var foo = doc.SelectSingleNode("//*[local-name()='foo']")!;
        Assert.EndsWith("/levelledPara[2]/x:foo[1]", XmlUtils.XPathOf(foo));
        Assert.Equal("/", XmlUtils.XPathOf(doc));
    }

    [Fact]
    public void XPathOfTextCountsOnlyTrueTextSiblings()
    {
        var doc = XmlUtils.ReadMem("<a>\n  <!--c-->text</a>");
        var text = doc.DocumentElement!.LastChild!;
        Assert.Equal(XmlNodeType.Text, text.NodeType);
        Assert.Equal("/a[1]/text()[1]", XmlUtils.XPathOf(text));
        Assert.Equal("/a[1]/#whitespace[1]", XmlUtils.XPathOf(doc.DocumentElement.FirstChild!));
        Assert.Equal("/a[1]/comment()[1]", XmlUtils.XPathOf(doc.DocumentElement.ChildNodes[1]!));
    }

    [Fact]
    public void XPathOfTextInsideAnEntityReference()
    {
        var doc = XmlUtils.ReadMem("<!DOCTYPE a [<!ENTITY myent \"v\">]><a><para>&myent;</para></a>");
        var text = doc.SelectSingleNode("//para")!.FirstChild!.FirstChild!;
        Assert.Equal("/a[1]/para[1]/myent[1]/text()[1]", XmlUtils.XPathOf(text));
    }

    [Fact]
    public void RemoveDeleteElements()
    {
        var doc = XmlUtils.ReadMem("<a> <b change=\"delete\"/> <c changeType=\"delete\"><d/></c> <e change=\"add\"/> <f change=\"\" changeType=\"delete\"/></a>");
        XmlUtils.RemoveDeleteElements(doc);
        Assert.Equal("<a>   <e change=\"add\" /> </a>", doc.DocumentElement!.OuterXml);
    }
}

public class CsdbTests
{
    [Fact]
    public void ObjectTypesByName()
    {
        Assert.True(Csdb.IsDataModule("DMC-EX-A-00-00-00-00A-040A-D_001-00_EN-CA.XML"));
        Assert.True(Csdb.IsDataModule("DMC-EX-A-00-00-00-00A-040A-D_001-00_EN-CA.xml"));
        Assert.False(Csdb.IsDataModule("PMC-EX-12345-00001-00_001-00_EN-CA.XML"));
        Assert.False(Csdb.IsDataModule("DMC-EX.txt"));
        Assert.False(Csdb.IsDataModule("dmc-x.XML"));
        Assert.True(Csdb.IsDataModule("DMC-.XML"));
        Assert.True(Csdb.IsPublicationModule("PMC-EX-12345-00001-00_001-00_EN-CA.XML"));
        Assert.True(Csdb.IsIcn("ICN-EX-A-000000-A-00001-A-001-01.PNG"));
        Assert.True(Csdb.IsIcn("ICN-X"));
        Assert.False(Csdb.IsIcn("SMC-EX-A-00.XML"));
        Assert.True(Csdb.IsScormContentPackage("SME-X.XML"));
        Assert.True(Csdb.IsDataUpdateFile("UPE-X.xml"));
        Assert.True(Csdb.IsComment("COM-X.XML"));
        Assert.True(Csdb.IsIcnMetadataFile("IMF-X.XML"));
        Assert.True(Csdb.IsDataDispatchNote("DDN-X.XML"));
        Assert.True(Csdb.IsDataManagementList("DML-X.XML"));
    }

    [Theory]
    [InlineData("5", "1~10", true)]
    [InlineData("30", "20~100", true)]
    [InlineData("100", "20~100", true)]
    [InlineData("101", "20~100", false)]
    [InlineData("b", "a~c", true)]
    [InlineData("d", "a~c", false)]
    [InlineData("7", "7", true)]
    [InlineData("8", "7", false)]
    [InlineData("A", "A~C", true)]
    [InlineData("a", "A~C", false)]
    public void IsInRange(string value, string range, bool expected) => Assert.Equal(expected, Csdb.IsInRange(value, range));

    [Theory]
    [InlineData("2", "1|2|3", true)]
    [InlineData("5", "1|2|3", false)]
    [InlineData("25", "1|20~30|99", true)]
    [InlineData("50", "1|20~30|99", false)]
    [InlineData("", "a||b", true)]
    public void IsInSet(string value, string set, bool expected) => Assert.Equal(expected, Csdb.IsInSet(value, set));

    [Fact]
    public void StrMatch()
    {
        Assert.True(Csdb.StrMatch("DMC-", "DMC-EX-A.XML"));
        Assert.True(Csdb.StrMatch("DM?-", "DMC-EX-A.XML"));
        Assert.False(Csdb.StrMatch("PMC-", "DMC-EX-A.XML"));
        Assert.True(Csdb.StrMatch("dmc-", "DMC-X"));
        Assert.True(Csdb.StrMatch("", "anything"));
        Assert.False(Csdb.StrMatch("DMC-XYZ", "DMC"));
        Assert.True(Csdb.StrMatch("DMC??", "DMC"));
    }

    [Fact]
    public void LatestObjects()
    {
        string[] files = ["DMC-A_001-00_EN.XML", "DMC-A_002-00_EN.XML", "DMC-B_001-00_EN.XML"];
        Assert.Equal(["DMC-A_002-00_EN.XML", "DMC-B_001-00_EN.XML"], Csdb.ExtractLatestObjects(files));
        Assert.Equal(["DMC-A_001-00_EN.XML"], Csdb.RemoveLatestObjects(files));
        Assert.True(Csdb.CompareBaseName("dir/DMC-A.XML", "DMC-a.xml") == 0);
    }

    [Fact]
    public void OfficialIssue()
    {
        Assert.True(Csdb.IsOfficialIssue("DMC-X_001-00_EN-CA.XML"));
        Assert.False(Csdb.IsOfficialIssue("DMC-X_001-01_EN-CA.XML"));
        Assert.True(Csdb.IsOfficialIssue("DMC-X.XML"));
    }

    [Fact]
    public void FindConfigWalksUp()
    {
        string root = TestUtil.TempDir();
        string deep = Path.Combine(root, "a", "b", "c");
        Directory.CreateDirectory(deep);
        Directory.CreateDirectory(Path.Combine(root, "a", "b", ".defaults")); // a directory does not count
        File.WriteAllText(Path.Combine(root, "a", ".defaults"), "");

        Assert.True(Csdb.FindConfig(TestUtil.Disk, ".defaults", out string found, deep));
        Assert.Equal(Path.Combine(root, "a", ".defaults"), found);

        Assert.False(Csdb.FindConfig(TestUtil.Disk, ".nothing-here-" + Guid.NewGuid().ToString("N"), out string missing, deep));
        Assert.StartsWith(".nothing-here-", missing);
    }
}

public class LineInfoTests
{
    [Fact]
    public void LineOfTheEndOfTheStartTag()
    {
        string src = "<a>\n<b x=\"1\"\n y=\">\"\n/>\n</a>";
        var doc = XmlUtils.ReadMem(src);
        var info = LineInfo.Build(doc, src);
        var b = (XmlElement)doc.SelectSingleNode("//b")!;
        Assert.Equal(4, info.LineOf(b));
        Assert.Equal(1, info.LineOf(doc.DocumentElement));
        Assert.Equal(4, info.LineOfNode(b.GetAttributeNode("x")));
        Assert.Equal(0, info.LineOf(doc.CreateElement("new")));
        Assert.Equal(0, info.LineOf(null));
        Assert.Equal(0, info.LineOfNode(b.FirstChild));
    }

    [Fact]
    public void PrologAndCommentsAreSkipped()
    {
        string src = "<?xml version=\"1.0\"?>\n<!DOCTYPE a [\n<!ENTITY e \"<x>\">\n]>\n<!-- <c> -->\n<a><![CDATA[<d>]]>\n<b/></a>";
        var doc = XmlUtils.ReadMem(src);
        var info = LineInfo.Build(doc, src);
        Assert.Equal(6, info.LineOf(doc.DocumentElement));
        Assert.Equal(7, info.LineOf((XmlElement)doc.SelectSingleNode("//b")!));
    }

    [Fact]
    public void AnUnreadableFileGivesAnEmptyMap()
    {
        var doc = XmlUtils.ReadMem("<a/>");
        var info = LineInfo.BuildFromFile(doc, TestUtil.Disk, Path.Combine(TestUtil.TempDir(), "missing.xml"));
        Assert.Equal(0, info.LineOf(doc.DocumentElement));
    }
}

public class ResourceTests
{
    [Fact]
    public void EmbeddedDefaultBrexIsByteForByte()
    {
        string file = "DMC-S1000D-J-04-10-0301-00A-022A-D_001-00_EN-US.XML";
        Assert.True(EmbeddedResources.Exists("brexcheck/" + file));
        Assert.Equal(File.ReadAllBytes(TestUtil.Sample("specs", "s1000d", "default-brex", file)), EmbeddedResources.ReadBytes("brexcheck/" + file));
        Assert.Contains("brexcheck." + file, EmbeddedResources.List("brexcheck/"));
        // The patched issues replace the unpatched ones (REVIEW-data F02/F03).
        foreach (var patched in new[] { "E-04-10-0301-00A-022A-D_013-00", "F-04-10-0301-00A-022A-D_002-00",
                                        "G-04-10-0301-00A-022A-D_002-00", "H-04-10-0301-00A-022A-D_002-00" })
            Assert.True(EmbeddedResources.Exists($"brexcheck/DMC-S1000D-{patched}_EN-US.XML"), patched);
        Assert.False(EmbeddedResources.Exists("brexcheck/DMC-S1000D-H-04-10-0301-00A-022A-D_001-00_EN-US.XML"));
        Assert.Throws<FileNotFoundException>(() => EmbeddedResources.ReadText("nope/none.xml"));
        Assert.Null(EmbeddedResources.Open("nope/none.xml"));
    }

    [Fact]
    public void DirectoryResolverUsesTheLeafAndExtensions()
    {
        string dir = TestUtil.TempDir();
        File.WriteAllText(Path.Combine(dir, "ICN-1.PNG"), "png");
        var r = ResourceResolvers.Directory(TestUtil.Disk, [dir], [".png"]);
        using (var s = r.Open("ICN-1")) Assert.NotNull(s);
        Assert.Equal(Path.Combine(dir, "ICN-1.PNG"), r.LocalPath("../../ICN-1"));
        Assert.Null(r.Open("../secret"));
        Assert.Null(r.LocalPath("dir/"));
        Assert.Null(r.LocalPath(" "));
        Assert.Throws<ArgumentNullException>(() => ResourceResolvers.Directory(TestUtil.Disk, (IEnumerable<string>)null!));
    }

    [Fact]
    public void EarlierDirectoryWins()
    {
        string a = TestUtil.TempDir(), b = TestUtil.TempDir();
        File.WriteAllText(Path.Combine(a, "x.png"), "a");
        File.WriteAllText(Path.Combine(b, "x"), "b");
        var r = ResourceResolvers.Directory(TestUtil.Disk, [a, b], [".png"]);
        Assert.Equal(Path.Combine(a, "x.png"), r.LocalPath("x"));
    }

    [Fact]
    public void ComposeAndDelegate()
    {
        string dir = TestUtil.TempDir();
        File.WriteAllText(Path.Combine(dir, "x"), "file");
        var bytes = ResourceResolvers.FromDelegate(n => n == "x" ? new MemoryStream([1, 2]) : null);
        var files = ResourceResolvers.Directory(TestUtil.Disk, dir);

        var composed = ResourceResolvers.Compose(null, bytes, files);
        Assert.Null(composed.LocalPath("x"));
        using (var s = composed.Open("x")!) Assert.Equal(2, s.Length);

        var onlySecond = ResourceResolvers.Compose(ResourceResolvers.None, files);
        Assert.Equal(Path.Combine(dir, "x"), onlySecond.LocalPath("x"));
        Assert.Null(ResourceResolvers.None.Open("x"));
        Assert.Throws<ArgumentNullException>(() => ResourceResolvers.FromDelegate(null!));
    }

    [Fact]
    public void EmbeddedResolverUsesAPrefix()
    {
        var r = ResourceResolvers.Embedded("brexcheck/");
        using var s = r.Open("DMC-AE-A-04-10-0301-00A-022A-D_003-00.XML");
        Assert.NotNull(s);
        Assert.Null(r.LocalPath("DMC-AE-A-04-10-0301-00A-022A-D_003-00.XML"));
    }

    private const string Importer = """
        <xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
          <xsl:import href="common.xsl"/>
          <xsl:template match="/"><out><xsl:call-template name="c"/></out></xsl:template>
        </xsl:stylesheet>
        """;

    private const string Common = """
        <xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
          <xsl:template name="c">common</xsl:template>
        </xsl:stylesheet>
        """;

    private static XslCompiledTransform Compile(IResourceResolver resolver)
    {
        var reader = XmlReader.Create(new StringReader(Importer), new XmlReaderSettings(), ResourceXmlResolver.OpaqueBaseUri + "main.xsl");
        var xslt = new XslCompiledTransform();
        xslt.Load(reader, XsltSettings.Default, new ResourceXmlResolver(resolver));
        return xslt;
    }

    [Fact]
    public void ImportsResolveThroughTheResolver()
    {
        var resolver = ResourceResolvers.FromDelegate(n => n == "common.xsl" ? new MemoryStream(System.Text.Encoding.UTF8.GetBytes(Common)) : null);
        var xslt = Compile(resolver);
        var sw = new StringWriter();
        xslt.Transform(XmlReader.Create(new StringReader("<a/>")), null, sw);
        Assert.Contains("<out>common</out>", sw.ToString());

        var e = Assert.ThrowsAny<Exception>(() => Compile(ResourceResolvers.None));
        Assert.Contains("'common.xsl' was not found by the resource resolver.", e.ToString());
    }

    [Fact]
    public void ResolveUriUsesTheOpaqueBase()
    {
        var r = new ResourceXmlResolver(ResourceResolvers.None);
        Assert.Equal("s1kd-resource:///common.xsl", r.ResolveUri(null, "common.xsl").ToString());
        Assert.Throws<ArgumentNullException>(() => r.GetEntity(null!, null, null));
    }
}

public class IcnTests
{
    [Fact]
    public void AddIcnToADocumentWithoutDoctype()
    {
        var doc = XmlUtils.ReadMem("<dmodule><x/></dmodule>");
        Icn.AddIcn(doc, "graphics/ICN-X-001-01.PNG", false);
        Assert.Equal(
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<!DOCTYPE dmodule [\n<!NOTATION PNG SYSTEM \"PNG\">\n<!ENTITY ICN-X-001-01 SYSTEM \"ICN-X-001-01.PNG\" NDATA PNG>\n]>\n<dmodule><x /></dmodule>",
            Icn.SerializeWithDtd(doc));

        Icn.AddIcn(doc, "graphics/ICN-X-001-01.PNG", false);
        var decls = Icn.ParseInternalSubset(doc, out string name);
        Assert.Equal("dmodule", name);
        Assert.Single(decls.Notations);
        Assert.Single(decls.Entities);
    }

    [Fact]
    public void FullPathAndMultiDotNotation()
    {
        var doc = XmlUtils.ReadMem("<dmodule/>");
        Icn.AddIcn(doc, "graphics/ICN-X-001-01.tar.gz", true);
        var decls = Icn.ParseInternalSubset(doc, out _);
        Assert.Equal("tar.gz", decls.Notations[0].Name);
        Assert.Equal(new EntityDecl("ICN-X-001-01", "graphics/ICN-X-001-01.tar.gz", "tar.gz"), decls.Entities[0]);
    }

    [Fact]
    public void PreambleIsKeptAndDeclarationsFollowIt()
    {
        var doc = XmlUtils.ReadMem("<?xml version=\"1.0\" encoding=\"UTF-8\"?><!DOCTYPE dmodule [\n<!NOTATION JPG PUBLIC \"-//J\" \"jpg\">\n<!ENTITY e \"E\">\n]><dmodule>&e;</dmodule>");
        Icn.AddNotation(doc, "SVG", null, "svg");
        Icn.AddNotation(doc, "SVG", "ignored", "ignored");
        Icn.AddNotation(doc, null, null, null);
        string s = Icn.SerializeWithDtd(doc);
        Assert.StartsWith("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<!DOCTYPE dmodule [\n<!ENTITY e \"E\">\n<!NOTATION JPG PUBLIC \"-//J\" \"jpg\">\n<!NOTATION SVG SYSTEM \"svg\">\n]>\n<dmodule>", s);
    }

    [Theory]
    [InlineData("a/b/c.png", "c.png")]
    [InlineData("c.png", "c.png")]
    [InlineData("a/b/", "b")]
    [InlineData("", "")]
    [InlineData("///", "/")]
    [InlineData("a\\b", "a\\b")]
    public void BaseName(string path, string expected) => Assert.Equal(expected, Icn.BaseName(path));
}
