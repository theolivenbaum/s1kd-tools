# s1kd-ref — generate XML for references to CSDB objects

Version string (`--version`): `ref (3.8.1)` (note: *not* the `s1kd-x (s1kd-tools) v`
form used by other tools).

## 1. Purpose

`ref` turns a code (`DMC-…`, `PMC-…`, `COM-…`, `ICN-…`, `CSN-…`, …) or a CSDB file
into the XML of the matching S1000D reference element (`dmRef`, `pmRef`,
`commentRef`, `infoEntityRef`, `catalogSeqNumberRef`, `externalPubRef`, …),
optionally pulling issue, language, title and date from the file. The reference
can be printed, written to a file, inserted into a data module's `refs` (or as
its source ident), converted to an older S1000D issue, or — with `-T` — textual
codes inside existing objects can be replaced by reference elements.

## 2. Synopsis and options

```
s1kd ref [options] [<code>|<file> ...]
```

### Option parsing

- Each argument is first compared exactly with the long/short spellings below.
- If it is not one of them but starts with `-` (and is not `-` itself, and its
  second character is not `-`), it is tried as a **bundle of flag letters**:
  every character after the `-` must be one of `c d f g i L l r R S t u`
  (the flag options without arguments); then all of them apply. If any character
  is not in that set (including value-taking letters such as `o`, `s`, `T`, `x`,
  `$`, `3`, or `q`/`v`/`h`), the whole argument is an unknown option. So `-il`,
  `-tdilu` work, `-tz`, `-iq`, `-io out.xml` do not.
- Unknown option: stderr `ref: ERROR: Unknown option: <arg>`, exit 2 (suppressed by
  an earlier `-q`).
- A value-taking option at the end of the arguments: exit 2 with **no message**.
- `-h`/`-?`/`--help` and `--version` act when reached (exit 0); later arguments
  are ignored. `-$` is validated when parsed: an unknown issue prints
  `ref: ERROR: Unsupported issue: <s>` and exits 3.
- Options and operands may be interleaved; options apply globally.

| option | arg | effect |
|---|---|---|
| `-$`, `--issue` | `<issue>` | Output XML for issue `2.0 2.1 2.2 2.3 3.0 4.0 4.1 4.2 5.0` (default 5.0). |
| `-c`, `--content` | | With `-T`: only transform text inside the first `content` element. |
| `-d`, `--include-date` | | Include the issue date (from the target file). |
| `-f`, `--overwrite` | | With `-r`: modify the `-s` source file in place. With `-T`: overwrite the transformed files. |
| `-g`, `--guess-prefix` | | Accept codes without their `DMC-`/`PMC-`/… prefix; with `-T`, non-strict matching (§4.7). |
| `-h`, `-?`, `--help` | | Help (below), exit 0. |
| `-i`, `--include-issue` | | Include issue info. |
| `-L`, `--list` | | With `-T`: operands (or stdin) are lists of files. Without `-T` it has no effect. |
| `-l`, `--include-lang` | | Include language. |
| `-o`, `--out` | `<dst>` | Write output to `<dst>` instead of stdout. |
| `-q`, `--quiet` | | Verbosity −1 (minimum quiet): errors and warnings are not printed. |
| `-R`, `--repository-id` | | Generate a `repositorySourceDmIdent`. Implies `-S` (and therefore `-i -l`). |
| `-r`, `--add` | | Insert the reference into the `-s` source data module (§4.5). |
| `-S`, `--source-id` | | Generate `sourceDmIdent` / `sourcePmIdent` / `sourceScormContentPackageIdent` instead of a reference. Implies `-i -l`. |
| `-s`, `--source` | `<src>` | Source module for `-r` (default `-` = stdin). |
| `-T`, `--transform` | `<types>` | Transform textual references; `<types>` is a string of letters `C D E G L P S Y` or `all` (= `CDEGLPSY`) (§4.7). |
| `-t`, `--include-title` | | Include the title (from the target file). For an external pub, the text becomes `externalPubTitle`. |
| `-u`, `--include-url` | | Add `xlink:href` = the file name argument (§4.3). |
| `-v`, `--verbose` | | Verbosity +1 (max debug). |
| `-x`, `--xpath` | `<xpath>` | With `-T`: XPath selecting the text nodes to transform (instead of the built-in lists). |
| `-3`, `--externalpubs` | `<file>` | Use this `.externalpubs` file. |
| `--version` | | Print `ref (3.8.1)`. |

