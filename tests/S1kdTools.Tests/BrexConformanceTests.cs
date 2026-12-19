// SPDX-License-Identifier: MIT

using System.Xml;
using S1kdTools.Tools;

namespace S1kdTools.Tests;

/// <summary>
/// BREX checking per S1000D (the conformance fix wave, REVIEW-rules F9–F14, REVIEW-data F01–F04,
/// REVIEW-samples B4–B7): deliberate deviations from the oracle.
/// </summary>
public class BrexConformanceTests
{
    private static XmlDocument Xml(string s) => XmlUtils.ReadMem(s);

    private const string Descript = "http://www.s1000d.org/S1000D_7/xml_schema_flat/descript.xsd";
    private const string Proced = "http://www.s1000d.org/S1000D_7/xml_schema_flat/proced.xsd";

    private static XmlDocument NotationDoc(string schema, params string[] notations)
    {
        string decls = string.Concat(notations.Select(n =>
            $"<!NOTATION {n} PUBLIC \"-//TEST//NOTATION {n.ToUpperInvariant()}//EN\"><!ENTITY ICN-{n} SYSTEM \"ICN-{n}.{n}\" NDATA {n}>"));
        return Xml($"""
            <!DOCTYPE dmodule [{decls}]>
            <dmodule xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" xsi:noNamespaceSchemaLocation="{schema}"/>
            """);
    }

    private static string Rule(string name, string flag, string use) => flag.Length == 0
        ? $"<notationRule><notationName>{name}</notationName><objectUse>{use}</objectUse></notationRule>"
        : $"<notationRule><notationName allowedNotationFlag=\"{flag}\">{name}</notationName><objectUse>{use}</objectUse></notationRule>";

    private static List<string> Invalid(XmlDocument doc, XmlDocument brex, out XmlDocument report)
    {
        BrexCheck.Check(doc, brex, BrexCheckOptions.Notations, out report);
        return report.SelectNodes("//notations/error/invalidNotation")!.OfType<XmlNode>().Select(n => n.InnerText).ToList();
    }

    [Fact]
    public void NotationsWithoutRulesAreNotRestricted()
    {
        // F9 / B4: the default BREX modules have no notation rules; Chap 4.10.2.2 Para 2.2.
        var doc = NotationDoc(Descript, "cgm", "png");
        Assert.Empty(Invalid(doc, BrexCheck.LoadDefaultBrex("DMC-S1000D-J-04-10-0301-00A-022A-D")!, out var r));
        Assert.NotNull(r.SelectSingleNode("//notations/noErrors"));
    }

    [Fact]
    public void AnExclusionAloneExcludesOnlyThatNotation()
    {
        // F9 / B5a: the Bike project BREX excludes Flash by public identifier; cgm stays allowed.
        var brex = Xml($"""
            <dmodule><content><brex><contextRules><notationRuleList>
            {Rule("-//TEST//NOTATION SWF//EN", "0", "Flash animation is not allowed in the project")}
            </notationRuleList></contextRules></brex></content></dmodule>
            """);
        Assert.Equal(["swf"], Invalid(NotationDoc(Descript, "cgm", "swf"), brex, out var r));
        Assert.Equal("Flash animation is not allowed in the project", r.SelectSingleNode("//notations/error/objectUse")!.InnerText);
    }

    [Fact]
    public void ContextListsRestrictTheBaseSetForTheirSchema()
    {
        // F10 / B5b, after the Chap 4.10.2 example BREX: base set CGM/PNG/TIF; process (here proced)
        // excludes TIF; IPD (here descript) redefines the set to CGM only.
        var brex = Xml($"""
            <dmodule><content><brex>
            <contextRules><notationRuleList>{Rule("CGM", "1", "base")}{Rule("PNG", "1", "base")}{Rule("TIF", "1", "base")}</notationRuleList></contextRules>
            <contextRules rulesContext="{Proced}"><notationRuleList>{Rule("TIF", "0", "No TIF in procedures.")}</notationRuleList></contextRules>
            <contextRules rulesContext="{Descript}"><notationRuleList>{Rule("CGM", "1", "CGM only.")}</notationRuleList></contextRules>
            </brex></content></dmodule>
            """);
        Assert.Equal(["tif"], Invalid(NotationDoc(Proced, "cgm", "png", "tif"), brex, out var p));
        Assert.Equal("No TIF in procedures.", p.SelectSingleNode("//notations/error/objectUse")!.InnerText);

        Assert.Equal(["png", "tif"], Invalid(NotationDoc(Descript, "cgm", "png", "tif"), brex, out var d));
        Assert.Equal("CGM only.", d.SelectSingleNode("//notations/error/objectUse")!.InnerText);

        // Another schema: the base set; a notation outside it gets the first inclusion's objectUse.
        Assert.Equal(["svg"], Invalid(NotationDoc("http://www.s1000d.org/S1000D_7/xml_schema_flat/ipd.xsd", "tif", "svg"), brex, out _));
    }

