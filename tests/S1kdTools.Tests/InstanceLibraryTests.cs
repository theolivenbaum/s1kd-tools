// SPDX-License-Identifier: MIT

using System.Xml;
using Xunit;

namespace S1kdTools.Tests;

/// <summary>libs1kd parity scenarios for <see cref="Instance"/> (specs/core/instance.md §5).</summary>
public class InstanceLibraryTests
{
    private static string Case(string name, string file) => TestUtil.Sample("specs", "examples", "instance-library", name, file);

    private static string Expected(string name) => File.ReadAllText(Case(name, "expected.stdout"));

    private static Applicability VersionA()
    {
        var app = new Applicability();
        app.Assign("version", "prodattr", "A");
        return app;
    }

    [Theory]
    [InlineData("01-test.xml-Default", "test.xml", FilterMode.Default)]
    [InlineData("02-test.xml-Reduce", "test.xml", FilterMode.Reduce)]
    [InlineData("03-test.xml-Simplify", "test.xml", FilterMode.Simplify)]
    [InlineData("04-test.xml-Prune", "test.xml", FilterMode.Prune)]
    [InlineData("05-rich-Default", "DMC-EX-A-00-00-00-00A-040A-D_001-00_EN-CA.XML", FilterMode.Default)]
    [InlineData("06-rich-Reduce", "DMC-EX-A-00-00-00-00A-040A-D_001-00_EN-CA.XML", FilterMode.Reduce)]
    [InlineData("07-rich-Simplify", "DMC-EX-A-00-00-00-00A-040A-D_001-00_EN-CA.XML", FilterMode.Simplify)]
    [InlineData("08-rich-Prune", "DMC-EX-A-00-00-00-00A-040A-D_001-00_EN-CA.XML", FilterMode.Prune)]
    public void FilterMatchesTheCapturedResult(string name, string file, FilterMode mode)
    {
        var doc = XmlUtils.ReadDoc(TestUtil.Disk, Case(name, file));
        string before = XmlUtils.ToXmlString(doc);
        var result = Instance.Filter(doc, VersionA(), mode);
        Assert.Equal(Expected(name), XmlUtils.ToXmlString(result));
        Assert.Equal(before, XmlUtils.ToXmlString(doc));
    }

    [Fact]
    public void TrivialRoot()
    {
        var result = Instance.Filter(XmlUtils.ReadMem("<root/>"), VersionA(), FilterMode.Default);
        Assert.Equal(Expected("09-trivial-root").TrimEnd('\n'), XmlUtils.ToXmlString(result));
        Assert.Equal("<?xml version=\"1.0\" encoding=\"utf-8\"?><root />", XmlUtils.ToXmlString(result));
    }

    [Fact]
    public void EmptyDefinitionsGiveAnIdenticalCopy()
    {
        var doc = XmlUtils.ReadDoc(TestUtil.Disk, Case("10-no-definitions", "test.xml"));
        var result = Instance.Filter(doc, new Applicability(), FilterMode.Reduce);
        Assert.NotSame(doc, result);
        Assert.Equal(Expected("10-no-definitions"), XmlUtils.ToXmlString(result));
    }

    [Fact]
    public void InlineApplicsAloneAreNotFiltered()
    {
        const string xml = "<dmodule><inlineapplics><applic id=\"a\"><assert actidref=\"version\" actreftype=\"prodattr\" actvalues=\"B\"/></applic></inlineapplics><p refapplic=\"a\">x</p></dmodule>";
        var doc = XmlUtils.ReadMem(xml);
        var result = Instance.Filter(doc, VersionA(), FilterMode.Reduce);
        Assert.Equal(XmlUtils.ToXmlString(doc), XmlUtils.ToXmlString(result));
    }