### Help output (`-h`), exact

```
Usage: s1kd-ref [-cdfgiLlqRrStuvh?] [-$ <issue>] [-s <src>] [-T <opts>] [-o <dst>] [-x <xpath>] [-3 <file>] [<code>|<file> ...]

Options:
  -$, --issue <issue>        Output XML for the specified issue of S1000D.
  -c, --content              Only transform textual references in the content section.
  -d, --include-date         Include issue date (target must be file).
  -f, --overwrite            Overwrite source data module instead of writing to stdout.
  -h, -?, --help             Show this help message.
  -i, --include-issue        Include issue info.
  -L, --list                 Treat input as a list of CSDB objects.
  -l, --include-lang         Include language.
  -o, --out <dst>            Output to <dst> instead of stdout.
  -g, --guess-prefix         Accept references without a prefix.
  -q, --quiet                Quiet mode. Do not print errors.
  -R, --repository-id        Generate a <repositorySourceDmIdent>.
  -r, --add                  Add reference to data module's <refs> table.
  -S, --source-id            Generate a <sourceDmIdent> or <sourcePmIdent>.
  -s, --source <src>         Source data module to add references to.
  -T, --transform <opts>     Transform textual references to XML in objects.
  -t, --include-title        Include title (target must be file)
  -u, --include-url          Include xlink:href to the full URL/filename.
  -v, --verbose              Verbose output.
  -x, --xpath <xpath>        Transform textual references using <xpath>.
  -3, --externalpubs <file>  Use a custom .externalpubs file.
  --version                  Show version information.
  <code>                     The code of the reference (must include prefix DMC/PMC/etc.).
  <file>                     A file to reference, or transform references in (-T).
```

Messages: errors `ref: ERROR: <msg>`, warnings `ref: WARNING: <msg>` (both
suppressed in quiet mode), info `ref: INFO: <msg>` (verbose and above), all on
stderr.

## 3. Inputs

- **Operands** (no `-T`): each operand is processed in turn. If it starts with
  `URN:S1000D:` the code is the remainder; otherwise the code is the operand's
  **base name** (directory part dropped) and the operand is also remembered as
  the *file* of the reference (whether or not it exists).
- **No operands, no `-T`**: stdin is read line by line; each line is trimmed of
  surrounding whitespace, empty lines skipped, and each line is a code (no file).
- **`-T`**: operands are objects to transform (or, with `-L`, list files: one path
  per line, text up to the first TAB/CR/LF, empty lines skipped); without
  operands, stdin is the object (or, with `-L`, the list).
- **`.externalpubs`**: `-3 <file>`, else the first `.externalpubs` found in the
  current directory or a parent. Unreadable/malformed → none. Same format as for
  `s1kd refs` (`externalPubs/externalPubRef/externalPubRefIdent/externalPubCode`…).

## 4. Behaviour

### 4.1 Choosing the reference type

With `-g`, a prefix is first added to a code lacking one, by testing the whole
code (anchored, case-sensitive, upper-case letters and digits only) against these
shapes in order, the first match winning (`X` = `[0-9A-Z]`):

| order | prefix | shape (after prefix) |
|---|---|---|
| 1 | `DME-` | `X+ - X+ - X{2,14} - X{1,4} - X{2,3} - X{2} - X{2,4} - X{3,5} - X{4} - [ABCDT] [- X{4}]` + issue + lang |
| 2 | `DMC-` | `X{2,14} - X{1,4} - X{2,3} - X{2} - X{2,4} - X{3,5} - X{4} - [ABCDT] [- X{4}]` + issue + lang |
| 3 | `PME-` | `X+ - X+ - X{2,14} - X{5} - X{5} - [0-9]{2}` + issue + lang |
| 4 | `PMC-` | `X{2,14} - X{5} - X{5} - [0-9]{2}` + issue + lang |
| 5 | `COM-` | `X{2,14} - X{5} - [0-9]{4} - [0-9]{5} - [QIR]` + lang |
| 6 | `DML-` | `X{2,14} - X{5} - [CPS] - [0-9]{4} - [0-9]{5}` + issue |

