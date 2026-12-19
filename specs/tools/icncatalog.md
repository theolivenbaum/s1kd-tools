# s1kd-icncatalog — manage an ICN catalog and resolve ICN entities

Version string: `s1kd-icncatalog (s1kd-tools) 3.3.2`

## 1. Purpose

A CSDB object refers to an illustration (ICN) through an unparsed `ENTITY`
declared in its internal DTD subset (`<!ENTITY ICN-… SYSTEM "file" NDATA nota>`)
and an `infoEntityIdent` attribute naming that entity. `icncatalog` keeps a
project catalog mapping ICN identifiers (or regular-expression patterns) to file
names and notations, per output media, and *resolves* objects: it rewrites/adds the
entity and notation declarations so that each ICN points at the catalogued file.
It can also create the catalog and add/delete entries.

## 2. Synopsis and options

```
s1kd icncatalog [options] [<object>...]
```

Parsing: exact match per argument; **no bundling**. Unknown option: stderr
`s1kd-icncatalog: ERROR: Unknown option: <arg>` (suppressed if `-q` came earlier),
exit 2. A value option at the end: `s1kd-icncatalog: ERROR: -a requires an
argument.` (option as typed, **with a trailing full stop**), exit 2 — printed even
when quiet. `-h`/`--version` act when reached.

| option | arg | effect |
|---|---|---|
| `-a`, `--add` | `<icn>` | Queue a new catalog entry with `infoEntityIdent=<icn>`; it becomes the *current entry*. Repeatable. |
| `-C`, `--create` | | Start from an empty catalog (ignore any existing file). |
| `-c`, `--catalog` | `<catalog>` | Catalog file (first `-c` wins). |
| `-d`, `--del` | `<icn>` | Queue deletion of the entry with that ident; becomes the current entry (so `-n/-t/-u` after it modify a deletion record and have no effect). Repeatable. |
| `-f`, `--overwrite` | | Write the modified catalog back to the catalog file, or resolved objects back to their files. |
| `-h`, `-?`, `--help` | | Help, exit 0. |
| `-l`, `--list` | | Operands (or stdin) are lists of objects. |
| `-m`, `--media` | `<media>` | Use the entries of `<media name="…">` instead of the top-level ones (first `-m` wins); also the place where `-a`/`-d` operate. |
| `-n`, `--ndata` | `<notation>` | Set `notation` of the current entry (ignored if there is none). |
| `-q`, `--quiet` | | Quiet (sets, does not decrement). |
| `-t`, `--type` | `<type>` | Set `type` of the current entry (`single` default, or `pattern`). |
| `-u`, `--uri` | `<uri>` | Set `uri` of the current entry. |
| `-v`, `--verbose` | | Verbose (sets). |
| `--version` | | Print version. |

### Help, exact

```
Usage: s1kd-icncatalog [options] [<object>...]

Options:
  -a, --add <icn>         Add an ICN to the catalog.
  -C, --create            Create a new ICN catalog.
  -c, --catalog <catalog> Use <catalog> as the ICN catalog.
  -d, --del <icn>         Delete an ICN from the catalog.
  -f, --overwrite         Overwrite input objects.
  -h, -?, --help          Show help/usage message.
  -l, --list              Treat input as list of objects.
  -m, --media <media>     Specify intended output media.
  -n, --ndata <notation>  Set the notation of the new ICN.
  -q, --quiet             Quiet mode.
  -t, --type <type>       Set the type of the new catalog entry.
  -u, --uri <uri>         Set the URI of the new ICN.
  -v, --verbose           Verbose output.
  --version               Show version information.
```

## 3. Inputs

### 3.1 Catalog file and format

Location: `-c <file>`; otherwise `.icncatalog` searched in the current directory
and its parents (first found; its full path is used); if none, the name
`.icncatalog` (current directory). If `-C` is given or the file does not exist, an
empty catalog is used (built-in template: `<?xml version="1.0"?>` newline
`<icnCatalog/>` newline — the template **ends with a newline after the root**). An existing but unparsable file: stderr
`s1kd-icncatalog: ERROR: Could not read catalog <file>: <parser message>`
(message text is the .NET XML exception message; unless quiet), exit 1.

Schema:

- `<icnCatalog>` root; children `notation`, `media`, `icn`.
- `<notation name="…" [publicId="…"] [systemId="…"]/>` — a NOTATION declaration
  available to entries.
- `<media name="…">` containing `icn` entries used when `-m <name>` is given.
- `<icn infoEntityIdent="…" [type="single|pattern"] [uri="…"] [notation="…"]/>` —
  top-level entries are used when no `-m` is given. For `type="pattern"`,
  `infoEntityIdent` is a regular expression (.NET syntax, unanchored) and `uri` a
  template where `\0`…`\9` insert capture groups.

Example:

