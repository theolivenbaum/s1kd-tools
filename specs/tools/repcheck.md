# s1kd-repcheck

## 1. Purpose

Validates references to Common Information Repository (CIR) items — parts, tools,
supplies, warnings, cautions, zones, access points, enterprises, functional items,
circuit breakers, controls/indicators, applicability — in CSDB objects: each such
reference must resolve to an identification element in a CIR data module given with
`-R`, found with `-R '*'`, named by the reference itself (`refs/dmRef`), or (with
`-a`) among the objects being checked. It can also just list the references (`-L`).

Program name in messages: `s1kd-repcheck: ` (with the `s1kd-` prefix). Version line:
`s1kd-repcheck (s1kd-tools) 1.10.0`.

## 2. Synopsis and options

```
s1kd repcheck [options] [<object>...]
```

### 2.1 Parsing

* Whole-argument matching (no bundling, no `--opt=value`, no `--`).
* Value options (`-d`, `-R`, `-t`, `-X`) take the next argument; missing →
  `s1kd-repcheck: ERROR: <opt> requires an argument` where `<opt>` is the **short**
  form (`-d`, `-R`, `-t`, `-X`) whatever was typed; **exit 0**.
* Unknown option (starts with `-`, longer than 1): `s1kd-repcheck: ERROR: Unknown option: <arg>`,
  **exit 0**, nothing else done.
* `-h`/`-?`/`--help`, `--version`: immediate, exit 0.
* `-v` and `-q` adjust one verbosity level (quiet < normal < verbose < debug; start
  normal), each occurrence moving one step, clamped. So `-v -v` is debug and
  `-q -v` is normal.

### 2.2 Options

| option | effect |
|---|---|
| `-A`, `--all-refs` | Also extract *indirect* references (§4.2). |
| `-a`, `--all` | A reference may also resolve against any of the objects being checked (they act as CIRs). |
| `-D`, `--dump-xsl` | Print the extraction stylesheet in effect and exit 0 (§7). |
| `-d`, `--dir <dir>` | Directory for `-R '*'` discovery and for explicitly referenced CIRs (default `.`). |
| `-F`, `--valid-filenames` / `-f`, `--filenames` | Print paths of valid / invalid objects (last wins). |
| `-L`, `--list-refs` | List references instead of checking them. |
| `-l`, `--list` | Operands are list files. |
| `-N`, `--omit-issue` | Explicitly referenced CIR file names have no issue part (§4.4). |
| `-o`, `--output-valid` | Print each valid object (§5). |
| `-p`, `--progress`, `--zenity-progress` | Accepted, no effect. |
| `-q`, `--quiet` / `-v`, `--verbose` | Verbosity (§2.1). |
| `-R`, `--cir <CIR>` | Add a CIR file (repeatable, order kept). The value `*` means: discover CIRs (§4.3). |
| `-r`, `--recursive` | Discovery and explicit-reference search descend into subdirectories. |
| `-T`, `--summary` | Summary to stderr (§5.3). |
| `-t`, `--type <type>` | Only handle references of this type code (§4.2 table; exact match). |
| `-X`, `--xsl <file>` | Use a custom extraction stylesheet (§4.6). |
| `-x`, `--xml` | XML report to stdout. |
| `-^`, `--remove-deleted` | Remove deleted elements from objects and CIRs before use; with `-R '*'` also skip CIRs whose issue type is `deleted`. |

### 2.3 Exact help output