issue = optional `_[0-9]{3}-[0-9]{2}`, lang = optional `_[A-Z]{2}-[A-Z]{2}`. (No
guessing for SMC, ICN or CSN. Lower-case codes are never guessed.)

Then the type is chosen by the (case-sensitive) prefix of the code:
`DMC-`/`DME-` → DM, `PMC-`/`PME-` → PM, `SMC-`/`SME-` → SCORM, `COM-` →
comment, `DML-` → DML, `ICN-` → ICN, `CSN-` → CSN. Otherwise:

1. if an `.externalpubs` is loaded and has a match (§4.4): that definition;
2. else if there is a file and it is XML whose ident gives a code (§4.2): a
   reference of that code's type, built from that code and the file;
3. else an external publication reference.

### 4.2 Codes of files with non-standard names

For a file whose name has no recognised prefix, its code is derived from the
document (equivalent to the built-in `ref.xsl`, a text-output stylesheet). Rules:
every element is visited recursively (only element children; text is not
copied), except that `commentRef`, `dmRef`, `refdm`, `dmlRef`, `pmRef`, `refpm`
subtrees produce nothing. Output fragments:

- `dmIdent` / 3.0 `dmaddres`: `DME-` if it has an `identExtension` child, else
  `DMC-`; then `<producer>-<code>-` for `identExtension`/`dmcextension`
  (attributes `extensionProducer`/`extensionCode` or children `dmeproducer`/
  `dmecode`); then the `dmCode`/`dmc` part
  `MIC-SDC-SYS-SUBSUBSUB-ASSY-DISDISV-INFINFV-ILC[-LEARNEVENT]` (attributes or
  the 3.0 `avee` children `modelic sdc chapnum section subsect subject discode
  discodev incode incodev itemloc`); then `_<issue>-<inwork>` for `issueInfo`/
  `issno`; then `_<language>-<country>` for `language` **as written** (no case
  change).
- `pmIdent` / `pmaddres`: `PME-`/`PMC-`, extension, then the code part
  **only for a 3.0 `pmc` element** (`modelic-pmissuer-pmnumber-pmvolume`) —
  a 4.x `pmCode` produces nothing (§8) — then issue and language.
- `scormContentPackageIdent`: `SME-`/`SMC-`, extension,
  `MIC-ISSUER-NUMBER-VOLUME` from `scormContentPackageCode`, issue, language.
- `commentIdent` / `cstatus`: `COM-` + `MIC-SENDER-YEAR-SEQ-TYPE` from
  `commentCode` attributes or `ccode` children (`modelic sendid diyear seqnum`,
  `ctype/@type`) + language.
- `dmlIdent` / `dml` having a `dmlc` child: `DML-` + `MIC-SENDER-TYPE-YEAR-SEQ`
  (`dmlCode` attributes or `dmlc` children, `dmltype/@type`) + issue.
- `imfIdent`: `ICN-` + `imfCode/@imfIdentIcn`.

All fragments of the whole document are concatenated and trimmed; if empty, the
file is not usable (fall through to an external pub). Only a result with a DM,
PM, SMC, COM, DML or ICN prefix is used.

### 4.3 Building each reference

The *code* is split at its first `_`: the part before is split on `-` into
fields; the remainder (issue/language suffix) is used for `-i`/`-l` when no file
is readable. When **any** of the flags `-c -d -g -i -l -r -R -S -t -u` is set (`-f`, `-L`,
`-o`, `-s`, `-$` do not count) the file (if any) is read; if it is unreadable or not XML
it is treated as absent.

**Common rules for issue/language without a readable file**

- issue (`-i`): the suffix must start with `_` followed by a digit; then
  `issueNumber` = up to 3 chars before the next `-`, `inWork` = the following 2
  chars. Otherwise warning `Could not read issue info from <kind>: <code>`.