    [Fact]
    public void AnOmittedFlagIncludesTheNotation()
    {
        var brex = Xml($"""<dmodule><content><brex><contextRules><notationRuleList>{Rule("svg", "", "SVG ok.")}</notationRuleList></contextRules></brex></content></dmodule>""");
        Assert.Equal(["png"], Invalid(NotationDoc(Descript, "svg", "png"), brex, out _));
    }

    private static XmlDocument ValueBrex(string flag, string values) => Xml($"""
        <dmodule><content><brex><contextRules><structureObjectRuleGroup><structureObjectRule>
        <objectPath allowedObjectFlag="{flag}">//@infoCode</objectPath><objectUse>A subset of information codes.</objectUse>
        {values}</structureObjectRule></structureObjectRuleGroup></contextRules></brex></content></dmodule>
        """);

    [Fact]
    public void FlagZeroWithValuesRestrictsTheValues()
    {
        // F11: allowedObjectFlag="0" with objectValues = only these values (Chap 4.10.2 example).
        var brex = ValueBrex("0", """<objectValue valueForm="range" valueAllowed="000~022"/><objectValue valueAllowed="040"/>""");
        var ok = Xml("""<dmodule><dmCode infoCode="040"/></dmodule>""");
        var bad = Xml("""<dmodule><dmCode infoCode="520"/><dmCode infoCode="012"/></dmodule>""");
        Assert.Equal(0, BrexCheck.Check(ok, brex, BrexCheckOptions.Values, out _));
        Assert.Equal(1, BrexCheck.Check(bad, brex, BrexCheckOptions.Values, out var r));
        var objects = r.SelectNodes("//error/object")!.OfType<XmlElement>().ToList();
        Assert.Single(objects);
        Assert.Equal("/dmodule[1]/dmCode[1]/@infoCode", objects[0].GetAttribute("xpath"));
        // Without -c the values are not checked, and presence alone is no violation.
        Assert.Equal(0, BrexCheck.Check(bad, brex, BrexCheckOptions.None, out _));
        // A plain flag-0 rule (no values) still forbids the object.
        Assert.Equal(1, BrexCheck.Check(ok, ValueBrex("0", ""), BrexCheckOptions.None, out _));
    }

    [Theory]
    [InlineData(@"\c+", "A", true)]                  // XSD name characters
    [InlineData(@"\i\c*", "x1.y", true)]
    [InlineData(@"\i\c*", "1x", false)]
    [InlineData("^[A-Z]+$", "ABC", false)]           // ^ and $ are ordinary characters
    [InlineData("^[A-Z]+$", "^ABC$", true)]
    [InlineData("[A-Z]{3}", "ABC\n", false)]         // whole value, no "$ before final newline"
    [InlineData(".", "\n", false)]
    [InlineData(@"\s", "\u00a0", false)]             // XSD \s is space, tab, CR, LF only
    [InlineData(@"\w", "!", false)]
    [InlineData(@"\w+", "aé1", true)]
    [InlineData("[a-z-[aeiou]]+", "bcd", true)]      // class subtraction
    [InlineData("[a-z-[aeiou]]+", "bad", false)]
    [InlineData(@"\p{Lu}{2}", "AB", true)]
    [InlineData("a|bc", "bc", true)]
    [InlineData("a{2,}", "aaa", true)]
    [InlineData("[^0-9]", "x", true)]
    [InlineData(@"a(\ )+b", "a  b", true)]          // "\ " is a literal space (S1000D default BREX patterns)
    [InlineData(@"a(\ )+b", "ab", false)]
    [InlineData(@"[a\ ]+", "a a", true)]
    [InlineData(@"((ic0[1-3])|(ic5[1-9])|(ic[6-9][0-9]))((\ )+((ic0[1-3])|(ic5[1-9])|(ic[6-9][0-9])))*", "ic01  ic51 ic99", true)]
    [InlineData(@"((ic0[1-3])|(ic5[1-9])|(ic[6-9][0-9]))((\ )+((ic0[1-3])|(ic5[1-9])|(ic[6-9][0-9])))*", "ic01 ic04", false)]
    public void PatternsAreXsdRegularExpressions(string pattern, string value, bool matches)
    {
        Assert.Equal(matches, XsdRegex.IsMatch(pattern, value));
        var brex = ValueBrex("2", $"""<objectValue valueForm="pattern" valueAllowed="{System.Security.SecurityElement.Escape(pattern)}"/>""");
        var doc = Xml("""<dmodule><dmCode infoCode=""/></dmodule>""");
        ((XmlElement)doc.SelectSingleNode("//dmCode")!).SetAttribute("infoCode", value);
        Assert.Equal(matches ? 0 : 1, BrexCheck.Check(doc, brex, BrexCheckOptions.Values, out _));
    }