```
Usage: s1kd-repcheck [options] [<object>...]

Options:
  -A, --all-refs         Validate indirect CIR references.
  -a, --all              Resolve against CIRs specified as objects to check.
  -d, --dir <dir>        Search for CIRs in <dir>.
  -F, --valid-filenames  List valid files.
  -f, --filenames        List invalid files.
  -h, -?, --help         Show help/usage message.
  -L, --list-refs        List CIR refs instead of validating them.
  -l, --list             Treat input as list of CSDB objects.
  -N, --omit-issue       Assume issue/inwork numbers are omitted.
  -o, --output-valid     Output valid CSDB objects to stdout.
  -p, --progress         Display a progress bar.
  -q, --quiet            Quiet mode.
  -R, --cir <CIR>        Check references against the given CIR.
  -r, --recursive        Search for CIRs recursively.
  -T, --summary          Print a summary of the check.
  -t, --type <type>      Type of CIR references to check.
  -v, --verbose          Verbose output.
  -X, --xsl <file>       Custom XSLT for extracting CIR references.
  -x, --xml              Output XML report.
  -^, --remove-deleted   Validate with elements marked as "delete" removed.
      --version          Show version information.
  <object>               CSDB object(s) to check.
```

(`-D` is not listed. Byte-exact in `specs/examples/repcheck/08-errors/expected.stdout`.)

## 3. Inputs

* Operands: objects, in order; none → stdin (`-`); none with `-l` → stdin is a list.
* List file lines are trimmed of spaces, tabs, CR, LF at both ends; non-empty lines are
  object paths. Unreadable list: `s1kd-repcheck: ERROR: Could not read list: <file>`
  (unless `-q`), continue.
* Object read failure: `s1kd-repcheck: ERROR: Could not read <path>: <.NET message>`
  (unless `-q`; e.g. `Data at the root level is invalid. Line 1, position 1.` or
  `Could not find file '<absolute path>'.`); the object counts as invalid (exit 1) and
  is absent from the report.
* CIR files are parsed when needed; an unreadable CIR is silently "not found".

## 4. Behaviour

For each object: read (keeping the text for line numbers), keep a copy for `-o`,
apply `-^`, extract references (§4.2) in document order, drop those whose type is
not `-t`, then list (`-L`) or check (§4.4) each. The object is invalid if any checked
reference is unresolved.

### 4.1 Line numbers

Each reference's line is that of its element, by the start-tag-end rule of
`specs/core/foundation.md` §4 (a `partRef` whose tag starts on line 7 and ends on
line 8 is line 8). References from a custom `-X` stylesheet have line `0`.

### 4.2 Extraction rules (the built-in stylesheets, in prose)

The original describes extraction as an XSLT identity transform that marks each
reference element with three attributes in namespace `urn:s1kd-tools:s1kd-repcheck` —
`type` (type code), `name` (display name) and `test` (how to find the item in a CIR).
The oracle applies the equivalent rules directly to the tree. Every element in the
object (document order, any depth, including the identification section) is tested
against this table; the first matching row applies. Element names are compared by
local name. "attr" is the element's attribute; a missing attribute is `""`.

