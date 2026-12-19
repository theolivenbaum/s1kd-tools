// SPDX-License-Identifier: MIT

using System.Text;
using System.Xml;
using System.Xml.Schema;

namespace S1kdTools.Tools;

/// <summary><c>s1kd-validate</c>: validate CSDB objects against their schema.</summary>
public sealed class ValidateTool : Tool
{
    public override string Name => "validate";
    public override string Description => "Validate S1000D CSDB objects against their schema.";
    public override string VersionLine => "s1kd-validate (s1kd-tools) 4.3.3";

    private const int ExitInvalid = 1;
    private const string XsiNamespace = "http://www.w3.org/2001/XMLSchema-instance";

    private const string Usage = """
        Usage: s1kd-validate [-s <path>] [-X <URI>] [-F|-f] [-o|-x] [-elqTv8^h?] [<object>...]

        Options:
          -e, --ignore-empty     Ignore empty/non-XML documents.
          -F, --valid-filenames  List valid files.
          -f, --filenames        List invalid files.
          -h, -?, --help         Show help/usage message.
          -l, --list             Treat input as list of filenames.
          -o, --output-valid     Output valid CSDB objects to stdout.
          -q, --quiet            Silent (no output).
          -s, --schema <path>    Validate against the given schema.
          -T, --summary          Print a summary of the check.
          -v, --verbose          Verbose output.
          -X, --exclude <URI>    Exclude namespace from validation by URI.
          -x, --xml              Output an XML report.
          -8, --deep-copy-nodes  The XML report will include a deep copy of invalid nodes.
          -^, --remove-deleted   Validate with elements marked as "delete" removed.
              --allow-unavailable-schema  An unavailable schema is a warning, not an error.
              --version          Show version information.
          <object>               Any number of CSDB objects to validate.

        """;

    private static readonly string[] IdRefNames =
    [
        "applicMapRefId", "applicRefId", "condRefId", "condTypeRefId", "conditionidref", "condtyperef",
        "dependencyTest", "derivativeClassificationRefId", "internalRefId", "nextActionRefId", "refapplic",
        "refid", "xrefid",
    ];

    private static readonly string[] IdRefsNames =
        ["applicRefIds", "cautionRefs", "controlAuthorityRefs", "reasonForUpdateRefIds", "warningRefs"];

    private static readonly OptionSpec Spec = new OptionSpec()
        .Flag('e', "--ignore-empty").Flag('F', "--valid-filenames").Flag('f', "--filenames")
        .Flag('h', "-?", "--help").Flag('l', "--list").Flag('o', "--output-valid").Flag('q', "--quiet")
        .Arg('s', "--schema").Flag('T', "--summary").Flag('v', "--verbose").Arg('X', "--exclude")
        .Flag('x', "--xml").Flag('8', "--deep-copy-nodes").Flag('^', "--remove-deleted")
        .Long("--version", false, "--version").Long("--allow-unavailable-schema", false, "--allow-unavailable-schema");

    private sealed class Options
    {
        public bool IgnoreEmpty, List, OutputValid, Summary, Xml, Deep, RemoveDeleted, AllowUnavailable;
        public int Filenames; // 1 invalid, 2 valid
        public int Verbosity = 1; // 0 quiet, 1 normal, 2 verbose
        public string? Schema;
        public readonly List<string> Exclude = [];
        public readonly List<string> Operands = [];
    }

    /// <summary>A compiled schema, or why there is none.</summary>
    private sealed record SchemaResult(XmlSchemaSet? Set, string? Reason);

    private readonly Dictionary<string, SchemaResult> _schemas = new(StringComparer.Ordinal);

