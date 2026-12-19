// SPDX-License-Identifier: MIT

using System.Xml;

namespace S1kdTools.Tests;

public class ApplicabilityTests
{
    private static XmlElement Parse(string xml) => XmlUtils.ReadMem(xml).DocumentElement!;

    private static string A(string ident, string type, string values) =>
        $"<assert applicPropertyIdent=\"{ident}\" applicPropertyType=\"{type}\" applicPropertyValues=\"{values}\"/>";

    [Fact]
    public void DefinedValues()
    {
        var a = new Applicability();
        a.Assign("version", "prodattr", "A");
        Assert.True(a.Eval(Parse(A("version", "prodattr", "A")), true));
        Assert.True(a.Eval(Parse(A("version", "prodattr", "A")), false));
        Assert.False(a.Eval(Parse(A("version", "prodattr", "B")), true));
        Assert.False(a.Eval(Parse(A("version", "prodattr", "B")), false));
        Assert.True(a.Eval(Parse(A("version", "prodattr", "A|B")), false));
    }

    [Fact]
    public void UndefinedPropertiesFollowAssume()
    {
        var a = new Applicability();
        Assert.True(a.Eval(Parse(A("weather", "condition", "cold")), true));
        Assert.False(a.Eval(Parse(A("weather", "condition", "cold")), false));
        Assert.True(a.Eval(Parse("<assert applicPropertyIdent=\"x\" applicPropertyType=\"prodattr\"/>"), true));
        Assert.False(a.Eval(Parse("<assert applicPropertyIdent=\"x\" applicPropertyType=\"prodattr\"/>"), false));
    }

    [Fact]
    public void Evaluates()
    {
        var a = new Applicability();
        a.Assign("version", "prodattr", "A");
        var and = Parse($"<evaluate andOr=\"and\">{A("version", "prodattr", "A")}{A("weather", "condition", "cold")}</evaluate>");
        Assert.False(a.Eval(and, false));
        Assert.True(a.Eval(and, true));

        a.Assign("weather", "condition", "cold");
        var or = Parse($"<evaluate andOr=\"or\">{A("version", "prodattr", "Z")}{A("weather", "condition", "cold")}</evaluate>");
        Assert.True(a.Eval(or, false));
        var xor = Parse($"<evaluate andOr=\"xor\">{A("version", "prodattr", "Z")}{A("weather", "condition", "cold")}</evaluate>");
        Assert.True(a.Eval(xor, false));
        Assert.False(a.Eval(Parse($"<evaluate>{A("version", "prodattr", "A")}</evaluate>"), true));
        Assert.True(a.Eval(Parse("<evaluate andOr=\"and\"/>"), true));
        Assert.False(a.Eval(Parse("<applic/>"), true));
    }

    [Fact]
    public void Ranges()
    {
        var a = new Applicability();
        a.Assign("temp", "condition", "25");
        Assert.True(a.Eval(Parse(A("temp", "condition", "20~30")), false));
        var b = new Applicability();
        b.Assign("temp", "condition", "30");
        Assert.True(b.Eval(Parse(A("temp", "condition", "20~100")), false));
    }

    [Fact]
    public void MultiValuedDefinitions()
    {
        var defs = Parse("<defs><assert applicPropertyIdent=\"version\" applicPropertyType=\"prodattr\"><value>A</value><value>C</value></assert></defs>");
        Assert.True(Applicability.EvalApplic(defs, Parse(A("version", "prodattr", "A|B")), true));
        Assert.False(Applicability.EvalApplic(defs, Parse(A("version", "prodattr", "A|B")), false));
        Assert.False(Applicability.EvalApplic(defs, Parse(A("version", "prodattr", "X")), true));
    }

    [Fact]
    public void FirstDefinitionWins()
    {
        var a = new Applicability();
        a.Assign("v", "prodattr", "A");
        a.Assign("v", "prodattr", "B");
        Assert.True(a.Eval(Parse(A("v", "prodattr", "A")), false));
        Assert.False(a.Eval(Parse(A("v", "prodattr", "B")), false));
    }

    [Fact]
    public void Issue30Spellings()
    {
        var a = new Applicability();
        a.Assign("version", "prodattr", "A");
        var e = Parse("<evaluate operator=\"and\"><assert actidref=\"version\" actreftype=\"prodattr\" actvalues=\"A\"/></evaluate>");
        Assert.True(a.Eval(e, false));
    }

