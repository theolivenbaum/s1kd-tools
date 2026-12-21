# Core: rendering (`FoRenderer`, `RenderFormat`)

Status: complete for the behaviour of the original as of this writing.
Consumers: the `render` tool (`specs/tools/render.md`), `S1kdTools.Editor.Server`'s
`EditorPresentation` (MIT, visible to you), and the glue's `IS1kdRendering`
(`specs/core/glue.md`). Resource resolvers (`ResourceResolvers`,
`ResourceXmlResolver`) are specified in `specs/core/foundation.md` §6 and are not
repeated here.

## 1. Purpose

S1000D tools traditionally hand XSL-FO to an external processor (Apache FOP, a Java
process). The .NET port lays FO out in-process with the NuGet package **FOP.Sharp**
(a C# port of Apache FOP). Core's rendering surface is a thin, stream-based wrapper
over it plus one algorithm of its own: merging several FO documents into one
(`MergeFo`).

**Use the same package and version: `FOP.Sharp` 26.12.9693.** Every byte of text,
Markdown and HTML output, every PDF layout decision, and the error messages that the
`render` tool prints (`Document does not contain an fo:root element.`) come from
FOP.Sharp; with the same version your output is the original's. Version 26.8.4328 or
later is required for the resource-resolver hook (§4.3); before it FOP.Sharp could only
open an `external-graphic` by file path.

## 2. Public API (signatures only)

Namespace `S1kdTools`, assembly `S1kdTools.Core`.

```
public enum RenderFormat { Pdf, Text, Markdown, Html }      // values 0, 1, 2, 3

public static class FoRenderer
    public static XmlDocument  MergeFo(IReadOnlyList<XmlDocument> foDocs)
    public static MemoryStream SerializeFo(XmlDocument fo)
    public static void   Render(Stream foInput, Stream output, RenderFormat format,
                                IReadOnlyList<string>? fontDirs = null, bool native = false,
                                IResourceResolver? resources = null)
    public static byte[] Render(string foXml, RenderFormat format,
                                IReadOnlyList<string>? fontDirs = null, bool native = false,
                                IResourceResolver? resources = null)
```

`RenderFormat` must have exactly these member names and numeric values: the glue
converts `S1kdRenderFormat` (MIT, same names, same order) to it by numeric cast, and the
original's tests assert that the two enums' names line up. `Editor.Server` calls
`FoRenderer.Render(input, output, RenderFormat.Pdf, resources: …)`.

## 3. `MergeFo(foDocs)` — several FO documents as one

Used by `render` when several inputs go to one output file, so that they lay out as one
document (one PDF with the objects back to back).

* `foDocs` null → `ArgumentNullException`; empty → `ArgumentException("No FO documents to merge.", "foDocs")`.
* One document → that same instance, unchanged.
* Otherwise the **first document is the base and is mutated in place and returned**.
  Its document element missing → `XmlException("XSL-FO document has no root element.")`.

Element lookups below are "the first child element of X in the XSL-FO namespace
`http://www.w3.org/1999/XSL/Format` with local name N" (prefix irrelevant).

1. *Masters.* Let M = the base root's `layout-master-set`. *Seen* = the `master-name`
   values of M's child elements that have a non-empty one.
2. *Bookmarks.* Let B = the base root's `bookmark-tree` (may be absent).
3. For each further document, in order (a document with no document element is
   skipped):
   * If both M and that document's `layout-master-set` exist: import each of the
     latter's **child nodes** (deep) and append it to M, except an element whose
     `master-name` (the empty string when absent) is already in *Seen* — such an
     element is skipped on the assumption that a same-named master is identical; an
     appended element's name is added to *Seen*. Non-element child nodes (whitespace,
     comments) are always imported. If the base has no `layout-master-set`, the other
     masters are dropped.
   * If that document has a `bookmark-tree`: if B is absent, import the whole tree and
     insert it as the following sibling of M (when M is absent too: as the base root's
     first child), and it becomes B; otherwise import and append each of its child nodes
     to B.
   * Import and append every `page-sequence` child of that document's root, in order,
     at the **end** of the base root.
   * Nothing else of that document (declarations, other top-level FO elements) is
     carried over.

Scenario (original test): two FO documents that both define a `simple-page-master`
named `p` and one page-sequence each merge into one root with one
`layout-master-set` holding one `simple-page-master` and two page-sequences in input
order. A second document defining masters `p` and `Letter` would contribute only
`Letter`. `specs/examples/render/11-fo-to-markdown-by-extension-merged`
shows the rendered result of a merge.