    [Fact]
    public void LoadApplicFromPct()
    {
        var pct = XmlUtils.ReadMem("<pct><product id=\"prod-A\"><assign applicPropertyIdent=\"version\" applicPropertyType=\"prodattr\" applicPropertyValue=\"A\"/></product><product id=\"prod-B\"><assign applicPropertyIdent=\"version\" applicPropertyType=\"prodattr\" applicPropertyValue=\"B\"/></product></pct>");
        var defsDoc = new XmlDocument();
        var defs = defsDoc.CreateElement("defs");
        defsDoc.AppendChild(defs);
        Assert.Equal(1, Instance.LoadApplicFromPct(defs, pct, "prod-A"));
        Assert.Equal("<defs><assert applicPropertyIdent=\"version\" applicPropertyType=\"prodattr\" applicPropertyValues=\"A\" userDefined=\"true\" /></defs>", defs.OuterXml);
        Assert.Equal(0, Instance.LoadApplicFromPct(defs, pct, "prod-Z"));
        Assert.Equal(1, Instance.LoadApplicFromPct(defs, pct, "version:prodattr=B"));
        Assert.Equal("<defs><assert applicPropertyIdent=\"version\" applicPropertyType=\"prodattr\" userDefined=\"true\"><value>A</value><value>B</value></assert></defs>", defs.OuterXml);
    }

    [Fact]
    public void DefineApplicValueRespectsUserDefinitions()
    {
        var defsDoc = new XmlDocument();
        var defs = defsDoc.CreateElement("defs");
        defsDoc.AppendChild(defs);
        Instance.DefineApplicValue(defs, "v", "prodattr", "1", false, true);
        Instance.DefineApplicValue(defs, "v", "prodattr", "2", true, false);
        Assert.Equal("<defs><assert applicPropertyIdent=\"v\" applicPropertyType=\"prodattr\" applicPropertyValues=\"1\" userDefined=\"true\" /></defs>", defs.OuterXml);
        Instance.DefineApplicValue(defs, "v", "prodattr", "2", false, true);
        Instance.DefineApplicValue(defs, "v", "prodattr", "2", false, true);
        Assert.Equal(2, defs.FirstChild!.ChildNodes.Count);
        Instance.DefineApplicValue(defs, "w", "condition", "x", true, false);
        Instance.ClearPerDmApplic(defs);
        Assert.Single(defs.ChildNodes.Cast<XmlNode>());
    }

    [Fact]
    public void LoadApplicFromInst()
    {
        var inst = XmlUtils.ReadMem("<dmodule><identAndStatusSection><dmStatus><applic><assert applicPropertyIdent=\"version\" applicPropertyType=\"prodattr\" applicPropertyValues=\"A\"/></applic></dmStatus></identAndStatusSection></dmodule>");
        var defsDoc = new XmlDocument();
        var defs = defsDoc.CreateElement("defs");
        defsDoc.AppendChild(defs);
        Instance.LoadApplicFromInst(defs, inst);
        Assert.Equal("<defs><assert applicPropertyIdent=\"version\" applicPropertyType=\"prodattr\" applicPropertyValues=\"A\" userDefined=\"false\" perDm=\"true\" /></defs>", defs.OuterXml);
    }

    [Fact]
    public void AutoName()
    {
        var dm = XmlUtils.ReadMem("<dmodule><identAndStatusSection><dmAddress><dmIdent><dmCode modelIdentCode=\"EX\" systemDiffCode=\"A\" systemCode=\"00\" subSystemCode=\"0\" subSubSystemCode=\"0\" assyCode=\"00\" disassyCode=\"00\" disassyCodeVariant=\"A\" infoCode=\"040\" infoCodeVariant=\"A\" itemLocationCode=\"D\"/><language languageIsoCode=\"en\" countryIsoCode=\"CA\"/><issueInfo issueNumber=\"002\" inWork=\"01\"/></dmIdent></dmAddress></identAndStatusSection></dmodule>");
        Assert.Equal("DMC-EX-A-00-00-00-00A-040A-D_002-01_EN-CA.XML", Instance.AutoName("ignored.XML", dm, ".", false));
        Assert.Equal("out/DMC-EX-A-00-00-00-00A-040A-D_EN-CA.XML", Instance.AutoName("ignored.XML", dm, "out", true));
        Assert.Equal("out/x.xml", Instance.AutoName("dir/x.xml", XmlUtils.ReadMem("<other/>"), "out", false));
    }