- language (`-l`): taken from the text after the **second** `_` of the code
  (`_<lang>-<country>`, lang 1–3 chars, country 2 chars), `languageIsoCode` is
  **lower-cased**, country kept. If there is no second `_` (e.g. a code with a
  language but no issue): warning `Could not read language from <kind>: <code>`.
  `<kind>` is `data module`, `publication module`, `SCORM content package`,
  `comment`, `DML`.

**DM (`dmRef`)**. Fields after `DMC`: MIC, SDC, SYS, SUB+SUBSUB, ASSY,
DIS+DISV, INF+INFV, ILC[, LEARN, EVENT]; after `DME`: producer, code, then the
same. Fewer than 9 fields (11 for DME): error `Data module code invalid: <code>`
(`Data module extended code invalid: <code>`), exit 2. Field splitting: SUB = first
char of the 4th field, SUBSUB = the rest; DIS = first 2 chars of its field, DISV
= the rest; INF = first 3 chars, INFV = the rest. Learn attributes are produced
only when **two** further fields exist (`…-D-H10-A` → `learnCode="H10"
learnEventCode="A"`); a single combined field such as `…-D-H10A` is ignored (§8).
Fields beyond are ignored.

Output: `<dmRef><dmRefIdent>[<identExtension extensionProducer extensionCode/>]<dmCode …all 11 attributes, then learnCode learnEventCode if any/>[issueInfo][language]</dmRefIdent>[<dmRefAddressItems>…</dmRefAddressItems>]</dmRef>`.

- `-i` with a readable file: `issueInfo` with `issueNumber` and `inWork` from the
  file's ident (`dmAddress/dmIdent/issueInfo`, 3.0 `dmaddres/issno`); inWork
  defaults to `00`; missing values empty.
- `-l` with a file: `language` with `languageIsoCode`/`countryIsoCode` from the
  file's `language` (3.0 attributes `language`/`country`) as written.
- `-t`/`-d`: only with a readable file is `dmRefAddressItems` created (appended
  after `dmRefIdent`): `-t` adds `<dmTitle><techName>…</techName>[<infoName>…</infoName>][<infoNameVariant>…</infoNameVariant>]</dmTitle>`
  from the file's `dmAddressItems/dmTitle` (3.0 `dmaddres/dmtitle` with
  `techname`/`infoname`); `-d` adds a copy of its `issueDate` (3.0 `issdate`,
  renamed to `issueDate`, attributes kept). If the file/title/date is missing:
  warning `Could not read title from data module: <code>` /
  `Could not read issue date from data module: <code>`.
- `-S`: instead of the `dmRef`, output `<sourceDmIdent>` (`-R`:
  `<repositorySourceDmIdent>`) containing a copy of `dmCode`, then `language`,
  then `issueInfo` (note the order: language before issue). Title/date are not
  included.
- `-u`: attribute `xlink:href` (namespace `http://www.w3.org/1999/xlink`, prefix
  `xlink`) on the `dmRef` (or source ident) with value = the operand as given (empty
  string when reading codes from stdin).

**PM (`pmRef`)**. Fields after `PMC`: MIC, ISSUER, NUMBER, VOLUME (first 2 chars
kept); `PME` adds producer, code first. Fewer than 5 (7) fields: `Publication
module code invalid: <code>` / `Publication module extended code invalid:
<code>`, exit 2. Output `<pmRef><pmRefIdent>[identExtension]<pmCode
modelIdentCode pmIssuer pmNumber pmVolume/>[issueInfo][language]</pmRefIdent>[<pmRefAddressItems>[pmTitle][issueDate]</pmRefAddressItems>]</pmRef>`.
Title/date from the file's `pmAddressItems/pmTitle`, `issueDate` (3.0
`pmaddres/pmtitle`, `issdate`), copied and renamed. Warnings `Could not read
title from publication module: <code>` / `Could not read date from publication
module: <code>`. `-S` → `<sourcePmIdent>` (pmCode, language, issueInfo).

