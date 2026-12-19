// SPDX-License-Identifier: MIT

using System.Xml;
using S1kdTools.Tools;

namespace S1kdTools.Tests;

/// <summary>
/// Deliberate S1000D-conformance fixes for applicability (data types, open-text attributes, unassigned
/// properties, CCT dependency cycles, line numbers) and for common information repositories
/// (repcheck, instance -R, newupf). See PROGRESS.md "Deliberate deviations from the oracle".
/// </summary>
public class ConformanceApplicCirTests
{
    private static TestUtil.Result Run(string dir, string tool, params string[] args) =>
        TestUtil.InDirectory(dir, () => TestUtil.RunTool(ToolRegistry.Find(tool)!, null, args));

    private const string Ident = """
        <dmIdent><dmCode modelIdentCode="EX" systemDiffCode="A" systemCode="00" subSystemCode="0" subSubSystemCode="0" assyCode="00" disassyCode="00" disassyCodeVariant="A" infoCode="{0}" infoCodeVariant="A" itemLocationCode="D"/><language languageIsoCode="en" countryIsoCode="CA"/><issueInfo issueNumber="{1}" inWork="00"/></dmIdent>
        """;

    private static string Dm(string infoCode, string content, string issue = "001") =>
        "<dmodule><identAndStatusSection><dmAddress>" + string.Format(Ident, infoCode, issue)
        + "<dmAddressItems><issueDate year=\"2026\" month=\"01\" day=\"01\"/><dmTitle><techName>T</techName></dmTitle></dmAddressItems></dmAddress>"
        + "<dmStatus issueType=\"new\"><security securityClassification=\"01\"/><responsiblePartnerCompany enterpriseCode=\"12345\"/><originator enterpriseCode=\"12345\"/>"
        + "<applic><displayText><simplePara>All</simplePara></displayText></applic><qualityAssurance><unverified/></qualityAssurance></dmStatus>"
        + "</identAndStatusSection><content>" + content + "</content></dmodule>";

    private const string Act = """
        <applicCrossRefTable><productAttributeList>
          <productAttribute id="serialno" valueDataType="integer"><name>S</name><descr>S</descr><enumeration applicPropertyValues="1~999"/></productAttribute>
          <productAttribute id="weight" valueDataType="real"><name>W</name><descr>W</descr></productAttribute>
          <productAttribute id="lbl"><name>L</name><descr>L</descr></productAttribute>
          <productAttribute id="model"><name>M</name><descr>M</descr><enumeration applicPropertyValues="A|B|C"/></productAttribute>
          <productAttribute id="mk" valuePattern="Mk[0-9]"><name>K</name><descr>K</descr><enumeration applicPropertyValues="Mk1|Mk9"/></productAttribute>
          <externalProductAttribute id="extattr"/>
        </productAttributeList></applicCrossRefTable>
        """;

    private static string Assert1(string id, string ident, string values, string type = "prodattr") =>
        $"<applic id=\"{id}\"><assert applicPropertyIdent=\"{ident}\" applicPropertyType=\"{type}\" applicPropertyValues=\"{values}\"/></applic>";

    private static string Write(string dir, string name, string xml)
    {
        File.WriteAllText(Path.Combine(dir, name), xml);
        return name;
    }

    // ------------------------------------------------------------------ values by data type (F8)

    [Fact]
    public void ValuesAreComparedByDeclaredDataType()
    {
        Assert.True(Csdb.IsInSet("007", "7", "integer"));
        Assert.True(Csdb.IsInSet("1.0", "1", "real"));
        Assert.True(Csdb.IsInSet("7", "1~999", "integer"));
        Assert.False(Csdb.IsInSet("007", "7", "string"));
        Assert.False(Csdb.IsInSet("007", "7", null));
        Assert.True(Csdb.ValuesEqual("007|2", "7|2", "integer"));
        Assert.False(Csdb.ValuesEqual("7|2", "7~2", "integer"));
        Assert.True(Csdb.IsValidOfType("-12", "integer"));
        Assert.False(Csdb.IsValidOfType("1.5", "integer"));
        Assert.True(Csdb.IsValidOfType("1.5", "real"));
        Assert.False(Csdb.IsValidOfType("1", "boolean"));
    }