    protected override int Execute(IReadOnlyList<string> args, ToolIO io)
    {
        // The instance is shared (ToolRegistry) and references are relative to this run's directory.
        _schemas.Clear();
        var o = new Options();
        foreach (var p in Spec.ParseLiteral(args))
        {
            switch (p.Kind)
            {
                case ParsedKind.Unknown:
                    Error(io, $"Unknown option: {p.Name}");
                    return ExitInvalid;
                case ParsedKind.MissingArgument:
                    Error(io, $"{p.Spelling} requires an argument");
                    return ExitInvalid;
                case ParsedKind.Operand:
                    o.Operands.Add(p.Name);
                    continue;
            }
            switch (p.Name)
            {
                case "-e": o.IgnoreEmpty = true; break;
                case "-F": o.Filenames = 2; break;
                case "-f": o.Filenames = 1; break;
                case "-l": o.List = true; break;
                case "-o": o.OutputValid = true; break;
                case "-q": o.Verbosity = 0; break;
                case "-s": o.Schema = p.Value; break;
                case "-T": o.Summary = true; break;
                case "-v": o.Verbosity = 2; break;
                case "-X": o.Exclude.Add(p.Value!); break;
                case "-x": o.Xml = true; break;
                case "-8": o.Deep = true; o.Xml = true; break;
                case "-^": o.RemoveDeleted = true; break;
                case "-h": io.Out.Write(Usage); return 0;
                case "--version": io.Out.WriteLine(VersionLine); return 0;
                case "--allow-unavailable-schema": o.AllowUnavailable = true; break;
            }
        }

        var objects = new List<string>();
        if (o.List)
        {
            var lists = o.Operands.Count == 0 ? ["-"] : o.Operands;
            foreach (var l in lists)
            {
                var entries = CliCommon.ReadListFile(l, io);
                if (entries is null) Error(io, $"Could not read list file: {l}");
                else objects.AddRange(entries);
            }
        }
        else if (o.Operands.Count == 0) objects.Add("-");
        else objects.AddRange(o.Operands);

        var report = XmlUtils.NewDocument();
        var root = report.CreateElement("s1kdValidateReport");
        report.AppendChild(root);

        bool allValid = true;
        foreach (var path in objects)
            if (!ValidateOne(o, io, path, root)) allValid = false;

        if (o.Xml)
        {
            CliCommon.WriteXml(io.Out, report);
            io.Out.Write('\n');
        }

        if (o.Summary) WriteSummary(io, root);

        return allValid ? 0 : ExitInvalid;
    }

    private static void WriteSummary(ToolIO io, XmlElement root)
    {
        var docs = root.ChildNodes.OfType<XmlElement>().Where(e => e.Name == "document").ToList();
        int d = docs.Count;
        int errors = docs.Sum(x => x.ChildNodes.OfType<XmlElement>().Count(e => e.Name == "error"));
        int failed = docs.Count(x => x.ChildNodes.OfType<XmlElement>().Any(e => e.Name == "error"));
        int passed = d - failed;
        var sb = new StringBuilder();
        sb.Append($"Total documents checked: {d}\n");
        if (d > 0)
        {
            sb.Append($"Total errors: {errors}\n");
            sb.Append($"Total documents that pass the check: {passed}\n");
            sb.Append($"Total documents that fail the check: {failed}\n");
            sb.Append($"Percentage passed: {(int)Math.Floor(passed * 100.0 / d)}%\n");
            sb.Append($"Percentage failed: {(int)Math.Ceiling(failed * 100.0 / d)}%\n");
        }
        io.Err.Write(sb.ToString());
    }

    private static XmlElement ReportError(XmlElement document, int line, string message)
    {
        var owner = document.OwnerDocument;
        var err = owner.CreateElement("error");
        err.SetAttribute("line", line.ToString(System.Globalization.CultureInfo.InvariantCulture));
        var m = owner.CreateElement("message");
        int nl = message.IndexOf('\n');
        m.AppendChild(owner.CreateTextNode(nl < 0 ? message : message[..nl]));
        err.AppendChild(m);
        document.AppendChild(err);
        return err;
    }

    private static void ReportWarning(XmlElement document, int line, string message)
    {
        var owner = document.OwnerDocument;
        var w = owner.CreateElement("warning");
        w.SetAttribute("line", line.ToString(System.Globalization.CultureInfo.InvariantCulture));
        var m = owner.CreateElement("message");
        int nl = message.IndexOf('\n');
        m.AppendChild(owner.CreateTextNode(nl < 0 ? message : message[..nl]));
        w.AppendChild(m);
        document.AppendChild(w);
    }