    [Theory]
    [InlineData("a*?")]
    [InlineData("(?:a)")]
    [InlineData("(?i)a")]
    [InlineData(@"\b")]
    [InlineData("a{1,")]
    [InlineData("a{,2}")]
    [InlineData("a{3,2}")]
    [InlineData("[")]
    [InlineData("[a-]b]")]
    [InlineData(@"\$")]
    [InlineData(@"\p{Foo}")]
    public void InvalidXsdPatternsAreRejectedVisibly(string pattern)
    {
        Assert.False(XsdRegex.TryCompile(pattern, out _, out var error));
        Assert.StartsWith("Invalid XML Schema regular expression", error);

        var brex = ValueBrex("2", $"""<objectValue valueForm="pattern" valueAllowed="{System.Security.SecurityElement.Escape(pattern)}"/>""");
        var doc = Xml("""<dmodule><dmCode infoCode="a"/></dmodule>""");
        Assert.Equal(0, BrexCheck.Check(doc, brex, BrexCheckOptions.Values, out var r));
        var pe = (XmlElement)r.SelectSingleNode("//brex/patternError")!;
        Assert.Equal(pattern, pe.GetAttribute("pattern"));
        Assert.Contains("Invalid XML Schema regular expression", pe.InnerText);
    }

    private const string IcnControllerRule = """
        //icnController[for $pos_cnt in count(icnPosition) return some $ast_cont in icnAssociatedControllerThisSheet satisfies count(//icnController[@id=$ast_cont/@icnAssociatedControllerRefId]/icnPosition) != $pos_cnt]
        """;

    [Fact]
    public void XPath2BindingExpressionsAreEvaluated()
    {
        // F14 / REVIEW-data F04: the Issue 7 default BREX rule BREX-S1-00285 (for/some), also its let form.
        var doc = Xml("""
            <dmodule>
              <icnController id="a"><icnPosition/><icnPosition/><icnAssociatedControllerThisSheet icnAssociatedControllerRefId="b"/></icnController>
              <icnController id="b"><icnPosition/><icnPosition/></icnController>
              <icnController id="c"><icnPosition/><icnAssociatedControllerThisSheet icnAssociatedControllerRefId="b"/></icnController>
            </dmodule>
            """);
        foreach (var path in new[] { IcnControllerRule.Trim(), IcnControllerRule.Trim().Replace("for $pos_cnt in", "let $pos_cnt :=") })
        {
            var brex = Xml($"""<dmodule><content><brex><contextRules><structureObjectRuleGroup><structureObjectRule><objectPath allowedObjectFlag="0">{System.Security.SecurityElement.Escape(path)}</objectPath><objectUse>Same number of positions.</objectUse></structureObjectRule></structureObjectRuleGroup></contextRules></brex></content></dmodule>""");
            Assert.Equal(1, BrexCheck.Check(doc, brex, BrexCheckOptions.None, out var r));
            Assert.Null(r.SelectSingleNode("//xpathError"));
            Assert.Equal(["/dmodule[1]/icnController[3]"], r.SelectNodes("//error/object/@xpath")!.OfType<XmlNode>().Select(n => n.Value!));
        }

        // every … satisfies; an unsupported XPath 2.0 function is still an xpathError.
        Assert.Equal(1, Count(doc, "/dmodule[every $c in icnController satisfies $c/icnPosition]"));
        Assert.Equal(0, Count(doc, "/dmodule[every $c in icnController satisfies count($c/icnPosition) = 2]"));
        var bad = Xml("""<dmodule><content><brex><contextRules><structureObjectRule><objectPath allowedObjectFlag="0">//x[matches(., 'a')]</objectPath><objectUse/></structureObjectRule></contextRules></brex></content></dmodule>""");
        BrexCheck.Check(doc, bad, BrexCheckOptions.None, out var xr);
        Assert.NotNull(xr.SelectSingleNode("//xpathError"));
    }

