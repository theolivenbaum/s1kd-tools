# s1kd-newupf — create a data update file from two issues of a CIR

Version line: `s1kd-newupf (s1kd-tools) 4.0.0`

Shared behaviour: `specs/tools/new-common.md` ("common §n"). Transcripts:
`specs/examples/newupf/`.

## 1. Purpose

Compares two issues of a common information repository (CIR) data module — a SOURCE
(older) and a TARGET (newer) — and writes an S1000D data update file (`dataUpdateFile`)
listing the repository objects deleted, inserted and replaced between them.

## 2. Synopsis and options

```
s1kd newupf [options] <SOURCE> <TARGET>
```

Exact-match parsing (common §2). The first two non-option arguments are SOURCE and
TARGET (further ones are ignored). Fewer than two: exit **2 with no message**
(`04-missing-args`). Unknown option: `s1kd-newupf: ERROR: Unknown option: <arg>`, exit 3.
Missing value: `s1kd-newupf: ERROR: <opt as typed> requires an argument`, exit 2.

Help (`01-help`):

```
Usage: s1kd-newupf [options] <SOURCE> <TARGET>

Options:
  -$, --issue <issue>         Specify which S1000D issue to use.
  -@, --out <path>            Output to specified file or directory.
  -%, --templates <dir>       Use templates in specified directory.
  -~, --dump-templates <dir>  Dump built-in template to directory.
  -d, --defaults <file>       Specify the .defaults file name.
  -f, --overwrite             Overwrite existing file.
  -h, -?, --help              Show help/usage message.
  -q, --quiet                 Don't report an error if file exists.
  -v, --verbose               Print file name of new update file.
      --version               Show version information.
```

| short | long | arg | effect |
|---|---|---|---|
| `-$` | `--issue` | issue | 7, 6, 5.0, 4.2, 4.1; else `s1kd-newupf: ERROR: Unsupported issue: <v>`, exit 4 |
| `-@` | `--out` | path | common §8 |
| `-%` | `--templates` | dir | `<dir>/update.xml`; missing: `s1kd-newupf: ERROR: No schema update in template directory "<dir>".`, exit 5 |
| `-~` | `--dump-templates` | dir | write `update.xml`; missing dir: `s1kd-newupf: ERROR: Cannot dump template in directory: <dir>`, exit 6 |
| `-d` | `--defaults` | file | `.defaults`; only keys `issue` (an unsupported value: exit 4, **no message**) and `templates` are read |
| `-f`, `-q`, `-v` | | | common §8 |

There are no metadata options: everything comes from SOURCE and TARGET.

## 3. Inputs

SOURCE and TARGET are read as XML (a missing or malformed file makes the oracle abort with
an unhandled exception, exit 134). They should be CIR data modules (S1000D 4.1+
`commonRepository` content).

## 4. Behaviour

Order: parse; read both inputs; `.defaults`; load the template; compare CIR types; build
metadata; build the three groups; down-issue (re-rooted) if older than 7; name; write.

### 4.1 CIR type

The type of a document is the name of the first element child of
`content/commonRepository` (first match anywhere): one of `accessPointRepository`,
`applicRepository`, `cautionRepository`, `circuitBreakerRepository`,
`controlIndicatorRepository`, `enterpriseRepository`, `functionalItemRepository`,
`partRepository`, `supplyRepository`, `toolRepository`, `warningRepository`; anything
else (or none) is "not a repository". If SOURCE and TARGET types differ:
`s1kd-newupf: ERROR: Source CIR and target CIR are of different types.`, exit 3. (Two
non-repositories are "equal" and processing continues.)

### 4.2 Metadata

Into the template (`dataUpdateFile/updateIdentAndStatusSection`), each item a deep copy
appended with no added whitespace:

1. `updateAddress` ← SOURCE's first `dmIdent`, **renamed** `updateIdent` (attributes and
   children kept); inside it, the `dmCode` is renamed `updateCode` and gets an
   additional attribute `objectIdentCode="UPF"` (appended last).
2. `updateAddress` ← TARGET's first `dmAddressItems/issueDate`.
3. `updateStatus` ← SOURCE's first `dmIdent`, renamed `sourceDmIdent`.
4. `updateStatus` ← TARGET's first `dmIdent/issueInfo`, renamed `targetDmIssueInfo`.
5. `updateStatus` ← TARGET's `dmStatus/responsiblePartnerCompany`,
   `dmStatus/originator`, `dmStatus/brexDmRef`, `dmStatus/qualityAssurance` (each if present).