| element (condition) | type | name | resolves when a CIR contains… |
|---|---|---|---|
| `accessPointRef` (has `accessPointNumber`), `accpnl` (has `accpnlnbr`) | `acp` | `Access Point N` | `accessPointIdent[@accessPointNumber=N]` or `accpnlid[@accpnlnbr=N]` |
| `applicRef` | `app` | `Applic V` (V = `applicIdentValue`) | `applicSpecIdent[@applicIdentValue=V]` |
| `cautionRef` | `caut` | `Caution N` (`cautionIdentNumber`) | `cautionIdent[@cautionIdentNumber=N]` |
| `circuitBreakerRef`, `cb` | `cbr` | `Circuit breaker N` (`circuitBreakerNumber`, else `cbnbr`) | `circuitBreakerIdent[@circuitBreakerNumber=N]` or `cbid[@cbnbr=N]` |
| `controlIndicatorRef` | `cin` | `Control/Indicator N` | `controlIndicatorSpec[@controlIndicatorNumber=N]` |
| `responsiblePartnerCompany`, `originator` (has `enterpriseCode`) | `ent` | `Enterprise C` | `enterpriseIdent[@manufacturerCodeValue=C]` or `organizationid[@mfc=C]` |
| `rpc`, `orig` (non-empty text) | `ent` | `Enterprise T` (T = text) | same, with T |
| `functionalItemRef`, `ein` | `fin` | `Functional item N` (`functionalItemNumber`, else `einnbr`) | `functionalItemIdent[@functionalItemNumber=N]` or `einid[@einnbr=N]` |
| `partRef` | `part` | `Part M/P` (`manufacturerCodeValue`/`partNumberValue`) | `partIdent` with both `manufacturerCodeValue=M` and `partNumberValue=P`, or `partid[@mfc=M and @pnr=P]` |
| `supplyRef`, `con` | `supply` | `Supply N (T)` if `supplyNumberType` T is non-empty, else `Supply N` (N = `supplyNumber`, else `connbr`) | `supplyIdent[@supplyNumber=N]` (and `@supplyNumberType=T` when T non-empty) or `conitemid[@itemnbr=N]` |
| `toolRef`, `tool` (has `toolnbr`) | `tool` | `Tool M/N` if M non-empty else `Tool N` (M = `manufacturerCodeValue` else `mfc`; N = `toolNumber` else `toolnbr`) | `toolIdent[@toolNumber=N]` (and `@manufacturerCodeValue=M` when M non-empty) or `toolid[@toolnbr=N]` (and `@mfc=M`) |
| `warningRef` | `warn` | `Warning N` (`warningIdentNumber`) | `warningIdent[@warningIdentNumber=N]` |
| `zoneRef` (has `zoneNumber`), `zone` (has `zonenbr`) | `zone` | `Zone N` | `zoneIdent[@zoneNumber=N]` or `zoneid[@zonenbr=N]` |

"Contains" means an element of that name anywhere in the CIR document with the given
attribute values (exact string equality). The CIR's type (part repository, tool
repository, …) is not checked — a `partIdent` anywhere satisfies a `partRef`.

**Indirect references (`-A` only; the second built-in stylesheet).** Additionally an
`identNumber` (or 3.0 `identno`) element that has a child `partAndSerialNumber` or a
child `pnr` is a reference; M = text of child `manufacturerCode` (else `mfc`), P =
text of `partAndSerialNumber/partNumber` (else of `pnr`). By the parent's name:

| parent | type | name | resolves against |
|---|---|---|---|
| `spareDescr`, `spare` | `part` | `Part M/P` | as `partRef` with M, P |
| `supplyDescr`, `supply` | `supply` | `Supply P` | `supplyIdent[@supplyNumber=P]` or `conitemid[@itemnbr=P]` |
| `supportEquipDescr`, `supequi` | `tool` | `Tool M/P` | `toolIdent` with `manufacturerCodeValue=M` and `toolNumber=P`, or `toolid[@mfc=M and @toolnbr=P]` |
| any other | `identno` | `Ident No. M/P` | any of the part, supply or tool forms above |

The table's lookups are XPath 1.0 string comparisons built by quoting values in
single quotes; a value containing `'` makes the lookup an invalid expression (the
oracle then fails with an unhandled exception — avoid in tests).

### 4.3 CIR discovery (`-R '*'`)

All files in `-d` (recursively with `-r`; order irrelevant) whose name is a data
module file name (`DMC-` prefix, `.XML` suffix any case) and whose content has a
`commonRepository`, `techRepository` or `techrep` element anywhere. With `-^`, a CIR
whose `dmStatus/@issueType` (or 3.0 `status/issno/@type`) is `deleted` is skipped.
They are sorted by base name (case-insensitive) and reduced to the latest issue of
each code (`Csdb.ExtractLatestObjects`, `specs/core/foundation.md` §3.5), then
**appended** to the `-R` files. Paths are `<dir>/<relative path>` (default
`./DMC-…`). `-R '*'` may be combined with explicit `-R` files.

### 4.4 Checking a reference