    [Fact]
    public void SameAnnotation()
    {
        var a = Parse("<applic id=\"a1\">\n  <assert x=\"1\" y=\"2\"/>\n</applic>");
        var b = Parse("<applic id=\"a1\"><assert x=\"1\" y=\"2\"/></applic>");
        var c = Parse("<applic id=\"a2\"><assert x=\"1\" y=\"2\"/></applic>");
        var d = Parse("<applic id=\"a1\"><assert y=\"2\" x=\"1\"/></applic>");
        Assert.True(Applicability.SameAnnotation(a, b));
        Assert.False(Applicability.SameAnnotation(b, c));
        Assert.False(Applicability.SameAnnotation(b, d));
    }

    private const string Cct = """
        <condCrossRefTable>
          <condList>
            <cond id="cond001"><name>c1</name><dependency dependencyTest="dep001" forCondValues="running"/></cond>
          </condList>
          <applic id="dep001"><displayText><simplePara>x</simplePara></displayText><assert applicPropertyIdent="cond002" applicPropertyType="condition" applicPropertyValues="on"/></applic>
        </condCrossRefTable>
        """;

    private static string C(string ident, string values) => A(ident, "condition", values);

    private static string Depends(string body, string cct = Cct)
    {
        var doc = XmlUtils.ReadMem(body);
        Applicability.AddCctDepends(doc, XmlUtils.ReadMem(cct), null);
        return doc.DocumentElement!.OuterXml;
    }

    private static string Norm(string xml) => XmlUtils.ReadMem(xml).DocumentElement!.OuterXml;

    [Fact]
    public void CctSingleValue() =>
        Assert.Equal(Norm($"<applic><evaluate andOr=\"and\">{C("cond002", "on")}{C("cond001", "running")}</evaluate></applic>"),
                     Depends($"<applic>{C("cond001", "running")}</applic>"));

    [Fact]
    public void CctUnrelated() =>
        Assert.Equal(Norm($"<applic>{C("cond009", "x")}</applic>"), Depends($"<applic>{C("cond009", "x")}</applic>"));

    [Fact]
    public void CctSet() =>
        Assert.Equal(Norm($"<applic><evaluate andOr=\"or\"><evaluate andOr=\"and\">{C("cond002", "on")}{C("cond001", "running")}</evaluate>{C("cond001", "stopped")}</evaluate></applic>"),
                     Depends($"<applic>{C("cond001", "running|stopped")}</applic>"));

    [Fact]
    public void CctInsideOr() =>
        Assert.Equal(Norm($"<applic><evaluate andOr=\"or\">{C("x", "1")}<evaluate andOr=\"and\">{C("cond002", "on")}{C("cond001", "running")}</evaluate>{C("cond001", "stopped")}</evaluate></applic>"),
                     Depends($"<applic><evaluate andOr=\"or\">{C("x", "1")}{C("cond001", "running|stopped")}</evaluate></applic>"));

    [Fact]
    public void CctInsideAnd() =>
        Assert.Equal(Norm($"<applic><evaluate andOr=\"and\">{C("x", "1")}{C("cond002", "on")}{C("cond001", "running")}</evaluate></applic>"),
                     Depends($"<applic><evaluate andOr=\"and\">{C("x", "1")}{C("cond001", "running")}</evaluate></applic>"));

    [Fact]
    public void CctSubDependency()
    {
        string cct = Cct.Replace("</condList>",
            "<cond id=\"cond002\"><dependency dependencyTest=\"dep002\" forCondValues=\"on\"/></cond></condList>" +
            "<applic id=\"dep002\"><assert applicPropertyIdent=\"cond003\" applicPropertyType=\"condition\" applicPropertyValues=\"ready\"/></applic>");
        string result = Depends($"<applic>{C("cond001", "running")}</applic>", cct);
        Assert.Contains("applicPropertyIdent=\"cond003\"", result);
        Assert.Contains("applicPropertyValues=\"running\"", result);
    }

    [Fact]
    public void CctWithoutDependencies() =>
        Assert.Equal(Norm($"<applic>{C("cond001", "running")}</applic>"),
                     Depends($"<applic>{C("cond001", "running")}</applic>", "<condCrossRefTable><cond id=\"cond001\"/></condCrossRefTable>"));
}