    [Fact]
    public void SetOrigIssue30()
    {
        var doc = XmlUtils.ReadMem("<dmodule><idstatus><status><rpc>OLD</rpc></status></idstatus></dmodule>");
        Instance.SetOrig(doc, "12345/Company|67890/Partner");
        Assert.Equal("<dmodule><idstatus><status><rpc rpcname=\"Partner\">67890</rpc><orig origname=\"Company\">12345</orig></status></idstatus></dmodule>", doc.DocumentElement!.OuterXml);
    }

    [Fact]
    public void FlattenAlts()
    {
        var doc = XmlUtils.ReadMem("<dmodule><figureAlts id=\"fig-1\"><figure id=\"x\" a=\"1\"><title>T</title></figure></figureAlts><multimediaAlts><multimedia/><multimedia/></multimediaAlts></dmodule>");
        Instance.FlattenAlts(doc, false);
        Assert.Equal("<dmodule><figure id=\"fig-1\" a=\"1\"><title>T</title></figure><multimediaAlts><multimedia /><multimedia /></multimediaAlts></dmodule>", doc.DocumentElement!.OuterXml);
    }

    [Fact]
    public void CirTypesAndStylesheets()
    {
        Assert.Equal(17, Instance.SupportedCirTypes.Count);
        foreach (var t in Instance.SupportedCirTypes)
        {
            Assert.Equal("instance/" + t + ".xsl", Instance.GetCirXslResource(t));
            var text = Instance.DumpCirXsl(t);
            Assert.NotNull(text);
            var xsl = new System.Xml.Xsl.XslCompiledTransform();
            xsl.Load(XmlReader.Create(new StringReader(text!)));
        }
        Assert.Null(Instance.GetCirXslResource("PartRepository"));
    }

    [Fact]
    public void ResolveCirAddsRepositoryIdent()
    {
        var dm = XmlUtils.ReadMem("<dmodule><identAndStatusSection><dmStatus><security securityClassification=\"01\"/></dmStatus></identAndStatusSection><content><para><functionalItemRef functionalItemNumber=\"f1\"/></para></content></dmodule>");
        var cir = XmlUtils.ReadMem("<dmodule><identAndStatusSection><dmAddress><dmIdent><dmCode a=\"1\"/></dmIdent></dmAddress></identAndStatusSection><content><commonRepository><functionalItemRepository><functionalItemSpec><functionalItemIdent functionalItemNumber=\"f1\"/><name>N</name></functionalItemSpec></functionalItemRepository></commonRepository></content></dmodule>");
        Assert.True(Instance.ResolveCir(dm, new Applicability().Definitions, cir, true));
        Assert.Contains("<repositorySourceDmIdent><dmCode a=\"1\" /></repositorySourceDmIdent><security", XmlUtils.ToXmlString(dm));
        Assert.Contains("<functionalItemRef functionalItemNumber=\"f1\"><name>N</name></functionalItemRef>", XmlUtils.ToXmlString(dm));
        Assert.False(Instance.ResolveCir(dm, new Applicability().Definitions, XmlUtils.ReadMem("<unknownThing/>"), true));
    }

    [Fact]
    public void RemoveEmptyPmEntries()
    {
        var pm = XmlUtils.ReadMem("<pm><content><pmEntry><pmEntryTitle>A</pmEntryTitle><pmEntry><dmRef/></pmEntry><pmEntry><pmEntryTitle>B</pmEntryTitle></pmEntry></pmEntry><pmEntry/></content></pm>");
        Instance.RemoveEmptyPmEntries(pm);
        Assert.Equal("<pm><content><pmEntry><pmEntryTitle>A</pmEntryTitle><pmEntry><dmRef /></pmEntry></pmEntry></content></pm>", pm.DocumentElement!.OuterXml);
    }
}
