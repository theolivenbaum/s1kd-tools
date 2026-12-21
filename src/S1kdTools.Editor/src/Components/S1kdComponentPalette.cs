using System;
using System.Threading.Tasks;
using Tesserae;
using Transpose;
using Transpose.Core;
using static Tesserae.UI;
using static Transpose.Core.dom;

namespace S1kdTools.Editor
{
    /// <summary>
    /// The things an author can add to a data module, as a Tesserae <see cref="Toolbox"/>
    /// to drag or click them into it: open, a row per component with its icon, name and
    /// what it is for, grouped and searchable; closed, a rail of icons beside the page.
    ///
    /// <b>Nothing in this list is written here.</b> The server derives it from the
    /// same template table the gutter's insert menu uses, and hands back a real
    /// projected block for each entry — so every preview is drawn by
    /// <see cref="BlockRenderer"/>, the surface's own renderer, from blocks the
    /// editing stylesheet produced. A preview therefore shows what dropping it will
    /// actually make: change the stylesheet and the preview changes with it, and an
    /// element added to the templates appears here without being named twice. Only
    /// the grouping is decided here, by the kind of block the server says an entry
    /// makes; the order inside a group is the server's.
    ///
    /// <b>Dragging is not the only way in.</b> A component is also a button: clicking
    /// it, or Enter on it, inserts after whichever block the author was last in. That
    /// is not a convenience — a palette that can only be used by dragging cannot be
    /// used with a keyboard at all.
    ///
    /// The <i>preview</i> is a tooltip rather than part of the row, because a rail
    /// wide enough to show a table and a parts row at their real shape is a rail too
    /// wide to keep open beside a page.
    /// </summary>
    public sealed class S1kdComponentPalette : IComponent
    {
        private readonly EditorClient _client;
        private readonly S1kdEditorSurface _surface;
        private readonly Toolbox _toolbox;
        private readonly TextBlock _status;

        /// <summary>The document the components on show were built for, or null for none.</summary>
        private string _loadedFor;

        private bool _loading;

        /// <summary>Build a palette that drops into <paramref name="surface"/>.</summary>
        public S1kdComponentPalette(EditorClient client, S1kdEditorSurface surface)
        {
            _client = client;
            _surface = surface;

            _status = TextBlock("Loading…").Tiny().Secondary();

            // Height from the host; the width is the toolbox's, open or closed, so a
            // host gives it room rather than a width (--tss-toolbox-width to change it).
            _toolbox = UI.Toolbox()
                .Title("Components")
                .Searchable("Find a component…")
                .EmptyMessage("")
                .Footer(_status)
                .Class("s1kd-palette");

            // What may be added depends on the object that is open, so the rail is
            // rebuilt when a different one is. Every other state change - a typed
            // word, an undo - leaves the answer the same and is ignored, because
            // rebuilding costs a request and a projection per entry.
            _client.StateChanged += _ => LoadAsync().FireAndForget();
        }

        /// <summary>The toolbox the components are in: open or close it, or follow it with <c>OnToggle</c>.</summary>
        public Toolbox Toolbox => _toolbox;

        /// <inheritdoc/>
        public HTMLElement Render() => _toolbox.Render();

        /// <summary>
        /// Fetch what the open document can take and build the toolbox.
        ///
        /// Once per document rather than once per page: a rail is only useful if
        /// every component on it can actually land somewhere in the object being
        /// edited. Called again whenever a different one is opened.
        /// </summary>
        public async Task LoadAsync()
        {
            string wanted = _client.DocumentId;
            if (_loading || wanted == _loadedFor)
            {
                return;
            }

            _loading = true;
            try
            {
                IPaletteEntry[] entries = await _client.PaletteAsync();

                _toolbox.Clear();
                _loadedFor = wanted;

                if (entries is null || entries.Length == 0)
                {
                    // Not an error and not a blank rail: an object whose every part
                    // is fixed by its schema is a real thing to be editing, and
                    // saying so is the difference between "nothing fits here" and
                    // "this is broken".
                    _status.Text = wanted is null
                        ? "Open a data module to see what can be added to it."
                        : "Nothing in the catalogue can be added to this object.";
                    return;
                }

                var groups = new System.Collections.Generic.Dictionary<string, ToolboxGroup>();

                for (var i = 0; i < entries.Length; i++)
                {
                    string title = GroupFor(entries[i].kind);

                    if (!groups.TryGetValue(title, out var group))
                    {
                        group = ToolboxGroup(title);
                        groups[title] = group;
                    }

                    group.Add(Item(entries[i]));
                }

                foreach (string title in GroupOrder)
                {
                    if (groups.TryGetValue(title, out var group)) _toolbox.Add(group);
                }

                _status.Text = "Drag a component into the page, or click to add it where you were.";
            }
            finally
            {
                _loading = false;
            }
        }

