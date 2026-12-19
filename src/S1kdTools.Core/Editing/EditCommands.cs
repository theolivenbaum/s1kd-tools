// SPDX-License-Identifier: MIT

using System.Xml;
using System.Xml.XPath;

namespace S1kdTools.Editing;

/// <summary>Applying edit commands to XML, addressed by a block's path.</summary>
public static class EditCommands
{
    public static void Apply(XmlDocument doc, EditCommand command, EditProfile? profile = null) =>
        Apply(doc, command, profile, reproduceB1: false);

    /// <summary>
    /// For differential testing only: <paramref name="reproduceB1"/> makes setText strip attributes
    /// as the reference implementation did (spec bug B1), so the rest of its behaviour can be compared.
    /// </summary>
    internal static void Apply(XmlDocument doc, EditCommand command, EditProfile? profile, bool reproduceB1)
    {
        ArgumentNullException.ThrowIfNull(doc);
        ArgumentNullException.ThrowIfNull(command);

        switch (command.Op)
        {
            case EditOps.SetText:
                SetText(Resolve(doc, command.Path), command.Runs ?? [], reproduceB1);
                break;
            case EditOps.SetAttr:
                SetAttr(Resolve(doc, command.Path), command.Name, command.Value);
                break;
            case EditOps.Insert:
                Insert(doc, Resolve(doc, command.Path), command, profile ?? EditProfile.Default);
                break;
            case EditOps.Delete:
                Delete(Resolve(doc, command.Path));
                break;
            case EditOps.Move:
                Move(Resolve(doc, command.Path), command.Direction);
                break;
            default:
                throw new EditCommandException($"Unknown edit operation '{command.Op}'.");
        }
    }

    /// <summary>Applies in order, in place, stopping at the first failure (not atomic by itself).</summary>
    public static void ApplyAll(XmlDocument doc, IEnumerable<EditCommand> commands, EditProfile? profile = null)
    {
        ArgumentNullException.ThrowIfNull(commands);
        foreach (var command in commands) Apply(doc, command, profile);
    }

    public static XmlElement Resolve(XmlDocument doc, string path)
    {
        ArgumentNullException.ThrowIfNull(doc);
        if (string.IsNullOrWhiteSpace(path)) throw new EditCommandException("The command carries no path.");

        XmlNode? node;
        try
        {
            node = doc.SelectSingleNode(path);
        }
        catch (XPathException)
        {
            throw new EditCommandException($"'{path}' is not a usable path.");
        }
        catch (ArgumentException)
        {
            throw new EditCommandException($"'{path}' is not a usable path.");
        }

        return node as XmlElement
            ?? throw new EditCommandException($"Nothing is at '{path}'. The document has changed since it was projected.");
    }

    // ----- setText -----

    private static void SetText(XmlElement target, IReadOnlyList<EditRun> runs, bool reproduceB1)
    {
        var doc = target.OwnerDocument;
        var originals = target.ChildNodes.OfType<XmlElement>().ToList();
        var claimed = new HashSet<int>();

        while (target.FirstChild is not null) target.RemoveChild(target.FirstChild);
        if (reproduceB1) target.RemoveAllAttributes();
        // Spec bug B1 is fixed here: the element keeps its attributes, and so does each styled
        // element that is reused below (the reference implementation removed them all).

        foreach (var run in runs)
        {
            if (run is null) continue;
            XmlElement? original = run.Src >= 1 && run.Src <= originals.Count ? originals[run.Src - 1] : null;

            if (run.Atomic)
            {
                if (original is null) continue;
                target.AppendChild(claimed.Add(run.Src) ? original : original.CloneNode(true));
                continue;
            }

            string? wanted = run.Style switch
            {
                "bold" or "italic" or "underline" => "emphasis",
                "subscript" => "subScript",
                "superscript" => "superScript",
                "code" => "verbatimText",
                _ => null,
            };
            string text = run.Text ?? "";

            if (wanted is null)
            {
                if (text.Length > 0) target.AppendChild(doc.CreateTextNode(text));
                continue;
            }

            XmlElement styled;
            if (original is not null && original.Name == wanted && !claimed.Contains(run.Src))
            {
                claimed.Add(run.Src);
                styled = original;
                while (styled.FirstChild is not null) styled.RemoveChild(styled.FirstChild);
                if (reproduceB1) styled.RemoveAllAttributes();
            }
            else
            {
                styled = doc.CreateElement(wanted);
            }

            if (text.Length > 0) styled.AppendChild(doc.CreateTextNode(text));
            if (wanted == "emphasis")
            {
                switch (run.Style)
                {
                    case "italic": styled.SetAttribute("emphasisType", "em02"); break;
                    case "underline": styled.SetAttribute("emphasisType", "em03"); break;
                    default: styled.RemoveAttribute("emphasisType"); break;
                }
            }
            target.AppendChild(styled);
        }
    }

