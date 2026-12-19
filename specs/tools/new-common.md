# The `new*` family — shared behaviour

This file specifies what `newdm`, `newpm`, `newcom`, `newddn`, `newdml`, `newimf`,
`newsmc` and `newupf` have in common (and `dmrl`, which drives them, and `defaults`,
which writes their configuration files). Each tool's own spec
(`specs/tools/<tool>.md`) refers back to the section numbers here and lists only what
differs. **Where the two disagree, the tool spec wins** — the tools were ported one by one
and are not uniform; every per-tool quirk observed in the oracle is recorded in the tool
spec.

Transcripts: `specs/examples/<tool>/` for each tool (see §12 for how they were made).

---

## 1. What the family does

Each tool creates **one new, mostly empty CSDB object** (data module, publication module,
comment, DDN, DML, ICN metadata file, SCORM content package, data update file) from a
**built-in XML template**, fills in its identification and status metadata from
command-line options and from a `.defaults` file, optionally converts it to an **older
issue of S1000D**, and writes it to a file whose **name is derived from the object's
code**.

The common pipeline, in order (tool specs say where a tool deviates):

1. Parse options (§2).
2. Locate and read `.defaults` (§3); a value already given on the command line is never
   replaced by a default.
3. Parse the object code given with `-#` (if any) into its components; check that every
   required component is present (from `-#` or `.defaults`).
4. Apply built-in fallbacks (issue number `000`, in-work `01`, security `01`, issue `7`,
   language/country from `LANG`, §4).
5. Load the template (§7), set the metadata in it, add content (references, entries…).
6. If the target S1000D issue is older than 7: set the issue's default BREX (§6.2) and
   run the down-issue transformation (§10).
7. Compute the output file name (§8), refuse to overwrite unless `-f`, write the file (§9),
   print the name if `-v`.

---

## 2. Option parsing

There is no shared parser. Two styles exist:

**Exact-match style** (`newdm`, `newcom`, `newddn`, `newdml`, `newimf`, `newsmc`,
`newupf`, `dmrl`): every argument is compared exactly against the option spellings. No
bundling (`-vf` is one unknown option), no `--opt=value`, no `--` terminator (`--` is an
unknown option). An option that takes a value consumes the **next** argument verbatim,
whatever it looks like. Options are processed strictly left to right: `-h`/`--version`
print and exit 0 *when reached*, so `newdm -h -x` prints help but `newdm -x -h` fails on
`-x`. A dump option (`-~`, `-,`, `-.`) also acts immediately when reached and ends the run.

**getopt style** (`newpm`, `defaults`): long options are exact matches; any other
argument that starts with `-` and is longer than one character is a cluster of short
options (`-vN`, `-tTitle`, `-#EX-12345-00001-00`). In a cluster, a value-taking option
takes the rest of the cluster as its value, or if nothing is left, the next argument.
`--foo` (unknown long option) is parsed as a cluster whose first letter is `-`, which is
reported as `Unknown option: --` in `newpm`; `defaults` treats any argument starting with
`--` that is not a known long option as a *file name*.

How each tool treats arguments that are not options, unknown options and a missing value:

| tool | non-option arguments | unknown option message (stderr) | exit | missing value message | exit |
|---|---|---|---|---|---|
| newdm | error: reported as unknown option | `newdm: ERROR: Unknown option: <arg>` | 2 | `newdm: ERROR: <opt as typed> requires an argument` | 2 |
| newpm | data modules to reference | `newpm: ERROR: Unknown option: -<c>` | 8 | `newpm: ERROR: -<c> requires an argument` (short letter even for the long form) | 8 |
| newcom | ignored | `s1kd-newcom: ERROR: Unknown option: <arg>` | 1 | `s1kd-newcom: ERROR: <opt as typed> requires an argument` | 1 |
| newddn | files for the delivery list | `s1kd-newddn: ERROR: Unknown option: <arg>` | 2 | `s1kd-newddn: ERROR: -<c> requires an argument` (short letter) | 2 |
| newdml | objects to list | `s1kd-newdml: ERROR: Unknown option: <arg>` | 2 | `s1kd-newdml: ERROR: -<c> requires an argument` (short letter) | 2 |
| newimf | ICN file names | `s1kd-newimf: ERROR: Unknown option: <arg>` | 2 | `s1kd-newimf: ERROR: <opt as typed> requires an argument.` (**with a final period**) | 2 |
| newsmc | data modules to reference | `newsmc: ERROR: Unknown option: <arg>` | 2 | `newsmc: ERROR: -<c> requires an argument` (short letter) | 2 |
| newupf | SOURCE and TARGET | `s1kd-newupf: ERROR: Unknown option: <arg>` | 3 | `s1kd-newupf: ERROR: <opt as typed> requires an argument` | 2 |
| defaults | files to convert | `defaults: ERROR: Unknown option: -<c>` | 2 | `defaults: ERROR: -<c> requires an argument` | 2 |
| dmrl | DML files | `dmrl: ERROR: Unknown option: <arg>` | 2 | `dmrl: ERROR: <opt as typed> requires an argument` | 2 |

"Short letter" means e.g. `newsmc --title` reports `-t requires an argument`. A lone `-`
is never an option; it is a positional argument (stdin where the tool supports it).
Note the inconsistent message prefixes (`newdm:` vs `s1kd-newcom:`): they are what the
oracle prints and must be reproduced per tool.

`-h`, `-?` and `--help` print the tool's usage on stdout and exit 0; `--version` prints a
version line on stdout and exits 0. The exact texts are in each tool spec and in its
`01-help`/`02-version` transcripts. The version line format varies by tool.

