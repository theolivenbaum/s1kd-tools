# s1kd-defaults — manage `.defaults`, `.dmtypes` and `.fmtypes` files

Version line: `defaults (4.0.0)`

Transcripts: `specs/examples/defaults/`. The file formats are those read by the `new*`
tools (`new-common.md` §3, `newdm.md` §4.4) and by `fmgen` (`.fmtypes`).

## 1. Purpose

Converts the three configuration files between their simple **text** form and their
**XML** form, prints the built-in default `.defaults`, derives `.defaults`/`.dmtypes` from a
BREX data module via a `.brexmap`, and initialises a new CSDB directory with all three
files (`-i`).

## 2. Synopsis and options

```
s1kd defaults [-Ddfisth?] [-b <BREX>] [-j <map>] [-n <name> -v <value> ...] [-o <dir>] [<file>...]
```

**getopt-style parsing** (`new-common.md` §2): long options exact; `-…` clusters of short
options (`-dts`, `-Ft`, `-if`); a value option in a cluster takes the rest of the cluster
or the next argument. Unknown letter: `defaults: ERROR: Unknown option: -<c>`, exit 2
(`25-unknown-option`). Missing value: `defaults: ERROR: -<c> requires an argument`,
exit 2. An argument starting with `--` that is not a known long option, and every
non-option argument (including `-`), is a **file**. `-h`/`-?`/`--help` and `-J` act
immediately.

Help (`01-help`):

```
Usage: s1kd-defaults [-Ddfisth?] [-b <BREX>] [-j <map>] [-n <name> -v <value> ...] [-o <dir>] [<file>...]

Options:
  -b, --brex <BREX>    Create from a BREX DM.
  -D, --dmtypes        Convert a .dmtypes file.
  -d, --defaults       Convert a .defaults file.
  -F, --fmtypes        Convert a .fmtypes file.
  -f, --overwrite      Overwrite an existing file.
  -h, -?, --help       Show usage message.
  -i, --init           Initialize a new CSDB.
  -J, --dump-brexmap   Dump default .brexmap file.
  -j, --brexmap <map>  Use a custom .brexmap file.
  -n, --name <name>    Default to set a value for with -v.
  -o, --dir <dir>      Use <dir> instead of current directory.
  -s, --sort           Sort entries.
  -t, --text           Output in the simple text format.
  -v, --value <value>  Value for default specified with -n.
  --version  Show version information.
```

| option | effect |
|---|---|
| `-b <file>` | BREX data module to derive `.defaults`/`.dmtypes` from (§4.6). Only the first `-b` counts; a file that cannot be read as XML is ignored as if `-b` were absent. |
| `-D` | the file kind is `.dmtypes` |
| `-d` | the file kind is `.defaults` |
| `-F` | the file kind is `.fmtypes` |
| `-f` | write the result back into the file instead of stdout (§4.3) |
| `-i` | initialise: create `.defaults`, `.dmtypes`, `.fmtypes` (§4.7) |
| `-J` | print the built-in `.brexmap` (§7) and exit 0 |
| `-j <file>` | brexmap for `-b` (first counts; unreadable → ignored). Without it: a `.brexmap` found by searching upward (`specs/core/foundation.md` §3.6), else the built-in one |
| `-n <name>` | start a user default `<name>` (§4.5) |
| `-o <dir>` | work in `<dir>` (created, with parents, if missing) for the whole run; failure: `defaults: ERROR: Could not create directory <dir>: <msg>` or `… Could not change to directory <dir>: <msg>`, exit 3 |
| `-s` | sort entries (§4.4) |
| `-t` | output the text form (default: XML form) |
| `-v <value>` | value for the most recent `-n` (ignored if there is none) |

The **file name**: the first of `-D`/`-d`/`-F` given fixes the default file name
(`.dmtypes`/`.defaults`/`.fmtypes`); a later one changes the kind but not the name
(`-D -d` converts the file `.dmtypes` as a `.defaults`). With no kind option the name is
`.defaults` and the kind is "none" (§4.1).

`--version` prints `defaults (4.0.0)`.

## 3. Inputs

The file(s) named on the command line, or the default name in the current (or `-o`)
directory; `-` means stdin (read as text only). The BREX (`-b`) and brexmap (`-j`) files.
`LANG` (for the built-in defaults).

## 4. Behaviour

With `-i`: §4.7, and nothing else. Otherwise, if there are file arguments, each is
processed in turn with the current options; else the default file name is processed. The
exit status is that of the last file that failed (0 if none). For each file F:

0. If a kind is selected, and either no BREX is loaded or the kind is `.fmtypes`, and F is
   not `-` and does not exist: `defaults: ERROR: Could not open file: <F>`, status 2, next
   file (`16-missing-file`).

### 4.1 No kind option: the built-in defaults

The document printed is the built-in `.defaults`, or — with a BREX — the BREX-derived one
(§4.6). The built-in one is, in this order:

```
countryIsoCode ZZ, inWork 01, issue 7, issueNumber 000, languageIsoCode und, securityClassification 01
```