**SCORM (`scormContentPackageRef`)**: as PM with `scormContentPackageCode`
attributes `modelIdentCode scormContentPackageIssuer scormContentPackageNumber
scormContentPackageVolume`; invalid → `SCORM content package code invalid:` /
`SCORM content package extended code invalid:`. From a file
(`scormContentPackageAddress`), issueInfo and language are **copied as is**,
`scormContentPackageTitle` and `issueDate` copied into
`scormContentPackageRefAddressItems`. `-S` → `sourceScormContentPackageIdent`.

**Comment (`commentRef`)**: fields MIC, SENDER, YEAR, SEQ, TYPE (fewer than 6
→ `Comment code invalid: <code>`, exit 2). `commentType` = first character of
the type field **lower-cased**. Output `<commentRef><commentRefIdent><commentCode
modelIdentCode senderIdent yearOfDataIssue seqNumber commentType/>[language]</commentRefIdent></commentRef>`.
`-l` from a file copies `commentAddress/commentIdent/language`. No issue, title
or date. `-u` supported.

**DML (`dmlRef`)**: fields MIC, SENDER, TYPE, YEAR, SEQ (fewer than 6 → `DML code
invalid: <code>`); `dmlType` = first char lower-cased. `-i` from a file copies
`dmlAddress/dmlIdent/issueInfo`; from the code as above.

**ICN**: `<infoEntityRef infoEntityRefIdent="<code>"/>` (whole operand base name
including any extension). No options apply.

**CSN (`catalogSeqNumberRef`)**: fields after `CSN`: MIC, SDC, SYS, SUB+SUBSUB,
ASSY, FIG+FIGV, ITEM+ITEMV, ILC (fewer than 9 → `CSN invalid: <code>`, exit 2).
FIG = first 2 chars, FIGV = the rest; ITEM = first 3, ITEMV = rest. Attributes in
this order: `modelIdentCode systemDiffCode systemCode subSystemCode
subSubSystemCode assyCode figureNumber [figureNumberVariant] item [itemVariant]
itemLocationCode`; a variant is omitted if empty or `*`. `-u` supported.

**External publication**: `<externalPubRef><externalPubRefIdent><externalPubCode>CODE</externalPubCode></externalPubRefIdent></externalPubRef>`;
with `-t`, `externalPubTitle` instead of `externalPubCode`. CODE is the operand
base name (e.g. `nofile.xml`), or the stdin line.

### 4.4 `.externalpubs` lookup

For a code with no recognised prefix, the first `externalPubRef` in the file
whose `externalPubRefIdent/externalPubCode` equals the code is used; failing
that, the first whose `externalPubCode` is a **prefix** of the code (so
`ABC-999` and `ABC Manual` both pick an entry with code `ABC`). The definition is
copied verbatim (whatever children it has). `-t`/`-u` etc. are not applied.

### 4.5 Insertion (`-r`)

For each generated reference (operands processed one by one):

- The source (`-s`, default stdin) is read; if unreadable: error
  `Could not read source data module: <src>`, exit 1 (processing stops).
- Verbose: `ref: INFO: Adding reference <code> to <src>...`.
- Without `-S`/`-R`: the reference is appended as the last child of the first
  `refs` element inside `content` (anywhere below it); if there is none, a new
  `refs` is inserted before the first element child of the first `content`
  (or appended to `content` if it has no element children).
- With `-S`/`-R`: the first existing `dmStatus/sourceDmIdent`,
  `pmStatus/sourcePmIdent` or `status/srcdmaddres` is removed (its surrounding
  whitespace stays) and the new ident is inserted **before** the first of
  `dmStatus/repositorySourceDmIdent`, `dmStatus/security`, `pmStatus/security`,
  `status/security` (document order). If no such anchor exists nothing is
  inserted (and nothing removed).
- Output: without `-f`, the modified source is written to `-o` (default stdout).
  Each operand re-reads the *original* source, so two operands give two complete
  documents on stdout (or the last one in `-o`). With `-f` the source file itself
  is rewritten after each operand, so references accumulate.

### 4.6 Issue conversion (`-$`)

For issues below 5.0 the generated element (after everything above, before
output/insertion) is converted with the same issue-downgrade stylesheets as
`s1kd newdm -$` (one stylesheet per target issue, applied directly to the 5.0
element). Observable results for reference elements (see `examples/ref/11-issue-*`):