    private bool ValidateOne(Options o, ToolIO io, string path, XmlElement root)
    {
        var report = root.OwnerDocument;
        bool quiet = o.Verbosity == 0;

        string text;
        XmlDocument doc;
        try
        {
            if (path == "-")
            {
                using var reader = io.StdinText();
                text = reader.ReadToEnd();
            }
            else text = File.ReadAllText(path);
            doc = XmlUtils.NewDocument();
            doc.Load(new StringReader(text));
        }
        catch (Exception e) when (CliCommon.IsReadError(e))
        {
            if (o.IgnoreEmpty) return true;
            if (!quiet) Error(io, $"{path}: {e.Message}");
            var d = report.CreateElement("document");
            d.SetAttribute("path", path);
            root.AppendChild(d);
            ReportError(d, e is XmlException xe ? xe.LineNumber : 0, e.Message);
            return false;
        }

        var document = report.CreateElement("document");
        document.SetAttribute("path", path);
        root.AppendChild(document);

        var lines = LineInfo.Build(doc, text);
        string? outputCopy = o.OutputValid ? XmlUtils.ToXmlString(doc) : null;

        foreach (var uri in o.Exclude)
        {
            var remove = doc.SelectNodes("//*")!.OfType<XmlElement>().Where(e => e.NamespaceURI == uri).ToList();
            foreach (var e in remove) e.ParentNode?.RemoveChild(e);
        }
        if (o.RemoveDeleted) XmlUtils.RemoveDeleteElements(doc);

        bool valid = CheckIds(o, io, path, doc, lines, document);

        string schemaRef = o.Schema
            ?? doc.DocumentElement?.GetAttributeNode("noNamespaceSchemaLocation", XsiNamespace)?.Value ?? "";
        if (schemaRef.Length == 0)
        {
            if (!quiet) Error(io, $"{path} has no schema.");
            return false;
        }

        var schema = LoadSchema(schemaRef);
        if (schema.Set is null)
        {
            // An object whose schema could not be loaded has not been validated: it does not pass
            // (unless --allow-unavailable-schema, which appcheck uses for its temporary copies).
            string message = $"schema unavailable ({schemaRef}): {schema.Reason}";
            if (o.AllowUnavailable)
            {
                if (!quiet) Warning(io, $"{path}: {message}");
            }
            else
            {
                if (!quiet) Error(io, $"{path}: {message}");
                ReportError(document, 0, message);
                valid = false;
            }
            var su = report.CreateElement("schemaUnavailable");
            su.SetAttribute("schema", schemaRef);
            su.SetAttribute("reason", schema.Reason);
            document.AppendChild(su);
        }
        else if (!ValidateXsd(io, quiet, doc, schema.Set, document))
        {
            valid = false;
        }

        if (o.Verbosity == 2)
        {
            if (valid) Success(io, $"{path} validates against schema {schemaRef}");
            else io.Err.WriteLine($"{Prefix}: FAILED: {path} fails to validate against schema {schemaRef}");
        }

        if (valid && outputCopy is not null) io.Out.Write(outputCopy);
        if (o.Filenames == 1 && !valid || o.Filenames == 2 && valid) io.Out.WriteLine(path);

        return valid;
    }