with `languageIsoCode`/`countryIsoCode` replaced from `LANG` when set: the part before
`_` (or all of `LANG`) and the part between `_` and `.` — **not truncated and not
re-cased** (`LANG=C` gives `languageIsoCode C`; `en_GB.UTF-8` gives `en`/`GB`,
`05-dump-defaults-lang-env`). Then the user defaults (§4.5) are applied (not for a BREX-
derived document). Output in XML (§5.1) or, with `-t`, text (§5.2), to stdout, or — with
`-f` and F not `-` — into F. F's contents are irrelevant here; with several file
arguments the document is printed once per file.

### 4.2 Text output of a kind (`-t` with `-d`/`-D`/`-F`)

F is read as **XML if it parses as XML** (BREX and `-s` are then **ignored**); otherwise
(and always for `-`) it is parsed as text (§4.8) — or, for `.defaults`/`.dmtypes` with a
BREX, replaced by the BREX-derived document — and sorted if `-s`. For `.defaults` the
user defaults (§4.5) are applied. The document is written in text form (§5.2). If the text
is empty nothing is written at all; otherwise it goes to stdout, or with `-f` (F not `-`)
into F (`15-overwrite-in-place`: a text file converted "to text" is rewritten in the
canonical tab-separated form).

### 4.3 XML output of a kind (`-d`/`-D`/`-F` without `-t`)

F is **always parsed as text** (§4.8), even if it is XML — an XML `.defaults` converted
with `-d` gives one bogus entry per line (`27-defaults-xml-input-as-text`,
`17-named-files` second file). For `.defaults`/`.dmtypes` with a BREX the BREX-derived
document is used instead. Sorted if `-s`; user defaults applied for `.defaults`; written
as XML (§5.1) to stdout, or with `-f` (F not `-`) into F.

### 4.4 Sorting (`-s`)

Only for a root named `defaults`, `dmtypes` or `fmtypes`: its `default`/`type`/`fm`
children are stably sorted by `ident` (or, lacking that, `infoCode`) using ordinal string
comparison; comments are moved after all entries; any other children (whitespace,
other elements) are dropped.

### 4.5 User defaults (`-n`/`-v`)

Each `-n <name>` adds a pending default; `-v` sets its value. When applied to a
`.defaults` document, for each pending default in order: if the document has a `default`
element with that `ident` (first one), its `value` is replaced; otherwise a new
`<default ident="…" value="…"/>` is appended (without a `value` attribute if no `-v`
followed: text form `flagOnly<TAB>` with an empty value). (`06-user-values`,
`29-user-values-on-convert`, `24-init-force`.)

### 4.6 From a BREX (`-b`) via the brexmap

**`.defaults`**: for each `structureObjectRule` in the BREX (anywhere, document order):
find the first brexmap `default` element (document order) that matches the rule — a
mapping with an `id` attribute matches a rule with the same `id`; a mapping without `id`
but with a `path` matches a rule whose first `objectPath` child's text equals `path`
exactly. If one matches and the rule has an `objectValue` child, emit
`<default ident="<mapping ident>" value="<first objectValue's valueAllowed>"/>`. The
result is always sorted (§4.4). User defaults are **not** applied.

**`.dmtypes`**: take the brexmap's first `dmtypes` element; for every rule it matches (same
id/path test), for each `objectValue` child in order emit
`<type infoCode="<valueAllowed>" infoName="<objectValue text>"/>` (**no `schema`
attribute**, so the text form has an empty second column: `040A-D<TAB><TAB>Description`).
Always sorted.

A `.fmtypes` cannot be derived from a BREX. Transcripts `19-from-brex`,
`20-from-brex-custom-map`, `30-init-from-brex`.

### 4.7 Initialise (`-i`)

In the working directory (`-o` or current), for each file in turn — only if `-f` is given
or the file does not exist:

1. `.defaults`: the document of §4.1 (built-in + `LANG` + user defaults, or
   BREX-derived), in text form with `-t`, else XML.
2. `.dmtypes`: with a BREX, the BREX-derived document (§4.6) in text/XML form; otherwise
   **exactly** the output of `newdm -.` (with `-t`) or `newdm -,` (the built-in table,
   `newdm.md` §7.4).
3. `.fmtypes`: exactly the output of `fmgen -.` (with `-t`) or `fmgen -,` (see the `fmgen`
   spec) — never from the BREX.

Nothing is printed; exit 0. Existing files are left untouched without `-f`
(`23-init-no-overwrite`). (If producing `.dmtypes`/`.fmtypes` failed, `defaults: ERROR:
Could not create .dmtypes file.` / `.fmtypes` would be printed and the exit code would
still be 0; this does not happen in practice.) Transcripts `21`, `22` (with `-o newcsdb`),
`23`, `24`, `30`.

### 4.8 Text parsing

Lines are split like a C `scanf` with width-limited fields: whitespace (space, TAB, CR,
LF, VT, FF) separates fields; a field is a run of non-whitespace characters **cut at the
field width — the remainder of the run becomes the next field**; the last field is the
rest of the line (from its first non-whitespace character), cut at its width.