| target | effect on reference XML |
|---|---|
| 4.2, 4.1 | `dmTitle/infoNameVariant` merged into `infoName` as `infoName + ", " + variant`; `issueDate` removed from `pmRefAddressItems`; rest unchanged |
| 4.0 | as 4.1, plus `catalogSeqNumberRef` becomes `<catalogSeqNumberRef catalogSeqNumberValue="…"/>` where the value is SYS+SUB+SUBSUB+ASSY+FIG+FIGV+ITEM+ITEMV (MIC/SDC/ILC dropped), e.g. `00000001A004A` |
| 3.0, 2.3 … 2.0 | `dmRef` → `refdm` with `avee` children and `issno`/`language` (3.0 attribute names), `dmtitle`/`techname`/`infoname`; `pmRef` keeps its name but contains `pmc` and `pmRefAddressItems/pmtitle`; `commentCode` → `ccode` with `ctype type`; `dmlCode` → `dmlc` with `dmltype type`; `catalogSeqNumberRef` → `<csnref refcsn="…"/>`; `sourceDmIdent` → `srcdmaddres` (3.0) or `sourceDmIdent` with `avee` (2.x); **in the oracle all code values become empty elements/attributes** (`<modelic />`, `issno=""`) — see §8; 2.0 drops `language` from `refdm` |
| ≤ 3.0 with SCORM refs | the oracle **crashes** (unhandled exception, exit 134) |

`infoEntityRef` and `externalPubRef` are unchanged at every issue.

### 4.7 Transforming textual references (`-T`)

Each object is read (unreadable: error `Could not read object: <path>`, exit 1,
processing stops; at verbose: `ref: INFO: Transforming textual references in
<path>...`). Then for each letter of `<types>` in order:

| letter | pattern(s), in order | text nodes searched (built-in, unless `-x`) | element built |
|---|---|---|---|
| `C` | COM | all descendant text nodes | commentRef |
| `D` | DME, then DMC | list *dmc* | dmRef |
| `E` | each `externalPubCode` of `.externalpubs` (literal text, in file order); skipped if no `.externalpubs` | list *epr* | externalPubRef with externalPubCode = matched text (not the definition) |
| `G` | ICN | list *icn* | infoEntityRef |
| `L` | DML | list *dml* | dmlRef |
| `P` | PME, then PMC | list *pmc* | pmRef |
| `S` | SME, then SMC | list *smc* | scormContentPackageRef |
| `Y` | CSN | list *csn* | catalogSeqNumberRef |
| other | — | — | warning `Unknown reference type: <c>`, continue |

Patterns (unanchored, searched within the text; strict mode requires the
prefix, `-g` makes the prefix optional):

- DME/DMC/PME/PMC/COM/DML: the shapes of §4.1, preceded by the prefix (optional
  with `-g`).
- SME/SMC: as PME/PMC with prefix `SME-`/`SMC-`.
- CSN: `CSN-X{2,14}-X{1,4}-X{2,3}-X{2}-X{2,4}-X{3,5}-X{4}-[ABCDT]` (no issue/lang).
- ICN (always): `ICN-X{5}-X{5,10}-[0-9]{3}-[0-9]{2}` or
  `ICN-X{2,14}-X{1,4}-X{6,9}-X-X{5}-X{5}-[A-Z]-[0-9]{2,3}-[0-9]{1,2}` (first match
  of either alternative).

Matching is case-sensitive. For each selected text node, repeatedly find the
leftmost match in the remaining text; the node is split into: text before, the new
element (built from the matched text, prefixed if it lacked the prefix, as if it
were an operand without a file — so `-i`/`-l` take issue/language from the matched
code and warn if absent), and the text after, which is searched next. In `-g` mode a
match immediately preceded by a conflicting prefix is not converted and searching
continues after it: DM matches preceded by `CSN-`, CSN preceded by `DMC-`, PM
preceded by `SMC-`, SMC preceded by `PMC-`. Text inside elements created by an
earlier letter is not re-scanned by later letters unless the node lists include
those elements.

