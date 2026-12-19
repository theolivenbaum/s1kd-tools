# s1kd-validate

## 1. Purpose

Validates CSDB objects: well-formedness, the S1000D ID/IDREF integrity checks that
XSD validation does not express on un-namespaced attributes, and XML Schema (XSD)
validation against the schema the object names (or one given with `-s`). Reports
through messages on stderr, optional filename lists, an optional XML report and an
optional summary.

Program name in messages: `validate: `. Version line:
`s1kd-validate (s1kd-tools) 4.3.3`.

## 2. Synopsis and options

```
s1kd validate [options] [<object>...]
```

### 2.1 Parsing

* Whole-argument matching: no bundling (`-xT` → unknown option), no `--opt=value`,
  no `--`.
* Value options (`-s`, `-X`) consume the next argument; missing →
  `validate: ERROR: <opt> requires an argument` (`<opt>` exactly as typed), exit 1.
* Other arguments starting with `-` and longer than 1 char:
  `validate: ERROR: Unknown option: <arg>`, exit 1. `-` is an operand (stdin).
* `-h`/`-?`/`--help` → help on stdout, exit 0; `--version` → version line, exit 0
  (both immediate).

### 2.2 Options

| option | effect |
|---|---|
| `-e`, `--ignore-empty` | An object that cannot be read or parsed is silently ignored (no message, no report entry, not an error). |
| `-F`, `--valid-filenames` | Print the path of each valid object. |
| `-f`, `--filenames` | Print the path of each invalid object. (`-f`/`-F`: last wins.) |
| `-l`, `--list` | Operands are list files (§3). |
| `-o`, `--output-valid` | Print each valid object to stdout (§5). |
| `-q`, `--quiet` | No messages at all. |
| `-s`, `--schema <path>` | Validate every object against this schema instead of the one it names. |
| `-T`, `--summary` | Print a summary to stderr at the end (§5.3). |
| `-v`, `--verbose` | Also print a SUCCESS/FAILED line per object. (`-q`/`-v`: last wins.) |
| `-X`, `--exclude <URI>` | Before checking, remove every element in namespace `<URI>` (with its subtree). Repeatable. |
| `-x`, `--xml` | Print the XML report to stdout. |
| `-8`, `--deep-copy-nodes` | Implies `-x`; report `object` copies are deep (§5.2). |
| `-^`, `--remove-deleted` | Remove `change="delete"`/`changeType="delete"` elements before checking (`specs/core/foundation.md` §2.5). |

The libxml2 parser options (`--dtdload`, `--huge`, …, `--xml-catalog`) are **not**
accepted (unknown option).

### 2.3 Exact help output

```
Usage: s1kd-validate [-s <path>] [-X <URI>] [-F|-f] [-o|-x] [-elqTv8^h?] [<object>...]

Options:
  -e, --ignore-empty     Ignore empty/non-XML documents.
  -F, --valid-filenames  List valid files.
  -f, --filenames        List invalid files.
  -h, -?, --help         Show help/usage message.
  -l, --list             Treat input as list of filenames.
  -o, --output-valid     Output valid CSDB objects to stdout.
  -q, --quiet            Silent (no output).
  -s, --schema <path>    Validate against the given schema.
  -T, --summary          Print a summary of the check.
  -v, --verbose          Verbose output.
  -X, --exclude <URI>    Exclude namespace from validation by URI.
  -x, --xml              Output an XML report.
  -8, --deep-copy-nodes  The XML report will include a deep copy of invalid nodes.
  -^, --remove-deleted   Validate with elements marked as "delete" removed.
      --version          Show version information.
  <object>               Any number of CSDB objects to validate.
```

(Byte-exact in `specs/examples/validate/04-misc-errors/expected.stdout`.)

## 3. Inputs

* Operands are object files, processed in order. No operand → one object from stdin
  (path `-`); no operand with `-l` → stdin is a **list**.
* List file: each line, cut at the first tab, trailing CR/LF removed, non-empty →
  an object path. Unreadable list: `validate: ERROR: Could not read list file: <file>`
  (printed even with `-q`), contributes no error, processing continues.
