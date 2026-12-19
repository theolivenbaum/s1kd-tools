// SPDX-License-Identifier: MIT

using System.Xml;

namespace S1kdTools.Tests;

/// <summary>The BrexCheck library: specs/core/brexcheck.md §7.</summary>
public class BrexCheckTests
{
    private static XmlDocument Xml(string s) => XmlUtils.ReadMem(s);

    private static XmlDocument Brex(string rules, string brexAttrs = "") => Xml($"""
        <dmodule><content><brex{brexAttrs}><contextRules>{rules}</contextRules></brex></content></dmodule>
        """);

    private const string Prohibited = """
        <structureObjectRule><brDecisionRef brDecisionIdentNumber="BREX-TEST-00001"/>
        <objectPath allowedObjectFlag="0">//prohibited</objectPath><objectUse>No.</objectUse></structureObjectRule>
        """;

    [Fact]
    public void FlagZeroRule()
    {
        var brex = Brex(Prohibited);
        Assert.Equal(0, BrexCheck.Check(Xml("<dmodule><content/></dmodule>"), brex, BrexCheckOptions.None, out var ok));
        Assert.NotNull(ok.SelectSingleNode("/brexCheck/document/brex/noErrors"));
        Assert.Null(ok.SelectSingleNode("//brex/error"));

        Assert.Equal(1, BrexCheck.Check(Xml("<dmodule><content><prohibited a=\"1\"/></content></dmodule>"), brex, BrexCheckOptions.None, out var bad));
        var err = (XmlElement)bad.SelectSingleNode("//brex/error")!;
        Assert.Equal("yes", err.GetAttribute("fail"));
        Assert.Equal("//prohibited", err["objectPath"]!.InnerText);
        Assert.Equal("0", err["objectPath"]!.GetAttribute("allowedObjectFlag"));
        Assert.Equal("No.", err["objectUse"]!.InnerText);
        Assert.Equal("BREX-TEST-00001", err["brDecisionRef"]!.GetAttribute("brDecisionIdentNumber"));
        Assert.Equal("/dmodule[1]/content[1]/prohibited[1]", ((XmlElement)err.SelectSingleNode("object")!).GetAttribute("xpath"));
        Assert.Equal("""<prohibited a="1" />""", err.SelectSingleNode("object")!.InnerXml);
        Assert.StartsWith("""<?xml version="1.0" encoding="utf-8"?><brexCheck layered="no" checkObjectValues="no" snsCheck="no" notationCheck="no"><document path="-"><brex path="-"><error fail="yes"><brDecisionRef""",
            XmlUtils.ToXmlString(bad));
    }

    [Fact]
    public void ValueRules()
    {
        var brex = Brex("""
            <structureObjectRule><objectPath allowedObjectFlag="2">//para/@status</objectPath>
            <objectValue valueAllowed="draft"/><objectValue valueAllowed="final"/></structureObjectRule>
            """);
        var good = Xml("""<dmodule><para status="draft"/></dmodule>""");
        var bad = Xml("""<dmodule><para status="bogus"/></dmodule>""");
        Assert.Equal(0, BrexCheck.Check(good, brex, BrexCheckOptions.Values, out _));
        Assert.Equal(1, BrexCheck.Check(bad, brex, BrexCheckOptions.Values, out var r));
        Assert.Equal("""<para status="bogus" />""", r.SelectSingleNode("//object")!.InnerXml);
        Assert.Equal(0, BrexCheck.Check(bad, brex, BrexCheckOptions.None, out _));
    }

    [Theory]
    [InlineData("range", "1~5|9", "3", true)]
    [InlineData("range", "1~5|9", "9", true)]
    [InlineData("range", "1~5|9", "05.0", true)]
    [InlineData("range", "1~5|9", "10", false)]
    [InlineData("pattern", "[A-Z]{3}", "ABC", true)]
    [InlineData("pattern", "[A-Z]{3}", "ABCD", false)]
    [InlineData("pattern", "[A-Z]{3}", "xyz", false)]
    [InlineData("pattern", "[", "[", false)]
    [InlineData("single", "abc", "abc", true)]
    [InlineData("single", "abc", "ABC", false)]
    public void ValueForms(string form, string allowed, string value, bool passes)
    {
        var brex = Brex($"""<structureObjectRule><objectPath allowedObjectFlag="2">//v</objectPath><objectValue valueForm="{form}" valueAllowed="{allowed}"/></structureObjectRule>""");
        var doc = Xml($"<dmodule><v>{value}</v></dmodule>");
        Assert.Equal(passes ? 0 : 1, BrexCheck.Check(doc, brex, BrexCheckOptions.Values, out _));
    }