```
<icnCatalog>
  <notation name="png" systemId="png"/>
  <notation name="svg" publicId="-//W3C//DTD SVG 1.1//EN" systemId="svg"/>
  <media name="web">
    <icn infoEntityIdent="ICN-12345-00001-001-01" uri="ICN-12345-00001-001-01.SVG" notation="svg"/>
  </media>
  <icn infoEntityIdent="ICN-12345-00001-001-01" uri="ICN-12345-00001-001-01.PNG" notation="png"/>
  <icn type="pattern" infoEntityIdent="ICN-(.*)-00003-(...)-01" uri="pat/\1-\2.TIF"/>
</icnCatalog>
```

### 3.2 Objects

Operands are objects to resolve; none → stdin (never overwritten). `-l`: lists,
one path per line with surrounding spaces/TABs/CR/LF trimmed, blank lines skipped;
unopenable list: `s1kd-icncatalog: ERROR: Could not read list: <path>` (unless
quiet). An object that cannot be read: `s1kd-icncatalog: ERROR: Could not read
<path>: <.NET message>` (unless quiet; the message for a missing file is
`Could not find file '<absolute path>'.`), skipped, exit status unaffected.

## 4. Behaviour

### 4.1 Mode selection

1. If any `-a`/`-d` was given: apply additions, then deletions, to the catalog;
   write it (to the catalog file with `-f`, else stdout). Operands are ignored.
2. Else if there are operands: resolve each.
3. Else if `-C`: write the (empty) catalog (file with `-f`, else stdout).
4. Else resolve stdin (or, with `-l`, the list on stdin).

### 4.2 Adding and deleting entries

- Add: the parent is the root element, or with `-m` the first
  `/icnCatalog/media[@name=<media>]` (if there is no such media, nothing is added).
  Each queued entry is appended as `<icn infoEntityIdent="…" [type] [uri]
  [notation]/>` — attributes always in this order, only those set.
- Delete: the first `/icnCatalog/icn[@infoEntityIdent=<icn>]` (with `-m`:
  `/icnCatalog/media[@name=<media>]/icn[...]`) is removed; none → nothing.
- Single quotes in idents/media names are stripped before matching.
- The catalog is re-serialised (§5), so pre-existing formatting is kept but the
  declaration becomes `<?xml version="1.0" encoding="utf-8"?>` and empty elements
  `<x />`.

### 4.3 Resolving an object

Verbose: `s1kd-icncatalog: INFO: Resolving ICN references in <path>...` (before
reading).

The object's internal DTD subset is read as a list of NOTATION declarations, list
of ENTITY declarations (general entities with a SYSTEM id, with optional NDATA),
and "other text" (everything else — element/attribute declarations, comments,
parsed entities, parameter entities — kept verbatim). Then for each catalog entry
of the selected level (top-level `icn`s, or those of the `-m` media), in catalog
order:

**Single entry** (`type` absent or not `pattern`) with ident *I*, uri *U*,
notation *N*:

- If the object declares an entity named *I*: replace it with
  `<!ENTITY I SYSTEM "U" NDATA n>` where `n` is *N* if given, else the entity's
  existing notation; if *N* is given, ensure notation *N* is declared (§4.4).
- Else, if **any attribute** in the object has the value *I*:
  - with *N*: declare notation *N* and add entity `I SYSTEM "U" NDATA N`;
  - without *N*: add an entity derived from the file name (§4.5).
- Else nothing.

**Pattern entry**: for each `infoEntityIdent` attribute in the object (document
order) whose value matches the regex: build the URI by copying the template,
replacing `\d` (one digit) by group *d* of the match (an undefined group: stderr
`s1kd-IcnCatalogTool: ERROR: Undefined reference in URI template: \d` — note the
odd program name — and nothing inserted); a backslash followed by a non-digit is
treated the same way as an undefined reference. Then, with the ICN value *V*:
if an entity *V* exists → replaced as above; else with *N* → notation + entity *V*;
else → entity derived from the built URI (§4.5) — **named after the URI's base
name, not after *V*** (`pat/ABC-007.TIF` → entity `ABC-007`, which does not match
`ICN-ABC-00003-007-01`; upstream behaves the same). An invalid regex: stderr
`s1kd-icncatalog: ERROR: Invalid regular expression: <pattern>` (unless quiet),
entry skipped.

Replacing or adding an entity removes any old declaration of that name and
appends the new one at the **end** of the entity list.

### 4.4 Declaring a notation

If the object has no notation of that name yet, one is appended: the catalog's
`<notation name=…>` with its `publicId`/`systemId` if the catalog declares it,
otherwise a declaration with neither — serialised as `<!NOTATION name>`, which is
not well-formed: the oracle then **crashes** (unhandled exception, exit 134) when
rebuilding the DTD (`examples/icncatalog/04`). Upstream would emit a notation
without ids.