* Each object is read as text and parsed (whitespace preserved, DTD internal subset
  parsed). The raw text is kept for line numbers.

## 4. Behaviour per object

### 4.1 Read

If the file cannot be read or parsed:
* with `-e`: ignored completely, counts 0;
* otherwise: `validate: ERROR: <path>: <message>` (unless `-q`), where `<message>` is
  the .NET exception message — e.g. `Data at the root level is invalid. Line 1, position 1.`,
  `Root element is missing.`, `Could not find file '<absolute path>'.` (the absolute
  path of the missing file). In the report: a `document` with one `error` whose
  `line` is the parser's line number (0 for I/O errors) and whose message is the
  first line of the exception message. Counts as an error. No `-f` line and no `-v`
  `FAILED` line are printed for such an object (Q-101).

### 4.2 Pre-processing

On the parsed tree, in this order: `-X` namespace stripping (each URI in order), then
`-^`. Line numbers always refer to the **original** text (§4.6). The `-o` copy is
taken before pre-processing.

### 4.3 ID / IDREF checks

1. **IDREF attributes** — every attribute named one of
   `applicMapRefId`, `applicRefId`, `condRefId`, `condTypeRefId`, `conditionidref`,
   `condtyperef`, `dependencyTest`, `derivativeClassificationRefId`,
   `internalRefId`, `nextActionRefId`, `refapplic`, `refid`, `xrefid`
   (anywhere in the document) whose value is not equal to the value of **any**
   attribute named `id` anywhere in the document. Each such attribute, in document
   order (the attributes of the union, ordered by document position), produces
   `validate: ERROR: <path> (<line>): No matching ID for '<value>'.`
2. **IDREFS attributes** — every attribute named `applicRefIds`, `cautionRefs`,
   `controlAuthorityRefs`, `reasonForUpdateRefIds` or `warningRefs`: split on spaces
   (empty tokens dropped); each token for which no **element** has `id` equal to it
   produces the same message with that token, in attribute order then token order.

`<line>` is the line of the attribute's owner element (§4.6). Any finding makes the
object invalid. Report entries: one `error` per message, with an `object` (§5.2).

### 4.4 Which schema

The schema reference is `-s <path>` if given, else the root element's
`xsi:noNamespaceSchemaLocation` (namespace
`http://www.w3.org/2001/XMLSchema-instance`). If that is empty/absent:
`validate: ERROR: <path> has no schema.` (unless `-q`) and the object is invalid;
**processing of this object stops here** — no SUCCESS/FAILED line, no `-f`/`-F`
line, no `-o` output, nothing more in its report entry.

The reference is mapped to a **local file**, with no network access and no cache:

1. if it names an existing file (relative to the cwd, or absolute) → that file;
2. else if it is an absolute URI: a `file:` URI → its local path if it exists; any
   other URI (e.g. `http://www.s1000d.org/S1000D_5-0/xml_schema_flat/descript.xsd`)
   → a file **in the current working directory** with the URL's last path segment as
   name (`descript.xsd`) if it exists;
3. otherwise the schema is *unavailable*.

The schema file is compiled as a no-namespace XSD; its `xs:import`/`xs:include`
`schemaLocation`s resolve relative to the schema file (so the S1000D flat schemas
need their siblings `xlink.xsd`, `rdf.xsd`, `dc.xsd` beside them; the
`http://www.w3.org/2001/xml.xsd` import is **fetched from the network** by the oracle,
whose schema compiler uses a URL-capable resolver for imports; offline, compilation of
any S1000D flat schema fails). A schema that cannot be compiled is also *unavailable*,
with the compiler's message as reason.

*Clean-room decision (Q-100):* the reimplementation does not use the network; it answers
that one URL with a local schema declaring the `xml:` attributes. This gives the same
result as the oracle when the network is available and a working validator when it is
not. Imports of any other remote URL are not fetched.

So the clean room's official schemas (`specs/s1000d/schemas/<issue>/xml_schema_flat/`,
created by `specs/s1000d/fetch-schemas.sh`) are used either with
`-s specs/s1000d/schemas/S1000D_5-0/xml_schema_flat/descript.xsd` or by copying
`descript.xsd` and its imports into the working directory
(`specs/examples/validate/03-schema-validation`, `11-cwd-schema-mirror`).