    [Theory]
    [InlineData("42", "", 0)]
    [InlineData("99", "systemCode/99", 1)]
    public void Sns(string system, string error, int expected)
    {
        var brex = Xml("<dmodule><content><brex><snsRules><snsDescr><snsSystem><snsCode>42</snsCode></snsSystem></snsDescr></snsRules></brex></content></dmodule>");
        var doc = Xml($"""<dmodule><identAndStatusSection><dmAddress><dmIdent><dmCode systemCode="{system}" subSystemCode="0" subSubSystemCode="0" assyCode="00"/></dmIdent></dmAddress></identAndStatusSection></dmodule>""");
        Assert.Equal(expected, BrexCheck.Check(doc, brex, BrexCheckOptions.Sns, out var r));
        if (expected == 0) Assert.NotNull(r.SelectSingleNode("//sns/noErrors"));
        else Assert.Equal(error, r.SelectSingleNode("//sns/error/code")!.InnerText + "/" + r.SelectSingleNode("//sns/error/invalidValue")!.InnerText);
        Assert.Equal("normal", r.DocumentElement!.GetAttribute("snsCheck"));
    }

    [Fact]
    public void Notations()
    {
        var brex = Xml("""
            <dmodule><content><brex><notationRuleList><notationRule><notationName allowedNotationFlag="0">png</notationName><objectUse>No PNG.</objectUse></notationRule></notationRuleList></brex></content></dmodule>
            """);
        var doc = Xml("""
            <!DOCTYPE dmodule [<!NOTATION png SYSTEM "png"><!ENTITY img SYSTEM "a.png" NDATA png>]>
            <dmodule/>
            """);
        Assert.Equal(1, BrexCheck.Check(doc, brex, BrexCheckOptions.Notations, out var r));
        Assert.Equal("png", r.SelectSingleNode("//notations/error/invalidNotation")!.InnerText);
        Assert.Equal("No PNG.", r.SelectSingleNode("//notations/error/objectUse")!.InnerText);

        Assert.Equal(0, BrexCheck.Check(Xml("<dmodule/>"), brex, BrexCheckOptions.Notations, out var none));
        Assert.Null(none.SelectSingleNode("//notations"));
    }

    [Fact]
    public void Severity()
    {
        var brsl = new BrexSeverityLevels(Xml("""
            <brSeverityLevels><brSeverityLevel value="brsl01" fail="yes">Error</brSeverityLevel><brSeverityLevel value="brsl02" fail="no">Warning</brSeverityLevel></brSeverityLevels>
            """));
        Assert.True(brsl.IsFailure("brsl01"));
        Assert.False(brsl.IsFailure("brsl02"));
        Assert.True(brsl.IsFailure("nope"));
        Assert.Equal("Warning", brsl.Type("brsl02"));
        Assert.Null(brsl.Type("nope"));

        var doc = Xml("<dmodule><para/></dmodule>");
        BrexModule[] Chain(string sev, string def = "") =>
        [
            new(Brex($"""<structureObjectRule{sev}><objectPath allowedObjectFlag="0">//para</objectPath></structureObjectRule>""", def), "b"),
        ];

        Assert.Equal(0, BrexCheck.Check(doc, Chain(" brSeverityLevel=\"brsl02\""), BrexCheckOptions.None, "d", false, brsl, out var warn));
        var err = (XmlElement)warn.SelectSingleNode("//brex/error")!;
        Assert.Equal("brsl02", err.GetAttribute("brSeverityLevel"));
        Assert.Equal("no", err.GetAttribute("fail"));
        Assert.Equal("Warning", err["type"]!.InnerText);

        Assert.Equal(1, BrexCheck.Check(doc, Chain(" brSeverityLevel=\"brsl01\""), BrexCheckOptions.None, "d", false, brsl, out var fail));
        err = (XmlElement)fail.SelectSingleNode("//brex/error")!;
        Assert.False(err.HasAttribute("fail"));
        Assert.Equal("Error", err["type"]!.InnerText);

        Assert.Equal(1, BrexCheck.Check(doc, Chain(" brSeverityLevel=\"brsl02\""), BrexCheckOptions.None, "d", false, null, out var noBrsl));
        Assert.Null(noBrsl.SelectSingleNode("//type"));

        Assert.Equal(0, BrexCheck.Check(doc, Chain("", " defaultBrSeverityLevel=\"brsl02\""), BrexCheckOptions.None, "d", false, brsl, out _));

        Assert.Equal(1, BrexCheck.Check(doc, Chain(" brSeverityLevel=\"brsl09\""), BrexCheckOptions.None, "d", false, brsl, out var unknown));
        Assert.Contains("<type></type>", XmlUtils.ToXmlString(unknown));
    }