## 4. Rendering

### 4.1 `SerializeFo(fo)`

Writes `fo` through an `XmlWriter` (UTF-8 without BOM, otherwise default settings —
declaration written, no indentation) into a new `MemoryStream`, leaves the stream open
and positioned at 0, and returns it. This is how the `render` tool feeds a merged
document to `Render`.

### 4.2 `Render(foInput, output, format, fontDirs, native, resources)`

Reads XSL-FO from `foInput` and writes the laid-out result to `output`. Either stream
null → `ArgumentNullException`. The caller owns both streams; neither is closed.

| `format` | engine (FOP.Sharp) | uses `fontDirs` / `native` / `resources` |
|---|---|---|
| `Text` | `Fop.Render.Text.PlainTextRenderer` — `new …().Convert(foInput, output)`; plain UTF-8 text | no |
| `Markdown` | `Fop.Render.Text.MarkdownRenderer` — same; GitHub-flavoured Markdown | no |
| `Html` | `Fop.Render.Text.HtmlRenderer` — same; a semantic HTML5 document | no |
| `Pdf` (and any other value) | `Fop.Render.Pdf.FopProcessor` | yes |

PDF: create a `FopProcessor`; if `resources` is non-null set its `ResourceResolver` to
`Fop.Layout.ResourceResolvers.FromDelegate(resources.Open)` (FOP.Sharp's own resolver
seam has the same meaning as `IResourceResolver.Open`: return a stream for a name, or
null to fall back to the file system); for each entry of `fontDirs` that **exists as a
directory** call `RegisterFontsDirectory(dir)` (nonexistent entries are silently
ignored); then `ConvertNative(foInput, output)` when `native` is true (FOP.Sharp's
renderer that does not use PdfSharp) or `Convert(foInput, output)` otherwise. Exceptions
from FOP.Sharp propagate unchanged.

PDF output is not byte-reproducible (creation date, document ID); compare PDFs by
structure (e.g. with `s1kd pdfdiff`) or just their `%PDF-` header.

### 4.3 `resources` and illustrations that are only bytes

`resources` is how an image the FO names becomes bytes when it is not a file on this
machine. It is passed straight to FOP.Sharp's resolver; any name it does not have
(returns null for) falls back to FOP.Sharp's ordinary file-system resolution. Null
means "everything is a file", which is what the command line renders with.

The `s1kd-icn:` convention lives entirely in the MIT `S1kdTools.Editor.Server`
(`EditorPresentation` / `ResolvedIllustrations`, readable by you): before transforming,
the server points each `graphic`/`symbol`/`multimediaObject` at either an absolute
file path (when its `IResourceResolver.LocalPath` has one) or the URI
`s1kd-icn:<infoEntityIdent>` (when the bytes could only be read), and hands Core a
resolver that answers exactly those `s1kd-icn:` names from the bytes it read. Core
must not write such illustrations to temporary files, and must not interpret the
scheme itself — it only forwards `resources` to FOP.Sharp.

### 4.4 `Render(foXml, format, fontDirs, native, resources)` → `byte[]`

Convenience: `foXml` null → `ArgumentNullException`; encode it as UTF-8 without BOM
into an input stream, render into a memory stream with the stream overload, return its
bytes (UTF-8 text for the text formats).

## 5. Test scenarios

1. A minimal FO (one A4 master, one page-sequence with a heading block and a body
   block) renders: PDF bytes start with `%PDF-`; the native PDF renderer also yields
   `%PDF-`; `Text` contains the body text; `Markdown` renders a bold 18pt heading block
   as `## Alpha heading`; `Html` output starts with `<!DOCTYPE html>` and contains the
   body text in a `<p>`. (Exact outputs for the FO in
   `specs/examples/render/10-…`, `11-…`, `12-…`.)
2. Stream-to-stream `Render` writes into the caller's stream and leaves it open.
3. `MergeFo` per §3 (masters deduplicated by name, page-sequences concatenated, base
   returned); a single document is returned as the same instance.
4. Merged FO of two inputs rendered once as Markdown contains both documents' headings
   in input order (`render/11`).
5. A PDF render with `resources` whose `Open("s1kd-icn:ICN-X")` returns PNG bytes draws
   the image without any file for it existing (Editor.Server scenario).
6. A `fontDirs` entry that does not exist is ignored (no error).