    [Fact]
    public void DefinitionsCarryTheDeclaredDataType()
    {
        var act = new XmlDocument();
        act.LoadXml(Dm("00W", Act));
        var app = new Applicability();
        app.Assign("serialno", "prodattr", "007");
        var assert = new XmlDocument();
        assert.LoadXml("<assert applicPropertyIdent=\"serialno\" applicPropertyType=\"prodattr\" applicPropertyValues=\"7\"/>");
        Assert.False(app.Eval(assert.DocumentElement!, false));
        app.ApplyDataTypes(act, null);
        Assert.True(app.Eval(assert.DocumentElement!, false));
        // Chap 7.8 §2.2.1.2: an asserted value not of the data type gives true.
        assert.DocumentElement!.SetAttribute("applicPropertyValues", "seven");
        Assert.True(app.Eval(assert.DocumentElement!, false));
        Assert.Equal("string", Applicability.DeclaredDataType(act, null, "lbl", "prodattr"));
        Assert.Null(Applicability.DeclaredDataType(act, null, "nosuch", "prodattr"));
    }

    [Fact]
    public void InstanceKeepsContentWhoseNumericValueMatches()
    {
        string dir = TestUtil.TempDir();
        Write(dir, "ACT.XML", Dm("00W", Act));
        string dm = Write(dir, "DMC-EX-A-00-00-00-00A-040A-D_001-00_EN-CA.XML", Dm("040",
            "<referencedApplicGroup>" + Assert1("a1", "serialno", "7") + Assert1("a2", "weight", "1") + Assert1("a3", "lbl", "07") + "</referencedApplicGroup>"
            + "<description><para applicRefId=\"a1\">P1</para><para applicRefId=\"a2\">P2</para><para applicRefId=\"a3\">P3</para></description>"));
        var r = Run(dir, "instance", "-1", "ACT.XML", "-s", "serialno:prodattr=007", "-s", "weight:prodattr=1.0", "-s", "lbl:prodattr=7", dm);
        Assert.Equal(0, r.Exit);
        Assert.Contains(">P1<", r.Out);
        Assert.Contains(">P2<", r.Out);
        Assert.DoesNotContain(">P3<", r.Out); // string: "07" is not "7"
    }

    [Fact]
    public void AsppFindsTheEnumerationLabelOfAnEqualNumber()
    {
        string dir = TestUtil.TempDir();
        Write(dir, "ACT.XML", Dm("00W", """
            <applicCrossRefTable><productAttributeList><productAttribute id="serialno" valueDataType="integer"><name>S</name><descr>S</descr>
            <enumeration applicPropertyValues="7" enumerationLabel="Seven"/></productAttribute></productAttributeList></applicCrossRefTable>
            """));
        string dm = Write(dir, "DM.XML", Dm("040", "<referencedApplicGroup>" + Assert1("a1", "serialno", "007") + "</referencedApplicGroup>"));
        var r = Run(dir, "aspp", "-g", "-A", "ACT.XML", dm);
        Assert.Contains("Seven", r.Out);
    }

    // ------------------------------------------------------------------ appcheck -s (F6, F7, B9)

    [Fact]
    public void StrictCheckFollowsTypeEnumerationAndPattern()
    {
        string dir = TestUtil.TempDir();
        Write(dir, "ACT.XML", Dm("00W", Act));
        string dm = Write(dir, "DM.XML", Dm("040", "<referencedApplicGroup>"
            + Assert1("a1", "serialno", "7") + Assert1("a2", "weight", "1.5") + Assert1("a3", "lbl", "anything at all")
            + Assert1("a4", "serialno", "1000") + Assert1("a5", "serialno", "x") + Assert1("a6", "mk", "Mk2")
            + Assert1("a7", "model", "B") + Assert1("a8", "extattr", "X") + "</referencedApplicGroup>"));
        var r = Run(dir, "appcheck", "-A", "ACT.XML", "-c", "-s", dm);
        Assert.Equal(1, r.Exit);
        var errors = r.Err.Split('\n').Where(l => l.Contains("ERROR")).ToList();
        Assert.Equal(3, errors.Count);
        Assert.Contains(errors, l => l.Contains("1000 is not a defined value of prodattr serialno"));
        Assert.Contains(errors, l => l.Contains("x is not a defined value of prodattr serialno"));
        Assert.Contains(errors, l => l.Contains("Mk2 is not a defined value of prodattr mk"));
        Assert.Contains("WARNING: DM.XML: prodattr extattr is an external product attribute", r.Err);
    }