    private static int Count(XmlDocument doc, string path)
    {
        var brex = Xml($"""<dmodule><content><brex><contextRules><structureObjectRule><objectPath allowedObjectFlag="0">{System.Security.SecurityElement.Escape(path)}</objectPath><objectUse/></structureObjectRule></contextRules></brex></content></dmodule>""");
        BrexCheck.Check(doc, brex, BrexCheckOptions.None, out var r);
        Assert.Null(r.SelectSingleNode("//xpathError"));
        return r.SelectNodes("//error/object")!.Count;
    }

    [Fact]
    public void TheIssue7DefaultBrexHasNoXPathErrors()
    {
        var doc = Xml("""<dmodule><identAndStatusSection/><content><icnController id="a"><icnPosition/></icnController></content></dmodule>""");
        BrexCheck.CheckDefault(doc, BrexCheckOptions.Values, out var r);
        Assert.Equal("DMC-S1000D-J-04-10-0301-00A-022A-D", ((XmlElement)r.SelectSingleNode("//brex")!).GetAttribute("path"));
        Assert.Null(r.SelectSingleNode("//xpathError"));
    }

    [Theory]
    [InlineData("tt51", 0)]
    [InlineData("tt05", 1)]
    public void Issue6UsesThePatchedDefaultBrex(string termType, int errors)
    {
        // REVIEW-data F03: patch 6.0.A (H 002-00) allows tt01–tt04 and tt51–tt99 (Issue 6 Chap 3.9.6.1).
        var doc = Xml($"""<dmodule xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" xsi:noNamespaceSchemaLocation="http://www.s1000d.org/S1000D_6/xml_schema_flat/descript.xsd"><content><description><para><acronym><acronymTerm termType="{termType}">X</acronymTerm></acronym></para></description></content></dmodule>""");
        BrexCheck.CheckDefault(doc, BrexCheckOptions.Values, out var r);
        int termErrors = r.SelectNodes("//brex/error[object[contains(@xpath, '@termType')]]")!.Count;
        Assert.Equal(errors, termErrors);
        Assert.Equal("002", ((XmlElement)BrexCheck.LoadDefaultBrex("DMC-S1000D-H-04-10-0301-00A-022A-D")!.SelectSingleNode("//dmIdent/issueInfo")!).GetAttribute("issueNumber"));
    }

    [Fact]
    public void PatchedDefaultBrexModulesAreEmbedded()
    {
        // REVIEW-data F02/F03: 4.1.E, 4.2.B, 5.0.C, 6.0.A.
        foreach (var (code, issue) in new[] { ("E", "013"), ("F", "002"), ("G", "002"), ("H", "002"), ("J", "001") })
        {
            var brex = BrexCheck.LoadDefaultBrex($"DMC-S1000D-{code}-04-10-0301-00A-022A-D")!;
            Assert.Equal(issue, ((XmlElement)brex.SelectSingleNode("//dmIdent/issueInfo")!).GetAttribute("issueNumber"));
        }
    }

    // ---- the command line ----