    private bool CheckIds(Options o, ToolIO io, string path, XmlDocument doc, LineInfo lines, XmlElement document)
    {
        var report = document.OwnerDocument;
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var idrefs = new List<XmlAttribute>();
        var idrefsList = new List<XmlAttribute>();

        foreach (XmlElement e in doc.GetElementsByTagName("*"))
        {
            foreach (XmlAttribute a in e.Attributes)
            {
                if (a.Name == "id") ids.Add(a.Value);
                if (IdRefNames.Contains(a.Name)) idrefs.Add(a);
                else if (IdRefsNames.Contains(a.Name)) idrefsList.Add(a);
            }
        }

        bool valid = true;

        void Finding(XmlAttribute a, string value)
        {
            valid = false;
            int line = lines.LineOfNode(a);
            string message = $"No matching ID for '{value}'.";
            if (o.Verbosity > 0) Error(io, $"{path} ({line}): {message}");
            var err = ReportError(document, line, message);
            var obj = report.CreateElement("object");
            obj.SetAttribute("xpath", XmlUtils.XPathOf(a));
            obj.AppendChild(report.ImportNode(a.OwnerElement!, o.Deep));
            err.AppendChild(obj);
        }

        foreach (var a in idrefs)
            if (!ids.Contains(a.Value)) Finding(a, a.Value);

        foreach (var a in idrefsList)
            foreach (var token in a.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                if (!ids.Contains(token)) Finding(a, token);

        return valid;
    }

    private bool ValidateXsd(ToolIO io, bool quiet, XmlDocument doc, XmlSchemaSet schemas, XmlElement document)
    {
        string text = XmlUtils.ToXmlString(doc);
        bool valid = true;
        var settings = new XmlReaderSettings
        {
            ValidationType = ValidationType.Schema,
            Schemas = schemas,
            // S1000D objects carry an internal DTD subset declaring their ICN entities and notations
            // (ENTITY-typed attributes such as infoEntityIdent refer to them): it is parsed, never fetched.
            DtdProcessing = DtdProcessing.Parse,
            XmlResolver = null,
        };
        settings.ValidationFlags |= XmlSchemaValidationFlags.ReportValidationWarnings;
        settings.ValidationEventHandler += (_, e) =>
        {
            int line = e.Exception?.LineNumber ?? 0;
            // Warnings (e.g. a schema default attribute in an undeclared namespace that cannot be added to
            // the infoset) do not affect validity under XSD: reported as warnings, not as errors.
            // The .NET validator reports an xs:ENTITY attribute naming a declared *unparsed* entity as an
            // error, but that is exactly what XSD requires of an ENTITY value (XML Schema Part 2 §3.3.11):
            // the object is valid, so the event is dropped. Undeclared entities stay errors.
            if (e.Message.StartsWith("Reference to an unparsed entity", StringComparison.Ordinal)) return;
            // A schema default attribute in a namespace the instance does not declare (xlink:type on dmRef
            // when the root lacks xmlns:xlink) cannot be added to the infoset; that is no validity error.
            if (e.Severity == XmlSeverityType.Warning
                || e.Message.Contains("could not be applied as the attribute namespace is not mapped to a prefix", StringComparison.Ordinal))
            {
                if (!quiet) Warning(io, $"({line}): {e.Message}");
                ReportWarning(document, line, e.Message);
                return;
            }
            if (!quiet) Error(io, $"({line}): {e.Message}");
            ReportError(document, line, e.Message);
            valid = false;
        };

        try
        {
            using var reader = XmlReader.Create(new StringReader(text), settings);
            while (reader.Read()) { }
        }
        catch (Exception e) when (e is XmlException or XmlSchemaException or InvalidOperationException)
        {
            if (!quiet) Error(io, e.Message);
            ReportError(document, 0, e.Message);
            valid = false;
        }
        return valid;
    }

    /// <summary>Maps a schema reference to a local file and compiles it (cached).</summary>
    private SchemaResult LoadSchema(string reference)
    {
        if (_schemas.TryGetValue(reference, out var cached)) return cached;

        string? file = null;
        if (File.Exists(reference)) file = reference;
        else if (Uri.TryCreate(reference, UriKind.Absolute, out var uri))
        {
            if (uri.IsFile)
            {
                if (File.Exists(uri.LocalPath)) file = uri.LocalPath;
            }
            else
            {
                string last = uri.Segments.Length > 0 ? Uri.UnescapeDataString(uri.Segments[^1]) : "";
                if (last.Length > 0 && !last.EndsWith('/') && File.Exists(last)) file = last;
            }
        }

        SchemaResult result;
        if (file is null) result = new SchemaResult(null, "schema is not locally resolvable");
        else
        {
            try
            {
                var set = new XmlSchemaSet { XmlResolver = new LocalOnlyResolver() };
                string full = Path.GetFullPath(file);
                using (var reader = XmlReader.Create(full, new XmlReaderSettings { XmlResolver = null, DtdProcessing = DtdProcessing.Ignore }))
                    set.Add(null, reader);
                set.Compile();
                result = new SchemaResult(set, null);
            }
            catch (Exception e) when (e is XmlSchemaException or XmlException or IOException or UnauthorizedAccessException)
            {
                result = new SchemaResult(null, e.Message);
            }
        }

        _schemas[reference] = result;
        return result;
    }

    /// <summary>
    /// Resolves only local files: imports and includes never reach the network. The one exception is the
    /// W3C schema for the <c>xml:</c> namespace, which every S1000D schema imports by its http URL; it is
    /// answered with a schema declaring the four <c>xml:</c> attributes (see Q-100).
    /// </summary>
    private sealed class LocalOnlyResolver : XmlUrlResolver
    {
        private const string XmlNamespaceSchema = """
            <?xml version="1.0"?>
            <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" targetNamespace="http://www.w3.org/XML/1998/namespace" xml:lang="en">
              <xs:attribute name="lang">
                <xs:simpleType>
                  <xs:union memberTypes="xs:language">
                    <xs:simpleType>
                      <xs:restriction base="xs:string">
                        <xs:enumeration value=""/>
                      </xs:restriction>
                    </xs:simpleType>
                  </xs:union>
                </xs:simpleType>
              </xs:attribute>
              <xs:attribute name="space">
                <xs:simpleType>
                  <xs:restriction base="xs:NCName">
                    <xs:enumeration value="default"/>
                    <xs:enumeration value="preserve"/>
                  </xs:restriction>
                </xs:simpleType>
              </xs:attribute>
              <xs:attribute name="base" type="xs:anyURI"/>
              <xs:attribute name="id" type="xs:ID"/>
              <xs:attributeGroup name="specialAttrs">
                <xs:attribute ref="xml:base"/>
                <xs:attribute ref="xml:lang"/>
                <xs:attribute ref="xml:space"/>
                <xs:attribute ref="xml:id"/>
              </xs:attributeGroup>
            </xs:schema>
            """;

        public override object? GetEntity(Uri absoluteUri, string? role, Type? ofObjectToReturn)
        {
            if (absoluteUri.AbsoluteUri == "http://www.w3.org/2001/xml.xsd")
                return new MemoryStream(Encoding.UTF8.GetBytes(XmlNamespaceSchema));
            if (!absoluteUri.IsFile) return null;
            return base.GetEntity(absoluteUri, role, ofObjectToReturn);
        }
    }
}