    [Fact]
    public void StrictCheckIsSkippedWhenTheModeFindsNoAct()
    {
        string dir = TestUtil.TempDir();
        string dm = Write(dir, "DM.XML", Dm("040", "<referencedApplicGroup>" + Assert1("a1", "serialno", "7") + "</referencedApplicGroup>"));
        var r = Run(dir, "appcheck", "-s", "-a", dm);
        Assert.Equal(1, r.Exit);
        Assert.Equal("s1kd-appcheck: ERROR: DM.XML uses computable applicability, but no ACT could be found.\n", r.Err);
        r = Run(dir, "appcheck", "-s", dm);
        Assert.Contains("prodattr serialno is not defined", r.Err);
    }

    [Fact]
    public void AppcheckReportsSourceLines()
    {
        string work = Path.Combine(TestUtil.TempDir(), "08");
        Directory.CreateDirectory(work);
        foreach (var f in Directory.GetFiles(TestUtil.Sample("specs", "examples", "appcheck", "08-strict"), "DMC-*"))
            File.Copy(f, Path.Combine(work, Path.GetFileName(f)));
        var r = Run(work, "appcheck", "-A", "DMC-EX-A-00-00-00-00A-00WA-D_001-00_EN-CA.XML", "-C", "DMC-EX-A-00-00-00-00A-00QA-D_001-00_EN-CA.XML",
            "-c", "-s", "-x", "DMC-EX-A-00-00-00-00A-041A-D_001-00_EN-CA.XML");
        Assert.Contains("prodattr colour is not defined (line 67)", r.Err);
        Assert.Contains("line=\"68\"", r.Out);
    }

    // ------------------------------------------------------------------ unassigned properties (B10)

    [Fact]
    public void UnassignedPropertyDoesNotMakeContentInapplicable()
    {
        string work = Path.Combine(TestUtil.TempDir(), "19");
        Directory.CreateDirectory(work);
        foreach (var f in Directory.GetFiles(TestUtil.Sample("specs", "examples", "appcheck", "19-all-no-cct"), "DMC-*"))
            File.Copy(f, Path.Combine(work, Path.GetFileName(f)));
        // Without schemas: the sample is not valid against the official schema, and the applicability logic is what is tested.
        var r = TestUtil.InDirectory(work, () => TestUtil.RunToolWith(ToolRegistry.Find("appcheck")!, TestUtil.NoSchemas, null,
            "-a", "-A", "DMC-EX-A-00-00-00-00A-00WA-D_001-00_EN-CA.XML", "-C", "nofile.xml", "-x", "DMC-EX-A-00-00-00-00A-040A-D_001-00_EN-CA.XML"));
        // The oracle finds version B invalid because the conditions (no CCT, unassigned) count as false.
        Assert.Contains("<asserts valid=\"yes\"><assign applicPropertyIdent=\"version\" applicPropertyType=\"prodattr\" applicPropertyValue=\"B\" />", r.Out);
    }

    // ------------------------------------------------------------------ CCT dependency cycles (B8)

    [Fact]
    public void SelfReferentialCctDependencyTerminates()
    {
        var cct = new XmlDocument();
        cct.LoadXml("<dmodule><content><condCrossRefTable><condList>"
            + "<cond id=\"SB\" condTypeRefId=\"t\"><name>SB</name><dependency forCondValues=\"POST\" dependencyTest=\"A-1\"/></cond>"
            + "</condList></condCrossRefTable><applic id=\"A-1\"><assert applicPropertyIdent=\"SB\" applicPropertyType=\"condition\" applicPropertyValues=\"POST\"/></applic></content></dmodule>");
        var doc = new XmlDocument();
        doc.LoadXml("<dmodule><applic><assert applicPropertyIdent=\"SB\" applicPropertyType=\"condition\" applicPropertyValues=\"POST\"/></applic></dmodule>");
        Applicability.AddCctDepends(doc, cct, null);
        Assert.Contains("evaluate", doc.OuterXml);
    }

