# s1kd-newdml — create a new data management list

Version line: `s1kd-newdml (s1kd-tools) 4.0.0`

Shared behaviour: `specs/tools/new-common.md` ("common §n"). Transcripts:
`specs/examples/newdml/`.

## 1. Purpose

Creates an S1000D data management list (`dml`) from the built-in `dml.xml` template. Its
entries are made from CSDB objects named on the command line (or in list files), and/or
generated from the SNS of a BREX data module (a DMRL with one entry per SNS leaf and info
code). Entries are sorted by data module code.

## 2. Synopsis and options

```
s1kd newdml [options] [<object>...]
```

Exact-match parsing (common §2). Non-option arguments (and `-`) are objects (or list files
with `-l`). Unknown option: `s1kd-newdml: ERROR: Unknown option: <arg>`, exit 2. Missing
value: `s1kd-newdml: ERROR: -<c> requires an argument` (short letter), exit 2.

Help (`01-help`):

```
Usage: s1kd-newdml [options] [<object>...]

Options:
  -$, --issue <issue>         Specify which S1000d issue to use.
  -@, --out <path>            Output to specified file or directory.
  -%, --templates <dir>       Use template in specified directory.
  -~, --dump-templates <dir>  Dump built-in template to directory.
  -d, --defaults <file>       Specify .defaults file name.
  -f, --overwrite             Overwrite existing file.
  -h, -?, --help              Show usage message.
  -i, --info-code <code>      Specify info code for SNS-generated DMRL.
  -l, --list                  Treat input as a list of objects to add to the new list.
  -N, --omit-issue            Omit issue/inwork from filename.
  -p, --prompt                Prompt the user for each value.
  -q, --quiet                 Don't report an error if file exists.
  -S, --sns <BREX>            Create a DMRL from SNS rules.
  -v, --verbose               Print file name of DML.
  --version                   Show version information.
  <object>...                 CSDB object(s) to add to the new list.

In addition, the following pieces of metadata can be set:
  -#, --code <code>           DML code
  -b, --brex <BREX>           BREX data module code
  -c, --security <sec>        Security classification
  -I, --date <date>           Issue date
  -m, --remarks <remarks>     Remarks
  -n, --issno <iss>           Issue number
  -R, --rpccode <CAGE>        Default RPC code
  -r, --rpcname <RPC>         Default RPC name
  -w, --inwork <inwork>       Inwork issue
  -z, --issue-type <type>     Issue type
```

| short | long | arg | effect | `.defaults` key |
|---|---|---|---|---|
| `-#` | `--code` | code | DML code (§4.1) | `modelIdentCode`, `senderIdent`, `dmlType`, `yearOfDataIssue`, `seqNumber` |
| `-$` | `--issue` | issue | all 11; bad: `s1kd-newdml: ERROR: Unsupported issue: <v>`, exit 6 | `issue` (**any string accepted**, §4.6) |
| `-@` | `--out` | path | common §8 | |
| `-%` | `--templates` | dir | `<dir>/dml.xml` | `templates` |
| `-~` | `--dump-templates` | dir | write `dml.xml`; missing dir: `s1kd-newdml: ERROR: Cannot dump template in directory: <dir>`, exit 8 | |
| `-d` | `--defaults` | file | `.defaults` | |
| `-f`, `-q`, `-v` | | | common §8 | |
| `-i` | `--info-code` | code | info code for `-S`; repeatable, in order (§4.4) | |
| `-l` | `--list` | | arguments are list files; none → read the list from stdin (§4.3) | |
| `-N` | `--omit-issue` | | no `_<issno>-<inwork>` in the file name | |
| `-p` | `--prompt` | | accepted, **ignored** | |
| `-S` | `--sns` | file | BREX data module whose SNS generates entries (§4.4) | |
| `-b` | `--brex` | code | BREX reference (§4.5) | `brex` |
| `-c` | `--security` | text | security (fallback `01`) | `securityClassification` |
| `-I` | `--date` | date | common §5 split style, exactly 3 parts; bad: `s1kd-newdml: ERROR: Bad issue date: <v>`, exit 5 | |
| `-m` | `--remarks` | text | remarks (else removed) | `remarks` |
| `-n` | `--issno` | text | issue number (fallback `000`) | `issueNumber` |
| `-R` | `--rpccode` | text | default RPC code for generated entries | `responsiblePartnerCompanyCode` |
| `-r` | `--rpcname` | text | default RPC name for generated entries | `responsiblePartnerCompany` |
| `-w` | `--inwork` | text | in-work (fallback `01`) | `inWork` |
| `-z` | `--issue-type` | text | `dmlStatus/@issueType` | `issueType` |

## 3. Inputs

`.defaults`; object files (any CSDB XML, or ICN file names); list files or stdin with
`-l`; the `-S` BREX file.

## 4. Behaviour

Order: parse; read `.defaults`; no `-i` → info codes = [`000`]; parse `-#`; required
check; fallbacks (issue `7`, `000`, `01`, `01`); load the template (after the code check);
set metadata; entries from `-S` (for each info code in order), then from the objects;
**sort** (§4.7); older issue → default BREX if no `-b`, down-issue (fresh document);
write.