1. **Explicit CIR.** If the reference element has `refs/dmRef/dmRefIdent` children
   (or 3.0 `refs/refdm`), only those data modules are tried, in order. For each, build
   a file-name pattern:
   `DMC-<modelIdentCode>-<systemDiffCode>-<systemCode>-<subSystemCode><subSubSystemCode>-<assyCode>-<disassyCode><disassyCodeVariant>-<infoCode><infoCodeVariant>-<itemLocationCode>`
   (3.0: `modelic`, `sdc`, `chapnum`, `section`+`subsect`, `subject`,
   `discode`+`discodev`, `incode`+`incodev`, `itemloc`, as child elements or
   attributes), then `-<learnCode><learnEventCode>` if a `learnCode` attribute is
   present; then, unless `-N`: `_<issueNumber>-<inWork or 00>` if an `issueInfo`
   (`issno`) is present, else `_???-??` if a `language` is present; then
   `_<languageIsoCode>-<countryIsoCode>` if a `language` is present (values as written,
   e.g. `_en-CA`). Find a file whose name matches the pattern (case-insensitive
   prefix match with `?` wildcards, `Csdb.StrMatch`): first among the data module
   files of `-d` (recursive with `-r`, directory order), else among the `-R` CIRs, else
   among the objects. Not found → `s1kd-repcheck: WARNING: Could not read referenced object: <pattern>`
   (unless `-q`). A found file resolves the reference if it contains the item.
2. **Otherwise**: try each CIR (`-R` order, then discovered), then — with `-a` — each
   object operand (as given, including the current one) in order. The first that
   contains the item resolves it.
3. Unresolved → `s1kd-repcheck: ERROR: <object> (<line>): <name> not found.`
   (unless `-q`).

Debug verbosity (`-v -v`) adds, to stderr:
`s1kd-repcheck: INFO: Checking CIR references in <object>...` at the start of each
object, `s1kd-repcheck: INFO: Searching for <name> in CIR <cir>...` before each CIR
tried, and `s1kd-repcheck: INFO: Found <name> in CIR <cir>` or
`s1kd-repcheck: INFO: Not found in CIR <cir>` after it.

Verbose (`-v`) adds at the end of each object:
`s1kd-repcheck: SUCCESS: All CIR references were resolved in <object>.` or
`s1kd-repcheck: FAILED: Could not resolve some CIR references in <object>.`
(also printed in `-L` mode, where it always says SUCCESS).

### 4.5 Listing (`-L`)

Each reference (after `-t`) is printed as `<object>:<line>:<name>` on stdout — or,
with `-x`, recorded in the report instead of printed. Nothing is checked; the
exit status is 0 unless an object could not be read.

### 4.6 Custom stylesheet (`-X <file>`)

The file is an XSLT 1.0 stylesheet (no `document()`, no scripts) applied to the
object; every element of the result carrying the `test` attribute in namespace
`urn:s1kd-tools:s1kd-repcheck` is a reference, with `type` and `name` from the
attributes of the same namespace and the `test` value used as an XPath 1.0
expression evaluated against each CIR (resolved if it selects any node). The three
attributes are removed from the reported copy, but the namespace declaration stays
(`xmlns:r="urn:s1kd-tools:s1kd-repcheck"` in the report copy). Lines are 0; the
`xpath` is that of the element in the result tree. See
`specs/examples/repcheck/10-custom-xsl` (the stylesheet there is a test fixture).

## 5. Outputs

### 5.1 stdout per object, in this order

`-L` lines as they are produced; then the `-f`/`-F` line (`<object>\n`); then, with
`-o` and a valid object, the **original** (pre-`-^`) object serialised with the shared
serialiser followed by `\n` (whitespace after the root element in the source is kept,
so a source ending in a newline gives a blank line).

### 5.2 XML report (`-x`)

After all objects, the report serialised (shared serialiser) + `\n`:

```
<?xml version="1.0" encoding="utf-8"?><repCheck><object path="obj.xml" valid="no"><ref type="part" name="Part 12345/ABC" line="8" xpath="/dmodule[1]/content[1]/procedure[1]/mainProcedure[1]/proceduralStep[1]/para[1]/partRef[1]" cir="./DMC-EX-A-00-00-00-00A-00GA-D_001-00_EN-CA.XML"><partRef manufacturerCodeValue="12345" partNumberValue="ABC" /></ref><ref type="part" name="Part 12345/XYZ" line="8" xpath="…/partRef[2]"><partRef manufacturerCodeValue="12345" partNumberValue="XYZ" /></ref></object></repCheck>
```

