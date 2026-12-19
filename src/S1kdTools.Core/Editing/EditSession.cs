// SPDX-License-Identifier: MIT

using System.Security.Cryptography;
using System.Text;
using System.Xml;
using System.Xml.Xsl;

namespace S1kdTools.Editing;

/// <summary>One open document: apply, undo, redo, serialize. Not thread-safe.</summary>
public sealed class EditSession
{
    private const int MaxHistory = 100;

    private readonly LinkedList<(XmlDocument Doc, string Label)> _undo = new();
    private readonly Stack<(XmlDocument Doc, string Label)> _redo = new();
    private EditDocument? _model;

    public EditSession(XmlDocument doc, EditProfile? profile = null)
    {
        Document = doc ?? throw new ArgumentNullException(nameof(doc));
        Profile = profile ?? EditProfile.Default;
    }

    public static EditSession Open(string path, EditProfile? profile = null) => new(XmlUtils.ReadDoc(path), profile);

    public static EditSession Parse(string xml, EditProfile? profile = null) => new(XmlUtils.ReadMem(xml), profile);

    public EditProfile Profile { get; }

    public XmlDocument Document { get; private set; }

    public int UndoDepth => _undo.Count;
    public int RedoDepth => _redo.Count;
    public string? UndoLabel => _undo.Count == 0 ? null : _undo.Last!.Value.Label;
    public string? RedoLabel => _redo.Count == 0 ? null : _redo.Peek().Label;

    public EditDocument Model => _model ??= EditInsertOptions.Decorate(EditProjection.Project(Document, Profile), Profile);

    public string Xml => XmlUtils.ToXmlString(Document);

    public EditDocument Apply(IReadOnlyList<EditCommand> commands)
    {
        ArgumentNullException.ThrowIfNull(commands);
        if (commands.Count == 0) return Model;

        var clone = (XmlDocument)Document.CloneNode(true);
        clone.PreserveWhitespace = true;
        EditCommands.ApplyAll(clone, commands, Profile);
        Commit(clone, Label(commands));
        return Model;
    }

    public EditDocument Apply(EditCommand command) => Apply([command]);

    public EditDocument SetXml(string xml, string label = "Edit source")
    {
        XmlDocument doc;
        try
        {
            doc = XmlUtils.ReadMem(xml);
        }
        catch (XmlException e)
        {
            throw new EditCommandException(e.Message);
        }
        Commit(doc, label);
        return Model;
    }

    private void Commit(XmlDocument doc, string label)
    {
        _undo.AddLast((Document, label));
        if (_undo.Count > MaxHistory) _undo.RemoveFirst();
        _redo.Clear();
        Document = doc;
        _model = null;
    }

    public bool Undo()
    {
        if (_undo.Count == 0) return false;
        var (doc, label) = _undo.Last!.Value;
        _undo.RemoveLast();
        _redo.Push((Document, label));
        Document = doc;
        _model = null;
        return true;
    }

    public bool Redo()
    {
        if (_redo.Count == 0) return false;
        var (doc, label) = _redo.Pop();
        _undo.AddLast((Document, label));
        Document = doc;
        _model = null;
        return true;
    }

    public static string Label(IReadOnlyList<EditCommand> commands) =>
        commands.Count == 1 ? commands[0].Describe() : $"{commands.Count} edits";
}

/// <summary>The revision stamp of a text.</summary>
public static class EditRevision
{
    public static string Of(string? xml)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(xml ?? ""));
        return Convert.ToHexStringLower(hash.AsSpan(0, 8));
    }
}

/// <summary>Projection of an object into the editing model. (Later wave.)</summary>
public static class EditProjection
{
    public static EditDocument Project(XmlDocument doc, EditProfile? profile = null) => Parse(Transform(doc, profile));

    public static XmlDocument Transform(XmlDocument doc, EditProfile? profile = null)
    {
        var sheet = (profile ?? EditProfile.Default).Stylesheet.Compiled;
        var output = XmlUtils.NewDocument();
        using (var writer = output.CreateNavigator()!.AppendChild())
            sheet.Transform(doc, null, writer);
        return output;
    }

    public static EditDocument Parse(XmlDocument projected) =>
        throw new NotImplementedException("Reading a projection is not implemented yet (later wave).");
}

/// <summary>Insert options on a projected model. (Later wave.)</summary>
public static class EditInsertOptions
{
    public static EditDocument Decorate(EditDocument document, EditProfile? profile = null) =>
        throw new NotImplementedException("Insert options are not implemented yet (later wave).");

    public static string ParentElement(string path)
    {
        int slash = path.LastIndexOf('/');
        if (slash <= 0) return "";
        return LeafElement(path[..slash]);
    }

    public static string LeafElement(string path)
    {
        int slash = path.LastIndexOf('/');
        string leaf = slash < 0 ? path : path[(slash + 1)..];
        int bracket = leaf.IndexOf('[');
        return bracket < 0 ? leaf : leaf[..bracket];
    }
}

/// <summary>Applying edit commands to XML. (Later wave.)</summary>
public static class EditCommands
{
    public static void Apply(XmlDocument doc, EditCommand command, EditProfile? profile = null) =>
        throw new NotImplementedException("Edit commands are not implemented yet (later wave).");

    public static void ApplyAll(XmlDocument doc, IEnumerable<EditCommand> commands, EditProfile? profile = null)
    {
        foreach (var command in commands) Apply(doc, command, profile);
    }

    public static XmlElement Resolve(XmlDocument doc, string path) =>
        throw new NotImplementedException("Resolving block paths is not implemented yet (later wave).");
}

/// <summary>The component catalogue. (Later wave.)</summary>
public static class EditPalette
{
    public static IReadOnlyList<PaletteEntry> Build(EditProfile? profile = null) =>
        throw new NotImplementedException("The palette is not implemented yet (later wave).");

    public static IReadOnlyList<PaletteEntry> Build(EditDocument document, EditProfile? profile = null) =>
        throw new NotImplementedException("The palette is not implemented yet (later wave).");

    public static IReadOnlyList<PaletteEntry> Offered(IEnumerable<PaletteEntry> catalogue, EditDocument document) =>
        throw new NotImplementedException("The palette is not implemented yet (later wave).");
}

/// <summary>Carrying edits over to a newer revision. (Later wave.)</summary>
public static class EditRebase
{
    public static string Apply(string baseXml, IReadOnlyList<EditCommand> commands, string currentXml, EditProfile? profile = null) =>
        throw new NotImplementedException("Rebasing is not implemented yet (later wave).");

    public static string Merge(string baseXml, string editedXml, string currentXml) =>
        throw new NotImplementedException("Merging is not implemented yet (later wave).");
}

/// <summary>Three-way text merging. (Later wave.)</summary>
public static class TextMerge
{
    public readonly record struct Hunk(int Start, int Length, string Text)
    {
        public int End => Start + Length;
    }

    public static bool TryMerge(string baseText, string ours, string theirs, out string? merged) =>
        throw new NotImplementedException("Text merging is not implemented yet (later wave).");

    public static List<Hunk> Diff(string a, string b) =>
        throw new NotImplementedException("Text diffing is not implemented yet (later wave).");
}