### 4.1 DML code

A leading `DML-` is removed; the rest is split at `-`; fewer than 5 parts:
`s1kd-newdml: ERROR: Bad DML code.`, exit 3 (extra parts ignored). Components
`modelIdentCode`, `senderIdent`, `dmlType`, `yearOfDataIssue`, `seqNumber`; any empty
(after defaults): `s1kd-newdml: ERROR: Missing required DML code components:
DML-<a>-<b>-<c>-<d>-<e>` (`???`), exit 3.

The **DML type** has its first character lower-cased in `dmlCode/@dmlType` and
upper-cased in the file name (the rest unchanged): `-# EX-12345-p-…` → `dmlType="p"`,
`DML-EX-12345-P-…`. A type whose first character is `s`/`S` makes this a **CSL** (status
list), which changes the entries (§4.2).

### 4.2 Entries from objects

Each object argument, in order: if it exists and parses as XML, the root element decides:

| root | entry appended to `dmlContent` |
|---|---|
| `dmodule` | `<dmlEntry [issueType]><dmRef><dmRefIdent>[identExtension][dmCode][issueInfo*][language]</dmRefIdent><dmRefAddressItems>[dmTitle][issueDate*]</dmRefAddressItems></dmRef>[security][responsiblePartnerCompany]</dmlEntry>` |
| `pm` | `<dmlEntry [issueType]><pmRef><pmRefIdent>[identExtension][pmCode][issueInfo*][language]</pmRefIdent><pmRefAddressItems>[pmTitle][issueDate*][shortPmTitle]</pmRefAddressItems></pmRef>[security][responsiblePartnerCompany]</dmlEntry>` |
| `comment` | `<dmlEntry><commentRef><commentRefIdent>[commentCode][language]</commentRefIdent></commentRef>[security]<RPC/></dmlEntry>` |
| `dml` | `<dmlEntry><dmlRef><dmlRefIdent>[dmlCode][issueInfo*]</dmlRefIdent></dmlRef>[security]<RPC/></dmlEntry>` |
| `icnMetadataFile` | an ICN entry (below) for `ICN-` + its `imfIdent/imfCode/@imfIdentIcn` |
| anything else | nothing |

`[x]` = a deep copy of the first such element of the object (`dmIdent/…`, `dmAddressItems/…`,
`dmStatus/security`, `dmStatus/responsiblePartnerCompany`; `pmIdent/…`, `pmAddressItems/…`,
`pmStatus/…`; `commentIdent/…`, `commentStatus/security`; `dmlIdent/…`,
`dmlStatus/security`), omitted if absent. Items marked `*` and the `issueType` attribute
(copied from `dmStatus`/`pmStatus`) are included **only for a CSL**. The address-items
element is always created (possibly empty).

`<RPC/>` is the **default RPC**: `<responsiblePartnerCompany>` with `enterpriseCode`
from `-R` and an `enterpriseName` child from `-r`, each only if given (so
`<responsiblePartnerCompany />` without either).

If the object does not exist or is not XML: when its file name (without directory)
starts with `ICN-`, an **ICN entry** is made from the name; otherwise it is silently
ignored (`06`: `notfound.xml`).

**ICN entry**: the name is cut at the first `.`; that is the ident; the security
classification is the part after its last `-`:
`<dmlEntry><infoEntityRef infoEntityRefIdent="ICN-…-001-01"/><security securityClassification="01"/><RPC/></dmlEntry>`.

### 4.3 List mode (`-l`)

Each argument is a list file (none → stdin). Each line is cut at its first TAB, CR or LF;
empty results are skipped; each remaining entry is processed as an object (§4.2). An
unreadable list file: `s1kd-newdml: ERROR: Could not read list: <file>` and processing
continues (exit unaffected). Transcripts `08-list-file`, `09-list-stdin`.

### 4.4 SNS-generated entries (`-S`)

The `-S` file must parse as XML, else `s1kd-newdml: ERROR: Specified BREX DM could not be
read: <path>`, exit 10. Each info code (`-i`, default `000`) is parsed: the part before
the first `-` must be non-empty (else `s1kd-newdml: ERROR: Bad info code: <code>`,
exit 2); info code = its first 3 characters, variant = its 4th character or `A`; item
location = the first character after the first `-`, or `D`. Examples: `040` → 040/A/D,
`520A-A` → 520/A/A, `941B` → 941/B/D.

For each info code, entries are generated from the document's SNS: every `snsSystem`
(anywhere, document order) is visited; an element that has children of the next level
(`snsSubSystem` under `snsSystem`, `snsSubSubSystem` under `snsSubSystem`, `snsAssy` under
`snsSubSubSystem`) is replaced by its children, recursively; each element without
next-level children yields one entry:

