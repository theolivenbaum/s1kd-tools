// SPDX-License-Identifier: MIT

using System.Xml;
using System.Xml.Schema;
using S1kdTools.Editing;
using S1kdTools.Schemas;

namespace S1kdTools.Tests;

/// <summary>
/// REVIEW-data F14: what the editor offers to insert keeps a valid object valid — decided by the
/// object's own schema when it can be found, by the catalogue's order rules otherwise.
/// </summary>
public class EditingSchemaTests
{
    private const string Xsi = "http://www.w3.org/2001/XMLSchema-instance";

    /// <summary>A small schema written for these tests, shaped like the S1000D step and table models.</summary>
    private const string StepSchema = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
          <xs:element name="dmodule"><xs:complexType><xs:sequence><xs:element ref="content"/></xs:sequence></xs:complexType></xs:element>
          <xs:element name="content"><xs:complexType><xs:choice><xs:element ref="procedure"/><xs:element ref="description"/></xs:choice></xs:complexType></xs:element>
          <xs:element name="procedure"><xs:complexType><xs:sequence><xs:element ref="mainProcedure"/></xs:sequence></xs:complexType></xs:element>
          <xs:element name="mainProcedure"><xs:complexType><xs:sequence><xs:element ref="proceduralStep" maxOccurs="unbounded"/></xs:sequence></xs:complexType></xs:element>
          <xs:element name="proceduralStep">
            <xs:complexType>
              <xs:sequence>
                <xs:element ref="title" minOccurs="0"/>
                <xs:element ref="warning" minOccurs="0" maxOccurs="unbounded"/>
                <xs:element ref="caution" minOccurs="0" maxOccurs="unbounded"/>
                <xs:choice minOccurs="0" maxOccurs="unbounded">
                  <xs:element ref="note"/><xs:element ref="para"/><xs:element ref="figure"/><xs:element ref="table"/>
                </xs:choice>
                <xs:element ref="proceduralStep" minOccurs="0" maxOccurs="unbounded"/>
              </xs:sequence>
              <xs:attribute name="id" type="xs:ID"/>
            </xs:complexType>
          </xs:element>
          <xs:element name="description"><xs:complexType><xs:choice maxOccurs="unbounded"><xs:element ref="para"/><xs:element ref="table"/></xs:choice></xs:complexType></xs:element>
          <xs:element name="title"><xs:complexType mixed="true"/></xs:element>
          <xs:element name="para"><xs:complexType mixed="true"><xs:choice minOccurs="0" maxOccurs="unbounded"><xs:element ref="randomList"/></xs:choice></xs:complexType></xs:element>
          <xs:element name="randomList"><xs:complexType><xs:sequence><xs:element ref="listItem" maxOccurs="unbounded"/></xs:sequence></xs:complexType></xs:element>
          <xs:element name="listItem"><xs:complexType><xs:sequence><xs:element ref="para" maxOccurs="unbounded"/></xs:sequence></xs:complexType></xs:element>
          <xs:element name="warning"><xs:complexType><xs:sequence><xs:element ref="warningAndCautionPara" maxOccurs="unbounded"/></xs:sequence></xs:complexType></xs:element>
          <xs:element name="caution"><xs:complexType><xs:sequence><xs:element ref="warningAndCautionPara" maxOccurs="unbounded"/></xs:sequence></xs:complexType></xs:element>
          <xs:element name="warningAndCautionPara"><xs:complexType mixed="true"/></xs:element>
          <xs:element name="note"><xs:complexType><xs:sequence><xs:element ref="notePara" maxOccurs="unbounded"/></xs:sequence></xs:complexType></xs:element>
          <xs:element name="notePara"><xs:complexType mixed="true"/></xs:element>
          <xs:element name="figure"><xs:complexType><xs:sequence><xs:element ref="title"/><xs:element ref="graphic" maxOccurs="unbounded"/></xs:sequence></xs:complexType></xs:element>
          <xs:element name="graphic"><xs:complexType><xs:attribute name="infoEntityIdent" type="xs:ENTITY" use="required"/></xs:complexType></xs:element>
          <xs:element name="table"><xs:complexType><xs:sequence><xs:element ref="title" minOccurs="0"/><xs:element ref="tgroup"/></xs:sequence></xs:complexType></xs:element>
          <xs:element name="tgroup">
            <xs:complexType>
              <xs:sequence>
                <xs:element ref="colspec" minOccurs="0" maxOccurs="unbounded"/><xs:element ref="thead" minOccurs="0"/><xs:element ref="tbody"/>
              </xs:sequence>
              <xs:attribute name="cols" type="xs:positiveInteger" use="required"/>
            </xs:complexType>
          </xs:element>
          <xs:element name="colspec"><xs:complexType><xs:attribute name="colname" type="xs:string"/></xs:complexType></xs:element>
          <xs:element name="thead"><xs:complexType><xs:sequence><xs:element ref="row" maxOccurs="unbounded"/></xs:sequence></xs:complexType></xs:element>
          <xs:element name="tbody"><xs:complexType><xs:sequence><xs:element ref="row" maxOccurs="unbounded"/></xs:sequence></xs:complexType></xs:element>
          <xs:element name="row"><xs:complexType><xs:sequence><xs:element ref="entry" maxOccurs="unbounded"/></xs:sequence></xs:complexType></xs:element>
          <xs:element name="entry"><xs:complexType><xs:sequence><xs:element ref="para" minOccurs="0" maxOccurs="unbounded"/></xs:sequence></xs:complexType></xs:element>
        </xs:schema>
        """;

    private const string StepBody =
        "<content><procedure><mainProcedure><proceduralStep>" +
        "<warning><warningAndCautionPara>Keep clear.</warningAndCautionPara></warning>" +
        "<para>Do it.</para>" +
        "<proceduralStep><para>Sub.</para></proceduralStep>" +
        "</proceduralStep></mainProcedure></procedure></content>";

    private static string SchemaFile()
    {
        string dir = TestUtil.TempDir();
        string path = Path.Combine(dir, "steps.xsd");
        File.WriteAllText(path, StepSchema);
        return path;
    }

    private static string WithSchema(string schema, string body) =>
        $"<dmodule xmlns:xsi=\"{Xsi}\" xsi:noNamespaceSchemaLocation=\"{schema}\">{body}</dmodule>";

    private static string[] Siblings(EditDocument model, string path) =>
        model.Find(path)!.InsertSiblings.Select(o => o.Element).ToArray();

    private static string[] Children(EditDocument model, string path) =>
        model.Find(path)!.InsertChildren.Select(o => o.Element).ToArray();

    private const string Step = "/dmodule[1]/content[1]/procedure[1]/mainProcedure[1]/proceduralStep[1]";

    [Fact]
    public void StepOrderComesFromTheSchemaAndFromTheFallbackAlike()
    {
        var withSchema = EditSession.Parse(WithSchema(SchemaFile(), StepBody)).Model;
        var without = EditSession.Parse("<dmodule>" + StepBody + "</dmodule>").Model;

        foreach (var model in new[] { withSchema, without })
        {
            // Beside the warning: more hazards and the step's content, not a sub-step (it would precede the para).
            Assert.Equal(["para", "warning", "caution", "note", "figure", "table"], Siblings(model, Step + "/warning[1]"));
            // After the para: content or a sub-step, never a hazard.
            Assert.Equal(["para", "proceduralStep", "note", "figure", "table"], Siblings(model, Step + "/para[1]"));
            // After a sub-step: only another sub-step.
            Assert.Equal(["proceduralStep"], Siblings(model, Step + "/proceduralStep[1]"));
            // At the end of the step (after its sub-step): only a sub-step.
            Assert.Equal(["proceduralStep"], Children(model, Step));
            // An empty-of-substeps step takes anything that follows a para, and no title after content.
            Assert.Equal(["para", "proceduralStep", "note", "figure", "table"], Children(model, Step + "/proceduralStep[1]"));
        }
    }

    [Fact]
    public void ListsAreNotOfferedBesideAParagraph()
    {
        var model = EditSession.Parse("<dmodule><content><description><para>A</para></description></content></dmodule>").Model;
        var para = model.Find("/dmodule[1]/content[1]/description[1]/para[1]")!;
        Assert.DoesNotContain(para.InsertSiblings, o => o.Element is "randomList" or "sequentialList");
        Assert.DoesNotContain(EditPalette.Build(), e => e.Element is "randomList" or "sequentialList");
    }

    [Fact]
    public void ParagraphChildOnlyWhereParagraphsBelong()
    {
        // No schema: a table, a graphic or a warning takes no paragraph; a container already holding one does.
        var model = EditSession.Parse(
            "<dmodule><content><description><table><title>T</title><tgroup cols=\"1\"><tbody><row><entry>x</entry></row></tbody></tgroup></table>" +
            "<challenge><para>Ask.</para></challenge></description></content></dmodule>").Model;
        Assert.Empty(Children(model, "/dmodule[1]/content[1]/description[1]/table[1]"));
        Assert.Empty(Children(model, "/dmodule[1]/content[1]/description[1]/table[1]/tgroup[1]/tbody[1]"));
        Assert.Equal(["para"], Children(model, "/dmodule[1]/content[1]/description[1]/challenge[1]"));
        Assert.Equal(["levelledPara", "para"], Children(model, "/dmodule[1]/content[1]/description[1]"));
    }

    [Fact]
    public void SafetyAndCommonInformationOrder()
    {
        var model = EditSession.Parse(
            "<dmodule><content><commonInfo><para>P</para><commonInfoDescrPara><para>Q</para></commonInfoDescrPara></commonInfo>" +
            "<procedure><preliminaryRqmts><reqSafety><safetyRqmts><warning><warningAndCautionPara>W</warningAndCautionPara></warning>" +
            "<note><notePara>N</notePara></note></safetyRqmts></reqSafety></preliminaryRqmts></procedure></content></dmodule>").Model;
        const string Safety = "/dmodule[1]/content[1]/procedure[1]/preliminaryRqmts[1]/reqSafety[1]/safetyRqmts[1]";
        Assert.Equal(["warning", "caution", "note"], Siblings(model, Safety + "/warning[1]"));
        Assert.Equal(["note"], Siblings(model, Safety + "/note[1]"));
        Assert.Empty(Children(model, Safety));                                    // after the note: neither hazard
        Assert.Equal(["para", "note"], Siblings(model, "/dmodule[1]/content[1]/commonInfo[1]/para[1]"));
        Assert.Empty(Siblings(model, "/dmodule[1]/content[1]/commonInfo[1]/commonInfoDescrPara[1]"));
    }

    [Fact]
    public void ConditionsAreNotOfferedBesideNoConds()
    {
        var model = EditSession.Parse(
            "<dmodule><content><procedure><preliminaryRqmts><reqCondGroup><noConds/></reqCondGroup></preliminaryRqmts></procedure></content></dmodule>").Model;
        Assert.Empty(model.AllBlocks().Single(b => b.Element == "reqCondGroup").InsertChildren);

        var conditions = EditSession.Parse(
            "<dmodule><content><procedure><preliminaryRqmts><reqCondGroup><reqCondNoRef><reqCond>C</reqCond></reqCondNoRef></reqCondGroup></preliminaryRqmts></procedure></content></dmodule>").Model;
        Assert.Equal(["reqCondNoRef"], conditions.AllBlocks().Single(b => b.Element == "reqCondGroup").InsertChildren.Select(o => o.Element));
        Assert.Equal(["reqCondNoRef"], conditions.AllBlocks().Single(b => b.Element == "reqCondNoRef").InsertSiblings.Select(o => o.Element));

        // closeRqmts holds a reqCondGroup, never a condition of its own.
        var close = EditSession.Parse(
            "<dmodule><content><procedure><closeRqmts><reqCondGroup><reqCondNoRef><reqCond>C</reqCond></reqCondNoRef></reqCondGroup></closeRqmts></procedure></content></dmodule>").Model;
        Assert.Empty(close.AllBlocks().Single(b => b.Element == "closeRqmts").InsertChildren);
        Assert.Empty(close.AllBlocks().Single(b => b.Element == "reqCondGroup").InsertSiblings);
        Assert.Equal(["reqCondNoRef"], close.AllBlocks().Single(b => b.Element == "reqCondNoRef").InsertSiblings.Select(o => o.Element));
    }

    private static EditCommand InsertFigure =>
        new() { Op = EditOps.Insert, Path = Step + "/para[1]", Element = "figure", Position = EditPositions.After };

    [Fact]
    public void FigureIsCreatedWithAPlaceholderIcnTheDocumentDeclares()
    {
        string xsd = SchemaFile();
        var session = EditSession.Parse(WithSchema(xsd, StepBody));
        Assert.Contains("figure", Siblings(session.Model, Step + "/para[1]"));

        session.Apply(InsertFigure);
        var doc = XmlUtils.ReadMem(session.Xml);
        var graphic = (XmlElement)doc.SelectSingleNode("//figure/graphic")!;
        Assert.Equal(EditTemplateCatalogue.PlaceholderIcn, graphic.GetAttribute("infoEntityIdent"));
        Assert.NotNull(doc.DocumentType!.Entities.GetNamedItem(EditTemplateCatalogue.PlaceholderIcn));

        // The whole result is valid against the schema. .NET's validator reports any xs:ENTITY value
        // as an error ("Reference to an unparsed entity" — yet an unparsed entity is exactly what XML
        // Schema requires), so that one message is set aside; the declaration is checked above, and
        // xmllint accepts the result (tests/scripts/edit-insert-validity.py).
        var errors = new List<string>();
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Parse, ValidationType = ValidationType.Schema };
        settings.Schemas.Add(null, xsd);
        settings.ValidationFlags |= XmlSchemaValidationFlags.ReportValidationWarnings;
        settings.ValidationEventHandler += (_, e) =>
        {
            if (e.Severity == XmlSeverityType.Error && e.Message != $"Reference to an unparsed entity, '{EditTemplateCatalogue.PlaceholderIcn}'.")
                errors.Add(e.Message);
        };
        using (var reader = XmlReader.Create(new StringReader(session.Xml), settings))
            while (reader.Read()) { }
        Assert.True(errors.Count == 0, string.Join("\n", errors));

        // A second figure does not declare it twice.
        session.Apply(InsertFigure);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(session.Xml, "<!ENTITY " + EditTemplateCatalogue.PlaceholderIcn));
    }

    [Fact]
    public void AnotherElementOnlyElementTakesNoText()
    {
        string body = "<content><description><table><tgroup cols=\"2\"><tbody><row><entry/><entry/></row></tbody></tgroup></table></description></content>";
        const string Entry = "/dmodule[1]/content[1]/description[1]/table[1]/tgroup[1]/tbody[1]/row[1]/entry[1]";
        var session = EditSession.Parse(WithSchema(SchemaFile(), body));
        Assert.Equal(["entry"], Siblings(session.Model, Entry));

        session.Apply(new EditCommand { Op = EditOps.Insert, Path = Entry, Element = "entry", Position = EditPositions.After, Text = "Typed" });
        Assert.Contains("<entry /><entry /><entry />", session.Xml);

        // Without a schema the catalogue cannot know, and keeps the old behaviour.
        var plain = EditSession.Parse("<dmodule>" + body + "</dmodule>");
        plain.Apply(new EditCommand { Op = EditOps.Insert, Path = Entry, Element = "entry", Position = EditPositions.After, Text = "Typed" });
        Assert.Contains("<entry>Typed</entry>", plain.Xml);
    }

    [Fact]
    public void AnInvalidParentFallsBackToTheCatalogueRules()
    {
        // The para before the warning already breaks the schema's order: the schema cannot judge
        // inserts there, so the catalogue's rules do (after the warning: no para-level content... the
        // fallback still sees "warning" followed by nothing and allows hazards and content).
        string body = "<content><procedure><mainProcedure><proceduralStep><para>P</para><warning><warningAndCautionPara>W</warningAndCautionPara></warning>" +
                      "</proceduralStep></mainProcedure></procedure></content>";
        var withSchema = EditSession.Parse(WithSchema(SchemaFile(), body)).Model;
        var without = EditSession.Parse("<dmodule>" + body + "</dmodule>").Model;
        Assert.Equal(Siblings(without, Step + "/warning[1]"), Siblings(withSchema, Step + "/warning[1]"));
        Assert.Equal(Siblings(without, Step + "/para[1]"), Siblings(withSchema, Step + "/para[1]"));
    }

    [Fact]
    public void SchemaLocationsResolveThroughTheOptions()
    {
        string root = TestUtil.TempDir();
        string flat = Path.Combine(root, "S1000D_7", "xml_schema_flat");
        Directory.CreateDirectory(flat);
        string proced = Path.Combine(flat, "proced.xsd");
        File.WriteAllText(proced, StepSchema);

        const string Url = "http://www.s1000d.org/S1000D_7/xml_schema_flat/proced.xsd";
        SchemaLoadResult Load(IEnumerable<string> dirs, string location, string? baseUri = null) =>
            new SchemaCompiler(new S1kdToolsOptions { Schemas = SchemaProviders.FromFileSystem(TestUtil.Disk, dirs) }).Load(location, baseUri);

        Assert.Equal(Url, Load([root], Url).Source);                                     // a mirror of the site
        Assert.NotNull(Load([flat], Url).Set);                                           // one issue's folder
        Assert.Null(Load([], Url).Set);                                                  // a provider of its own replaces the official one
        Assert.Null(Load([root], "http://www.s1000d.org/S1000D_6/xml_schema_flat/crew.xsd").Set);
        Assert.Equal(proced, Load([], proced).Source);                                   // a path
        Assert.Equal(proced, Load([], new Uri(proced).AbsoluteUri).Source);
        Assert.Equal(proced, Load([], "proced.xsd", new Uri(Path.Combine(flat, "DMC-X.XML")).AbsoluteUri).Source);

        var compiler = new SchemaCompiler();
        var doc = XmlUtils.ReadMem(WithSchema(proced, "<content/>"));
        Assert.NotNull(compiler.For(doc));
        Assert.Same(compiler.For(doc), compiler.For(doc));                               // compiled once
        Assert.Null(compiler.For(XmlUtils.ReadMem("<dmodule/>")));

        // Default options: the official schema, embedded, out of the box.
        var official = compiler.Load(Url);
        Assert.NotNull(official.Set);
        Assert.Equal(Url, official.Source);
        Assert.Same(official.Set, new SchemaCompiler().Load(Url).Set);                   // compiled once per provider
    }

    /// <summary>The official Issue 7 procedure schema, when the workspace has it (specs/s1000d/fetch-schemas.sh).</summary>
    [Fact]
    public void OfficialIssue7ProcedureSchema()
    {
        string xsd = TestUtil.Sample("specs", "s1000d", "schemas", "S1000D_7", "xml_schema_flat", "proced.xsd");
        if (!File.Exists(xsd)) return;

        var session = EditSession.Parse(WithSchema(xsd, StepBody));
        Assert.Equal(["para", "proceduralStep", "note", "figure", "table"], Siblings(session.Model, Step + "/para[1]"));
        Assert.Equal(["proceduralStep"], Siblings(session.Model, Step + "/proceduralStep[1]"));
        Assert.DoesNotContain("para", Children(session.Model, Step + "/warning[1]"));
    }
}