    // ----- setAttr -----

    private static void SetAttr(XmlElement target, string? name, string? value)
    {
        if (string.IsNullOrEmpty(name)) throw new EditCommandException("An attribute edit carries no attribute name.");
        if (string.IsNullOrEmpty(value))
        {
            target.RemoveAttribute(name);
            return;
        }
        // Spec bug B5 fixed: the DOM accepts an attribute name that cannot be written (the failure
        // used to surface later as an unwrapped ArgumentException), so the name is checked here.
        CheckName(name);
        try
        {
            target.SetAttribute(name, value);
        }
        catch (ArgumentException e)
        {
            throw new EditCommandException(e.Message);
        }
    }

    private static void CheckName(string name)
    {
        foreach (string part in name.Split(':'))
        {
            for (int i = 0; i < part.Length; i++)
            {
                char c = part[i];
                if (char.IsSurrogate(c)) continue;
                bool ok = i == 0 ? XmlConvert.IsStartNCNameChar(c) : XmlConvert.IsNCNameChar(c);
                if (!ok)
                    throw new EditCommandException(
                        $"Invalid name character in '{name}'. The '{c}' character, hexadecimal value 0x{(int)c:X2}, cannot be included in a name.");
            }
            if (part.Length == 0)
                throw new EditCommandException($"'{name}' is not a valid attribute name.");
        }
    }

    // ----- insert -----

    private static void Insert(XmlDocument doc, XmlElement anchor, EditCommand command, EditProfile profile)
    {
        var templates = profile.Templates;
        XmlElement created;
        try
        {
            created = templates.Create(doc, command.Element, command.Text ?? "", templates.Schema(doc, profile.Schemas));
        }
        catch (XmlException e)
        {
            // B5: an invalid element name.
            throw new EditCommandException(e.Message);
        }

        switch (command.Position)
        {
            case EditPositions.FirstChild:
                anchor.PrependChild(created);
                EditTemplateCatalogue.DeclarePlaceholders(doc, created);
                return;
            case EditPositions.LastChild:
                anchor.AppendChild(created);
                EditTemplateCatalogue.DeclarePlaceholders(doc, created);
                return;
        }

        var parent = anchor.ParentNode
            ?? throw new EditCommandException("The root element cannot be inserted beside, moved or removed.");
        try
        {
            if (command.Position == EditPositions.Before) parent.InsertBefore(created, anchor);
            else parent.InsertAfter(created, anchor);
        }
        catch (InvalidOperationException e)
        {
            // B5: beside the document element.
            throw new EditCommandException(e.Message);
        }
        EditTemplateCatalogue.DeclarePlaceholders(doc, created);
    }

    // ----- delete -----

    private static void Delete(XmlElement target)
    {
        var parent = target.ParentNode
            ?? throw new EditCommandException("The root element cannot be inserted beside, moved or removed.");
        parent.RemoveChild(target);
    }

    // ----- move -----

    private static void Move(XmlElement target, string? direction)
    {
        bool up = direction == "up";
        var parent = target.ParentNode
            ?? throw new EditCommandException("The root element cannot be inserted beside, moved or removed.");

        XmlNode? other = up ? target.PreviousSibling : target.NextSibling;
        while (other is not null && other is not XmlElement)
            other = up ? other.PreviousSibling : other.NextSibling;

        if (other is null)
            throw new EditCommandException(up ? "There is nothing to move above." : "There is nothing to move below.");

        parent.RemoveChild(target);
        if (up) parent.InsertBefore(target, other);
        else parent.InsertAfter(target, other);
    }
}