    [Fact]
    public void UnevaluablePathsAreXPathErrors()
    {
        var brex = Brex("""
            <structureObjectRule><objectPath allowedObjectFlag="0">//para[matches(., 'x')]</objectPath></structureObjectRule>
            <structureObjectRule><objectPath allowedObjectFlag="0">str:tokenize('a')</objectPath></structureObjectRule>
            <structureObjectRule><objectPath allowedObjectFlag="0">//xlink:href</objectPath></structureObjectRule>
            <structureObjectRule><objectPath allowedObjectFlag="0">count(//para) &gt; 0</objectPath></structureObjectRule>
            <structureObjectRule><objectPath allowedObjectFlag="0">//para[</objectPath></structureObjectRule>
            """);
        Assert.Equal(0, BrexCheck.Check(Xml("<dmodule><para>x</para></dmodule>"), brex, BrexCheckOptions.None, out var r));
        Assert.Equal(5, r.SelectNodes("//xpathError")!.Count);
        Assert.Null(r.SelectSingleNode("//noErrors"));
        Assert.Equal("/dmodule[1]/content[1]/brex[1]/contextRules[1]/structureObjectRule[4]/objectPath[1]",
            ((XmlElement)r.SelectNodes("//xpathError")![3]!).GetAttribute("xpath"));
    }

    [Fact]
    public void RulesContext()
    {
        var brex = Brex("""<structureObjectRule><objectPath allowedObjectFlag="0">//para</objectPath></structureObjectRule>""")
            .DocumentElement!.OwnerDocument;
        var ctx = (XmlElement)brex.SelectSingleNode("//contextRules")!;
        var doc = Xml("""<dmodule xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" xsi:noNamespaceSchemaLocation="u.xsd"><para/></dmodule>""");
        Assert.Equal(1, BrexCheck.Check(doc, brex, BrexCheckOptions.None, out _));
        ctx.SetAttribute("rulesContext", "u.xsd");
        Assert.Equal(1, BrexCheck.Check(doc, brex, BrexCheckOptions.None, out _));
        ctx.SetAttribute("rulesContext", "other.xsd");
        Assert.Equal(0, BrexCheck.Check(doc, brex, BrexCheckOptions.None, out _));
    }

    [Fact]
    public void DefaultBrexAgainstRealModule()
    {
        var brex = BrexCheck.LoadDefaultBrex("DMC-S1000D-J-04-10-0301-00A-022A-D")!;
        Assert.Equal("J", ((XmlElement)brex.SelectSingleNode("//dmIdent/dmCode")!).GetAttribute("systemDiffCode"));
        Assert.NotNull(brex.SelectSingleNode("//structureObjectRule"));

        var doc = XmlUtils.ReadDoc(TestUtil.Sample("specs", "examples", "validate", "09-valid-sample", "DMC-S1KDTOOLS-A-32-00-00-00A-040A-D_EN-CA.XML"));
        BrexCheck.CheckDefault(doc, BrexCheckOptions.Values | BrexCheckOptions.Notations, out var report);
        Assert.Equal("DMC-S1000D-G-04-10-0301-00A-022A-D", ((XmlElement)report.SelectSingleNode("//brex")!).GetAttribute("path"));
        Assert.Empty(report.SelectNodes("//xpathError")!.OfType<XmlNode>());
    }

    [Fact]
    public void LayeredAttributeAndOneBrexElementPerModule()
    {
        var brex = Brex(Prohibited);
        var doc = Xml("<dmodule><prohibited/></dmodule>");
        Assert.Equal(2, BrexCheck.Check(doc, [new BrexModule(brex, "a"), new BrexModule(brex, "a")], BrexCheckOptions.None, "d", out var r));
        Assert.Equal("yes", r.DocumentElement!.GetAttribute("layered"));
        Assert.Equal(2, r.SelectNodes("//brex")!.Count);
    }
}