6. `updateIdentAndStatusSection` ← TARGET's first `dmStatus`, renamed `targetDmStatus`,
   appended as its last child (after the template's whitespace).

### 4.3 Objects and their identity

The **objects** of a document are all elements named `accessPointSpec`, `applicSpec`,
`cautionSpec`, `circuitBreakerSpec`, `controlIndicatorSpec`, `enterpriseSpec`,
`functionalItemSpec`, `partSpec`, `supplySpec`, `toolSpec`, `warningSpec`, anywhere, in
document order.

Each object has a **selector** (an XPath, which is also written out as `targetPath`) and
an **ident** node:

| object | selector (exact text) | ident |
|---|---|---|
| any object with an `id` attribute | `//<name>[@id='<id>']` | its first element child |
| `partSpec` | `//partSpec[partIdent/@partNumberValue='<p>' and partIdent/@manufacturerCodeValue='<m>']` (values from its first element child) | first element child |
| `toolSpec` | `//toolSpec[toolIdent/@toolNumber='<t>' and toolIdent/@manufacturerCodeValue='<m>']` | first element child |
| `controlIndicatorSpec` | `//controlIndicatorSpec[@controlIndicatorNumber='<n>']` (its own attribute) | a new `<controlIndicatorIdent controlIndicatorNumber="<n>"/>` |
| `accessPointSpec` | `//accessPointSpec[<E>/@accessPointNumber='<v>']` where `<E>` is the name of its first element child and `<v>` that child's attribute | first element child |
| `applicSpec` | same with `applicIdentValue` | |
| `cautionSpec` | `cautionIdentNumber` | |
| `circuitBreakerSpec` | `circuitBreakerNumber` | |
| `enterpriseSpec` | `manufacturerCodeValue` | |
| `functionalItemSpec` | `functionalItemNumber` | |
| `supplySpec` | `supplyNumber` | |
| `warningSpec` | `warningIdentNumber` | |

Missing attributes are empty strings. Values are put between single quotes unescaped (a
value containing `'` makes the oracle crash). Quirk: computing a `controlIndicatorSpec`'s
selector also inserts the synthetic `controlIndicatorIdent` into that document right after
the object (in memory only), so it becomes an element sibling seen by §4.4's neighbour
rule.

### 4.4 Groups

- **Delete**: for each SOURCE object (document order) whose selector selects nothing in
  TARGET: `<deleteObject>` containing a copy of its ident.
- **Insert**: for each TARGET object whose selector selects nothing in SOURCE:
  `<insertObject targetPath="S" insertionOrder="after">` where S is the selector of the
  object's **previous element sibling** (whatever element it is); if it has none, the next
  element sibling's selector with `insertionOrder="before"`; if neither, no attributes.
  Content: a copy of the whole TARGET object. (For a sibling that is not an object, the
  selector is the empty string.)
- **Replace**: for each SOURCE object whose selector selects something in TARGET (the
  first match), if the two elements' serialised XML text differs (exact string
  comparison: attributes, order, whitespace, everything): `<replaceObject>` containing a
  copy of the TARGET element.

`content/update` receives `deleteObjectGroup`, `insertObjectGroup`, `replaceObjectGroup`
in that order, each only if non-empty. Identical inputs give `<update />`
(`12-identical`). Transcripts `03-parts-delete-insert-replace`, `11-id-keyed-and-tools`.

## 5. Outputs

File name from the result's `updateIdent`:
`UPF-<MIC>-<SDC>-<SYS>-<SUB><SUBSUB>-<ASSY>-<DIS><DISV>-<INFO><INFOV>-<ILC>_<ISSNO>-<INWORK>_<LANG>-<COUNTRY>.XML`
— the SOURCE's code, **SOURCE's** issue (e.g. `_001-00`), language upper-cased, country
as is; no learn codes, no `-N`. `-@` per common §8; exists: `s1kd-newupf: ERROR: <path>
already exists. Use -f to overwrite.` (`<dir>/<name>` with a directory `-@`), exit 1; `-v`
prints the path. Write failure: unhandled exception (134).

XML: the template with copies appended (common §9.1). For 6/5.0/4.2/4.1 the document is
re-rooted through the down-issue rules (common §10.1–10.3; DOCTYPE
`<!DOCTYPE dataUpdateFile []>` kept, final newline kept). No default BREX is set.

## 6. Exit codes

| code | when |
|---|---|
| 0 | success; help/version/dump; existing file with `-q` |
| 1 | output exists |
| 2 | fewer than two inputs (silent); missing option value |
| 3 | unknown option; different CIR types |
| 4 | unsupported issue |
| 5 | template missing in `-%` dir |
| 6 | `-~` directory missing |
| 134 | unreadable input, write failure, or a `'` in an identifying value (crash) |

## 7. Built-in data

`update.xml` (`10-dump-template`).

## 9. Test scenarios (`specs/examples/newupf/`)

`01-help`, `02-version`, `03-parts-delete-insert-replace` (GHI deleted; JKL inserted after
DEF; DEF replaced), `04-missing-args`, `05-different-cir-types`, `06-exists`,
`07-out-dir-and-file`, `08-unknown-option`, `09-bad-issue`, `10-dump-template`,
`11-id-keyed-and-tools` (T2 deleted, T0 inserted before T1, `id`-keyed tool replaced),
`12-identical`, `13-issue-from-defaults` (4.2), `14-custom-template`, `30-issue-matrix`.