### 4.5 Entity derived from a file name

Base name = text after the last `/` (trailing `/` ignored). Ident = base name up to
its first `.`; notation = the rest after the first `.` (e.g. `CGM`, `TIF`; none if
no dot). If the notation is not yet declared, `<!NOTATION X SYSTEM "X">` is
appended. Entity: `<!ENTITY ident SYSTEM "<full uri as given>" NDATA X>` (no NDATA
if no extension). E.g. `graphics/ICN-12345-00002-001-01.CGM` →
`<!NOTATION CGM SYSTEM "CGM">`, `<!ENTITY ICN-12345-00002-001-01 SYSTEM
"graphics/ICN-12345-00002-001-01.CGM" NDATA CGM>`.

### 4.6 Writing the object

If the object had no DOCTYPE and nothing was declared, it is written unchanged
(normal serialisation, §5). Otherwise a DOCTYPE is (re)built: name = old DOCTYPE
name (or the root element name), old public/system ids kept, internal subset:

```
\n
[other text, with leading/trailing newlines trimmed, then \n]
<!NOTATION name [PUBLIC "pub" ["sys"] | SYSTEM "sys"]>\n      (each, in order)
<!ENTITY name SYSTEM "uri"[ NDATA nota]>\n                     (each, in order)
```

and the whole object is written as:

```
<?xml version="V" encoding="E"?>\n
<!DOCTYPE name[ PUBLIC "p" "s"| SYSTEM "s"] [SUBSET]>\n
ROOT-ELEMENT-XML
```

`V`/`E` come from the object's XML declaration (defaults `1.0`/`utf-8`; the
original spelling such as `UTF-8` is kept). Only the root element follows: comments
and processing instructions outside the root, and whitespace between DOCTYPE and
root, are **dropped**. Inside the root, whitespace is kept; empty elements are
written `<x />`. stdout gets an extra `\n`; `-f` writes the file (UTF-8, no BOM)
without it.

## 5. Catalog / plain output

Catalog (and DTD-less objects): `<?xml version="1.0" encoding="utf-8"?>`, then the
document as parsed (whitespace kept: a newline after the original declaration is
kept), empty elements `<x />`; stdout adds `\n`. For the catalog, everything after
its root is kept too (whitespace, comments). Because the built-in template ends with
a newline, `s1kd icncatalog -C` prints
`<?xml version="1.0" encoding="utf-8"?>\n<icnCatalog />\n\n` (a blank line at the
end), and `-C -a …` ends `</icnCatalog>\n\n`. A catalog file that ends right after
`</icnCatalog>` gives a single `\n` (`s1kd-oracle icncatalog -C | od -c`).

## 6. Exit codes

| code | when |
|---|---|
| 0 | success (unreadable objects/lists don't change it) |
| 1 | catalog file exists but cannot be parsed |
| 2 | unknown option / missing value |
| 134 | crash on an undeclared notation (§4.4) |

## 7. Built-in data

`icncatalog.xml` — the empty catalog template (`<?xml version="1.0"?>`, newline,
`<icnCatalog/>`, newline), output by `-C` (§5 for the resulting trailing blank line).

## 8. Known deviations / bugs

- Undeclared notation → crash (§4.4).
- Pattern-generated entities are named after the URI base name (upstream too).
- Content outside the root element is lost when a DOCTYPE is written.
- Error message texts embed .NET exception messages.
- The undefined-backreference message names the program `s1kd-IcnCatalogTool`.

## 9. Test scenarios (`specs/examples/icncatalog/`)

1. `01-resolve-default` — existing entity re-pointed and its NDATA switched to the
   catalog's `png` (notation copied from catalog), entity without notation in the
   catalog derived from its file name (`CGM`), pattern entry, unused entry ignored,
   unrelated entity `other` kept (moved before replaced ones), comment before the
   root dropped.
2. `02-resolve-media` — `-m pdf` (JPG), `-m web` (SVG, PUBLIC notation) + verbose.
3. `03-resolve-no-doctype` — DOCTYPE created; object needing nothing stays
   DOCTYPE-less.
4. `04-undeclared-notation-crash`.
5. `05-create-and-add` — empty catalog; attribute order; `-n` before any `-a`
   ignored.
6. `06-delete-and-media` — delete existing / missing; add/delete inside a media;
   unknown media (nothing added).
7. `07-catalog-file-and-overwrite` — `-c` (first wins), `-C -f`, `-a -f`,
   default `.icncatalog` created in the current directory.
8. `08-parent-catalog-list-overwrite` — catalog found in the parent directory,
   `-f -l -v` with a list whose lines are trimmed, missing listed file, unreadable
   list.
9. `09-stdin-and-errors` — help, version, unknown option (and quiet), missing
   value, stdin, unparsable catalog (exit 1).