---

## 3. The `.defaults` file

### 3.1 Location

Unless the tool's `-d <file>` option names a file, the tool looks for a file named
`.defaults` in the current directory, then in each parent directory up to the root, and
uses the first one found (`specs/core/foundation.md` §3.6). If none exists, no defaults
are read. A `-d` file that does not exist is silently ignored (no defaults, no error) in
every `new*` tool. (`defaults` itself reports a missing file; see `defaults.md`.)

For `newdm` the directory containing the `.defaults` file that was found (or the current
directory if none was found) is also the directory searched for SNS/BREX data modules
(`newdm.md` §4.6).

### 3.2 Formats

A `.defaults` file is either **XML** or **plain text**. The tool first tries to parse the
file as XML; if that fails, it reads it as text.

**XML form**: any root element; every *element child* of the root that has both an
`ident` and a `value` attribute is an entry `ident = value`. Other children (comments,
elements lacking either attribute) are ignored. The element name is not checked; the
canonical form is:

```xml
<?xml version="1.0"?>
<defaults>
  <default ident="modelIdentCode" value="EX"/>
  <default ident="responsiblePartnerCompany" value="Example Company Ltd"/>
</defaults>
```

**Text form**: one entry per line. Leading whitespace is skipped; the **key** is the first
run of non-whitespace characters; it is separated from the **value** by whitespace; the
value is the rest of the line (leading whitespace skipped). A line with no value (a key
alone) is ignored, as is an empty line. There is no comment syntax: a line such as
`# note` is the entry `#` = `note`, which matches no key and so has no effect. Trailing
spaces in a value are kept (only the line terminator is removed). Tabs and spaces are
both separators. (Exact trimming differs slightly per tool — e.g. `newupf` also trims
trailing whitespace — but no tool's observable behaviour differs for well-formed files.)

Upstream caps keys at 31 and values at 255 characters; the oracle does not truncate.

Unknown keys are ignored. When a key occurs more than once, the **first** occurrence
wins (later ones only fill a value that is still unset — which it no longer is).

### 3.3 Precedence

For every metadata field: a command-line option beats `.defaults`, which beats the
built-in fallback. Because the command line is parsed before `.defaults` is read, the
order of options does not matter. For each tool, its spec lists the keys it reads.
Keys common to most tools:

| key | meaning |
|---|---|
| `modelIdentCode` … (code components) | the object code parts (names per tool) |
| `languageIsoCode`, `countryIsoCode` | language (§4) |
| `issueNumber`, `inWork` | issue info |
| `securityClassification` | security classification |
| `responsiblePartnerCompany`, `responsiblePartnerCompanyCode` | RPC name and enterprise code |
| `originator`, `originatorCode` | originator name and code |
| `brex` | BREX data module code (§6.1) |
| `issue` | S1000D issue (§6) |
| `templates` | template directory (like `-%`) |
| `remarks` | remarks text (like `-m`) |
| `issueType` | `issueType` attribute (like `-z`) |
| `act` | ACT data module code (like `-a`) |
| `skillLevelCode` | skill level (like `-k`) |

An `issue` value in `.defaults` is validated exactly like `-$` in `newdm`, `newpm`,
`newddn`, `newimf`, `newsmc` (an unsupported value is a fatal error with the same message
and exit code). `newdm` and `newupf` fail with their `EXIT_BAD_ISSUE` code but print **no
message** for a bad `issue` default; `newcom` silently ignores an unsupported value (the
default issue 7 is used); `newdml` accepts any string (an unknown one produces an Issue 7
object; see `newdml.md`).

---

#### Explicitly empty option values

An option given with an empty value (`-m ""`) is not uniformly "not given". Confirmed
against the oracle field by field (Q-602):

| option(s) | an empty value … | tools |
|---|---|---|
| `-m` remarks | is a value: `<remarks><simplePara></simplePara></remarks>` (newdml: `<simplePara />`); `.defaults` `remarks` not used | all |
| `-z` issue type | is a value: `issueType=""`; `.defaults` not used | newdm, newpm, newcom, newdml, newsmc |
| `-k` skill | is a value: `skillLevelCode=""` (newdm keeps `skillLevel`; newsmc no `sk01`) | newdm, newsmc |
| `-V` info name variant | is a value: `<infoNameVariant></infoNameVariant>`; `.defaults`/`.dmtypes` not used | newdm |
| `-a` ACT | is a value, and a bad code (newdm exit 4, newpm/newsmc exit 3, silent) | newdm, newpm, newsmc |
| `-%` templates | is a value: `No schema <x> in template directory "".` | all |
| `-R`/`-r` default RPC | is a value: `enterpriseCode=""`, `<enterpriseName />` in the entries that carry the default RPC (checked for ICN entries) | newdml |
| `-#` code | means "not given" (newdm: a random code, like `-# -`; others: the missing-components error) | all |
| `-I` date | means "not given" (today's date) | all |
| everything else (`-b`, `-c`, `-n`, `-w`, `-L`, `-C`, `-t`, `-i`, `-r`, `-R`, `-o`, `-O`, `-s`, `-T`, `-S`, `-M`, …) | means "not given": `.defaults` and fallbacks fill it | all |

## 4. Language and country

`languageIsoCode` and `countryIsoCode` come from (in order) the `-L`/`-C` options, the
`.defaults` keys, then the `LANG` environment variable, then the fallbacks `und` / `ZZ`.

From `LANG`: the language is the part before the first `_` (or the whole value if there
is no `_`), truncated to 3 characters; the country is the part between the first `_` and
the next `.` (or the end), truncated to 2 characters. If `LANG` is unset or empty, or a
part is empty, the fallback is used for that part. Examples:

| `LANG` | language | country |
|---|---|---|
| unset / empty | `und` | `ZZ` |
| `fr_CA.UTF-8` | `fr` | `CA` |
| `C` | `C` → lower-cased `c` | `ZZ` |
| `en_US` | `en` | `US` |
| `german_Germany.1252` | `ger` | `Ge` → upper-cased `GE` |

After this, the language is **lower-cased** and the country **upper-cased** (invariant
culture) in the XML. In the **file name** the language is upper-cased: `_EN-US`.
(`newddn`, `newdml`, `newimf`, `newupf` have no language; `newupf` copies it from its
input.)

All transcripts under `specs/examples/` were captured with `LANG`, `LC_ALL` and
`LANGUAGE` **unset**, so a transcript without `-L`/`-C` expects `und`/`ZZ`. Run them the
same way.

---

## 5. Issue date

`-I <date>` sets `issueDate`'s `year`, `month` and `day` attributes. Without `-I` they
are **today's local date** (year in 4 digits, month and day zero-padded to 2). There is
no `.defaults` key and no environment variable for the date; **tests pin the date with
`-I`**, and every transcript does (except where noted in a `NOTE` file).

Parsing of `-I` is loose and differs by tool:

- **Split style** (`newdm`, `newpm`, `newddn`, `newdml`, `newimf`, `newsmc`): the value is
  split at every `-`. It must give at least 3 parts (`newdm`, `newddn`, `newsmc`) or
  exactly 3 parts (`newpm`, `newdml`, `newimf`), each non-empty (`newsmc` does not even
  require non-empty parts). Year = first part truncated to 4 characters, month = second
  part truncated to 2, day = third part truncated to 2. **No digit or range check**:
  `-I 20245-1-123x` gives `year="2024" month="1" day="12"` (`newdm/51-date-loose-parse`).
- **scanf style** (`newcom`): leading whitespace skipped; year = up to 4 non-whitespace
  characters, then a literal `-` must follow; month = up to 2 non-whitespace characters,
  then `-`; day = up to 2 non-whitespace characters. So `not-a-date` fails (`not-` is
  taken as the year and `a` is not `-`), and `20240-01-02` fails.

A bad date exits with the tool's `EXIT_BAD_DATE` code. Whether a message is printed
varies (`newdm`, `newpm`, `newddn`, `newsmc` print **nothing**; `newcom`, `newdml`,
`newimf` print `<prefix>: ERROR: Bad issue date: <value>`). The date is applied while
the metadata is being set, so no file is written.

---

## 6. S1000D issues

### 6.1 Names

`-$ <issue>` (and the `issue` default) take exactly one of these strings:

| string | issue | schema URL prefix written by the down-issue step |
|---|---|---|
| `7` | 7 (default for every tool) | (templates are issue 7) `http://www.s1000d.org/S1000D_7/xml_schema_flat/` |
| `6` | 6 | `http://www.s1000d.org/S1000D_6/xml_schema_flat/` |
| `5.0` | 5.0 | `http://www.s1000d.org/S1000D_5-0/xml_schema_flat/` |
| `4.2` | 4.2 | `http://www.s1000d.org/S1000D_4-2/xml_schema_flat/` |
| `4.1` | 4.1 | `http://www.s1000d.org/S1000D_4-1/xml_schema_flat/` |
| `4.0` | 4.0 | `http://www.s1000d.org/S1000D_4-0/xml_schema_flat/` |
| `3.0` | 3.0 | `http://www.s1000d.org/S1000D_3-0/xml_schema_flat/` |
| `2.3` | 2.3 | `http://www.s1000d.org/S1000D_2-3/xml_schema_flat/` |
| `2.2` | 2.2 | `http://www.s1000d.org/S1000D_2-2/xml_schema/` + mapped name (§10.6) |
| `2.1` | 2.1 | `http://www.s1000d.org/S1000D_2-1/xml_schema/` + mapped name |
| `2.0` | 2.0 | `http://www.s1000d.org/S1000D_2-0/xml_schema/` + mapped name |

Any other string (`4.3`, `5`, `6.0`, `4.0.1` …) is rejected with
`<prefix>: ERROR: Unsupported issue: <value>` and the tool's `EXIT_BAD_ISSUE` code.
Supported subsets: `newdm`, `newpm`, `newcom`, `newddn`, `newdml` — all eleven;
`newsmc`, `newupf` — 7, 6, 5.0, 4.2, 4.1; `newimf` — 7, 6, 5.0, 4.2. The issue is
validated at the moment the option is parsed.

Issues are ordered 2.0 < 2.1 < 2.2 < 2.3 < 3.0 < 4.0 < 4.1 < 4.2 < 5.0 < 6 < 7.

### 6.2 Default BREX per issue

Every built-in template refers, in `brexDmRef`, to the **Issue 6** default BREX
`S1000D-H-04-10-0301-00A-022A-D` (upstream still ships it so; kept). When the target
issue is older than 7, the tools replace that reference with the default BREX of the
target issue before down-issuing:

| issue | default BREX data module code |
|---|---|
| 7 | (none set: template value `S1000D-H-04-10-0301-00A-022A-D` stays) |
| 6 | `S1000D-H-04-10-0301-00A-022A-D` |
| 5.0 | `S1000D-G-04-10-0301-00A-022A-D` |
| 4.2 | `S1000D-F-04-10-0301-00A-022A-D` |
| 4.1 | `S1000D-E-04-10-0301-00A-022A-D` |
| 4.0 | `S1000D-A-04-10-0301-00A-022A-D` |
| 3.0, 2.3, 2.2 | `AE-A-04-10-0301-00A-022A-D` |
| 2.1, 2.0 | (none set) |

In `newdm`, `newcom`, `newddn`, `newdml`, `newimf` this happens **only if no BREX was
given** (`-b` or the `brex` default). In `newpm` and `newsmc` it happens **always**, so
for an older issue `-b` is silently overridden (upstream bug, reproduced; see the
`30-issue-matrix` transcripts). `newupf` sets no BREX at all. The S1000D-issued BREX data
modules themselves are in `specs/s1000d/default-brex/`.

### 6.3 Data module codes given to `-b` / `-a`

A BREX (`-b`) or ACT (`-a`) value is a data module code, optionally a file name: in
`newdm`, `newpm`, `newsmc` the directory part is dropped and a leading `DMC-` is removed
(so `-b DMC-EX-…_001-00_EN-US.XML` works); in `newcom`, `newddn`, `newdml`, `newimf` the
value is used as is (a `DMC-` prefix makes it invalid). The code is split at `-` into
fields: `MIC-SDC-SYS-<sub><subsub>-ASSY-<disassy><variant>-<info><infovariant>-<itemloc>`
with optional learn fields. The components written to the `dmCode` attributes are:
`modelIdentCode`, `systemDiffCode`, `systemCode`, `subSystemCode` (first character of
field 4), `subSubSystemCode` (second character), `assyCode`, `disassyCode` (first two
characters of field 6), `disassyCodeVariant` (the rest of field 6), `infoCode` (first
three characters of field 7), `infoCodeVariant` (the fourth character), `itemLocationCode`
(first character of field 8), plus `learnCode`/`learnEventCode` when present. Tools differ
in field-count and width checks (a value that fails exits with `EXIT_BAD_BREX_DMC`;
whether `Bad BREX data module code.` is printed is per tool) — see each tool spec. A
well-formed 8-field code is accepted by all of them.

---

## 7. Templates

Each tool has one built-in template per object type (`newdm` has 22, the others one).
They are **data**: the exact files are produced by `-~ <dir>` (`--dump-templates`), which
writes them into an *existing* directory and exits 0 (a missing directory is an error,
`EXIT_BAD_TEMPL_DIR`). Transcripts `*/NN-dump-template*` hold every template's bytes;
reproduce them byte for byte (all are Issue 7 objects with empty metadata attributes).

| tool | template file name(s) |
|---|---|
| newdm | `<schema>.xml` for each of 22 schemas (`newdm.md` §7) |
| newpm | `pm.xml` |
| newcom | `comment.xml` |
| newddn | `ddn.xml` |
| newdml | `dml.xml` |
| newimf | `icnmetadata.xml` |
| newsmc | `scormcontentpackage.xml` |
| newupf | `update.xml` |

`-% <dir>` (`--templates`, or the `templates` default) makes the tool read
`<dir>/<file name>` instead of the built-in template. If that file does not exist the tool
fails with `… No schema <name> in template directory "<dir>".` (newdml: `No schema dml
found in template directory "<dir>".`). A custom template is used as is — the tool only
sets the metadata it knows, at the element paths it expects; a template lacking a required
element makes the oracle crash (unhandled exception) rather than report an error. The
down-issue step (§10) is applied to custom templates too.

---

## 8. Output file names and destination

The file name is built from the object's code; the per-tool formats are in the tool specs
(e.g. `DMC-<MIC>-<SDC>-<SYS>-<SUB><SUBSUB>-<ASSY>-<DIS><DISV>-<INFO><INFOV>-<ILC>[-<LEARN><LEV>][_<ISSNO>-<INWORK>]_<LANG>-<COUNTRY>.XML`).
`-N` (`--omit-issue`) drops the `_<issueNumber>-<inWork>` part where the tool has it.

`-@ <path>` (`--out`):

- if `<path>` is an **existing directory**, the generated name is used inside it;
- otherwise `<path>` **is** the output file name (no `.XML` is added).

Before writing, if the target file exists and `-f` (`--overwrite`) was not given:
with `-q` (`--quiet`) the tool exits **0 silently without writing**; otherwise it prints
`<prefix>: ERROR: <name> already exists. Use -f to overwrite.` (where `<name>` is the
generated name, or `<dir>/<generated name>` with a directory `-@`, or the `-@` file name)
and exits with the tool's `EXIT_*_EXISTS` code.

`-v` (`--verbose`) prints the written file's name on stdout followed by a newline: the
generated name, `<dir>/<name>` for a directory `-@` (the directory exactly as given, then
`/`), or the `-@` file name.

---

## 9. Serialisation

### 9.1 Direct (Issue 7) output

The object is the template document with the metadata changed in place, and is written
with the shared serialiser of `specs/cli.md` §10. Consequences that show in every
transcript:

- `<?xml version="1.0" encoding="utf-8"?>` then a newline (the template has one), then the
  DOCTYPE re-spelled with brackets: a template's `<!DOCTYPE dmodule>` comes out as
  `<!DOCTYPE dmodule []>`; then a newline; the root element; and a final newline after the
  root end tag (the templates end with one). `icnmetadata.xml` has no DOCTYPE.
- All of the template's whitespace is kept. Every **removed** element (an unused
  `infoNameVariant`, `applicCrossRefTableRef`, `skillLevel`, `remarks` …) leaves its
  surrounding indentation behind: an empty line consisting of the original indentation
  spaces (e.g. a line of 10 spaces in `dmTitle`, 6 spaces in `dmStatus`).
- Empty elements are written `<x />`. An element whose text was set to the empty string
  is written `<x></x>` (e.g. `<techName></techName>` when there is no tech name).
- **New** elements are inserted with **no** whitespace around them: setting an RPC name on
  a `<responsiblePartnerCompany/>` gives
  `<responsiblePartnerCompany enterpriseCode="12345"><enterpriseName>RPC Name</enterpriseName></responsiblePartnerCompany>`;
  remarks give `<remarks><simplePara>A remark</simplePara></remarks>`.
- Attributes keep the template's order; an attribute that the template lacks is appended
  after the existing ones (e.g. `learnCode`, `issueType`, `enterpriseCode`).

### 9.2 Down-issued output

When §10 runs, the result document is produced differently, which changes the bytes:

- **Fresh-document tools** (`newdm`, `newcom`, `newddn`, `newdml`, `newimf`, `newsmc`):
  the transformed tree replaces the whole document. Output starts
  `<?xml version="1.0" encoding="utf-8"?>` **immediately followed by the root start tag**
  (no newline, **no DOCTYPE**), and the file **ends with the root end tag and no newline**.
- **Re-rooted tools** (`newpm`, `newupf`): only the root element is replaced; the prolog
  is kept, so the output has the declaration, newline, `<!DOCTYPE pm []>`, newline, root…
  and, like direct output, **ends with the template's final newline**.
- In the transformed root start tag, **attributes come before namespace declarations**:
  `<dmodule xsi:noNamespaceSchemaLocation="…" xmlns:dc="…" xmlns:rdf="…" xmlns:xlink="…" xmlns:xsi="…">`.
- Whitespace text nodes are kept wherever a rule copies "all child nodes"; they disappear
  where a rule rebuilds an element from selected children (e.g. `dmTitle` at 4.x comes out
  on one line: `<dmTitle><techName>T</techName><infoName>Description, Var</infoName></dmTitle>`).

The `30-issue-matrix` / `60-issue-*` transcripts show every case byte for byte.

---

Empty elements in re-rooted output: where the output is re-rooted (newpm and newupf
down-issued; newdml always, because of its sort, newdml.md §4.7), an element whose only
content was set to the empty string is written `<x />` (e.g. `<pmTitle />`, `<pmtitle />`
at 3.0); in fresh-document output it stays `<x></x>` (Q-602).

## 10. The down-issue transformation

The down-issue step is an XSLT 1.0 transformation, one per target issue, shared by all
tools (`newupf` uses identical copies for 6, 5.0, 4.2, 4.1). They are described here as
rules. Each is an **identity copy** of the whole document (every element, attribute,
text, comment and PI copied as is) **plus** the rules listed for that issue. Rules match
anywhere in the document unless a parent is named (`A/B` = a `B` whose parent is `A`); a
more specific rule beats a general one (`isolationProcedure/closeRqmts` beats
`closeRqmts`, `dmlEntry/dmRef` beats `dmRef`, `ddn/identAndStatusSection` beats
`identAndStatusSection`, …). The transformation is applied once, from Issue 7 straight to
the target (there is no chaining).

### 10.1 The schema location (all targets)

The root's `xsi:noNamespaceSchemaLocation` becomes `<target prefix>` (§6.1) followed by
**the part of the old value after** `http://www.s1000d.org/S1000D_7/xml_schema_flat/`. If
the old value does not start with that prefix (e.g. a custom `-s` schema), the part after
it is empty and the new value is the bare prefix:
`-s http://example.com/my.xsd -$ 4.2` → `http://www.s1000d.org/S1000D_4-2/xml_schema_flat/`.
For 2.2/2.1/2.0 see §10.6.

### 10.2 Issue 6 and 5.0

Only §10.1.

### 10.3 Issues 4.2 and 4.1

§10.1, plus:

- **`dmTitle`** (anywhere, including `dmTitle` copied into references) is rebuilt with its
  attributes and only its `techName` and `infoName` children, in document order; all
  other children (including whitespace and `infoNameVariant`) are dropped.
- **`infoName`** is copied, and if its parent `dmTitle` has an `infoNameVariant`, the text
  `, ` followed by the variant's content is appended inside it:
  `<infoName>Description, Var</infoName>`. (A variant without an `infoName` is lost.)

### 10.4 Issue 4.0

§10.3, plus:

| matched | becomes |
|---|---|
| `commentStatus` | `commentStatus` with **no attributes** and only these children, in this order: `security`, `commentPriority`, `commentResponse`, `commentRefs` (no whitespace between them; `brexDmRef`, `remarks` dropped) |
| `ddnStatus` | `ddnStatus` with only `security`, `authorization` |
| `dmlStatus` | `dmlStatus` with only `security` |
| `pmStatus` | `pmStatus` with only `security`, `responsiblePartnerCompany`, `applic`, `qualityAssurance` |
| `dmlEntry` | renamed `dmEntry` (attributes and children kept) |
| `catalogSeqNumber` | copied with attributes `id`, `changeMark`, `changeType`, `reasonForUpdateRefIds` (those present), then a new `catalogSeqNumberValue` (below), then `indenture`, `securityClassification`, `commercialClassification`, `caveat`; then all children. Other attributes are dropped. |
| `catalogSeqNumberRef` | copied with `id`, `changeMark`, `changeType`, `reasonForUpdateRefIds`, `initialProvisioningProjectValue`, `responsiblePartnerCompanyCode`, `authorityName`, `authorityDocument`, `securityClassification`, `commercialClassification`, `caveat`, then `catalogSeqNumberValue`, then `itemSeqNumberValue`; then all children |
| `itemSeqNumber` | renamed `itemSequenceNumber`: all its attributes, then its `quantityPerNextHigherAssy` children, then the result of its `partRef` children (below), then the fixed content `<partIdentSegment><descrForPart/></partIdentSegment><locationRcmdSegment><locationRcmd><service/><sourceMaintRecoverability/></locationRcmd></locationRcmdSegment>`. Other children are dropped. |
| `partRef` | replaced by the result of its attributes: `manufacturerCodeValue` → element `manufacturerCode`, `partNumberValue` → element `partNumber` (see §10.7 for their content) |

`catalogSeqNumberValue` is the concatenation: `systemCode`+`subSystemCode`+
`subSubSystemCode`+`assyCode` if **all four** attributes are present, else six spaces;
then `figureNumber`; then `figureNumberVariant` or one space; then `item`; then
`itemVariant` or one space. Values are preserved. (With the `ipd` template:
`catalogSeqNumberValue="      01 000 "`.)

### 10.5 Issue 3.0 (and the base for 2.x)

§10.1, plus a renaming to the pre-4.0 vocabulary. In the table, "content: all" means the
new element gets the old element's attributes and all child nodes (whitespace kept);
"content: children" means child nodes only (attributes dropped); a list means only those
children, in that order (no whitespace); "—" means the matched node is **removed**.

**Identification and status**

| matched | becomes | content |
|---|---|---|
| `identAndStatusSection` | `idstatus` | children |
| `dmAddress` | `dmaddres` | children |
| `dmIdent` | (no element of its own) | `<dmc>` containing its `dmCode`, then the sibling `dmAddressItems/dmTitle`, its `issueInfo`, the sibling `dmAddressItems/issueDate`, its `language` |
| `dmAddressItems` | — | (its content was pulled up by `dmIdent`) |
| `dmCode` | `avee` | its attributes, each turned into an element (below), in attribute order |
| `@modelIdentCode` → `modelic`, `@systemDiffCode` → `sdc`, `@systemCode` → `chapnum`, `@subSystemCode` → `section`, `@subSubSystemCode` → `subsect`, `@assyCode` → `subject`, `@disassyCode` → `discode`, `@disassyCodeVariant` → `discodev`, `@infoCode` → `incode`, `@infoCodeVariant` → `incodev`, `@itemLocationCode` → `itemloc` | element | §10.7 |
| `issueInfo` | `issno` | its attributes (renamed: `issueNumber` → `issno`, `inWork` → `inwork`), its children, then — if the document has a `dmStatus` with `issueType` — attribute `type` |
| `dmTitle` | `dmtitle` | attributes, `techName`, `infoName` |
| `techName` | `techname` | all |
| `infoName` | `infoname` | all, plus `, <variant>` as in §10.3 |
| `infoNameVariant` | (text only, inside `infoname`) | |
| `issueDate` | `issdate` | all |
| `language` | `language` | attributes renamed `languageIsoCode` → `language`, `countryIsoCode` → `country` |
| `dmStatus` | `status` | children (its `issueType` moves to `issno/@type`) |
| `sourceDmIdent` | `srcdmaddres` | `<dmc>` with its `dmCode`, then `issueInfo`, `language` |
| `security` | `security` | attribute `securityClassification` → `class`; `commercialClass` → `commcls` |
| `responsiblePartnerCompany` | `rpc` | attribute `rpcname` = text of its `enterpriseName`, then the content of `@enterpriseCode` as text (§10.7) |
| `originator` | `orig` | attribute `origname` = text of its `enterpriseName`, then `@enterpriseCode` as text |
| `applicCrossRefTableRef` | `actref` | all |
| `brexDmRef` | `brexref` | all |
| `dmRef` | `refdm` | attributes, then its `dmRefIdent` only (`dmRefAddressItems` dropped) |
| `dmRefIdent` | (none) | its `dmCode`, `issueInfo`, the sibling `dmRefAddressItems/dmTitle`, `language` |
| `qualityAssurance` | `qa` | all |
| `unverified` | `unverif` | empty |
| `displayText` | `displaytext` | all |
| `simplePara` | `p` | all |
| `skillLevel` | `skill` | all; attribute `skillLevelCode` → `skill` |

**Content**

| matched | becomes | content |
|---|---|---|
| `description` | `descript` | children |
| `procedure` → `proced`, `preliminaryRqmts` → `prelreqs`, `reqCondGroup` → `reqconds`, `reqSupportEquips` → `supequip`, `reqSupplies` → `supplies`, `reqSpares` → `spares`, `reqSafety` → `safety`, `mainProcedure` → `mainfunc`, `closeRqmts` → `closereqs`, `proceduralStep` → `step1` | | all |
| `noConds` → `noconds`, `noSupportEquips` → `nosupeq`, `noSupplies` → `nosupply`, `noSpares` → `nospares`, `noSafety` → `nosafety` | | empty |
| `faultIsolation` → `afi`, `faultIsolationProcedure` → `afi-proc`, `isolationProcedure` → `isoproc`, `isolationMainProcedure` → `isolatep`, `isolationProcedureEnd` → `isoend` | | all |
| `isolationProcedure/closeRqmts` | `closetxt` | empty |
| `snsRules`, `nonContextRules` | — | |
| `contextRules` | `contextrules` | all |
| `applicCrossRefTable` → `act`, `condCrossRefTable` → `cct`, `productCrossRefTable` → `pct` | | all |
| `dmSeq` → `dm-seq`, `dmNode` → `dm-node` | | all |
| `illustratedPartsCatalog` | `ipc` | all |
| `catalogSeqNumber` | `csn` | attribute `csn` = the value of §10.4, then `indenture` → attribute `ind`, then children (other attributes dropped) |
| `catalogSeqNumberRef` | `csnref` | attribute `refcsn` = the §10.4 value, then `itemSeqNumberValue` → attribute `refisn`, then children |
| `itemSeqNumber` | `isn` | all (attribute `itemSeqNumberValue` → `isn`), then the fixed `<applics><applic><displaytext><p>All</p></displaytext></applic></applics>` |
| `quantityPerNextHigherAssy` | `qna` | all |
| `partRef` | (none) | its attributes: `manufacturerCodeValue` → element `mfc`, `partNumberValue` → element `pnr` |
| `crew` → `acrw`, `crewRefCard` → `frc`, `maintPlanning` → `schedule`, `inspectionDefinition` → `definspec`, `wiringData` → `wrngdata`, `wiringFields` → `wrngflds`, `techRepository` → `techrep` | | all |

**Publication modules**

| matched | becomes | content |
|---|---|---|
| `pmAddress` | `pmaddres` | its `pmIdent/pmCode`, `pmAddressItems/pmTitle`, `pmIdent/issueInfo`, `pmAddressItems/issueDate`, `pmIdent/language` |
| `pmCode` | `pmc` | attributes as elements: `modelIdentCode` → `modelic`, `pmIssuer` → `pmissuer`, `pmNumber` → `pmnumber`, `pmVolume` → `pmvolume` |
| `pmIdent`, `pmRefIdent` | (none) | its `pmCode` only |
| `pmTitle` | `pmtitle` | children |
| `pmStatus` | `pmstatus` | `security`, `responsiblePartnerCompany`, `originator`, `applicCrossRefTableRef` — or, if there is none, the fixed `<actref><refdm/></actref>` — then `applic`, `qualityAssurance` |
| `pmEntry` | `pmentry` | all |
| `pmEntryTitle` | `title` | all |
| `pmEntry/dmRef/dmRefIdent` | (none) | `<dmc>` with its `dmCode`, then (relative to the `dmRef`) `dmAddressItems/dmTitle`, its `issueInfo`, `dmAddressItems/issueDate`, its `language`. (A 4.x+ `dmRef` has `dmRefAddressItems`, not `dmAddressItems`, so its title and date are not carried over.) |

**Comments**

| matched | becomes | content |
|---|---|---|
| `comment/identAndStatusSection` | `cstatus` | all |
| `commentAddress` | (none) | `commentIdent/commentCode`, `commentAddressItems/issueDate`, `commentIdent/language`, `commentAddressItems/commentOriginator` (the `commentTitle` is dropped) |
| `commentCode` | `ccode` | attributes as elements: `modelIdentCode` → `modelic`, `senderIdent` → `sendid`, `yearOfDataIssue` → `diyear`, `seqNumber` → `seqnum`; `commentType` → `<ctype type="<value>"/>` (value **kept**) |
| `commentStatus` | (none) | `security`, `commentPriority`, `commentResponse`, `commentRefs` |
| `commentPriority` | `priority` | attributes only: `commentPriorityCode` → `cprio` |
| `commentResponse` | `response` | attributes only: `responseType` → `rsptype` |
| `commentOriginator` → `corig`, `dispatchAddress` → `dispaddr`, `commentRefs` → `crefs`, `commentContent` → `ccontent` | | all |
| `enterprise/enterpriseName` | `ent-name` | all |
| `noReferences` | `cnorefs` | empty |

**DDNs**

| matched | becomes | content |
|---|---|---|
| `ddn/identAndStatusSection` | (none) | `ddnAddress/ddnIdent/ddnCode`, `ddnAddress/ddnAddressItems/issueDate`, `ddnStatus/security`, `ddnAddress/ddnAddressItems/dispatchTo`, `…/dispatchFrom`, `ddnStatus/authorization` |
| `ddnCode` | `ddnc` | attributes as elements: `modelIdentCode` → `modelic`, `senderIdent` → `sendid`, `receiverIdent` → `recvid`, `yearOfDataIssue` → `diyear`, `seqNumber` → `seqnum` |
| `dispatchTo` → `dispto`, `dispatchFrom` → `dispfrom`, `authorization` → `authrtn`, `deliveryList` → `delivlst`, `dispatchFileName` → `ddnfilen` | | children |
| `ddnContent`, `deliveryListItem` | (none) | children |

**DMLs**

| matched | becomes | content |
|---|---|---|
| `dml/identAndStatusSection` | (none) | `dmlAddress/dmlIdent/dmlCode`, `dmlAddress/dmlIdent/issueInfo`, `dmlAddress/dmlAddressItems/issueDate`, `dmlStatus/security` |
| `dmlCode` | `dmlc` | attributes as elements: `modelic`, `sendid`, `dmlType` → `<dmltype type="<value>"/>` (value kept), `diyear`, `seqnum` |
| `dmlContent` | (none) | children |
| `dmlEntry` | `dmentry` | children (attributes such as `issueType` dropped) |
| `dmlEntry/dmRef` | `addresdm` | `<dmc>` with `dmRefIdent/dmCode`, then (relative to the `dmRef`) `../dmAddressItems/dmTitle`, `issueInfo`, `../dmAddressItems/issueDate`, `language` — for 4.x+ input these do not exist, so in practice only `<dmc>` |

### 10.6 Issues 2.3, 2.2, 2.1, 2.0

**2.3** = 3.0 with these changes: `applicCrossRefTableRef` is **removed**;
`sourceDmIdent` has no rule (identity copy, its children still processed);
`itemSeqNumber` appends `<applics><applic/></applics>` instead of the 3.0 content;
`pmStatus` has only `security`, `responsiblePartnerCompany`, `originator`,
`qualityAssurance`; and every **`applic`** element becomes an empty `<applic/>`.

**2.2** = 2.3 with these changes:

- Schema location: `http://www.s1000d.org/S1000D_2-2/xml_schema/` followed by the mapped
  name of the Issue 7 schema file (the part after the Issue 7 prefix): `brex.xsd` →
  `dm/brexSchema.xsd`, `crew.xsd` → `dm/crewSchema.xsd`, `descript.xsd` →
  `dm/descriptSchema.xsd`, `fault.xsd` → `dm/faultSchema.xsd`, `ipd.xsd` →
  `dm/ipdSchema.xsd`, `proced.xsd` → `dm/procedSchema.xsd`, `process.xsd` →
  `dm/processSchema.xsd`, `schedul.xsd` → `dm/schedulSchema.xsd`, `wrngdata.xsd` →
  `dm/wrngdataSchema.xsd`, `wrngflds.xsd` → `dm/wrngfldsSchema.xsd`, `comment.xsd` →
  `comment/commentSchema.xsd`, `ddn.xsd` → `ddn/ddnSchema.xsd`, `dml.xsd` →
  `dml/dmlSchema.xsd`, `pm.xsd` → `pm/pmSchema.xsd`; any other name → nothing (bare
  prefix).
- `dmRefIdent`: no `language`.
- `faultIsolation` → `afi` starts with the fixed `<fault fcode="000"/><describe><fdesc/></describe>`
  before its own content.
- `faultIsolationProcedure`: no element of its own (content only).
- `itemSeqNumber` → `isn` with no extra content.
- `partRef`: after `mfc`/`pnr`, the fixed `<pas><dfp/></pas><ces><srv/><smr/></ces>`.

**2.1** = 2.2 with these changes: no `brex.xsd` mapping (bare prefix); `brexDmRef` is
**removed**; `closeRqmts` (not inside `isolationProcedure`) → empty `<closeup/>`; `dmNode`
→ empty `<dm-node/>`; `commentAddress` has no `language`; and `content` gets a rule: a
`content` that is a child of `dmodule` becomes `content` beginning with the fixed
`<refs><norefs/></refs>`, then its attributes and children (other `content` elements:
plain copy).

**2.0** = 2.1 with one change: `ddn/identAndStatusSection` emits the fixed
`<issno issno="000" inwork="01"/>` right after the `ddnc`.

### 10.7 Values carried by renamed attributes — an oracle defect

Wherever a rule above turns an **attribute** into an element or into an attribute of a
different name *by processing the attribute's content* (all the `dmCode`/`pmCode`/
`commentCode`/`ddnCode`/`dmlCode` component elements, `issno`/`inwork`/`type`,
`language`/`country`, `class`, `commcls`, `cprio`, `rsptype`, `skill`, `ind`, `isn`,
`refisn`, the RPC/originator enterprise code text, `manufacturerCode`/`partNumber`/`mfc`/
`pnr`), the stylesheet's intent (and upstream libxslt's behaviour) is to carry the
attribute's value. In the oracle the value is **lost**: the element is empty and the
attribute value is the empty string:

