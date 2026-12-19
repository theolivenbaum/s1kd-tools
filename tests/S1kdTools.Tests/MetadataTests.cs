// SPDX-License-Identifier: MIT

using System.Xml;

namespace S1kdTools.Tests;

public class MetadataTests
{
    private static string DemoDm => TestUtil.Sample("samples", "datasets", "pdfdiff-demo", "csdb", "DMC-S1KDPDF-A-00-00-00-00A-040A-D_EN-CA.XML");
    private static string Brex30 => TestUtil.Sample("specs", "s1000d", "default-brex", "DMC-AE-A-04-10-0301-00A-022A-D_003-00.XML");

    private const string Small = """
        <?xml version="1.0"?>
        <dmodule>
          <identAndStatusSection>
            <dmAddress>
              <dmIdent>
                <dmCode modelIdentCode="EX" systemDiffCode="A" systemCode="00" subSystemCode="0" subSubSystemCode="0" assyCode="00" disassyCode="00" disassyCodeVariant="A" infoCode="040" infoCodeVariant="A" itemLocationCode="D"/>
                <language languageIsoCode="en" countryIsoCode="CA"/>
                <issueInfo issueNumber="001" inWork="01"/>
              </dmIdent>
              <dmAddressItems>
                <issueDate year="2026" month="06" day="25"/>
                <dmTitle><techName>Example</techName></dmTitle>
              </dmAddressItems>
            </dmAddress>
            <dmStatus issueType="new">
              <security securityClassification="01"/>
              <responsiblePartnerCompany enterpriseCode="RC"/>
              <originator enterpriseCode="OC"/>
              <qualityAssurance><firstVerification verificationType="tabtop"/><secondVerification verificationType="onobject"/></qualityAssurance>
            </dmStatus>
          </identAndStatusSection>
          <content><description><para>Hi</para></description></content>
        </dmodule>
        """;

    private static XmlDocument SmallDoc() => XmlUtils.ReadMem(Small);

    [Fact]
    public void Issue42DataModule()
    {
        var doc = XmlUtils.ReadDoc(TestUtil.Disk, DemoDm);
        Assert.Equal("S1KDPDF-A-00-00-00-00A-040A-D", Metadata.Get(doc, "dmCode"));
        Assert.Equal("S1KDPDF-A-00-00-00-00A-040A-D", Metadata.Get(doc, "code"));
        Assert.Equal("001-00", Metadata.Get(doc, "issueInfo"));
        Assert.Equal("en-CA", Metadata.Get(doc, "language"));
        Assert.Equal("4.2", Metadata.Get(doc, "issue"));
        Assert.Equal("descript", Metadata.Get(doc, "schema"));
        Assert.Equal("Hydraulic power system - General description", Metadata.Get(doc, "title"));
        Assert.Equal("unverified", Metadata.Get(doc, "qualityAssurance"));
        Assert.Equal("2026-03-17", Metadata.Get(doc, "issueDate"));
        Assert.Equal("dmodule", Metadata.Get(doc, "type"));
        Assert.Equal("All aircraft", Metadata.Get(doc, "applic"));
    }

    [Fact]
    public void Issue30Brex()
    {
        var doc = XmlUtils.ReadDoc(TestUtil.Disk, Brex30);
        Assert.Equal("AE-A-04-10-0301-00A-022A-D", Metadata.Get(doc, "dmCode"));
        Assert.Equal("AE-A-04-10-0301-00A-022A-D", Metadata.Get(doc, "brex"));
        Assert.Equal("changed", Metadata.Get(doc, "issueType"));
        Assert.Equal("01", Metadata.Get(doc, "securityClassification"));
        Assert.Equal("SIOM", Metadata.Get(doc, "responsiblePartnerCompany"));
        Assert.Equal("SF815", Metadata.Get(doc, "responsiblePartnerCompanyCode"));
        Assert.Equal("firstVerification", Metadata.Get(doc, "qualityAssurance"));
        Assert.Equal("tabtop", Metadata.Get(doc, "firstVerificationType"));
        Assert.Equal(doc.SelectSingleNode("//rfu/p")!.InnerText, Metadata.Get(doc, "reasonForUpdate"));
        Assert.Equal("3.0", Metadata.Get(doc, "issue"));
        Assert.False(Metadata.HasNode(doc, "applic"));
    }

    [Fact]
    public void MissingAndUnknownKeys()
    {
        var doc = SmallDoc();
        Assert.Null(Metadata.Get(doc, "learnCode"));
        Assert.False(Metadata.HasNode(doc, "learnCode"));
        Assert.False(Metadata.HasNode(doc, "url"));
        Assert.False(Metadata.HasNode(doc, "bogus"));
        Assert.Throws<ArgumentException>(() => Metadata.Get(doc, "bogus"));
        Assert.Throws<ArgumentException>(() => Metadata.Set(doc, "bogus", "x"));
        Assert.False(Metadata.IsKnown("path"));
    }