Context: the document element, or with `-c` the first `content` element (if none,
that letter does nothing). The text-node set is evaluated relative to the context.

**Built-in text-node lists** (data; each is the union of the text-node children of
the named elements, self or descendant of the context):

- *dmc*: action, actref, applicCrossRefTableRef, applicRef, assocWarningMalfunction,
  attentionListItemPara, bitMessage, brDecisionPointText, brexDmRef, brexref,
  captext, captionText, caseCond, cautionRef, cctref, change, changeInline,
  closetxt, condCrossRefTableRef, condit, controlAuthority, copyright,
  copyrightPara, def, definitionTitle, dmEntry, dmlEntry, dmNode, dm-node,
  dmRefGroup, emphasis, enterpriseRef, entry, exportRegistrationStmt,
  expstatement, frontMatterDmEntry, functionalPhysicalAreaRef, hotspot,
  icnObject, item, lcObjectiveItem, listItemDefinition, listItemTerm,
  materialSetRef, msgdesc, notePara, organizationref, para, pctref, pmEntry,
  pmentry, productCrossRefTableRef, reasonForAmendment, refdm, refs, reqCondDm,
  reqcondm, reqTechInfo, rfa, rqmtSource, scoEntryContent, scoEntryItem,
  simpleRefPara, sourceDocRef, term, termTitle, title, tocEntry, trainingStep,
  warningAndCautionPara, warningMalfunction, warningRef, wmlf2desc, wmlfdesc.
- *pmc*: action, attentionListItemPara, brDecisionPointText, captionText,
  caseCond, changeInline, definitionTitle, dmlEntry, emphasis, entry,
  frontMatterPmEntry, listItemDefinition, listItemTerm, notePara, para, pmEntry,
  pmRefGroup, reasonForAmendment, refs, reqCondPm, reqTechInfo, rqmtSource,
  simpleRefPara, sourceDocRef, termTitle, title, tocEntry, warningAndCautionPara.
- *epr*: action, attentionListItemPara, brDecisionPointText, captionText,
  caseCond, changeInline, definitionTitle, emphasis, entry, externalSco,
  frontMatterExternalPubEntry, listItemDefinition, listItemTerm, notePara, para,
  pmEntry, reasonForAmendment, refs, reqCondExternalPub, reqTechInfo,
  rqmtSource, simpleRefPara, sourceDocRef, termTitle, title, tocEntry,
  warningAndCautionPara.
- *csn*: alteredFromPart, embeddedSpareDescr, embeddedSupplyDescr,
  embeddedSupportEquipDescr, equip, hotspot, icnObject,
  localFabricationMaterial, lru, optionalPart, preferredSparePart, referTo,
  replacedBy, sbAlteredToPart, sbRemovedSpareDescr, spareDescr, sru,
  supplyDescr, supportEquipDescr.
- *dml*: dmlEntry, dmlRefGroup, dmlStatus.
- *icn*: dmlEntry.
- *smc*: scoEntryItem.

`-x <xpath>` replaces the list for every letter; it is evaluated relative to the
context and must select text nodes (other node kinds are ignored). An invalid
XPath: error `Invalid XPath expression: <xpath>`, exit 4.

Output: the transformed document to stdout (serialisation as in §5) followed by
`\n`, or with `-f` back to the file. With `-L`, an unreadable list file: error
`Could not read list: <path>` (exit status unaffected), continue.

## 5. Outputs

- A generated reference is printed as a single line: the element's XML in .NET
  style (double-quoted attributes, `<x />` for empty elements, no XML
  declaration, no indentation) followed by `\n`. With `-o <dst>` the same XML is
  written to the file **without** a trailing newline (each operand overwrites it).
- Documents (`-r`, `-T`): `<?xml version="1.0" encoding="utf-8"?>` followed
  directly by the original content (whitespace preserved; if the source had no
  newline after its own declaration — or no declaration — the root follows `?>`
  immediately), then an extra `\n` on stdout. Files written (`-f`, `-o` with `-r`)
  are UTF-8 without BOM and without the extra newline.

## 6. Exit codes