    // ------------------------------------------------------------------ CIRs (F15, F16, F17)

    private const string RefsContent = """
        <procedure><preliminaryRqmts><reqSupplies><supplyDescrGroup>
          <supplyDescr><supplyRqmtRef supplyRqmtNumber="RQ-1"/><reqQuantity>1</reqQuantity></supplyDescr>
        </supplyDescrGroup></reqSupplies></preliminaryRqmts>
        <mainProcedure><proceduralStep><para><hazardRef hazardIdentNumber="H1"/><terminologyRef terminologyIdentNumber="T1"/><functionalPhysicalAreaRef systemCode="21" subSystemCode="1"/></para></proceduralStep></mainProcedure></procedure>
        """;

    private const string RqmtCir = """
        <commonRepository><supplyRqmtRepository><supplyRqmtSpec><supplyRqmtIdent supplyRqmtNumber="RQ-1"/>
          <supplyRqmtAlts><supplyRqmt><supplyRqmtAltIdent supplyRqmtNumber="RQ-1"/><supplySetGroup><supplySet><supplyRef supplyNumber="S1"/></supplySet></supplySetGroup><name>Grease</name></supplyRqmt></supplyRqmtAlts>
        </supplyRqmtSpec></supplyRqmtRepository></commonRepository>
        """;

    private static string FpaCir(string specs) =>
        "<commonRepository><functionalPhysicalAreaRepository>" + specs + "</functionalPhysicalAreaRepository></commonRepository>";

    [Fact]
    public void RepcheckExtractsTheNewerCirReferences()
    {
        string dir = TestUtil.TempDir();
        string dm = Write(dir, "DMC-EX-A-00-00-00-00A-520A-A_001-00_EN-CA.XML", Dm("520", RefsContent));
        var r = Run(dir, "repcheck", "-L", dm);
        Assert.Contains(":Supply requirement RQ-1\n", r.Out);
        Assert.Contains(":Hazard H1\n", r.Out);
        Assert.Contains(":Terminology T1\n", r.Out);
        Assert.Contains(":Functional/physical area 21-1\n", r.Out);

        string cir = Write(dir, "DMC-EX-A-00-00-00-00A-00MA-D_001-00_EN-CA.XML", Dm("00M", RqmtCir));
        Assert.Equal(0, Run(dir, "repcheck", "-t", "sreq", "-R", cir, dm).Exit);
        string fpa = Write(dir, "DMC-EX-A-00-00-00-00A-0A1A-D_001-00_EN-CA.XML", Dm("0A1",
            FpaCir("<functionalPhysicalAreaSpec><functionalPhysicalAreaIdent systemCode=\"21\" subSystemCode=\"1\"/></functionalPhysicalAreaSpec>")));
        Assert.Equal(0, Run(dir, "repcheck", "-t", "fpa", "-R", fpa, dm).Exit);
        // subSubSystemCode differs: a different area.
        File.WriteAllText(Path.Combine(dir, fpa), Dm("0A1",
            FpaCir("<functionalPhysicalAreaSpec><functionalPhysicalAreaIdent systemCode=\"21\" subSystemCode=\"1\" subSubSystemCode=\"2\"/></functionalPhysicalAreaSpec>")));
        Assert.Equal(1, Run(dir, "repcheck", "-t", "fpa", "-R", fpa, dm).Exit);
        Assert.Equal(1, Run(dir, "repcheck", "-t", "haz", "-R", cir, dm).Exit);
    }