**Unavailable** schema: `validate: WARNING: <path>: schema unavailable (<ref>): <reason>`
(unless `-q`) where `<reason>` is `schema is not locally resolvable` or the compile
error message (e.g. `Reference to undeclared attribute group 'http://www.w3.org/1999/xlink:XLINKATT'.`
when only `descript.xsd` is present). This is **not** an error: the object's validity
is then decided by §4.3 alone. Report: `<schemaUnavailable schema="<ref>" reason="<reason>" />`.

### 4.5 XSD validation

The (pre-processed) tree is serialised with the shared serialiser
(`specs/cli.md` §10: `<?xml version="1.0" encoding="utf-8"?>` replacing the original
declaration, original whitespace text kept, attributes re-written on one line with
single spaces, empty elements `<x />`) and that text is validated by the .NET
`System.Xml` XSD validator (validating `XmlReader`, schema validation with warnings
reported, default settings otherwise — in particular DTDs prohibited). Every
validation event produces
`validate: ERROR: (<line>): <message>` (no path!) and a report `error` (no `object`),
where `<line>` is the event's line **in the re-serialised text** (so it differs from
the source line when a start tag spanned several lines) and `<message>` is the .NET
message verbatim, e.g.

```
validate: ERROR: (3): The element 'dmodule' has invalid child element 'content'. List of possible elements expected: 'Description' in namespace 'http://www.w3.org/1999/02/22-rdf-syntax-ns#' as well as 'identAndStatusSection'.
validate: ERROR: (6): Reference to undeclared ID is 'rfu2'.
```

The XSD's own ID/IDREF errors are reported at the end, in the validator's order (the
transcript shows reverse order), so an object with dangling references gets both the
§4.3 messages and these. Warnings print the same way (prefix `ERROR` too) but only
errors make the object invalid. A parser exception during validation prints
`validate: ERROR: <message>` (no line) and makes it invalid — this is what happens to
**every object that has a DOCTYPE** (`For security reasons DTD is prohibited in this XML document. …`,
report line 0), because the re-serialised text keeps the DOCTYPE — a known bug
(`specs/examples/validate/10-doctype-bug`); the fossig and s1000d-spec samples all
have DOCTYPEs and therefore all fail schema validation in the oracle.

The clean room should use the same .NET validator to reproduce messages exactly.

### 4.6 Line numbers (IDREF findings)

The line of an element is the 1-based line, in the original source text, on which
its start tag **ends** (the `>` or `/>`; a `>` inside a quoted attribute value does
not count) — libxml2's convention, `specs/core/foundation.md` §4. Example:
`<internalRef internalRefId="p2"` on line 5 and `internalRefTargetType="irtt07"/>` on
line 6 → line 6.

### 4.7 Finishing the object

Valid = no read error, no §4.3 finding, a schema reference present, and (if the
schema was available) no validation error.

* `-o` and valid: the pre-processing copy serialised (shared serialiser) to stdout,
  **no trailing newline** added (a newline after the root only if the source had one).
* `-v` (and not `-q`): `validate: FAILED: <path> fails to validate against schema <ref>`
  or `validate: SUCCESS: <path> validates against schema <ref>` (no final period;
  `<ref>` as in §4.4, i.e. the `-s` value or the URL).
* `-f` and invalid / `-F` and valid: `<path>\n` on stdout.

## 5. Outputs

### 5.1 Order

Per object: stderr messages as they arise (read error; IDREF findings; no-schema /
unavailable / validation messages; FAILED/SUCCESS), stdout `-o` document, `-f`/`-F`
line. After all objects: the `-x` report on stdout, then the `-T` summary on stderr.

### 5.2 XML report (`-x`, `-8`)

Serialised with the shared serialiser and followed by `\n`:

```
<?xml version="1.0" encoding="utf-8"?><s1kdValidateReport><document path="dm.xml"><error line="6"><message>No matching ID for 'p2'.</message><object xpath="/dmodule[1]/content[1]/description[1]/para[1]/internalRef[1]/@internalRefId"><internalRef internalRefId="p2" internalRefTargetType="irtt07" /></object></error>…<schemaUnavailable schema="…" reason="…" /></document></s1kdValidateReport>
```

