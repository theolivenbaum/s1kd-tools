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

    /// <summary>Opens the object at <paramref name="path"/> of the profile's file system (<see cref="EditProfile.Options"/>).</summary>
    public static EditSession Open(string path, EditProfile? profile = null)
    {
        var p = profile ?? EditProfile.Default;
        return new(XmlUtils.ReadDoc(p.Options.GetFileSystem(), path), p);
    }

    public static EditSession Parse(string xml, EditProfile? profile = null) => new(XmlUtils.ReadMem(xml), profile);

    public EditProfile Profile { get; }

    public XmlDocument Document { get; private set; }

    public int UndoDepth => _undo.Count;
    public int RedoDepth => _redo.Count;
    public string? UndoLabel => _undo.Count == 0 ? null : _undo.Last!.Value.Label;
    public string? RedoLabel => _redo.Count == 0 ? null : _redo.Peek().Label;

    public EditDocument Model => _model ??= EditInsertOptions.Decorate(EditProjection.Project(Document, Profile), Document, Profile);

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
