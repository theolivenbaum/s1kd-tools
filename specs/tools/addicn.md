# s1kd-addicn — add ICN entity and notation declarations to an object

Version string: `s1kd-addicn (s1kd-tools) 1.5.1`

## 1. Purpose

`addicn` adds to a CSDB object's internal DTD subset the `NOTATION` and unparsed
`ENTITY` declarations needed to reference ICN files (one per ICN file name given),
so that `infoEntityIdent="ICN-…"` attributes can point at them.

## 2. Synopsis and options

```
s1kd addicn [-o <file>] [-s <src>] [-fFh?] <ICN>...
```

| option | arg | effect |
|---|---|---|
| `-F`, `--full-path` | | Use the ICN path exactly as given as the entity's system id (default: its base name). |
| `-f`, `--overwrite` | | Overwrite the source file (ignored when the source is stdin). |
| `-h`, `-?`, `--help` | | Help, exit 0. |
| `-o`, `--out` | `<file>` | Write to `<file>` instead of stdout (ignored with `-f` and a file source). |
| `-s`, `--source` | `<src>` | Source object (default `-` = stdin). Last one wins. |
| `--version` | | Print version. |

Parsing:

- Long options and exact short options as in the table; value options take the
  next argument (`-s <src>`).
- Short-option **clusters** are supported getopt-style: `-fF`; `s`/`o` inside a
  cluster take the rest of the cluster as their value (`-sDM.XML`, `-fsDM.XML`) or,
  if nothing follows in the cluster, the next argument; `h`/`?` in a cluster print
  help and exit 0 immediately. Any other character makes the whole argument
  unknown.
- Unknown option: stderr `s1kd-addicn: ERROR: Unknown option: <arg>`, exit 2.
- Missing value: `s1kd-addicn: ERROR: -s requires an argument.` (with full stop;
  the option as typed, or `-s`/`-o` inside a cluster), exit 2.
- Every non-option argument is an ICN file name/path. Options may follow ICNs.

### Help, exact

```
Usage: s1kd-addicn [-o <file>] [-s <src>] [-fh?] <ICN>...

Options:
  -F, --full-path     Include full ICN file path.
  -f, --overwrite     Overwrite source file.
  -h, -?, --help      Show help/usage message.
  -o, --out <file>    Output filename.
  -s, --source <src>  Source filename.
  --version           Show version information.
  <ICN>...            ICNs to add.
```

## 3. Inputs

The source object (file or stdin). If it cannot be read/parsed: stderr
`s1kd-addicn: ERROR: Could not read <src>: <.NET exception message>` (e.g.
`Could not find file '<absolute path>'.`), **exit 0**, nothing written.

## 4. Behaviour

For each ICN argument, in order:

1. Base name = text after the last `/` (trailing `/` ignored; `/` alone stays `/`).
2. Ident = base name up to its first `.`; notation = everything after the first
   `.` (so `ICN-D.tar.gz` → notation `tar.gz`); no dot (or nothing after it) → no
   notation. Notation names are case-sensitive (`png` and `PNG` are different).
3. If there is a notation and the subset has no NOTATION of that name, append
   `<!NOTATION X SYSTEM "X">`. (An existing declaration of that name is left as it
   is — first wins.)
4. Remove any existing ENTITY declaration with the ident's name, then append
   `<!ENTITY ident SYSTEM "sysid"[ NDATA X]>` where sysid is the base name, or the
   whole argument with `-F`.

If no ICN is given, the document is output unchanged (normal serialisation, no
DOCTYPE added).

### 4.1 The internal subset model

The existing internal subset is split into: NOTATION declarations (forms
`NAME`, `NAME SYSTEM "s"`, `NAME PUBLIC "p" ["s"]`), general ENTITY declarations
with a SYSTEM id (optional `NDATA`), and **everything else** kept verbatim
("other text": parameter entities such as `<!ENTITY % ISOEntities …>`, ELEMENT /
ATTLIST declarations, comments, the newlines between declarations — the newlines
left where extracted declarations stood remain, which shows as blank lines). A
declaration is recognised as `<!` up to the next `>`.

The rebuilt subset is:

```
\n
[other text with leading and trailing \n trimmed, then \n — only if it is not blank]
each NOTATION:  <!NOTATION name PUBLIC "p"[ "s"]>\n   or   <!NOTATION name SYSTEM "s">\n
each ENTITY:    <!ENTITY name SYSTEM "s"[ NDATA n]>\n
```

(existing declarations first, in their original order, then added ones; a
replaced entity moves to the end). A notation with no public id is always written
with `SYSTEM "…"` (empty string if it had no system id). The DOCTYPE name is the
existing one, or the root element name; existing PUBLIC/SYSTEM ids are kept.

## 5. Outputs

**stdout or `-o`** (when a DOCTYPE exists after processing):

```
<?xml version="V" encoding="E"?>\n
<!DOCTYPE name[ PUBLIC "p" "s"| SYSTEM "s"][ [SUBSET]]>\n
ROOT-ELEMENT
```

`V`, `E` from the source's declaration (default `1.0` / `utf-8`, original spelling
kept, e.g. `UTF-8`). Only the root element is written: comments/PIs outside it and
whitespace between prolog and root are dropped. Inside the root whitespace is kept,
empty elements `<x />`. stdout adds a final `\n`; `-o` writes UTF-8 without BOM and
without it.

**`-f`** (and stdout when no DOCTYPE exists): the standard serialisation —
`<?xml version="1.0" encoding="utf-8"?>` (encoding always lower-case `utf-8`), the
document's top-level nodes as parsed (comments and whitespace kept), with the
DOCTYPE placed immediately before the root element and **no newline between `]>`
and the root**; when the DOCTYPE has a PUBLIC/SYSTEM id there is **no space before
`[`** (`… "x.dtd"[`). See `examples/addicn/04`.

## 6. Exit codes

| code | when |
|---|---|
| 0 | success, and also when the source could not be read |
| 2 | unknown option / missing value |

## 7. Built-in data

None.

## 8. Known deviations

- Two different serialisations (stdout/`-o` vs `-f`), §5.
- Read errors exit 0 with a .NET-worded message.
- Prolog comments are lost on stdout/`-o`.

## 9. Test scenarios (`specs/examples/addicn/`)

1. `01-add-to-dm-without-doctype` — four ICNs: path stripped to base name, CGM,
   no extension (no NDATA, no notation), double extension.
2. `02-existing-subset-full-path` — PUBLIC DOCTYPE with a parameter entity, an
   ELEMENT declaration, `png` notation and an `ICN-A` entity: other text kept,
   `PNG` added alongside `png`, `ICN-A` replaced (full path) and moved last.
3. `03-out-file` — `-o out.xml` (`expected-files/out.xml`).
4. `04-overwrite` — `-f` serialisation, and cluster `-fF -sDTD.XML`.
5. `05-stdin-and-no-icns`.
6. `06-errors` — help, version, unreadable source (exit 0), unknown cluster,
   missing values, `-fh` cluster prints help.

Unit-test derived:

7. Two ICNs with the same extension declare the notation once.
8. Adding an ICN whose entity already exists replaces the entity.