```
<dmc><avee><modelic /><sdc /><chapnum />…<itemloc /></avee></dmc>…<issno issno="" inwork="" type="" />…<language language="" country="" />
<security class="" />
```

Values *are* kept where the rule reads them directly: `catalogSeqNumberValue`/`csn`/
`refcsn`, `ctype/@type`, `dmltype/@type`, `rpcname`/`origname` (taken from element text),
and all element-to-element renames. The `60-issue-3.0-*` … `2.0` transcripts show this.
The clean room must decide whether to reproduce the loss (byte parity with the oracle) or
carry the values (upstream intent); record the choice.

A related crash: a data module with `learnCode`/`learnEventCode` down-issued to 3.0 or
earlier makes the oracle abort with an unhandled exception (the learn attributes are
copied onto `avee` after element children were added), exit code 134 on Linux, and no file
is written (`newdm/62-learn-code-downgrade-crash`).

---

## 11. Known deviations shared by the family

1. **No interactive prompting** in `newdm`, `newpm`, `newddn`, `newdml`, `newsmc`: `-p`
   is accepted and ignored. `newcom` and `newimf` do prompt (they read answers from
   stdin; see their specs).
2. Field widths that upstream enforces with fixed buffers (e.g. 14-character model ident
   codes) are mostly not enforced; exceptions are listed per tool.
3. Upstream's libxml2 parser options (`--dtdload`, `--net`, …) are not accepted.
4. §6.2: `newpm`/`newsmc` override `-b` for older issues (upstream bug).
5. §10.7: renamed attribute values lost; learn-code crash.

---

## 12. How the transcripts were made

Each `specs/examples/<tool>/<NN>-<name>/` holds the input files, `cmd` (run with `bash`
in a copy of that directory, `s1kd` being the program under test), `expected.stdout`,
`expected.stderr`, `expected.exit` (the exit status of the **last** command in `cmd`),
and `expected-files/` with every file the command **created or changed** (path relative
to the directory). Environment: `LANG`, `LC_ALL`, `LANGUAGE` unset; no `.defaults`,
`.dmtypes`, `.fmtypes` or `.brexmap` in any ancestor directory of the run directory. Some
`cmd` files run several commands; `echo "quiet=$?"` lines record intermediate exit codes.
A `NOTE` file explains any part of a transcript that is not stable.
