// SPDX-License-Identifier: MIT

using System.Globalization;
using System.Xml;

namespace S1kdTools.Editing;

/// <summary>The component catalogue: one projected preview block per insertable element.</summary>
public static class EditPalette
{
    private const string SlotName = "s1kdPaletteSlot";

    private const string Ident =
        "<identAndStatusSection><dmAddress><dmAddressItems><dmTitle>" +
        "<techName>Component</techName><infoName>Preview</infoName>" +
        "</dmTitle></dmAddressItems></dmAddress></identAndStatusSection>";

    /// <summary>The whole catalogue, every entry projected through the profile. Not cached.</summary>
    public static IReadOnlyList<PaletteEntry> Build(EditProfile? profile = null)
    {
        var p = profile ?? EditProfile.Default;
        var templates = p.Templates;
        var considered = new HashSet<string>(StringComparer.Ordinal);
        var entries = new List<PaletteEntry>();

        foreach (var context in templates.PaletteContexts)
        {
            foreach (var option in templates.SiblingOptions(context.Parent))
            {
                if (!considered.Add(option.Element)) continue;
                var preview = Preview(p, context, option);
                if (preview is null) continue;
                entries.Add(new PaletteEntry(option.Element, option.Label, option.Kind,
                    templates.Summary(option.Element), context.Parent, preview));
            }
        }

        return entries;
    }

    /// <summary>The catalogue narrowed to what <paramref name="document"/> can accept.</summary>
    public static IReadOnlyList<PaletteEntry> Build(EditDocument document, EditProfile? profile = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        return Offered(Build(profile), document);
    }

    /// <summary>The entries of <paramref name="catalogue"/> some block of <paramref name="document"/> offers.</summary>
    public static IReadOnlyList<PaletteEntry> Offered(IEnumerable<PaletteEntry> catalogue, EditDocument document)
    {
        ArgumentNullException.ThrowIfNull(catalogue);
        ArgumentNullException.ThrowIfNull(document);

        var accepted = new HashSet<string>(StringComparer.Ordinal);
        foreach (var block in document.AllBlocks())
        {
            foreach (var o in block.InsertSiblings) accepted.Add(o.Element);
            foreach (var o in block.InsertChildren) accepted.Add(o.Element);
        }

        return catalogue.Where(e => accepted.Contains(e.Element)).ToList();
    }

    private static EditBlock? Preview(EditProfile profile, EditTemplateCatalogue.PaletteContext context, InsertOption option)
    {
        string scaffold = string.Format(CultureInfo.InvariantCulture, context.Scaffold ?? "", "<" + SlotName + "/>");
        var doc = XmlUtils.ReadMem("<dmodule>" + Ident + scaffold + "</dmodule>");

        var slot = doc.GetElementsByTagName(SlotName).OfType<XmlElement>().FirstOrDefault()
            ?? throw new InvalidOperationException($"The scaffold for '{option.Element}' has no slot.");

        var created = profile.Templates.Create(doc, option.Element, "");
        slot.ParentNode!.ReplaceChild(created, slot);

        var model = EditInsertOptions.Decorate(EditProjection.Project(doc, profile), doc, profile);
        return model.Find(XmlUtils.XPathOf(created));
    }
}
