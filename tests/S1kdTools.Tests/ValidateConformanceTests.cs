// SPDX-License-Identifier: MIT

using S1kdTools.Tools;

namespace S1kdTools.Tests;

/// <summary>
/// validate per XML Schema semantics (REVIEW-data F13, REVIEW-samples B1–B3): deliberate deviations from the oracle.
/// </summary>
public class ValidateConformanceTests
{
    private const string Schema = """
        <?xml version="1.0"?>
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" xmlns:xlink="http://www.w3.org/1999/xlink">
          <xs:import namespace="http://www.w3.org/1999/xlink" schemaLocation="xlink.xsd"/>
          <xs:element name="dmodule">
            <xs:complexType>
              <xs:sequence>
                <xs:element name="graphic" minOccurs="0" maxOccurs="unbounded">
                  <xs:complexType><xs:attribute name="infoEntityIdent" type="xs:ENTITY"/></xs:complexType>
                </xs:element>
                <xs:element name="dmRef" minOccurs="0">
                  <xs:complexType><xs:attribute ref="xlink:type" default="simple"/></xs:complexType>
                </xs:element>
              </xs:sequence>
            </xs:complexType>
          </xs:element>
        </xs:schema>
        """;

    private const string XlinkSchema = """
        <?xml version="1.0"?>
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" targetNamespace="http://www.w3.org/1999/xlink">
          <xs:attribute name="type" type="xs:string"/>
        </xs:schema>
        """;

    private static string Work(params (string Name, string Text)[] files)
    {
        string dir = TestUtil.TempDir();
        File.WriteAllText(Path.Combine(dir, "test.xsd"), Schema);
        File.WriteAllText(Path.Combine(dir, "xlink.xsd"), XlinkSchema);
        foreach (var (name, text) in files) File.WriteAllText(Path.Combine(dir, name), text);
        return dir;
    }

    private const string Root = """<dmodule xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" xsi:noNamespaceSchemaLocation="test.xsd">""";

    private static TestUtil.Result Run(string dir, params string[] args) =>
        TestUtil.InDirectory(dir, () => TestUtil.RunTool(new ValidateTool(), null, args));

    [Fact]
    public void ObjectsWithAnInternalDtdSubsetValidate()
    {
        // B1 / F13: <!DOCTYPE … []> and ICN entity declarations; ENTITY attributes name declared unparsed entities.
        string dir = Work(
            ("empty.xml", $"<?xml version=\"1.0\"?>\n<!DOCTYPE dmodule []>\n{Root}</dmodule>"),
            ("icn.xml", $"<?xml version=\"1.0\"?>\n<!DOCTYPE dmodule [\n<!NOTATION png PUBLIC \"-//W3C//NOTATION Portable Network Graphics//EN\">\n<!ENTITY ICN-1 SYSTEM \"ICN-1.PNG\" NDATA png>\n]>\n{Root}<graphic infoEntityIdent=\"ICN-1\"/></dmodule>"),
            ("undeclared.xml", $"<?xml version=\"1.0\"?>\n<!DOCTYPE dmodule []>\n{Root}<graphic infoEntityIdent=\"ICN-2\"/></dmodule>"));
        var ok = Run(dir, "-v", "empty.xml", "icn.xml");
        Assert.Equal(0, ok.Exit);
        Assert.Equal("validate: SUCCESS: empty.xml validates against schema test.xsd\nvalidate: SUCCESS: icn.xml validates against schema test.xsd\n", ok.Err);
        var bad = Run(dir, "undeclared.xml");
        Assert.Equal(1, bad.Exit);
        Assert.Contains("undeclared entity", bad.Err);
    }

    [Fact]
    public void AnUnmappableDefaultAttributeIsAWarning()
    {
        // B2 / F13: a schema default xlink:type on dmRef when the root does not declare xmlns:xlink.
        string dir = Work(("dm.xml", $"{Root}<dmRef/></dmodule>"));
        var r = Run(dir, "-v", "-x", "dm.xml");
        Assert.Equal(0, r.Exit);
        Assert.StartsWith("validate: WARNING: (1): Default attribute 'http://www.w3.org/1999/xlink:type'", r.Err);
        Assert.EndsWith("validate: SUCCESS: dm.xml validates against schema test.xsd\n", r.Err);
        Assert.Contains("<warning line=\"1\"><message>Default attribute", r.Out);
        Assert.DoesNotContain("<error", r.Out);
        Assert.EndsWith("Percentage passed: 100%\nPercentage failed: 0%\n", Run(dir, "-T", "-q", "dm.xml").Err);
    }

    [Fact]
    public void AnUnavailableSchemaIsNotAPass()
    {
        // B3: an object that could not be checked has not passed.
        string dir = Work(("dm.xml", """<dmodule xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" xsi:noNamespaceSchemaLocation="http://example.com/x.xsd"/>"""));
        var r = Run(dir, "-v", "dm.xml");
        Assert.Equal(1, r.Exit);
        Assert.Equal("validate: ERROR: dm.xml: schema unavailable (http://example.com/x.xsd): schema is not locally resolvable\n"
            + "validate: FAILED: dm.xml fails to validate against schema http://example.com/x.xsd\n", r.Err);
        Assert.EndsWith("Percentage passed: 0%\nPercentage failed: 100%\n", Run(dir, "-T", "-q", "dm.xml").Err);

        var lenient = Run(dir, "-v", "--allow-unavailable-schema", "dm.xml");
        Assert.Equal(0, lenient.Exit);
        Assert.StartsWith("validate: WARNING: dm.xml: schema unavailable", lenient.Err);
    }

    [Fact]
    public void ANewIssue7ModuleValidatesAgainstTheLocalSchema()
    {
        // The reviewers' observation: -s with the local Issue 7 flat schemas failed with "DTD is prohibited".
        string xsd = TestUtil.Sample("specs", "s1000d", "schemas", "S1000D_7", "xml_schema_flat", "descript.xsd");
        if (!File.Exists(xsd)) return;
        string dir = TestUtil.TempDir();
        TestUtil.InDirectory(dir, () => TestUtil.RunTool(new NewdmTool(), null,
            "-#", "EX-A-00-00-00-00A-040A-D", "-n", "001", "-w", "00", "-L", "EN", "-C", "US", "-t", "T", "-i", "I", "-q"));
        string dm = "DMC-EX-A-00-00-00-00A-040A-D_001-00_EN-US.XML";
        Assert.StartsWith("<?xml", File.ReadAllText(Path.Combine(dir, dm)));
        Assert.Contains("<!DOCTYPE", File.ReadAllText(Path.Combine(dir, dm)));
        var r = Run(dir, "-v", "-s", xsd, dm);
        Assert.Equal($"validate: SUCCESS: {dm} validates against schema {xsd}\n", r.Err);
        Assert.Equal(0, r.Exit);
    }
}