| code | name | when |
|---|---|---|
| 0 | | success (warnings do not change it) |
| 1 | EXIT_MISSING_FILE | `-r` source unreadable; `-T` object unreadable |
| 2 | EXIT_BAD_INPUT | invalid code for its type; unknown option; missing option argument |
| 3 | EXIT_BAD_ISSUE | unsupported `-$` issue |
| 4 | EXIT_BAD_XPATH | invalid `-x` XPath |
| 134 | (crash) | oracle bugs of §8 |

## 7. Built-in data and stylesheets

- `elems/{dmc,pmc,epr,csn,dml,icn,smc}.txt` — the text-node lists of §4.7 (data).
- `ref.xsl` — derive a code from a file's ident (§4.2, prose).
- Issue-downgrade stylesheets shared with `newdm` (§4.6).

## 8. Known deviations / bugs of the oracle

- **4.x PM with a non-standard file name**: §4.2 yields `PMC-_<iss>-<iw>_<lang>-<c>`
  (no code part) and the tool fails with `Publication module code invalid:
  PMC-_004-00_en-CA`, exit 2 (`examples/ref/06`).
- **`URN:S1000D:` with any option** (e.g. `-i`): the oracle tries to open the URN as
  a file and crashes (unhandled exception, exit 134). Without options it works.
  A reimplementation should treat a URN operand as a code with no file.
- **Downgrade to 3.0/2.x** loses every code value (empty `avee` children, empty
  `issno`/`language` attributes, empty `pmc`/`ccode`/`dmlc` children); upstream is
  expected to carry the values over. SCORM references at ≤ 3.0 crash.
- Learn code is taken only from two separate fields (`-H10-A`), not from the S1000D
  combined form (`-H10A`).
- Language from a code with no issue part (e.g. `COM-…-Q_EN-CA`, `DMC-…-D_EN-CA`)
  is not found (warning) because the language is looked for after the second `_`.
- Language from a file is copied without case change; from a code it is
  lower-cased.
- `-R` inserted with `-r -S` replaces an existing `sourceDmIdent` rather than an
  existing `repositorySourceDmIdent`.
- A value-taking option without its value exits 2 silently.

## 9. Test scenarios

Transcripts under `specs/examples/ref/`:

1. `01-codes-of-every-type` — DMC, DME with learn, 3-char subsystem split, DMC with
   combined learn field (ignored), PMC, PME, SMC, COM (type lower-cased), DML, ICN,
   CSN with/without `*` variants, plain text → externalPubRef.
2. `02-issue-and-language-from-code` — `-i -l`, bundled `-il`, warnings when the
   code has no issue / no second `_`.
3. `03-guess-prefix` — `-g` for DMC, DME, PMC, COM, DML; lower case not guessed.
4. `04-from-files-title-date-url` — title, infoName, infoNameVariant, issueDate,
   xlink:href; `-t -d` for a code without a file (warnings); `-t` on a nonexistent
   file → externalPubTitle.
5. `05-source-and-repository-ident` — `-S -u`, `-R`, `-S` for a PM.
6. `06-non-standard-file-names` — DM resolved via its ident; 4.x PM bug (exit 2).
7. `07-externalpubs` — exact match, prefix match, `-t`, unreadable `-3` file.
8. `08-insert-into-source` (two documents), `09-insert-source-ident-verbose`,
   `10-insert-overwrite-and-out` (`expected-files/`).
9. `11-issue-4.2`, `11-issue-4.0`, `11-issue-3.0`, `11-issue-2.0`.
10. `12-smc-downgrade-crash`.
11. `13-transform-all` — only element lists that contain `para` convert there (DM,
    PM, COM, external pub); CSN/ICN/DML/SMC in `para` are left as text.
12. `14-transform-options` — `-c -g`, `-x`, unknown letter, invalid XPath (exit 4).
13. `15-transform-list-and-overwrite` — `-L -f`, missing object (exit 1), missing
    list, quiet.
14. `16-codes-on-stdin` — lines trimmed, blank lines skipped.
15. `17-errors` — help, version, invalid codes, bad issue, missing value, unknown
    and bad bundled options, quiet.
16. `18-urn-prefix`.
