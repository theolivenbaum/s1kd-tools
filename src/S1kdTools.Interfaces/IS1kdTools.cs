// SPDX-License-Identifier: MIT

using System.Xml;
using System.Xml.Xsl;
using S1kdTools.Editing;

namespace S1kdTools;

/// <summary>
/// The S1kdTools features an application uses, implemented by S1kdTools.Core. Get one with
/// <see cref="S1kdToolsRuntime.TryCreate(S1kdToolsOptions?)"/>: an application compiles against this package alone.
/// </summary>
public interface IS1kdTools
{
    /// <summary>The version of the implementation (S1kdTools.Core), as its assembly states it.</summary>
    string Version { get; }

    /// <summary>The options this instance works with (as given to <see cref="IS1kdToolsProvider.Create"/>; never null).</summary>
    S1kdToolsOptions Options { get; }

    /// <summary>The WYSIWYG editing model: projection, commands, merging.</summary>
    IS1kdEditing Editing { get; }

    /// <summary>Business rules (BREX) checking.</summary>
    IS1kdBrex Brex { get; }

    /// <summary>Presentation: XSLT to XSL-FO, and XSL-FO laid out.</summary>
    IS1kdRendering Rendering { get; }
}

/// <summary>
/// Which S1000D dialect an editor speaks: an editing stylesheet, and what new elements are made of. Opaque; made by
/// <see cref="IS1kdEditing.CreateProfile"/> or taken from <see cref="IS1kdEditing.DefaultProfile"/>.
/// </summary>
public interface IS1kdEditProfile
{
    /// <summary>The editing stylesheet's name.</summary>
    string Name { get; }
}

/// <summary>A CSDB object projected into the addressed tree of editable blocks a front end draws.</summary>
public interface IS1kdEditView
{
    /// <summary>The projected model. Serialize it with <see cref="EditJson.Options"/> for the S1kdTools.Editor components.</summary>
    EditDocument Model { get; }

    /// <summary>The XML as the editor serializes it.</summary>
    string Xml { get; }
}

/// <summary>Editing a CSDB object by blocks, and carrying edits made against old revisions over to the current one.</summary>
/// <remarks>
/// The model, the commands and the palette are the types in <see cref="S1kdTools.Editing"/>, which this package carries;
/// a host that relays them to the S1kdTools.Editor components serializes them with <see cref="EditJson.Options"/>.
/// </remarks>
public interface IS1kdEditing
{
    /// <summary>The built-in profile.</summary>
    IS1kdEditProfile DefaultProfile { get; }

    /// <summary>A profile whose editing stylesheet is <paramref name="stylesheet"/>; its <c>xsl:import</c>s resolve through <paramref name="imports"/>, then the built-in stylesheets.</summary>
    IS1kdEditProfile CreateProfile(Stream stylesheet, string name, IResourceResolver? imports = null);

    /// <summary>Projects <paramref name="xml"/>.</summary>
    /// <exception cref="XmlException">The text is not well-formed.</exception>
    IS1kdEditView Project(string xml, IS1kdEditProfile? profile = null);

    /// <summary><paramref name="xml"/> serialized as every edit serializes it, so a first edit does not rewrite the whole text.</summary>
    /// <exception cref="XmlException">The text is not well-formed.</exception>
    string Normalize(string xml);

    /// <summary>Applies <paramref name="commands"/> to <paramref name="xml"/>; answers the edited text.</summary>
    /// <exception cref="EditCommandException">A command does not apply, or the text is not well-formed.</exception>
    string Apply(string xml, IReadOnlyList<EditCommand> commands, IS1kdEditProfile? profile = null);

    /// <summary>What <paramref name="commands"/> do, as an undo label ("Insert paragraph").</summary>
    string Describe(IReadOnlyList<EditCommand> commands);

    /// <summary>The components <paramref name="xml"/> can take, each projected as the block it becomes.</summary>
    /// <exception cref="XmlException">The text is not well-formed.</exception>
    IReadOnlyList<PaletteEntry> Palette(string xml, IS1kdEditProfile? profile = null);

    /// <summary>The revision stamp of a text: what a projection is drawn from and an edit names.</summary>
    string Revision(string text);

    /// <summary>Carries the change from <paramref name="baseText"/> to <paramref name="editedText"/> over to <paramref name="currentText"/>.</summary>
    /// <exception cref="Editing.EditConflictException">The change overlaps a change made meanwhile.</exception>
    string Merge(string baseText, string editedText, string currentText);
}

/// <summary>Checking an object against business rules exchange (BREX) data modules.</summary>
public interface IS1kdBrex
{
    /// <summary>The code of the default BREX for the object's issue.</summary>
    string DefaultBrexCode(XmlDocument document);

    /// <summary>Checks <paramref name="document"/> against its default BREX; answers the s1kd-brexcheck XML report.</summary>
    XmlDocument CheckDefault(XmlDocument document, bool checkValues = true, bool checkNotations = true);
}

/// <summary>The formats a laid-out object can be written in.</summary>
public enum S1kdRenderFormat
{
    /// <summary>PDF.</summary>
    Pdf,

    /// <summary>Plain UTF-8 text.</summary>
    Text,

    /// <summary>GitHub-flavoured Markdown.</summary>
    Markdown,

    /// <summary>A semantic HTML5 document.</summary>
    Html,
}

/// <summary>Presentation: a stylesheet turns an object into XSL-FO, and the FO is laid out.</summary>
public interface IS1kdRendering
{
    /// <summary>
    /// Compiles the presentation stylesheet called <paramref name="name"/> from <paramref name="stylesheets"/>, whose
    /// <c>xsl:import</c> and <c>xsl:include</c> hrefs resolve through the same resolver, by name, and never from the file system.
    /// </summary>
    /// <exception cref="FileNotFoundException"><paramref name="stylesheets"/> has no stylesheet of that name.</exception>
    XslCompiledTransform CompileStylesheet(string name, IResourceResolver stylesheets);

    /// <summary>Lays out the XSL-FO read from <paramref name="fo"/> and writes it to <paramref name="output"/>.</summary>
    /// <param name="fo">The XSL-FO document.</param>
    /// <param name="output">Where the laid-out document is written.</param>
    /// <param name="format">The format to write.</param>
    /// <param name="resources">Where an image the FO names turns into bytes, when it is not a file; null: files only.</param>
    void Render(Stream fo, Stream output, S1kdRenderFormat format, IResourceResolver? resources = null);
}