* One `document` per object that was read (and per read failure without `-e`), in
  order, `path` = the operand.
* `error` serialises as `<error line="N"><message>TEXT</message>…</error>`. For IDREF
  findings an `object` child follows: `xpath` = `XmlUtils.XPathOf(attribute)`
  (ending `/@name`, `specs/core/foundation.md` §2.4) and a copy of the owner element —
  shallow (element + attributes, no children) normally, deep with `-8`.
* `schemaUnavailable` as in §4.4, after the IDREF errors.
* Report `error` for validation events: `line` and `message`, no `object`. Messages
  are cut at the first newline.

### 5.3 Summary (`-T`)

Computed from the report (built internally even without `-x`), written to stderr:

```
Total documents checked: <D>
Total errors: <E>
Total documents that pass the check: <P>
Total documents that fail the check: <F>
Percentage passed: <floor(P/D*100)>%
Percentage failed: <ceiling(F/D*100)>%
```

D = number of `document` entries; E = number of `error` entries; F = documents with
at least one `error`; P = D − F. Only the first line when D = 0. Note "fail" here
means "has a report error", which differs from validity: a document with no schema
reference and no IDREF findings is invalid (exit 1) but counts as passed.

## 6. Exit codes

| code | when |
|---|---|
| 0 | every object valid (also: only ignored `-e` failures; unreadable list files) |
| 1 | at least one invalid object; also bad/unknown option, missing option argument |

(Upstream defines 2 "max schemas" and 3 "missing schema"; the oracle never returns
them.)

## 7. Built-in data and stylesheets

None needed: the summary is computed directly (the original embeds upstream's
`stats.xsl`, a text-output XSLT that computes exactly the six lines of §5.3).

## 8. Known deviations / bugs

1. Schemas are never fetched; a remote URL resolves only to a same-named file in the
   cwd; an unresolvable or uncompilable schema is a warning, not an error (upstream
   fails).
2. Objects with a DOCTYPE always fail schema validation (§4.5).
3. Validation messages are .NET's, with line numbers of the re-serialised text, and
   carry no file name.
4. `-T`'s pass/fail counts are report-based (§5.3).
5. A "has no schema" object gets no `-f`/`-F`/`-v` output.

## 9. Test scenarios

Transcripts in `specs/examples/validate/` (conventions as in `specs/tools/brexcheck.md` §9;
`03`, `09`, `10`, `11` need `specs/s1000d/schemas/` to exist and use paths relative
to the example directory):

1. `01-idrefs-no-schema` — dangling `internalRefId` (start tag over two lines → line 6)
   and IDREFS tokens; schema URL not local → warning; exit 1; `-v`; `-q` silent.
2. `02-xml-report` — report for that object and for one with no schema (no
   `schemaUnavailable`, IDREF error inside a foreign-namespace element: xpath step
   `x:foo[1]`).
3. `03-schema-validation` — `-s` to the official 5.0 schema: XSD errors with
   re-serialised line numbers.
4. `04-misc-errors` — junk, empty, junk in `-x`, `-e`, junk on stdin, `-xT`, `-s`
   without value, help, version.
5. `05-filenames-output` — `-F`, `-f -q`, `-o` (no trailing newline), `-o -x`.
6. `06-summary` — `-T` with 3 documents (33%/67%), `-T -e` with nothing → one line.
7. `07-list` — list file with a tab-suffixed line and a blank line; list on stdin;
   missing list.
8. `08-exclude-ns-remove-deleted` — `-^` removes elements carrying bad IDREFs;
   `-X urn:x` removes the foreign-namespace element and its bad IDREF.
9. `09-valid-sample` — a real 5.0 module without DOCTYPE validates: SUCCESS, exit 0.
10. `10-doctype-bug` — a 4.2 sample with DOCTYPE fails with the DTD-prohibited message.
11. `11-cwd-schema-mirror` — schema URL resolved from `descript.xsd` (+ imports) in
    the cwd.