    private static string Dm(string brexDmRef) => $"""
        <?xml version="1.0"?>
        <dmodule xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" xsi:noNamespaceSchemaLocation="http://www.s1000d.org/S1000D_7/xml_schema_flat/descript.xsd">
        <identAndStatusSection><dmAddress><dmIdent><dmCode modelIdentCode="EX" systemDiffCode="A" systemCode="00" subSystemCode="0" subSubSystemCode="0" assyCode="00" disassyCode="00" disassyCodeVariant="A" infoCode="040" infoCodeVariant="A" itemLocationCode="D"/></dmIdent></dmAddress>
        <dmStatus>{brexDmRef}</dmStatus></identAndStatusSection>
        <content><description><prohibited a="1"/></description></content>
        </dmodule>
        """;

    private static string BrexRef(string mic, string sdc, bool language) =>
        $"""<brexDmRef><dmRef><dmRefIdent><dmCode modelIdentCode="{mic}" systemDiffCode="{sdc}" systemCode="04" subSystemCode="1" subSubSystemCode="0" assyCode="0301" disassyCode="00" disassyCodeVariant="A" infoCode="022" infoCodeVariant="A" itemLocationCode="D"/>{(language ? "<language languageIsoCode=\"en\" countryIsoCode=\"US\"/>" : "")}</dmRefIdent></dmRef></brexDmRef>""";

    [Fact]
    public void LayeredChainHoldsTheDefaultBrexOnce()
    {
        // F13 / B6: the project BREX references J with a language, J references itself without.
        string dir = TestUtil.TempDir();
        File.WriteAllText(Path.Combine(dir, "DMC-EX-A-00-00-00-00A-040A-D_001-00_EN-US.XML"), Dm(BrexRef("PROJ", "A", false)));
        File.WriteAllText(Path.Combine(dir, "DMC-PROJ-A-04-10-0301-00A-022A-D_001-00_EN-US.XML"), $"""
            <dmodule><identAndStatusSection><dmAddress><dmIdent><dmCode modelIdentCode="PROJ" systemDiffCode="A" systemCode="04" subSystemCode="1" subSubSystemCode="0" assyCode="0301" disassyCode="00" disassyCodeVariant="A" infoCode="022" infoCodeVariant="A" itemLocationCode="D"/></dmIdent></dmAddress>
            <dmStatus>{BrexRef("S1000D", "J", true)}</dmStatus></identAndStatusSection><content><brex><contextRules/></brex></content></dmodule>
            """);
        var r = TestUtil.InDirectory(dir, () => TestUtil.RunTool(new BrexcheckTool(), null, "-l", "-x", "DMC-EX-A-00-00-00-00A-040A-D_001-00_EN-US.XML"));
        var report = Xml(r.Out);
        var paths = report.SelectNodes("//brex/@path")!.OfType<XmlNode>().Select(n => n.Value!).ToList();
        Assert.Equal(2, paths.Count);
        Assert.StartsWith("DMC-S1000D-J-04-10-0301-00A-022A-D", paths[1]);
    }

    [Fact]
    public void ErrorsArePrintedAsText()
    {
        // B7: without -x the findings are printed (upstream manual: objectUse, line number, the XML).
        string dir = TestUtil.TempDir();
        File.WriteAllText(Path.Combine(dir, "bad.xml"), Dm(""));
        File.WriteAllText(Path.Combine(dir, "brex.xml"), """
            <dmodule><content><brex><contextRules><structureObjectRule><brDecisionRef brDecisionIdentNumber="BREX-TEST-00001"/>
            <objectPath allowedObjectFlag="0">//prohibited</objectPath><objectUse>The prohibited element must not be used.</objectUse>
            </structureObjectRule></contextRules></brex></content></dmodule>
            """);
        TestUtil.InDirectory(dir, () =>
        {
            var t = new BrexcheckTool();
            var plain = TestUtil.RunTool(t, null, "-b", "brex.xml", "bad.xml");
            Assert.Equal(1, plain.Exit);
            Assert.Equal("", plain.Out);
            Assert.Equal("""
                brexcheck: ERROR: bad.xml: BREX brex.xml
                  BREX-TEST-00001
                  The prohibited element must not be used.
                  object path: //prohibited
                  line 5: /dmodule[1]/content[1]/description[1]/prohibited[1]
                    <prohibited a="1" />

                """.Replace("\r", ""), plain.Err);

            var shortForm = TestUtil.RunTool(t, null, "-s", "-b", "brex.xml", "bad.xml");
            Assert.Equal("brexcheck: ERROR: bad.xml (5): BREX brex.xml: BREX-TEST-00001: The prohibited element must not be used. (/dmodule[1]/content[1]/description[1]/prohibited[1])\n", shortForm.Err);

            Assert.Equal((1, ""), (TestUtil.RunTool(t, null, "-q", "-b", "brex.xml", "bad.xml").Exit, TestUtil.RunTool(t, null, "-q", "-b", "brex.xml", "bad.xml").Err));
            var xml = TestUtil.RunTool(t, null, "-x", "-b", "brex.xml", "bad.xml");
            Assert.Equal("", xml.Err);
            Assert.Contains("<brex path=\"brex.xml\"><error", xml.Out);
            return 0;
        });
    }