        private ToolboxItem Item(IPaletteEntry entry)
        {
            return ToolboxItem(IconFor(entry.kind), entry.label, entry.summary)
                .SetKey(entry.element)
                .SetKeywords(entry.element)
                // The preview is the projection, drawn by the surface's own renderer,
                // wrapped in the page's own class so it inherits the page's type and
                // spacing rather than the tooltip's.
                .Preview(() => Raw(Div(Att("s1kd-page s1kd-palette-preview"),
                    BlockRenderer.Draw(entry.preview, BlockRenderer.Mode.Preview))))
                // Firefox will not start a drag at all unless something is set, and
                // the payload is also what makes the drop meaningful to anything
                // outside this page.
                .DragData(entry.element)
                .OnDragStart((_, __) => PaletteDrag.Begin(entry.element, entry.label))
                .OnDragEnd((_, __) => PaletteDrag.End())
                .OnClick(_ => AddAsync(entry).FireAndForget());
        }

        /// <summary>
        /// Add a component without dragging it: after the block the author was last
        /// in, which is the one they were looking at when they reached for the rail.
        /// </summary>
        private async Task AddAsync(IPaletteEntry entry)
        {
            if (!await _surface.InsertFromPaletteAsync(entry.element))
            {
                Toast().Warning(
                    entry.label + " cannot go there",
                    "Put the caret in the part of the data module it belongs in, then try again.");
            }
        }

        private const string GroupText = "Text";
        private const string GroupNotices = "Notices";
        private const string GroupProcedure = "Procedure";
        private const string GroupFiguresAndTables = "Figures & tables";
        private const string GroupOther = "Other";

        private static readonly string[] GroupOrder = { GroupText, GroupNotices, GroupProcedure, GroupFiguresAndTables, GroupOther };

        /// <summary>The group an entry is listed in, by the kind of block it makes.</summary>
        private static string GroupFor(string kind)
        {
            switch (kind)
            {
                case BlockKinds.Para:
                case BlockKinds.Title:
                case BlockKinds.Section:
                case BlockKinds.List:
                case BlockKinds.ListItem:
                    return GroupText;
                case BlockKinds.Warning:
                case BlockKinds.Caution:
                case BlockKinds.Note:
                case BlockKinds.Attention:
                    return GroupNotices;
                case BlockKinds.Step:
                case BlockKinds.Requirement:
                    return GroupProcedure;
                case BlockKinds.Figure:
                case BlockKinds.Graphic:
                case BlockKinds.Table:
                case BlockKinds.Row:
                    return GroupFiguresAndTables;
                default:
                    return GroupOther;
            }
        }

        /// <summary>
        /// A glyph per block kind. The rail is read by shape as much as by label —
        /// an author who has used it twice reaches for the triangle, not for the
        /// word "Warning".
        /// </summary>
        private static UIcons IconFor(string kind)
        {
            switch (kind)
            {
                case BlockKinds.Para: return UIcons.Paragraph;
                case BlockKinds.Step: return UIcons.ListCheck;
                case BlockKinds.Warning: return UIcons.TriangleWarning;
                case BlockKinds.Caution: return UIcons.TriangleWarning;
                case BlockKinds.Note: return UIcons.Info;
                case BlockKinds.Attention: return UIcons.Bulb;
                case BlockKinds.Title: return UIcons.Heading;
                case BlockKinds.Section: return UIcons.Heading;
                case BlockKinds.Figure: return UIcons.Picture;
                case BlockKinds.Graphic: return UIcons.Picture;
                case BlockKinds.Table: return UIcons.Table;
                case BlockKinds.Row: return UIcons.Grid;
                case BlockKinds.List: return UIcons.List;
                case BlockKinds.ListItem: return UIcons.CircleSmall;
                case BlockKinds.Requirement: return UIcons.Tools;
                default: return UIcons.Box;
            }
        }
    }
}