    [Fact]
    public void SimpleEdits()
    {
        var doc = SmallDoc();
        Assert.True(Metadata.Set(doc, "techName", "X"));
        Assert.Equal("X", Metadata.Get(doc, "techName"));
        Assert.True(Metadata.Set(doc, "issueNumber", "002"));
        Assert.Equal("002", Metadata.Get(doc, "issueNumber"));
        Assert.True(Metadata.Set(doc, "securityClassification", "02"));
        Assert.Equal("02", Metadata.Get(doc, "securityClassification"));
    }

    [Fact]
    public void DmCodeEdits()
    {
        var doc = SmallDoc();
        Assert.True(Metadata.Set(doc, "dmCode", "DMC-X-A-00-00-00-00A-040A-D-H30C"));
        var code = (XmlElement)doc.SelectSingleNode("//dmCode")!;
        Assert.Equal("H30", code.GetAttribute("learnCode"));
        Assert.Equal("C", code.GetAttribute("learnEventCode"));
        Assert.Equal("X-A-00-00-00-00A-040A-D-H30C", Metadata.Get(doc, "dmCode"));

        string before = doc.OuterXml;
        Assert.False(Metadata.Set(doc, "dmCode", "bad"));
        Assert.Equal(before, doc.OuterXml);
    }

    [Fact]
    public void Dates()
    {
        var doc = SmallDoc();
        Assert.True(Metadata.Set(doc, "issueDate", "2026-06-25"));
        Assert.False(Metadata.Set(doc, "issueDate", "June 25"));
        Assert.Equal("25.06.2026", Metadata.Get(doc, "issueDate", "%d.%m.%Y"));
        Assert.Equal("176", Metadata.Get(doc, "issueDate", "%j"));
        Assert.Equal("26", Metadata.Get(doc, "issueDate", "%y"));
        Assert.Equal("100%", Metadata.Strftime("100%%", DateTime.Now));
        Assert.Equal("%Q-2026", Metadata.Strftime("%Q-%Y", new DateTime(2026, 1, 1)));
        Assert.Equal("17 March 2026 (Tue) 076 %Q", Metadata.Strftime("%d %B %Y (%a) %j %Q", new DateTime(2026, 3, 17)));

        Assert.True(Metadata.Set(doc, "issueDate", "2026-3-5T10:00"));
        Assert.Equal("3", ((XmlElement)doc.SelectSingleNode("//issueDate")!).GetAttribute("month"));
        Assert.True(Metadata.Set(doc, "issueDate", "2026-13-5"));
        Assert.Null(Metadata.Get(doc, "issueDate"));
    }

    [Fact]
    public void Verification()
    {
        var doc = SmallDoc();
        Assert.True(Metadata.Set(doc, "firstVerificationType", "unverified"));
        Assert.Equal("<qualityAssurance><unverified /></qualityAssurance>", doc.SelectSingleNode("//qualityAssurance")!.OuterXml);
        Assert.True(Metadata.Set(doc, "firstVerificationType", "tabtop"));
        Assert.Equal("<qualityAssurance><firstVerification verificationType=\"tabtop\" /></qualityAssurance>", doc.SelectSingleNode("//qualityAssurance")!.OuterXml);
        Assert.True(Metadata.Set(doc, "secondVerificationType", "onobject"));
        Assert.Equal("secondVerification", Metadata.Get(doc, "qualityAssurance"));
    }

    [Fact]
    public void SchemaAndIssue()
    {
        var doc = SmallDoc();
        Assert.True(Metadata.Set(doc, "schemaUrl", "http://www.s1000d.org/S1000D_4-1/xml_schema_flat/descript.xsd"));
        Assert.Equal("4.1", Metadata.Get(doc, "issue"));
        Assert.True(Metadata.Set(doc, "issue", "5.0"));
        Assert.Equal("http://www.s1000d.org/S1000D_5-0/xml_schema_flat/descript.xsd", Metadata.Get(doc, "schemaUrl"));
        Assert.False(Metadata.Set(doc, "issue", "9.9"));
        Assert.True(Metadata.Set(doc, "issue", "6"));
        Assert.Null(Metadata.Get(doc, "issue"));
        Assert.True(Metadata.HasNode(doc, "issue"));
    }

    [Fact]
    public void InfoNameCreateAndRemove()
    {
        var doc = SmallDoc();
        Assert.True(Metadata.Set(doc, "infoName", "Desc"));
        Assert.Equal("<dmTitle><techName>Example</techName><infoName>Desc</infoName></dmTitle>", doc.SelectSingleNode("//dmTitle")!.OuterXml);
        Assert.Equal("Example - Desc", Metadata.Get(doc, "title"));
        Assert.True(Metadata.Set(doc, "infoNameVariant", "V"));
        Assert.Equal("Example - Desc, V", Metadata.Get(doc, "title"));
        Assert.True(Metadata.Set(doc, "infoName", ""));
        Assert.Null(doc.SelectSingleNode("//infoName"));
    }