    [Fact]
    public void NewObjectsAtIssue7ReferenceTheIssue7DefaultBrex()
    {
        // F5 / REVIEW-data F01: S1000D-J (Chap 4.10.3; the module published with Issue 7).
        string dir = TestUtil.TempDir();
        TestUtil.InDirectory(dir, () =>
        {
            TestUtil.RunTool(new NewdmTool(), null, "-#", "EX-A-00-00-00-00A-040A-D", "-n", "001", "-w", "00", "-L", "EN", "-C", "US", "-t", "T", "-i", "I", "-q", "-f");
            TestUtil.RunTool(new NewcomTool(), null, "-#", "EX-12345-2026-00001-Q", "-q");
            TestUtil.RunTool(new NewdmTool(), null, "-#", "EX-A-00-00-00-00A-041A-D", "-n", "001", "-w", "00", "-L", "EN", "-C", "US", "-t", "T", "-i", "I", "-q", "-$", "6");
            string Sdc(string file) => ((XmlElement)XmlUtils.ReadDoc(TestUtil.Disk, file).SelectSingleNode("//brexDmRef//dmCode")!).GetAttribute("systemDiffCode");
            Assert.Equal("J", Sdc("DMC-EX-A-00-00-00-00A-040A-D_001-00_EN-US.XML"));
            Assert.Equal("J", Sdc(Directory.GetFiles(".", "COM-*.XML").Single()));
            Assert.Equal("H", Sdc("DMC-EX-A-00-00-00-00A-041A-D_001-00_EN-US.XML"));

            // A project BREX given with -b is kept.
            TestUtil.RunTool(new NewdmTool(), null, "-#", "EX-A-00-00-00-00A-042A-D", "-n", "001", "-w", "00", "-L", "EN", "-C", "US", "-t", "T", "-i", "I", "-q", "-b", "PROJ-A-04-10-0301-00A-022A-D");
            Assert.Equal("PROJ", ((XmlElement)XmlUtils.ReadDoc(TestUtil.Disk, "DMC-EX-A-00-00-00-00A-042A-D_001-00_EN-US.XML").SelectSingleNode("//brexDmRef//dmCode")!).GetAttribute("modelIdentCode"));
            return 0;
        });
    }

    [Fact]
    public void RefreshDefaultBrexKeepsAProjectBrex()
    {
        var doc = Xml("""<dmodule><brexDmRef><dmRef><dmRefIdent><dmCode modelIdentCode="PROJ" systemDiffCode="A" systemCode="04" subSystemCode="1" subSubSystemCode="0" assyCode="0301" disassyCode="00" disassyCodeVariant="A" infoCode="022" infoCodeVariant="A" itemLocationCode="D"/></dmRefIdent></dmRef></brexDmRef></dmodule>""");
        Creation.DownIssue.RefreshDefaultBrex(doc, "S1000D-J-04-10-0301-00A-022A-D");
        Assert.Equal("PROJ", ((XmlElement)doc.SelectSingleNode("//dmCode")!).GetAttribute("modelIdentCode"));
        ((XmlElement)doc.SelectSingleNode("//dmCode")!).SetAttribute("modelIdentCode", "S1000D");
        ((XmlElement)doc.SelectSingleNode("//dmCode")!).SetAttribute("systemDiffCode", "H");
        Creation.DownIssue.RefreshDefaultBrex(doc, "S1000D-J-04-10-0301-00A-022A-D");
        Assert.Equal("J", ((XmlElement)doc.SelectSingleNode("//dmCode")!).GetAttribute("systemDiffCode"));
    }
}