    [Fact]
    public void InstanceResolvesSupplyRequirementsAndWarnsForUnsupportedCirs()
    {
        string dir = TestUtil.TempDir();
        string dm = Write(dir, "DMC-EX-A-00-00-00-00A-520A-A_001-00_EN-CA.XML", Dm("520", RefsContent));
        string cir = Write(dir, "DMC-EX-A-00-00-00-00A-00MA-D_001-00_EN-CA.XML", Dm("00M", RqmtCir));
        var r = Run(dir, "instance", "-R", cir, dm);
        Assert.Contains("<supplyDescr><name>Grease</name><supplyRqmtRef supplyRqmtNumber=\"RQ-1\" /><reqQuantity>1</reqQuantity></supplyDescr>", r.Out);
        Assert.Contains("<repositorySourceDmIdent>", r.Out);
        Assert.Equal("", r.Err);

        string fpa = Write(dir, "DMC-EX-A-00-00-00-00A-0A1A-D_001-00_EN-CA.XML", Dm("0A1",
            FpaCir("<functionalPhysicalAreaSpec><functionalPhysicalAreaIdent systemCode=\"21\"/></functionalPhysicalAreaSpec>")));
        r = Run(dir, "instance", "-R", fpa, dm);
        Assert.Contains("No built-in XSLT for CIR type functionalPhysicalAreaRepository", r.Err);
    }

    private static string Zones(params string[] numbers) =>
        "<commonRepository><zoneRepository>" + string.Concat(numbers.Select(n =>
            $"<zoneSpec><zoneIdent zoneNumber=\"{n}\"/><zoneAlts><zone><itemDescr>Z{n}</itemDescr></zone></zoneAlts></zoneSpec>"))
        + "</zoneRepository></commonRepository>";

    [Fact]
    public void NewupfHandlesTheOtherRepositoriesAndNeverWritesAnEmptyUpdate()
    {
        string dir = TestUtil.TempDir();
        string src = Write(dir, "SRC.XML", Dm("00H", Zones("100", "200"), "001"));
        string tgt = Write(dir, "TGT.XML", Dm("00H", Zones("100", "300"), "002"));
        var r = Run(dir, "newupf", "-@", "upf.xml", src, tgt);
        Assert.Equal(0, r.Exit);
        string upf = File.ReadAllText(Path.Combine(dir, "upf.xml"));
        Assert.Contains("<deleteObject><zoneIdent zoneNumber=\"200\" /></deleteObject>", upf);
        Assert.Contains("<insertObject targetPath=\"//zoneSpec[zoneIdent/@zoneNumber='100']\" insertionOrder=\"after\">", upf);

        r = Run(dir, "newupf", "-@", "same.xml", src, src);
        Assert.Equal(3, r.Exit);
        Assert.Contains("same repository objects", r.Err);
        Assert.False(File.Exists(Path.Combine(dir, "same.xml")));

        string a = Write(dir, "A.XML", Dm("040", "<description/>"));
        r = Run(dir, "newupf", "-@", "none.xml", a, a);
        Assert.Equal(3, r.Exit);
        Assert.Contains("not common information repositories", r.Err);

        string f1 = Write(dir, "F1.XML", Dm("0A1", FpaCir("<functionalPhysicalAreaSpec><functionalPhysicalAreaIdent systemCode=\"21\" subSystemCode=\"1\"/><name>A</name></functionalPhysicalAreaSpec>")));
        string f2 = Write(dir, "F2.XML", Dm("0A1", FpaCir("<functionalPhysicalAreaSpec><functionalPhysicalAreaIdent systemCode=\"21\" subSystemCode=\"1\"/><name>B</name></functionalPhysicalAreaSpec>")));
        r = Run(dir, "newupf", "-@", "fpa.xml", f1, f2);
        Assert.Equal(0, r.Exit);
        Assert.Contains("<replaceObject><functionalPhysicalAreaSpec>", File.ReadAllText(Path.Combine(dir, "fpa.xml")));

        string h1 = Write(dir, "H1.XML", Dm("0A6", "<commonRepository><hazardRepository><hazardSpec><hazardIdent hazardIdentNumber=\"H1\"/></hazardSpec></hazardRepository></commonRepository>"));
        string h2 = Write(dir, "H2.XML", Dm("0A6", "<commonRepository><hazardRepository><hazardSpec><hazardIdent hazardIdentNumber=\"H2\"/></hazardSpec></hazardRepository></commonRepository>"));
        Assert.Equal(0, Run(dir, "newupf", "-@", "h.xml", h1, h2).Exit);
        r = Run(dir, "newupf", "-$", "5.0", "-@", "h5.xml", h1, h2);
        Assert.Equal(3, r.Exit);
        Assert.Contains("needs issue 6 or later", r.Err);
    }
}
