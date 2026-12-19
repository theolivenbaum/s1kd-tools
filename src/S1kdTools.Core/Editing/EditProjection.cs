// SPDX-License-Identifier: MIT

using System.Globalization;
using System.Xml;

namespace S1kdTools.Editing;

/// <summary>Projection of an object into the editing model, through the profile's editing stylesheet.</summary>
public static class EditProjection
{
    /// <summary>Transform and read; the result is not decorated with insert options.</summary>
    public static EditDocument Project(XmlDocument doc, EditProfile? profile = null) => Parse(Transform(doc, profile));

    /// <summary>The raw output of the editing stylesheet.</summary>
    public static XmlDocument Transform(XmlDocument doc, EditProfile? profile = null)
    {
        ArgumentNullException.ThrowIfNull(doc);
        var sheet = (profile ?? EditProfile.Default).Stylesheet.Compiled;

        var text = new StringWriter(CultureInfo.InvariantCulture);
        var settings = new XmlWriterSettings
        {
            ConformanceLevel = ConformanceLevel.Auto,
            OmitXmlDeclaration = true,
            Indent = false,
        };
        using (var writer = XmlWriter.Create(text, settings))
            sheet.Transform(doc, null, writer);

        var output = XmlUtils.NewDocument();
        output.LoadXml(text.ToString());
        return output;
    }

    /// <summary>Reads the intermediate vocabulary into the model.</summary>
    public static EditDocument Parse(XmlDocument projected)
    {
        ArgumentNullException.ThrowIfNull(projected);
        var root = projected.DocumentElement
            ?? throw new InvalidOperationException("The editing stylesheet produced no output.");

        var sections = new List<EditSection>();
        foreach (var section in Children(root, "section"))
        {
            sections.Add(new EditSection
            {
                Key = Attr(section, "key"),
                Label = Attr(section, "label"),
                Blocks = BlocksOf(section),
            });
        }

        return new EditDocument
        {
            Root = Attr(root, "root"),
            Schema = Attr(root, "schema"),
            ObjectType = Attr(root, "objectType"),
            Code = Attr(root, "code"),
            Title = Attr(root, "title"),
            Sections = sections,
        };
    }

    private static IReadOnlyList<EditBlock> BlocksOf(XmlElement owner)
    {
        var container = First(owner, "blocks");
        if (container is null) return [];
        var list = new List<EditBlock>();
        foreach (var block in Children(container, "block")) list.Add(ReadBlock(block));
        return list;
    }

    private static EditBlock ReadBlock(XmlElement e)
    {
        var runs = new List<EditRun>();
        if (First(e, "runs") is { } runsElement)
        {
            foreach (var r in Children(runsElement, "run"))
            {
                runs.Add(new EditRun
                {
                    Text = Attr(r, "text"),
                    Style = Attr(r, "style"),
                    Atomic = Attr(r, "atomic") == "1",
                    Element = Attr(r, "element"),
                    RefKind = Attr(r, "refKind"),
                    Target = Attr(r, "target"),
                    Src = Int(Attr(r, "src")),
                });
            }
        }

        var attributes = new List<EditAttribute>();
        if (First(e, "attrs") is { } attrsElement)
        {
            foreach (var a in Children(attrsElement, "attr"))
            {
                string type = Attr(a, "type");
                attributes.Add(new EditAttribute
                {
                    Name = Attr(a, "name"),
                    Value = Attr(a, "value"),
                    Label = Attr(a, "label"),
                    Type = type.Length == 0 ? "text" : type,
                    Options = Options(Attr(a, "options")),
                });
            }
        }

        return new EditBlock
        {
            Path = Attr(e, "path"),
            Element = Attr(e, "element"),
            Kind = Attr(e, "kind"),
            Label = Attr(e, "label"),
            Heading = Attr(e, "heading"),
            Level = Int(Attr(e, "level")),
            Editable = Attr(e, "editable") switch
            {
                "text" => EditMode.Text,
                "attr" => EditMode.Attr,
                _ => EditMode.None,
            },
            Placeholder = Attr(e, "placeholder"),
            AttrName = Attr(e, "attrName"),
            Value = Attr(e, "value"),
            Options = Options(Attr(e, "options")),
            CanDelete = Attr(e, "canDelete") == "1",
            CanMove = Attr(e, "canMove") == "1",
            Runs = runs,
            Attributes = attributes,
            Blocks = BlocksOf(e),
        };
    }

    private static string Attr(XmlElement e, string name) => e.GetAttributeNode(name)?.Value ?? "";

    private static int Int(string s) =>
        int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : 0;

    private static IReadOnlyList<string> Options(string s)
    {
        if (s.Length == 0) return [];
        return s.Split(',').Select(o => o.Trim()).Where(o => o.Length > 0).ToArray();
    }

    private static IEnumerable<XmlElement> Children(XmlElement parent, string name)
    {
        for (var n = parent.FirstChild; n is not null; n = n.NextSibling)
            if (n is XmlElement e && e.Name == name && e.NamespaceURI.Length == 0) yield return e;
    }

    private static XmlElement? First(XmlElement parent, string name) => Children(parent, name).FirstOrDefault();
}

/// <summary>Insert options on a projected model.</summary>
public static class EditInsertOptions
{
    public static EditDocument Decorate(EditDocument document, EditProfile? profile = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        var templates = (profile ?? EditProfile.Default).Templates;

        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        var blocks = document.AllBlocks().ToList();
        foreach (var block in blocks)
        {
            string sibship = Sibship(block.Path);
            if (sibship.Length == 0) continue;
            counts[sibship] = counts.TryGetValue(sibship, out int n) ? n + 1 : 1;
        }

        foreach (var block in blocks)
        {
            if (block.Kind == "metaField") continue;

            string parent = ParentElement(block.Path);
            IReadOnlyList<InsertOption> siblings = [];
            if (parent.Length > 0)
            {
                var options = templates.SiblingOptions(parent);
                if (options.Count > 0)
                    siblings = options;
                else
                {
                    string sibship = Sibship(block.Path);
                    if (sibship.Length > 0 && counts.TryGetValue(sibship, out int n) && n >= 2)
                        siblings = [templates.Another(block.Element, block.Kind)];
                }
            }

            block.InsertSiblings = siblings;
            block.InsertChildren = block.Editable == EditMode.None ? templates.ChildOptions(block.Element) : [];
        }

        return document;
    }

    private static string Sibship(string path)
    {
        if (string.IsNullOrEmpty(path)) return "";
        int bracket = path.LastIndexOf('[');
        return bracket < 0 ? path : path[..bracket];
    }

    public static string ParentElement(string path)
    {
        if (string.IsNullOrEmpty(path)) return "";
        var steps = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (steps.Length < 2) return "";
        return StripPredicate(steps[^2]);
    }

    public static string LeafElement(string path)
    {
        if (string.IsNullOrEmpty(path)) return "";
        var steps = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (steps.Length == 0) return "";
        return StripPredicate(steps[^1]);
    }

    private static string StripPredicate(string step)
    {
        int bracket = step.IndexOf('[');
        return bracket < 0 ? step : step[..bracket];
    }
}
