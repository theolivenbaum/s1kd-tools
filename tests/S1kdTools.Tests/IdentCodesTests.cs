// SPDX-License-Identifier: MIT

using System.Xml;
using S1kdTools.Creation;
using S1kdTools.Tools;

namespace S1kdTools.Tests;

/// <summary>
/// The S1000D identification-code fixes (deliberate deviations from the oracle): learn codes in the
/// standard <c>-LLLE</c> spelling, extended (DME/PME) codes, code-part rules in the creation tools,
/// the upissue issue rules, and refs line numbers and ICN entities.
/// </summary>
public class IdentCodesTests
{
    private const string Ns = "xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\"";

    private static TestUtil.Result Run(string dir, Tool tool, params string[] args) =>
        TestUtil.InDirectory(dir, () => TestUtil.RunTool(tool, null, args));

    private static string Dm(string code, string learn = "", string issueType = "new", string issue = "001", string inWork = "00",
        string content = "<description><para>Text.</para></description>")
    {
        var p = DmCodeParsers.ParseNewdmCode(code)!;
        string learnAttrs = learn.Length == 4 ? $" learnCode=\"{learn[..3]}\" learnEventCode=\"{learn[3..]}\"" : "";
        return $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <dmodule {Ns}>
            <identAndStatusSection>
            <dmAddress>
            <dmIdent>
            <dmCode modelIdentCode="{p.ModelIdentCode}" systemDiffCode="{p.SystemDiffCode}" systemCode="{p.SystemCode}" subSystemCode="{p.SubSystemCode}" subSubSystemCode="{p.SubSubSystemCode}" assyCode="{p.AssyCode}" disassyCode="{p.DisassyCode}" disassyCodeVariant="{p.DisassyCodeVariant}" infoCode="{p.InfoCode}" infoCodeVariant="{p.InfoCodeVariant}" itemLocationCode="{p.ItemLocationCode}"{learnAttrs}/>
            <language languageIsoCode="en" countryIsoCode="US"/>
            <issueInfo issueNumber="{issue}" inWork="{inWork}"/>
            </dmIdent>
            <dmAddressItems><issueDate year="2026" month="01" day="01"/><dmTitle><techName>T</techName></dmTitle></dmAddressItems>
            </dmAddress>
            <dmStatus issueType="{issueType}"><security securityClassification="01"/><qualityAssurance><unverified/></qualityAssurance></dmStatus>
            </identAndStatusSection>
            <content>{content}</content>
            </dmodule>
            """;
    }

    // ------------------------------------------------------------------ shared Core helpers

    [Fact]
    public void LearnSegmentIsReadInBothSpellings()
    {
        Assert.True(IdentCodes.TryReadLearn(["A", "H18A"], 1, out var lc, out var lec));
        Assert.Equal(("H18", "A"), (lc, lec));
        Assert.True(IdentCodes.TryReadLearn(["A", "H18", "A"], 1, out lc, out lec));
        Assert.Equal(("H18", "A"), (lc, lec));
        Assert.False(IdentCodes.TryReadLearn(["A"], 1, out _, out _));
        Assert.False(IdentCodes.TryReadLearn(["A", "H1"], 1, out _, out _));
    }

    [Fact]
    public void DmNameHasLearnSegmentAndExtension()
    {
        var doc = new XmlDocument();
        doc.LoadXml("<dmRef><dmRefIdent><identExtension extensionProducer=\"SF518\" extensionCode=\"CE0701\"/>"
            + "<dmCode modelIdentCode=\"EX\" systemDiffCode=\"A\" systemCode=\"00\" subSystemCode=\"0\" subSubSystemCode=\"0\" assyCode=\"00\" "
            + "disassyCode=\"00\" disassyCodeVariant=\"A\" infoCode=\"200\" infoCodeVariant=\"A\" itemLocationCode=\"T\" learnCode=\"T36\" learnEventCode=\"D\"/>"
            + "</dmRefIdent></dmRef>");
        var code = (XmlElement)doc.SelectSingleNode("//dmCode")!;
        Assert.Equal("DME-SF518-CE0701-EX-A-00-00-00-00A-200A-T-T36D", IdentCodes.DmName(code));
        Assert.True(IdentCodes.IsDataModuleFile("DME-SF518-CE0701-EX-A-00-00-00-00A-200A-T_001-00_EN-US.XML"));
        Assert.True(IdentCodes.IsPublicationModuleFile("PME-SF518-X-EX-12345-00001-00_001-00_EN-US.XML"));
        Assert.False(IdentCodes.IsDataModuleFile("DME-readme.txt"));
    }

    // ------------------------------------------------------------------ F1 ref

    [Fact]
    public void RefReadsTheStandardLearnSpelling()
    {
        string dir = TestUtil.TempDir();
        var r = Run(dir, new RefTool(), "DMC-EX-A-00-00-00-00A-234A-A-H18A_001-00_EN-US");
        Assert.Equal(0, r.Exit);
        Assert.Contains("learnCode=\"H18\" learnEventCode=\"A\"", r.Out);
    }

    // ------------------------------------------------------------------ F3 newdm, dmrl

    [Fact]
    public void NewdmAcceptsTheStandardLearnSpelling()
    {
        string dir = TestUtil.TempDir();
        var r = Run(dir, new NewdmTool(), "-# EX-A-00-00-00-00A-234A-A-H18A -q".Split(' '));
        Assert.Equal(0, r.Exit);
        Assert.True(File.Exists(Path.Combine(dir, "DMC-EX-A-00-00-00-00A-234A-A-H18A_000-01_UND-ZZ.XML")));
        Assert.Contains("learnCode=\"H18\" learnEventCode=\"A\"", File.ReadAllText(Path.Combine(dir, "DMC-EX-A-00-00-00-00A-234A-A-H18A_000-01_UND-ZZ.XML")));
    }

    [Fact]
    public void DmrlCreatesLearnCodeModules()
    {
        string dir = TestUtil.TempDir();
        File.WriteAllText(Path.Combine(dir, "DML.XML"), """
            <dml><dmlContent><dmlEntry><dmRef><dmRefIdent>
            <dmCode modelIdentCode="EX" systemDiffCode="A" systemCode="00" subSystemCode="0" subSubSystemCode="0" assyCode="00" disassyCode="00" disassyCodeVariant="A" infoCode="520" infoCodeVariant="A" itemLocationCode="A" learnCode="H10" learnEventCode="A"/>
            </dmRefIdent><dmRefAddressItems><dmTitle><techName>T</techName></dmTitle></dmRefAddressItems></dmRef></dmlEntry></dmlContent></dml>
            """);
        var r = Run(dir, new DmrlTool(), "DML.XML");
        Assert.Equal(0, r.Exit);
        Assert.True(File.Exists(Path.Combine(dir, "DMC-EX-A-00-00-00-00A-520A-A-H10A_000-01_UND-ZZ.XML")), r.Err);
    }

    // ------------------------------------------------------------------ F2, F4 flatten

    [Fact]
    public void FlattenFindsLearnCodeAndExtendedModules()
    {
        string dir = TestUtil.TempDir();
        File.WriteAllText(Path.Combine(dir, "DMC-EX-A-00-00-00-00A-200A-T-T36D_001-00_EN-US.XML"), Dm("EX-A-00-00-00-00A-200A-T", "T36D", content: "<description><para>LEARN</para></description>"));
        File.WriteAllText(Path.Combine(dir, "DMC-EX-A-00-00-00-00A-131A-A_001-00_EN-US.XML"), Dm("EX-A-00-00-00-00A-131A-A", content: "<description><para>PLAIN</para></description>"));
        File.WriteAllText(Path.Combine(dir, "DME-SF518-CE0701-EX-A-00-00-00-00A-131A-A_001-00_EN-US.XML"), Dm("EX-A-00-00-00-00A-131A-A", content: "<description><para>EXTENDED</para></description>"));
        string code(string info, string ilc, string extra = "") =>
            $"<dmCode modelIdentCode=\"EX\" systemDiffCode=\"A\" systemCode=\"00\" subSystemCode=\"0\" subSubSystemCode=\"0\" assyCode=\"00\" disassyCode=\"00\" disassyCodeVariant=\"A\" infoCode=\"{info}\" infoCodeVariant=\"A\" itemLocationCode=\"{ilc}\"{extra}/>";
        File.WriteAllText(Path.Combine(dir, "PMC-EX-12345-00001-00_001-00_EN-US.XML"), $"""
            <pm><identAndStatusSection/><content><pmEntry>
            <dmRef><dmRefIdent>{code("200", "T", " learnCode=\"T36\" learnEventCode=\"D\"")}<issueInfo issueNumber="001" inWork="00"/><language languageIsoCode="en" countryIsoCode="US"/></dmRefIdent></dmRef>
            <dmRef><dmRefIdent><identExtension extensionProducer="SF518" extensionCode="CE0701"/>{code("131", "A")}<issueInfo issueNumber="001" inWork="00"/><language languageIsoCode="en" countryIsoCode="US"/></dmRefIdent></dmRef>
            </pmEntry></content></pm>
            """);
        var r = Run(dir, new FlattenTool(), "PMC-EX-12345-00001-00_001-00_EN-US.XML");
        Assert.Equal(0, r.Exit);
        Assert.DoesNotContain("Could not read", r.Err);
        Assert.Contains("LEARN", r.Out);
        Assert.Contains("EXTENDED", r.Out);
        Assert.DoesNotContain("PLAIN", r.Out);
    }

    // ------------------------------------------------------------------ B12 ls

    [Fact]
    public void LsListsExtendedModulesAsDataModules()
    {
        string dir = TestUtil.TempDir();
        File.WriteAllText(Path.Combine(dir, "DME-SF518-CE0701-EX-A-00-00-00-00A-131A-A_001-00_EN-US.XML"), "<dmodule/>");
        File.WriteAllText(Path.Combine(dir, "PME-SF518-CE0701-EX-12345-00001-00_001-00_EN-US.XML"), "<pm/>");
        File.WriteAllText(Path.Combine(dir, "readme.txt"), "x");
        Assert.Contains("DME-SF518", Run(dir, new LsTool(), "-D").Out);
        Assert.Contains("PME-SF518", Run(dir, new LsTool(), "-P").Out);
        var other = Run(dir, new LsTool(), "-n").Out;
        Assert.DoesNotContain("DME-", other);
        Assert.Contains("readme.txt", other);
    }

    // ------------------------------------------------------------------ metadata

    [Fact]
    public void MetadataEditsALearnCodeInEitherSpelling()
    {
        string dir = TestUtil.TempDir();
        File.WriteAllText(Path.Combine(dir, "DM.XML"), Dm("EX-A-00-00-00-00A-040A-D"));
        var r = Run(dir, new MetadataTool(), "-n", "dmCode", "-v", "EX-A-00-00-00-00A-040A-D-H10-A", "-f", "DM.XML");
        Assert.Equal(0, r.Exit);
        Assert.Equal("EX-A-00-00-00-00A-040A-D-H10A", Run(dir, new MetadataTool(), "-n", "dmCode", "DM.XML").Out.Trim());
    }

    // ------------------------------------------------------------------ F22 / data F17 creation-tool code rules

    [Fact]
    public void NewdmKeepsOverlongPartsAndWarns()
    {
        string dir = TestUtil.TempDir();
        var r = Run(dir, new NewdmTool(), "-# ABCDEFGHIJKLMNO-ABCDE-A01-00-AB-00ABCD-040A-Z".Split(' '));
        Assert.Equal(0, r.Exit);
        Assert.Contains("newdm: WARNING: modelIdentCode \"ABCDEFGHIJKLMNO\" does not conform to S1000D", r.Err);
        Assert.Contains("itemLocationCode \"Z\"", r.Err);
        Assert.True(File.Exists(Path.Combine(dir, "DMC-ABCDEFGHIJKLMNO-ABCDE-A01-00-AB-00ABCD-040A-Z_000-01_UND-ZZ.XML")));
    }

    [Theory]
    [InlineData("EX-A-00-00X-00-00A-040A-D")]   // sub-subsystem field with three characters
    [InlineData("EX-A-00-00-00-00A-040AB-D")]   // info code field with five characters
    [InlineData("EX-A-00-00-00-00A-040A-DD")]   // two item location characters
    [InlineData("EX-A-00-00-00-00A-040A-D-H10")] // learn code without event
    [InlineData("EX-A-00-00-00-00A-040A-D-H10-A-X")]
    public void NewdmRejectsCodesWhoseCharactersWouldBeDropped(string code)
    {
        string dir = TestUtil.TempDir();
        var r = Run(dir, new NewdmTool(), "-#", code);
        Assert.Equal(3, r.Exit);
        Assert.Equal($"newdm: ERROR: Bad data module code: {code}\n", r.Err);
    }

    [Fact]
    public void ValidCodesGiveNoWarning()
    {
        Assert.Empty(CodeRules.CheckDataModuleCode(DmCodeParsers.ParseNewdmCode("S1000DBIKE-AAA-DA0-10-20-00AA-520A-T-T4JC")!, S1000dIssue.Issue70));
        Assert.Empty(CodeRules.CheckCommentCode("EX", "12345", "2026", "00001", "q", S1000dIssue.Issue70));
        Assert.Empty(CodeRules.CheckDdnCode("EX", "12345", "54321", "2026", "00001", S1000dIssue.Issue70));
        Assert.Empty(CodeRules.CheckDmlCode("EX", "12345", "s", "2026", "00001", S1000dIssue.Issue70));
        Assert.Empty(CodeRules.CheckPublicationModuleCode("EX", "12345", "00001", "00", S1000dIssue.Issue70));
        // Lower case is allowed in 3.0 data module codes; item location Z only before 4.1.
        Assert.Empty(CodeRules.CheckDataModuleCode(DmCodeParsers.ParseNewdmCode("ex-a-00-00-00-00a-040a-z")!, S1000dIssue.Issue30));
        Assert.Single(CodeRules.CheckDataModuleCode(DmCodeParsers.ParseNewdmCode("EX-A-00-00-00-00A-040A-Z")!, S1000dIssue.Issue42));
    }

    [Fact]
    public void NewcomWarnsAboutSchemaInvalidParts()
    {
        string dir = TestUtil.TempDir();
        var r = Run(dir, new NewcomTool(), "-# AA-AAAAA-12-1-x -q".Split(' '));
        Assert.Equal(0, r.Exit);
        Assert.Contains("yearOfDataIssue \"12\" does not conform to S1000D: 4 digits.", r.Err);
        Assert.Contains("seqNumber \"1\" does not conform to S1000D: 5 digits.", r.Err);
        Assert.Contains("commentType \"x\" does not conform to S1000D: one of q, i, r.", r.Err);
    }

    [Fact]
    public void NewsmcNoLongerTruncates()
    {
        string dir = TestUtil.TempDir();
        var r = Run(dir, new NewsmcTool(), "-# SMC-EXAMPLEMODELIDENT-1234567-1234567-001".Split(' '));
        Assert.Equal(0, r.Exit);
        Assert.Contains("scormContentPackageVolume \"001\"", r.Err);
        Assert.True(File.Exists(Path.Combine(dir, "SMC-EXAMPLEMODELIDENT-1234567-1234567-001_000-01_UND-ZZ.XML")));
    }

    [Fact]
    public void NewddnAndNewdmlRejectExtraParts()
    {
        string dir = TestUtil.TempDir();
        var ddn = Run(dir, new NewddnTool(), "-# DDN-EX-12345-54321-2024-00001-extra".Split(' '));
        Assert.Equal(2, ddn.Exit);
        Assert.Contains("Bad DDN code.", ddn.Err);
        var dml = Run(dir, new NewdmlTool(), "-# DML-EX-12345-S-2024-00001-extra".Split(' '));
        Assert.Equal(3, dml.Exit);
        Assert.Contains("Bad DML code.", dml.Err);
    }

    // ------------------------------------------------------------------ F18, F19 upissue issue types

    [Theory]
    [InlineData("deleted", true, 4, "rinstate-status")]
    [InlineData("deleted", false, 4, null)]
    [InlineData("new", true, 1, null)]      // 001-00 -> 001-01 stays new
    [InlineData("new", false, 2, "status")] // 001-01 -> 002-00: new not permitted
    [InlineData("new", false, 1, null)]     // 000-01 -> 001-00
    [InlineData("changed", true, 3, "status")]
    [InlineData("changed", false, 3, null)]
    public void UpissueIssueTypeFollowsChap3951(string old, bool official, int newIssue, string? expected)
    {
        Assert.Equal(expected, UpissueTool.NextIssueType(old, official, newIssue));
    }

    [Fact]
    public void UpissueReinstatesADeletedModule()
    {
        string dir = TestUtil.TempDir();
        File.WriteAllText(Path.Combine(dir, "DMC-EX-A-00-00-00-00A-040A-D_003-00_EN-US.XML"), Dm("EX-A-00-00-00-00A-040A-D", issueType: "deleted", issue: "003"));
        var r = Run(dir, new UpissueTool(), "-i", "DMC-EX-A-00-00-00-00A-040A-D_003-00_EN-US.XML");
        Assert.Equal(0, r.Exit);
        Assert.Contains("issueType=\"rinstate-status\"", File.ReadAllText(Path.Combine(dir, "DMC-EX-A-00-00-00-00A-040A-D_004-00_EN-US.XML")));
    }

    [Fact]
    public void UpissueKeepsNewWithinIssue001()
    {
        string dir = TestUtil.TempDir();
        File.WriteAllText(Path.Combine(dir, "DMC-EX-A-00-00-00-00A-040A-D_001-00_EN-US.XML"), Dm("EX-A-00-00-00-00A-040A-D"));
        Assert.Equal(0, Run(dir, new UpissueTool(), "DMC-EX-A-00-00-00-00A-040A-D_001-00_EN-US.XML").Exit);
        Assert.Contains("issueType=\"new\"", File.ReadAllText(Path.Combine(dir, "DMC-EX-A-00-00-00-00A-040A-D_001-01_EN-US.XML")));
        Assert.Equal(0, Run(dir, new UpissueTool(), "-i", "DMC-EX-A-00-00-00-00A-040A-D_001-01_EN-US.XML").Exit);
        Assert.Contains("issueType=\"status\"", File.ReadAllText(Path.Combine(dir, "DMC-EX-A-00-00-00-00A-040A-D_002-00_EN-US.XML")));
    }

    // ------------------------------------------------------------------ F20, F21 upissue file names

    [Fact]
    public void UpissueRefusesDispatchNotesAndComments()
    {
        string dir = TestUtil.TempDir();
        File.WriteAllText(Path.Combine(dir, "DDN-EX-12345-54321-2026-00001.XML"), "<ddn/>");
        var r = Run(dir, new UpissueTool(), "-i", "DDN-EX-12345-54321-2026-00001.XML");
        Assert.Equal(3, r.Exit);
        Assert.False(File.Exists(Path.Combine(dir, "DDN-EX-12345-54321-2036-00001.XML")));
        File.WriteAllText(Path.Combine(dir, "COM-EX-12345-2026-00001-Q_EN-US.XML"), "<comment/>");
        Assert.Equal(3, Run(dir, new UpissueTool(), "-i", "COM-EX-12345-2026-00001-Q_EN-US.XML").Exit);
    }

    [Fact]
    public void UpissueKeepsThePre40IcnIssueWidth()
    {
        string dir = TestUtil.TempDir();
        File.WriteAllText(Path.Combine(dir, "ICN-AE-A-004004-G-S3627-00355-A-02-1.CGM"), "x");
        File.WriteAllText(Path.Combine(dir, "ICN-U8025-12345-001-01.PNG"), "x");
        Assert.Equal(0, Run(dir, new UpissueTool(), "-i", "ICN-AE-A-004004-G-S3627-00355-A-02-1.CGM").Exit);
        Assert.True(File.Exists(Path.Combine(dir, "ICN-AE-A-004004-G-S3627-00355-A-03-1.CGM")));
        Assert.Equal(0, Run(dir, new UpissueTool(), "-i", "ICN-U8025-12345-001-01.PNG").Exit);
        Assert.True(File.Exists(Path.Combine(dir, "ICN-U8025-12345-002-01.PNG")));
    }

    // ------------------------------------------------------------------ B13, B14 refs

    [Fact]
    public void RefsReportsSourceLineNumbers()
    {
        string dir = TestUtil.TempDir();
        File.WriteAllText(Path.Combine(dir, "DM.XML"), "<dmodule>\n<content>\n<para>\n<dmRef><dmRefIdent><dmCode modelIdentCode=\"EX\" systemDiffCode=\"A\" systemCode=\"00\" subSystemCode=\"0\" subSubSystemCode=\"0\" assyCode=\"00\" disassyCode=\"00\" disassyCodeVariant=\"A\" infoCode=\"040\" infoCodeVariant=\"A\" itemLocationCode=\"D\"/></dmRefIdent></dmRef>\n</para>\n</content>\n</dmodule>\n");
        var r = Run(dir, new RefsTool(), "-n", "-a", "DM.XML");
        Assert.Equal("DM.XML (4): DMC-EX-A-00-00-00-00A-040A-D\n", r.Out);
        Assert.Contains("line=\"4\"", Run(dir, new RefsTool(), "-x", "-a", "DM.XML").Out);
        Assert.Equal("4\n", Run(dir, new RefsTool(), "-a", "-t", "%line%", "DM.XML").Out);
    }

    [Fact]
    public void RefsResolvesAnIcnThroughItsEntity()
    {
        string dir = TestUtil.TempDir();
        File.WriteAllText(Path.Combine(dir, "ICN-EX-00001-001-01.CGM"), "x");
        File.WriteAllText(Path.Combine(dir, "ICN-EX-00001-001-01.PNG"), "x");
        File.WriteAllText(Path.Combine(dir, "DM.XML"), """
            <?xml version="1.0"?>
            <!DOCTYPE dmodule [
            <!NOTATION cgm SYSTEM "cgm">
            <!ENTITY ICN-EX-00001-001-01 SYSTEM "ICN-EX-00001-001-01.CGM" NDATA cgm>
            ]>
            <dmodule><content><figure><graphic infoEntityIdent="ICN-EX-00001-001-01"/></figure></content></dmodule>
            """);
        var r = Run(dir, new RefsTool(), "-G", "DM.XML");
        Assert.Equal(0, r.Exit);
        Assert.Equal("ICN-EX-00001-001-01.CGM\n", r.Out);
    }
}