| kind | fields (width) | required | element |
|---|---|---|---|
| `.defaults` | key (31), value = rest (255) | both | `<default ident value/>` |
| `.dmtypes` | infoCode (5), schema (63), infoName = rest (255) | first two | `<type infoCode schema [infoName]/>` |
| `.fmtypes` | infoCode (4), type (31), xsl = rest (1023) | first two | `<fm infoCode type [xsl]/>` |

Lines with too few fields are skipped (`lonely` in `08`). There is no comment syntax: `#
comment` becomes the entry `#` (`08`). Width effects (`10`, `28`): `.dmtypes` line
`520A-A proced` → infoCode `520A-`, schema `A`, infoName `proced`; `040AB-C-H10A descriptx
Long schema name` → `040AB` / `-C-H10A` / `descriptx Long schema name`.

## 5. Outputs

### 5.1 XML form

```
<?xml version="1.0"?>
<defaults>
  <default ident="countryIsoCode" value="ZZ" />
  …
</defaults>
```

Declaration `<?xml version="1.0"?>` (no encoding) and a newline; the root and its children
indented by two spaces, one element per line, `\n` line ends; empty elements written
`<x a="…" />`; attributes in the order `ident`, `value` / `infoCode`, `schema`, `infoName`
/ `infoCode`, `type`, `xsl`; usual escaping (`&quot;`, `&lt;`, `&gt;`, `&amp;`); a final
newline. Roots: `defaults`, `dmtypes`, `fmtypes`.

### 5.2 Text form

One line per entry, fields separated by a single TAB, `\n` after each line:

- `.defaults`: `ident<TAB>value`;
- `.dmtypes`: `infoCode<TAB>schema`, then `<TAB>infoName` if present, then `, <infoNameVariant>`
  if present (the variant is folded into the info name);
- `.fmtypes`: `infoCode<TAB>type`, then `<TAB>xsl` if present;
- a comment child of the root becomes `#` + the comment text exactly (`<!-- a comment -->`
  → `# a comment `); other nodes and elements of other names are skipped.

## 6. Exit codes

| code | when |
|---|---|
| 0 | success |
| 2 | file not found; unknown option; missing option value |
| 3 | `-o` directory cannot be created or entered |

## 7. Built-in data

- Default `.defaults` (§4.1); transcript `03-dump-defaults-xml`.
- Default `.brexmap`, printed by `-J` (`07-dump-brexmap`) — the same bytes `newdm` uses
  for `-B`:

```
<?xml version="1.0"?>
<brexMap>
  <dmtypes path="//@infoCode"/>
  <default path="//@countryIsoCode" ident="countryIsoCode"/>
  <default path="//@languageIsoCode" ident="languageIsoCode"/>
  <default path="//@modelIdentCode" ident="modelIdentCode"/>
  <default path="//@systemDiffCode" ident="systemDiffCode"/>
  <default path="//responsiblePartnerCompany/@enterpriseCode" ident="responsiblePartnerCompanyCode"/>
  <default path="//responsiblePartnerCompany/enterpriseName" ident="responsiblePartnerCompany"/>
  <default path="//originator/@enterpriseCode" ident="originatorCode"/>
  <default path="//originator/enterpriseName" ident="originator"/>
  <default path="//@skillLevelCode" ident="skillLevelCode"/>
  <default path="//@securityClassification" ident="securityClassification"/>
</brexMap>
```

(`-J` output ends with a newline.) The conversions themselves are described in §4–§5
(upstream implements them as small XSLT stylesheets; the oracle as code).

## 8. Known deviations

1. XML output of a kind always parses the input as text (§4.3) — upstream converts XML
   input too; the oracle's behaviour is what the transcripts show.
2. `LANG` values are not truncated or re-cased here (unlike the `new*` tools).
3. `-i` runs `newdm`/`fmgen` in-process instead of via a shell.

## 9. Test scenarios (`specs/examples/defaults/`)

`01-help`, `02-version`, `03-dump-defaults-xml`, `04-dump-defaults-text`,
`05-dump-defaults-lang-env`, `06-user-values`, `07-dump-brexmap`,
`08-text-to-xml-defaults` (key `#`, a key without value skipped, tab-separated line),
`09-xml-to-text-defaults` (comment, foreign element skipped), `10-text-to-xml-dmtypes`,
`11-xml-to-text-dmtypes` (variant folded, comment), `12-text-to-xml-fmtypes`,
`13-xml-to-text-fmtypes`, `14-sort` (duplicate keys stable), `15-overwrite-in-place`,
`16-missing-file`, `17-named-files`, `18-stdin`, `19-from-brex`, `20-from-brex-custom-map`,
`21-init-xml`, `22-init-text-dir`, `23-init-no-overwrite`, `24-init-force`,
`25-unknown-option`, `26-missing-argument`, `27-defaults-xml-input-as-text`,
`28-dmtypes-field-widths`, `29-user-values-on-convert`, `30-init-from-brex`.
