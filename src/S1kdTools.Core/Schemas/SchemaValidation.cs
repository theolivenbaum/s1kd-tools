// SPDX-License-Identifier: MIT

using System.Xml;
using System.Xml.Schema;

namespace S1kdTools.Schemas;

/// <summary>One schema finding: an error makes the object invalid, a warning does not.</summary>
/// <param name="Line">The line in the serialised document (0 when unknown).</param>
/// <param name="IsError">True for an error.</param>
/// <param name="Message">The validator's message.</param>
public sealed record SchemaFinding(int Line, bool IsError, string Message)
{
    public override string ToString() => $"{(IsError ? "ERROR" : "WARNING")} ({Line}): {Message}";
}

/// <summary>The outcome of <see cref="SchemaValidation.Validate"/>.</summary>
/// <param name="Schema">The schema location validated against (the object's own, or the one given).</param>
/// <param name="SchemaAvailable">False when the schema could not be found or compiled (<see cref="Reason"/> says why); the object then does not pass.</param>
/// <param name="Reason">Why the schema is unavailable.</param>
/// <param name="Findings">Errors and warnings, in document order.</param>
public sealed record SchemaValidationResult(string? Schema, bool SchemaAvailable, string? Reason, IReadOnlyList<SchemaFinding> Findings)
{
    /// <summary>Whether the object is valid: its schema is available and there is no error.</summary>
    public bool IsValid => SchemaAvailable && Findings.All(f => !f.IsError);
}

/// <summary>
/// XML Schema validation of a CSDB object as a library call — what <c>s1kd validate</c> does for the
/// schema part, without files: the schema the object cites (or <paramref name="schemaLocation"/>)
/// comes from the options' schema provider (by default the official schemas, embedded) or file
/// system, through <see cref="SchemaCompiler"/>.
/// </summary>
public static class SchemaValidation
{
    private const string XsiNamespace = "http://www.w3.org/2001/XMLSchema-instance";

    /// <summary>Validates <paramref name="document"/> (not changed).</summary>
    public static SchemaValidationResult Validate(XmlDocument document, S1kdToolsOptions? options = null, string? schemaLocation = null) =>
        Validate(document, new SchemaCompiler(options), schemaLocation);

    /// <summary>Validates <paramref name="document"/> with schemas from <paramref name="compiler"/> (which keeps what it compiles).</summary>
    public static SchemaValidationResult Validate(XmlDocument document, SchemaCompiler compiler, string? schemaLocation = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(compiler);
        string location = schemaLocation
            ?? document.DocumentElement?.GetAttributeNode("noNamespaceSchemaLocation", XsiNamespace)?.Value ?? "";
        if (location.Length == 0) return new SchemaValidationResult(null, false, "the object has no schema", []);

        var loaded = compiler.Load(location, document.BaseURI, fileNameFallback: true);
        if (loaded.Set is null) return new SchemaValidationResult(location, false, loaded.Reason, []);

        var findings = new List<SchemaFinding>();
        var settings = new XmlReaderSettings
        {
            ValidationType = ValidationType.Schema,
            Schemas = loaded.Set,
            DtdProcessing = DtdProcessing.Parse, // the internal subset declares the ICN entities; never fetched
            XmlResolver = null,
        };
        settings.ValidationFlags |= XmlSchemaValidationFlags.ReportValidationWarnings;
        settings.ValidationEventHandler += (_, e) =>
        {
            int line = e.Exception?.LineNumber ?? 0;
            // An ENTITY attribute naming a declared unparsed entity is what XSD requires (Part 2 §3.3.11).
            if (e.Message.StartsWith("Reference to an unparsed entity", StringComparison.Ordinal)) return;
            bool warning = e.Severity == XmlSeverityType.Warning
                || e.Message.Contains("could not be applied as the attribute namespace is not mapped to a prefix", StringComparison.Ordinal);
            findings.Add(new SchemaFinding(line, !warning, e.Message));
        };
        try
        {
            using var reader = XmlReader.Create(new StringReader(XmlUtils.ToXmlString(document)), settings);
            while (reader.Read()) { }
        }
        catch (Exception e) when (e is XmlException or XmlSchemaException or InvalidOperationException)
        {
            findings.Add(new SchemaFinding(e is XmlException x ? x.LineNumber : 0, true, e.Message));
        }
        return new SchemaValidationResult(location, true, null, findings);
    }
}