* One `object` per object read successfully, `path` = operand; `valid="yes|no"`
  except in `-L` mode (no `valid` attribute).
* One `ref` per handled reference: attributes `type`, `name`, `line`, `xpath`
  (`XmlUtils.XPathOf` the element), and `cir` = the path of the CIR that resolved it
  (absent if unresolved or in `-L` mode). Child: a **deep** copy of the reference
  element.

### 5.3 Summary (`-T`), stderr, after the report

```
Checked <n> CSDB object[s]
Passed <v> CSDB object[s]
Failed <i> CSDB object[s]
```

("s" omitted when the number is exactly 1). n = number of report `object`s (objects
read), i = those with `valid="no"`, v = n − i. (With `-L`, all count as passed.)
Note: differs from the upstream `stats.xsl` wording.

## 6. Exit codes

| code | when |
|---|---|
| 0 | all references resolved (or `-L`), also on any option error, unknown option, `-h`, `--version`, `-D` |
| 1 | some reference unresolved, or an object could not be read |

## 7. Built-in stylesheets

The original embeds two extraction stylesheets (`cirrefs.xsl`; with `-A`,
`cirrefsall.xsl`) whose rules are exactly §4.2, plus a `stats.xsl`; the oracle does
not run them (it applies the rules directly). `-D` prints the stylesheet in effect
(the `-X` file's text if given, else the built-in one for `-A`/no `-A`) — **do not
run `s1kd-oracle repcheck -D`** (stylesheet text is off limits). The reimplementation's
`-D` should print its *own* stylesheet implementing §4.2 that, used with `-X`,
produces the same references (type, name, test semantics); byte parity is not
expected.

## 8. Known deviations / bugs

1. Option errors and unknown options exit 0.
2. `-X` references report line 0, and the report copy keeps the namespace declaration.
3. A quote in a reference value breaks the lookup (unhandled exception).
4. `-T` wording differs from upstream.
5. Explicit-CIR search scans `-d` in directory order (first match, not latest issue).

## 9. Test scenarios

Transcripts in `specs/examples/repcheck/` (conventions as in
`specs/tools/brexcheck.md` §9). The CIR is
`DMC-EX-A-00-00-00-00A-00GA-D_001-00_EN-CA.XML` (a `commonRepository` with one
`partIdent` 12345/ABC and one `warningIdent` W1); `obj.xml` references an enterprise
12345, parts ABC and XYZ, warnings W1 and W2, a tool T1, and has an indirect
`spareDescr/identNumber` for 12345/ABC.

1. `01-no-cir` — no CIR: six "not found" errors with lines 3, 8, 8, 9, 9, 10; exit 1.
2. `02-explicit-cir` — `-R` CIR: only enterprise, XYZ, W2, T1 remain; `-v` FAILED line.
3. `03-find-cirs` — `-R '*'`; `-T -q`; `-t warn`.
4. `04-list-refs` — `-L`, `-A -L` (adds `obj.xml:5:Part 12345/ABC`), `-L -x`.
5. `05-xml-report` — `cir` attribute on resolved refs; `-t part`.
6. `06-filenames-output` — `-F`, `-f`, `-o`.
7. `07-explicit-refs` — `refs/dmRef` to the CIR (found by pattern in `.`) and to a
   missing `00H` module (`WARNING: Could not read referenced object: DMC-EX-A-00-00-00-00A-00HA-D_001-00_en-CA`);
   debug output.
8. `08-errors` — unknown option, missing argument, missing CIR (not found), junk
   object, help, version.
9. `09-all-objects` — CIR in `sub/`: not found by default; `-a` with the CIR as an
   operand and via `-l` list; `-R '*' -r`; `-R '*' -d sub`.
10. `10-custom-xsl` — a user stylesheet marking only `warningRef`s.