```
<dmlEntry><dmRef><dmRefIdent><dmCode modelIdentCode="M" systemDiffCode="A" systemCode="S" subSystemCode="U" subSubSystemCode="V" assyCode="Y" disassyCode="00" disassyCodeVariant="A" infoCode="…" infoCodeVariant="…" itemLocationCode="…"/></dmRefIdent></dmRef>RPC</dmlEntry>
```

- `M` = the value of the **first `modelIdentCode` attribute** in the BREX document
  (document order — normally the BREX's own `dmCode`).
- S/U/V/Y = the `snsCode` of the enclosing `snsSystem` / `snsSubSystem` /
  `snsSubSubSystem` / the `snsAssy`; levels below the leaf are `0`, `0`, `00`.
- RPC = with a default RPC code or name (`-R`/`-r` or defaults): a
  `responsiblePartnerCompany` with `enterpriseCode` and/or `enterpriseName`; otherwise a
  copy of the BREX's first `responsiblePartnerCompany` element, if it has one.

Attribute order is exactly as shown. Transcript `10-sns-dmrl`.

### 4.5 BREX code

Used as given. Split at `-`: exactly **8 or 9** fields; field 4 ≥ 2 characters (sub,
sub-sub = 1st, 2nd); field 6 ≥ 2: **`disassyCodeVariant` = its last character,
`disassyCode` = the rest**; field 7 ≥ 2: `infoCodeVariant` = last character, `infoCode` =
the rest; field 8 ≥ 1 (first character); 9th field (optional) ≥ 1: `learnEventCode` =
last character, `learnCode` = the rest (so `…-D-H10A` works). Failure:
`s1kd-newdml: ERROR: Bad BREX data module code.`, exit 4.

### 4.6 Issues

`-$` is validated (11 issues). The `issue` default is taken as any string. If the issue is
not `7`: the default BREX for that string (common §6.2; none for 2.0, 2.1 or an unknown
string) is set when no BREX was given, and the down-issue stylesheet for it is applied —
an unknown string has none, so the output is an unchanged Issue 7 DML.

### 4.7 Sorting

After all entries are added, `dmlContent` is rebuilt: its attributes, then its `dmlEntry`
children only (whitespace and other nodes between them are dropped), **stably sorted** by
the attributes of `dmRef/dmRefIdent/dmCode` as text keys in this order: `modelIdentCode`,
`systemDiffCode`, `systemCode`, `subSystemCode`, `subSubSystemCode`, `assyCode`,
`disassyCode`, `disassyCodeVariant`, `infoCode`, `infoCodeVariant`, `itemLocationCode`,
`learnCode`, `learnEventCode`. A missing key is the empty string, so entries without a
`dmRef` (PM, comment, DML, ICN) come **first**, in their original order. The comparison is
the .NET XSLT text sort (culture-aware); for codes of upper-case letters and digits it
equals ordinal order. The result: `dmlContent` and all its entries on one line
(`<dmlContent />` when empty). The rest of the document is unchanged (prolog kept).

## 5. Outputs

File name: `DML-<MIC>-<SENDER>-<TYPE>-<YEAR>-<SEQ>[_<ISSNO>-<INWORK>].XML` (no language).
`-@` per common §8. Existing file: `s1kd-newdml: ERROR: <path> already exists. Use -f to
overwrite.` (`<dir>/<name>` with a directory `-@`), exit 1. `-v` prints that path. A
write failure is an unhandled exception (exit 134).

## 6. Exit codes

| code | when |
|---|---|
| 0 | success; help/version/dump; existing file with `-q`; unreadable list file |
| 1 | output exists |
| 2 | unknown option; missing value; bad `-i` info code |
| 3 | bad DML code; missing code components |
| 4 | bad BREX code |
| 5 | bad date |
| 6 | unsupported `-$` issue |
| 7 | `dml.xml` missing in `-%` dir: `s1kd-newdml: ERROR: No schema dml found in template directory "<dir>".` |
| 8 | `-~` directory missing |
| 10 | `-S` file unreadable |

## 7. Built-in data

`dml.xml` (`19-dump-template`). The sort and SNS rules (§4.4, §4.7) are built-in
stylesheets described above. Down-issue: common §10 (DML rules §10.4–10.5).

## 8. Known deviations

`-p` ignored. The `issue` default is not validated.

## 9. Test scenarios (`specs/examples/newdml/`)

`01-help`, `02-version`, `03-basic` (`p` → `P` in the name), `04-dml-prefix-omit-issue`,
`05-metadata`, `06-objects-dmrl` (DM, PM, comment, ICN name, missing file; default RPC;
sorted), `07-objects-csl` (`S` type: issue info, dates, `issueType`; a DML reference),
`08-list-file`, `09-list-stdin` (empty line skipped, tab-cut), `10-sns-dmrl` (three info
codes; `-R` default RPC), `11-sns-bad-file`, `12-bad-code`, `13-missing-components`,
`14-bad-date`, `15-bad-issue`, `16-bad-brex`, `17-exists`, `18-unknown-option`,
`19-dump-template`, `20-defaults`, `21-out-dir`, `30-issue-matrix`.