    [Fact]
    public void EnterpriseNames()
    {
        var doc = SmallDoc();
        Assert.True(Metadata.Set(doc, "originator", "ACME"));
        Assert.Equal("<originator enterpriseCode=\"OC\"><enterpriseName>ACME</enterpriseName></originator>", doc.SelectSingleNode("//originator")!.OuterXml);
        Assert.True(Metadata.Set(doc, "responsiblePartnerCompany", "RPC"));
        Assert.Equal("RPC", Metadata.Get(doc, "responsiblePartnerCompany"));
        Assert.Equal("RC", Metadata.Get(doc, "responsiblePartnerCompanyCode"));
    }

    [Fact]
    public void RemarksReasonAndSkill()
    {
        var doc = SmallDoc();
        Assert.True(Metadata.Set(doc, "remarks", "R"));
        Assert.Equal("remarks", ((XmlElement)doc.SelectSingleNode("//dmStatus/*[last()]")!).Name);
        Assert.Equal("<remarks><simplePara>R</simplePara></remarks>", doc.SelectSingleNode("//remarks")!.OuterXml);
        Assert.True(Metadata.Set(doc, "reasonForUpdate", "U"));
        Assert.Equal("qualityAssurance", doc.SelectSingleNode("//reasonForUpdate")!.PreviousSibling!.Name);
        Assert.True(Metadata.Set(doc, "skillLevelCode", "sk01"));
        Assert.Equal("qualityAssurance", doc.SelectSingleNode("//skillLevel")!.PreviousSibling!.Name);
        Assert.Equal("sk01", Metadata.Get(doc, "skillLevelCode"));
    }

    [Fact]
    public void ReadOnlyKeys()
    {
        var doc = SmallDoc();
        Assert.False(Metadata.Set(doc, "title", "x"));
        Assert.False(Metadata.Set(doc, "issueInfo", "x"));
        Assert.False(Metadata.Set(doc, "language", "x"));
        Assert.False(Metadata.Set(doc, "commentTitle", "x"));
    }

    [Fact]
    public void LegacyEdits()
    {
        var doc = XmlUtils.ReadDoc(TestUtil.Disk, Brex30);
        Assert.True(Metadata.Set(doc, "modelIdentCode", "ZZ"));
        Assert.Equal("ZZ", doc.SelectSingleNode("//modelic")!.InnerText);
        Assert.True(Metadata.Set(doc, "issueNumber", "004"));
        var issno = (XmlElement)doc.SelectSingleNode("//issno")!;
        Assert.Equal("004", issno.GetAttribute("issueNumber"));
        Assert.Equal("003", issno.GetAttribute("issno"));
        Assert.Equal("004", Metadata.Get(doc, "issueNumber"));
    }

    [Fact]
    public void IcnNames()
    {
        const string name = "ICN-S1000DBIKE-AAA-D000000-0-U8025-00555-A-001-01.PNG";
        Assert.Equal("icn", Metadata.GetIcn(name, "type"));
        Assert.Equal("ICN-S1000DBIKE-AAA-D000000-0-U8025-00555-A-001-01", Metadata.GetIcn(name, "code"));
        Assert.Equal("01", Metadata.GetIcn(name, "securityClassification"));
        Assert.Equal("001", Metadata.GetIcn(name, "issueNumber"));
        Assert.Equal("ICN-S1000DBIKE-AAA-D000000-0-U8025-00555-A-001-01", Metadata.GetIcn("dir/sub/" + name, "code"));
        Assert.Null(Metadata.GetIcn(name, "techName"));
    }

    [Fact]
    public void ConditionContent()
    {
        var doc = SmallDoc();
        Assert.Equal("001-01", Metadata.GetConditionContent(doc, "issueInfo", null));
        Assert.Equal("Example", Metadata.GetConditionContent(doc, "techName", null));
        Assert.Equal("", Metadata.GetConditionContent(doc, "issueNumber", null));
        Assert.Null(Metadata.GetConditionContent(doc, "learnCode", null));
    }

    [Fact]
    public void KeyTable()
    {
        Assert.Equal(72, Metadata.Keys.Count);
        Assert.Equal(72, Metadata.Keys.Select(k => k.Name).Distinct().Count());
        Assert.Equal(61, Metadata.Keys.Count(k => k.Editable));
        string[] readOnly = ["commentCode", "ddnCode", "dmlCode", "issueInfo", "language", "qualityAssurance", "schema", "source", "title", "type", "url"];
        Assert.Equal(readOnly.OrderBy(x => x), Metadata.Keys.Where(k => !k.Editable).Select(k => k.Name).OrderBy(x => x));
        Assert.Equal(["code", "issueNumber", "securityClassification", "type"], Metadata.IcnKeys);
    }

    [Fact]
    public void Issue6UrlHasNoIssue()
    {
        var doc = XmlUtils.ReadMem("<dmodule xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" xsi:noNamespaceSchemaLocation=\"http://www.s1000d.org/S1000D_6/xml_schema_flat/descript.xsd\"/>");
        Assert.Null(Metadata.Get(doc, "issue"));
        Assert.Equal("descript", Metadata.Get(doc, "schema"));
    }
}
