# s1kd-newdm — create a new data module

Version line: `newdm (s1kd-tools) 6.0.0`

Shared behaviour of the `new*` family is in `specs/tools/new-common.md` (cited as
"common §n"). Transcripts: `specs/examples/newdm/`.

## 1. Purpose

Creates one new S1000D data module from a built-in template chosen by the data module's
**information code** (via a `.dmtypes` table) or by `-T`, fills in its identification and
status section from options and `.defaults`, optionally derives its tech name from an SNS
(maintained SNS or a project BREX), optionally generates BREX rules from the
`.defaults`/`.dmtypes` (for BREX data modules), optionally down-issues it to an older
S1000D issue, and writes it as `DMC-<code>_<issue>_<lang>.XML`.

## 2. Synopsis and options

```
s1kd newdm [options]
```

Parsing is the exact-match style (common §2): no bundling, no positional arguments (any
non-option argument is `newdm: ERROR: Unknown option: <arg>`, exit 2), value options take
the next argument verbatim. A missing value: `newdm: ERROR: <opt as typed> requires an
argument`, exit 2. Repeating an option: the last value wins, except `-j` (first wins).

`-h`, `-?`, `--help` print this text on stdout (exit 0) — bytes in
`examples/newdm/01-help/expected.stdout`:

```
Usage: s1kd-newdm [options]

Options:
  -$, --issue <issue>               Specify which S1000D issue to use.
  -@, --out <path>                  Output to specified file or directory.
  -%, --templates <dir>             Use templates in specified directory.
  -~, --dump-templates <dir>        Dump default templates to a directory.
  -,, --dump-dmtypes-xml            Dump default dmtypes XML.
  -., --dump-dmtypes                Dump default dmtypes text file.
  -!, --no-infoname                 Do not include an info name.
  -B, --generate-brex-rules         Generate BREX rules from .defaults file.
  -D, --dmtypes <dmtypes>           Specify .dmtypes file name.
  -d, --defaults <defaults>         Specify .defaults file name.
  -f, --overwrite                   Overwrite existing file.
  -j, --brexmap <map>               Use a custom .brexmap file.
  -M, --maintained-sns <SNS>        Use one of the maintained SNS.
  -N, --omit-issue                  Omit issue/inwork from filename.
  -P, --sns-levels <levels>         Levels of SNS to include in tech name.
  -p, --prompt                      Prompt the user for each value.
  -q, --quiet                       Don't report an error if file exists.
  -S, --sns <BREX>                  Get tech name from BREX SNS.
  -v, --verbose                     Print file name of new data module.
  --version                         Show version information.

In addition, the following pieces of meta data can be set:
  -#, --code <code>                 Data module code
  -a, --act <ACT>                   ACT data module code
  -b, --brex <BREX>                 BREX data module code
  -C, --country <country>           Country ISO code
  -c, --security <sec>              Security classification
  -I, --date <date>                 Issue date
  -i, --infoname <info>             Info name
  -k, --skill <skill>               Skill level
  -L, --language <lang>             Language ISO code
  -m, --remarks <remarks>           Remarks
  -n, --issno <iss>                 Issue number
  -O, --origcode <CAGE>             Originator CAGE code.
  -o, --origname <orig>             Originator enterprise name
  -R, --rpccode <CAGE>              Responsible partner company CAGE code.
  -r, --rpcname <RPC>               Responsible partner company enterprise name
  -s, --schema <schema>             Schema
  -T, --type <type>                 DM type (descript, proced, frontmatter, etc.)
  -t, --techname <tech>             Tech name
  -V, --infoname-variant <variant>  Info name variant
  -w, --inwork <inwork>             Inwork issue
  -z, --issue-type <type>           Issue type
```

`--version` prints `newdm (s1kd-tools) 6.0.0`.

| option | long | arg | effect | `.defaults` key |
|---|---|---|---|---|
| `-#` | `--code` | code | Data module code (§4.2). A value **without any `-`** is taken as a model ident code and a random code is generated from it immediately (§4.2.3). | the 13 component keys |
| `-$` | `--issue` | issue | Target S1000D issue (common §6). Validated on parse: `newdm: ERROR: Unsupported issue: <v>`, exit 6. | `issue` |
| `-@` | `--out` | path | Output file, or existing directory (common §8). | |
| `-%` | `--templates` | dir | Template directory (§7). | `templates` |
| `-~` | `--dump-templates` | dir | Write the 22 built-in templates into `<dir>` and exit 0; missing dir: `newdm: ERROR: Cannot dump templates in directory: <dir>`, exit 7. Acts when reached. | |
| `-,` | `--dump-dmtypes-xml` | | Print the built-in `.dmtypes` (XML form) to stdout, exit 0. | |
| `-.` | `--dump-dmtypes` | | Print the built-in `.dmtypes` (text form), exit 0. | |
| `-!` | `--no-infoname` | | No info name: neither `.defaults` nor `.dmtypes` may supply one, and the `infoName` element is removed. `-i` still sets one. | |
| `-B` | `--generate-brex-rules` | | Generate BREX context rules (§4.8). | |
| `-D` | `--dmtypes` | file | `.dmtypes` file to use instead of searching (§4.4). | |
| `-d` | `--defaults` | file | `.defaults` file to use instead of searching (common §3). | |
| `-f` | `--overwrite` | | Overwrite an existing output file. | |
| `-j` | `--brexmap` | file | `.brexmap` for `-B` (§4.8). First `-j` wins. | |
| `-M` | `--maintained-sns` | name | Use a built-in maintained SNS (§4.6, §7.3). | `maintainedSns` |
| `-N` | `--omit-issue` | | Omit `_<issno>-<inwork>` from the file name. | |
| `-P` | `--sns-levels` | n | SNS levels in the tech name (§4.6). Parsed like C `atoi` (leading digits, optional sign; junk → 0); 0 means 1. | `snsLevels` |
| `-p` | `--prompt` | | **Accepted and ignored** (no prompting; upstream prompts). | |
| `-q` | `--quiet` | | If the output exists: exit 0 silently, write nothing. | |
| `-S` | `--sns` | code | Take the tech name from the SNS of this BREX data module (§4.6). | `sns` |
| `-v` | `--verbose` | | Print the output file name. | |
| `-a` | `--act` | code | ACT data module code for `applicCrossRefTableRef` (§4.7). Without it the reference is removed. | `act` |
| `-b` | `--brex` | code | BREX data module code for `brexDmRef`; also an SNS source (§4.6). | `brex` |
| `-C` | `--country` | text | `countryIsoCode` | `countryIsoCode` |
| `-c` | `--security` | text | `securityClassification` (fallback `01`) | `securityClassification` |
| `-I` | `--date` | date | Issue date (common §5, split style, ≥3 parts; bad date exit 5, no message) | |
| `-i` | `--infoname` | text | Info name | `infoName` |
| `-k` | `--skill` | text | `skillLevelCode`; without it the `skillLevel` element is removed | `skillLevelCode` |
| `-L` | `--language` | text | `languageIsoCode` | `languageIsoCode` |
| `-m` | `--remarks` | text | Remarks; without it the `remarks` element is removed | `remarks` |
| `-n` | `--issno` | text | `issueNumber` (fallback `000`) | `issueNumber` |
| `-O` | `--origcode` | text | originator `enterpriseCode` | `originatorCode` |
| `-o` | `--origname` | text | originator `enterpriseName` | `originator` |
| `-R` | `--rpccode` | text | RPC `enterpriseCode` | `responsiblePartnerCompanyCode` |
| `-r` | `--rpcname` | text | RPC `enterpriseName` | `responsiblePartnerCompany` |
| `-s` | `--schema` | URL | Replaces the root's `xsi:noNamespaceSchemaLocation` | `schema` |
| `-T` | `--type` | schema | Template type (§7.1), bypassing `.dmtypes` | |
| `-t` | `--techname` | text | Tech name (also disables SNS tech names) | `techName` |
| `-V` | `--infoname-variant` | text | `infoNameVariant` | `infoNameVariant` |
| `-w` | `--inwork` | text | `inWork` (fallback `01`) | `inWork` |
| `-z` | `--issue-type` | text | `dmStatus/@issueType` (template: `new`) | `issueType` |

Further `.defaults` keys for the code: `modelIdentCode`, `systemDiffCode`, `systemCode`,
`subSystemCode`, `subSubSystemCode`, `assyCode`, `disassyCode`, `disassyCodeVariant`,
`infoCode`, `infoCodeVariant`, `itemLocationCode`, `learnCode`, `learnEventCode`.
No values are validated (any text is accepted for any attribute) except as stated.

## 3. Inputs

- `.defaults` (common §3; `-d`), `.dmtypes` (§4.4; `-D`), `.brexmap` (§4.8; `-j`) — each
  found by searching the current directory and its ancestors unless named.
- SNS/BREX data modules for `-S`/`-b` tech names (§4.6), searched under the directory of
  the `.defaults` file.
- A template directory (`-%`).
- No stdin, no positional files.

## 4. Behaviour

The steps run in this order; the first failure ends the run.

1. Parse options (dump options act immediately).
2. Locate `.defaults` and `.dmtypes` (unless `-d`/`-D`), read the brexmap (§4.8).
3. If `-B`: start the rule group with the info-code rule (§4.8).
4. Read `.defaults` (fills only unset fields; adds `-B` rules).
5. If `-#` is `-`: generate a random code (§4.2.3).
6. If a `-#` code is set: parse it (§4.2) — its components **replace** any from
   `.defaults` (including clearing `learnCode`/`learnEventCode` if the code has none).
7. If the schema is still unknown, or the info name is still empty and `-!` is not
   given: consult `.dmtypes` (§4.4).
8. Check required code components (§4.3).
9. If `-t` was **not** given and any of `-M`/`maintainedSns`, `-S`/`sns`, or a BREX code
   (`-b`/`brex`) is set: derive the tech name from an SNS (§4.6).
10. Fallbacks: issue 7, issue number `000`, in-work `01`, security `01`; language and
    country (common §4) — then lower/upper-case them; SNS levels 0 → 1.
11. Select and load the template (§7.2).
12. Set the metadata (§4.7).
13. If the issue is older than 7: if no BREX code was given, set the issue's default BREX
    (common §6.2); down-issue (common §10).
14. Compute the file name (§5.1), check for an existing file, write, print if `-v`.

### 4.2 The data module code (`-#`)

A leading `DMC-` (case-sensitive) is removed. The rest is split at **every** `-` into
fields; components are taken as follows (field numbers from 1):

| field | gives | rule |
|---|---|---|
| 1 | `modelIdentCode` | non-empty; first 14 characters |
| 2 | `systemDiffCode` | non-empty; first 4 |
| 3 | `systemCode` | non-empty; first 3 |
| 4 | `subSystemCode`, `subSubSystemCode` | at least 2 characters; 1st and 2nd (extra ignored) |
| 5 | `assyCode` | non-empty; first 4 |
| 6 | `disassyCode`, `disassyCodeVariant` | at least 2 characters; first 2, then the rest (first 3 of it; may be empty) |
| 7 | `infoCode`, `infoCodeVariant` | at least 4 characters; first 3, then the 4th |
| 8 | `itemLocationCode` | non-empty; 1st character |
| 9 | `learnCode` | at least 3 characters; first 3 (optional) |
| 10 | `learnEventCode` | non-empty; 1st character (optional) |

Parsing stops at the first field that is missing or too short. The code is valid when
**exactly fields 1–8** were taken (11 components) or **fields 1–10** (13 components);
fields after the 10th are ignored. Otherwise: `newdm: ERROR: Bad data module code: <value
as given>`, exit 3 (`13-bad-code`).

**Learn codes must be written as two fields**, `…-D-H10-A`, giving file name
`…-D-H10A_…` (`11-learn-code`). The standard spelling `…-D-H10A` is rejected (field 9
`H10A` is taken as learn code `H10`, field 10 is missing → 12 components; transcript
`12-learn-code-standard-form-rejected`). Upstream accepts `H10A`; this is an oracle
deviation, and it means `dmrl`'s generated `newdm` commands for learn codes fail
(`dmrl.md` §8).

#### 4.2.3 Random codes

`-# -` generates a code using the `modelIdentCode` (from `.defaults`, or 14 random
characters if none); `-# <text>` where `<text>` contains no `-` generates one with `<text>`
as model ident code. Form: `<MIC>-<4>-<2>-<2>-<4>-<5>-000A-D`, each `<n>` being *n*
random characters from `A`–`Z` and `0`–`9` — so the `systemCode` has 2 characters, the
`disassyCodeVariant` 3, and the info code is `000` (schema `descript`). Not testable for
exact output; check the shape only.

### 4.3 Required components

All of `modelIdentCode`, `systemDiffCode`, `systemCode`, `subSystemCode`,
`subSubSystemCode`, `assyCode`, `disassyCode`, `disassyCodeVariant`, `infoCode`,
`infoCodeVariant`, `itemLocationCode` must be non-empty. Otherwise:

```
newdm: ERROR: Missing required DMC components: DMC-<MIC>-<SDC>-<SYS>-<SUB><SUBSUB>-<ASSY>-<DIS><DISV>-<INFO><INFOV>-<ILC>
```

with `???` for each empty component (`14-missing-components`:
`DMC-???-???-???-??????-???-??????-??????-???`), exit 3.

### 4.4 `.dmtypes` — information code → schema and info name

Located by `-D <file>`, else by searching for `.dmtypes` (common §3.1). If the file does
not exist, the **built-in table** is used (`-,` prints it as XML, `-.` as text; 580
entries, transcripts `26`/`27`; the two dumps are data and must be reproduced byte for
byte). If the file exists, it is parsed as XML if possible, else as text; it is then the
only table (no fallback to the built-in one even if nothing matches).

**XML form**: element children of the root with both `infoCode` and `schema` attributes;
optional `infoName` and `infoNameVariant` attributes:

```xml
<dmtypes>
  <type infoCode="040" schema="descript" infoName="Description" infoNameVariant="Overview"/>
</dmtypes>
```

**Text form**: per line, a key (first whitespace-delimited token), a schema (second
token) and an optional info name (rest of the line, leading whitespace skipped). Lines
with fewer than two tokens are ignored. There is no infoNameVariant in the text form.

**Key matching.** A key has the shape `<code>[<variant>][-<itemloc>[-<learn>[<event>]]]`:
the part before the first `-` gives a 3-character info code and an optional 1-character
variant (its 4th character); the second part's 1st character is the item location; the
third part's first 3 characters the learn code and its 4th the learn event code. Each
part that is **present** must equal the data module's component, or be a wildcard: `*`
for variant, item location and learn event code, `***` for the learn code. Absent parts
match anything. So `040` matches every `040x-y`; `040*-*` likewise; `040B-C` only
`040B-C`. The info code itself must match exactly (case-sensitive).

Entries are scanned in file order; for each matching entry:

- if the schema is still unknown, it becomes that entry's schema;
- if the entry has an info name, the info name is still empty and `-!` is not set, it
  becomes the info name — and, in the XML form, the entry's `infoNameVariant` becomes the
  variant if none is set.

So schema and info name can come from different entries (the first matching entry, and
the first matching entry that has an info name). `.dmtypes` is consulted only if the
schema or the info name is still missing (step 7); with `-T` and `-i` (or `-T` and `-!`)
it is not read at all. Transcripts `32`, `33`, `52`.

### 4.5 No schema

If no schema results (no `-T`, no `.dmtypes` match):
`newdm: ERROR: No schema defined for information type <INFO><INFOV>-<ILC>` (or
`…-<ILC>-<LEARN><EVENT>` when a learn code is set), exit 2 (`15-unknown-infocode`).

### 4.6 Tech name from an SNS

Applies only when `-t` was not given (a `techName` from `.defaults` **is** replaced by an
SNS title if one is found). The SNS document is chosen as follows, first success wins:

1. `-M <name>` (or `maintainedSns`): one of the built-in maintained SNS (§7.3). An
   unknown name selects nothing here (the error comes later only for `-T brex`).
2. `-S <code>` (or `sns`): a BREX data module file found by code (below).
3. the BREX code (`-b` or `brex`): a file found by code.

**Finding a file by code**: the search directory is the directory of the `.defaults`
file in use (the current directory if none was found or named). Every file under it,
**recursively**, is considered. The pattern is the code itself if it starts with `DMC-`
(case-sensitive test), else `DMC-` + code. A file matches when its name starts with the
pattern, compared case-insensitively, `?` in the pattern matching any character
(`specs/core/foundation.md` §3.3). Of all matches the one whose **file name** is greatest
(ordinal, case-insensitive comparison) is used — normally the latest issue
(`38-sns-from-brex-file`: `…_001-00_EN-US.XML` in a subdirectory beats `…_000-00_EN-US.XML`).
If nothing matches, step 2 falls through to step 3; if no document is found the tech name
is left unchanged. (The matched file is parsed as XML; a non-XML match crashes the oracle.)

**Finding the title**: with the data module's `systemCode` S, `subSystemCode` U,
`subSubSystemCode` V, `assyCode` A, look (anywhere in the document) for, in this order:

1. an `snsSystem` whose `snsCode` child is S, with an `snsSubSystem` child (code U), with
   an `snsSubSubSystem` child (code V), with an `snsAssy` child (code A) → its `snsTitle`;
2. else the `snsSubSubSystem`'s `snsTitle` (S/U/V);
3. else the `snsSubSystem`'s `snsTitle` (S/U);
4. else the `snsSystem`'s `snsTitle` (S).

Codes are compared as exact strings (`snsCode` text). If none matches, the tech name is
left unchanged — and is empty if nothing else set it (`38`, third command).

**Levels (`-P n`)**: the tech name is the found title prefixed by up to *n*−1 ancestor
titles, nearest last, separated by ` - `; an ancestor whose title equals the title just
below it is skipped (so system "Fuel" / sub-system "Fuel" gives one "Fuel"). Default 1 (no
ancestors). `n` larger than the depth just stops at the system.

```
-P 1: Pump assembly
-P 4: Engine - Fuel - Pumps - Pump assembly
-M generic, 05-10, -P 3: Scheduled/unscheduled maintenance - Time limits
```

Transcripts `36`–`39`.

### 4.7 Setting the metadata

In the loaded template (paths relative to `dmodule/identAndStatusSection`; "first"
means the first such element in the whole document):

| item | rule |
|---|---|
| `-s` | root attribute `xsi:noNamespaceSchemaLocation` set to the value |
| `dmAddress/dmIdent/dmCode` | the 11 code attributes set; `learnCode`, `learnEventCode` added only if non-empty |
| `dmIdent/language` | `languageIsoCode`, `countryIsoCode` |
| `dmIdent/issueInfo` | `issueNumber`, `inWork` |
| `dmAddressItems/issueDate` | `year`, `month`, `day` (common §5) |
| `dmStatus/@issueType` | set only if `-z`/`issueType` given |
| `sbOriginalIssueDate/issueDate` | for schema `sb` only: same date as `issueDate` (`43`) |
| `dmStatus/security/@securityClassification` | set |
| `dmTitle/techName` | text set (empty → `<techName></techName>`) |
| `dmTitle/infoName` | text set if an info name is known, **else the element is removed** |
| `dmTitle/infoNameVariant` | text set if a variant is known, else removed |
| RPC | `dmStatus/responsiblePartnerCompany/@enterpriseCode` if `-R`; name: if the document has a `responsiblePartnerCompany/enterpriseName` (first), its text is set, else a new `enterpriseName` is appended to the RPC |
| originator | same with `originator` and `-O`/`-o` |
| skill level | first `skillLevel`: `skillLevelCode` set, or the element removed if no skill level |
| remarks | first `remarks`: a `simplePara` with the text appended, or the element removed |
| ACT | with `-a`: the first `applicCrossRefTableRef/dmRef/dmRefIdent/dmCode` gets the ACT code's attributes (common §6.3, directory and `DMC-` prefix dropped); else the first `applicCrossRefTableRef` is removed |
| BREX | with a BREX code: the first `brexDmRef/dmRef/dmRefIdent/dmCode` gets its attributes |
| `-B` | the rule group (§4.8) appended to the first `contextRules` (brex template) |

ACT and BREX codes are parsed like §4.2 (11 or 13 components). A bad one exits **4 with
no message** (`48-bad-act-code`, `49-bad-brex-code`). The ACT/BREX elements' attributes
are simply set, so a 13-component code adds learn attributes.

### 4.8 `-B`: BREX rules from `.defaults` and `.dmtypes`

The **brexmap** maps configuration keys to XPaths. It is `-j <file>` if that file
exists, else a `.brexmap` found by searching (common §3.1), else the built-in map (the
same bytes as `defaults -J`, see `defaults.md` §7):

```xml
<brexMap>
  <dmtypes path="//@infoCode"/>
  <default path="//@countryIsoCode" ident="countryIsoCode"/>
  …
</brexMap>
```

With `-B`, a `structureObjectRuleGroup` is built:

1. If the brexmap has a `dmtypes` element: a first `structureObjectRule` (with an `id`
   attribute copied from the mapping's `id`, if any) containing
   `<objectPath allowedObjectFlag="2">` = the mapping's `path`, and
   `<objectUse>The information code used is not in the allowed set.</objectUse>`.
2. For **every** `.defaults` entry, in file order, whose key has a brexmap `default`
   element with that `ident` (first such element): a `structureObjectRule` (with `id` if
   the mapping has one) containing `objectPath` (`allowedObjectFlag="2"`, the mapping's
   `path`), `<objectUse><key> must be <value></objectUse>`, and
   `<objectValue valueAllowed="<value>"/>`. The rule uses the `.defaults` value even when
   the command line overrides that field; duplicate keys give duplicate rules.
3. If `.dmtypes` is consulted (step 7), **every** entry of it (not only matches), in
   order, appends `<objectValue valueAllowed="<key>">infoName</objectValue>` (no text if
   the entry has no info name) to the **first** rule of the group. With no `.dmtypes`
   file this is the whole built-in table (580 values).

The group is appended to the template's first `contextRules` element (if there is none,
it is discarded). New elements carry no whitespace. Transcript
`44-brex-generate-rules`.

## 5. Outputs

### 5.1 File name

```
DMC-<MIC>-<SDC>-<SYS>-<SUB><SUBSUB>-<ASSY>-<DIS><DISV>-<INFO><INFOV>-<ILC>[-<LEARN><EVENT>]_<ISSNO>-<INWORK>_<LANG>-<COUNTRY>.XML
```

`-<LEARN><EVENT>` only when **both** learn components are set; `_<ISSNO>-<INWORK>` omitted
with `-N`; `<LANG>` upper-cased. `-@` per common §8. Existing file: `newdm: ERROR: <name>
already exists. Use -f to overwrite.` (or `<dir>/<name>`), exit 1; with `-q` exit 0.

### 5.2 stdout / stderr

stdout: nothing, or the file name with `-v` (common §8), or dumps/help/version. A write
failure (e.g. missing directory in a `-@` file path): `newdm: ERROR: Could not write
<path>: <system message>`, exit 9.

### 5.3 XML

Common §9: direct output is the template with metadata applied (byte-exact transcripts
`03`–`11`, `30`–`44`, `60-issue-7-all-templates`); down-issued output per common §9.2
and §10 (`60-issue-*-all-templates`).

## 6. Exit codes

| code | when |
|---|---|
| 0 | success; also help, version, dumps, and an existing file with `-q` |
| 1 | output file exists (no `-f`/`-q`) |
| 2 | unknown option or positional argument; missing option value; no schema for the info code; unknown schema (`-T`); schema not available for the issue; template missing in `-%` dir; unknown maintained SNS for a BREX |
| 3 | bad `-#` code; missing required code components |
| 4 | bad ACT or BREX code (no message) |
| 5 | bad `-I` date (no message) |
| 6 | unsupported issue (`-$`: message; `issue` in `.defaults`: no message) |
| 7 | `-~` directory does not exist |
| 9 | the output file cannot be written |
| 134 | (crash) learn code + down-issue to ≤ 3.0 (common §10.7) |

(8, "encoding error" upstream, is never produced.)

## 7. Built-in data

### 7.1 Templates

22 templates, one per schema name; `-~ <dir>` writes them all as `<schema>.xml`
(transcript `28-dump-templates` holds every file). Schemas and the issues each is offered
for (`-$`); asking for another combination fails with
`newdm: ERROR: No schema <schema> for issue <issue>`, exit 2:

| schema | issues |
|---|---|
| `descript`, `proced`, `process`, `ipd`, `fault`, `crew`, `schedul`, `wrngdata`, `wrngflds` | all (2.0 – 7) |
| `container` | 2.3 – 7 |
| `appliccrossreftable`, `prdcrossreftable`, `condcrossreftable` | 3.0 – 7 |
| `brex` | 2.2, 2.3, 3.0, 4.0 – 7 |
| `checklist`, `learning` | 4.0 – 7 |
| `frontmatter`, `comrep`, `sb`, `scocontent` | 4.1 – 7 |
| `brdoc` | 4.2 – 7 |
| `techrep` | 2.3, 3.0, 4.0 only — **not 7**, so `techrep` cannot be created at the default issue |

Any other `-T` value: `newdm: ERROR: Unknown schema <schema>`, exit 2. All templates are
Issue 7 objects (`xsi:noNamespaceSchemaLocation=
"http://www.s1000d.org/S1000D_7/xml_schema_flat/<schema>.xsd"`); the older-issue output
is produced by common §10.

### 7.2 Template selection

1. No schema → §4.5.
2. With `-%` (or `templates`): `<dir>/<schema>.xml` must exist, else
   `newdm: ERROR: No schema <schema> in template directory "<dir>".`, exit 2. **No
   schema-name or issue check** is made, and `-M` is not used as skeleton.
3. Unknown schema / not available for the issue → §7.1 errors.
4. Schema `brex` with `-M`/`maintainedSns`: the maintained SNS document itself is the
   skeleton (§7.3); unknown name → `newdm: ERROR: No maintained SNS: <name>`, exit 2.
5. Otherwise the built-in template.

### 7.3 Maintained SNS

Eight S1000D maintained SNS BREX data modules are built in. `-M` names are matched
**case-insensitively**:

| `-M` name | built-in data module | systems / sub-systems / sub-sub-systems |
|---|---|---|
| `Generic` | `DMC-S1000D-A-08-02-0100-00A-022A-D_EN-CA` | 14 / 75 / 28 |
| `Support and training equipment` | `…-0200-…` | 83 / 0 / 0 |
| `Ordnance` | `…-0300-…` | 82 / 325 / 0 |
| `General communications` | `…-0400-…` | 71 / 303 / 0 |
| `Air vehicle, engines and equipment` | `…-0500-…` | 73 / 429 / 1 |
| `Tactical missiles` | `…-0600-…` | 13 / 45 / 0 |
| `General surface vehicles` | `…-0700-…` | 66 / 300 / 0 |
| `General sea vehicles` | `…-0800-…` | 121 / 313 / 0 |

Each is an Issue 7 BREX data module (`<!DOCTYPE dmodule>`, schema `brex.xsd`, tech name
`Maintained SNS - <name>`) whose `content/brex/snsRules/snsDescr` holds the nested
`snsSystem` / `snsSubSystem` / `snsSubSubSystem` elements, each with `snsCode` and
`snsTitle` children; there are no `snsAssy` levels. **How to obtain the data:** transcript
`61-maintained-sns-brex-skeletons` runs `newdm -T brex -M "<name>"` for all eight; because
the SNS document is the skeleton, each output file is the built-in SNS module with only the
metadata of §4.7 changed (identity, title, dates, status and `contextRules` lines) — the
`snsRules` content is byte-identical to the built-in data. Reconstruct the eight files
from those outputs.

### 7.4 Default `.dmtypes`

Transcripts `26-dump-dmtypes-text` (text form: `<code>  <schema padded to 21 columns>
<info name>` per line, 580 lines) and `27-dump-dmtypes-xml` (`<dmtypes>` with `<type
infoCode schema infoName/>`). All keys are plain 3-character info codes. Schemas used:
`descript` 233, `proced` 296, `comrep` 16, `fault` 16, `checklist` 6, `ipd` 2, `sb` 2,
`appliccrossreftable` 2, and one each for `brex` (022), `brdoc` (024),
`prdcrossreftable` (00P), `condcrossreftable` (00Q), `container` (914), `process` (951),
`learning` (952). `frontmatter`, `scocontent`, `crew`, `schedul`, `wrngdata`, `wrngflds`,
`techrep` have no info code in the table and need `-T` (or a project `.dmtypes`).

### 7.5 Down-issue stylesheets

Common §10.

## 8. Known deviations / bugs

1. `-p` is ignored (upstream prompts for every value interactively).
2. Learn codes must be given as `-H10-A` (§4.2); the standard `-H10A` is rejected.
3. Bad dates, bad ACT/BREX codes and a bad `issue` default exit without a message.
4. Down-issue to ≤ 3.0 loses attribute values and crashes on learn codes (common §10.7).
5. `-S`/`-b` SNS search is recursive over the whole `.defaults` directory tree and a
   non-XML file whose name matches crashes the oracle.
6. An RPC/originator name is written into the **first** matching element of the whole
   document, which for the SNS skeleton is still the module's own status.

## 9. Test scenarios

Each has a transcript under `specs/examples/newdm/`.

1. `01-help`, `02-version` — texts above.
2. `03-basic-descript` — info code 040 → `descript`, info name "Description", file
   `DMC-EX-A-00-00-00-00A-040A-D_000-01_EN-US.XML`, `-v` prints it.
3. `04-default-language-und-zz`, `05-lang-from-env` (`LANG=fr_CA.UTF-8` → `fr`/`CA`).
4. `06-omit-issue` — `DMC-` prefix in `-#` accepted; `-N` → `…-040A-D_EN-US.XML`.
5. `07-no-infoname` — `infoName` removed (its line becomes blank indentation).
6. `08-all-metadata` — every metadata option; language `EN`/country `us` normalised.
7. `09-procedure-from-infocode` (520 → `proced`, "Remove procedure"), `10-type-override`.
8. `11-learn-code`, `12-learn-code-standard-form-rejected` (§4.2).
9. `13-bad-code`, `14-missing-components`, `15-unknown-infocode`.
10. `16-exists` (exit 1), `17-exists-quiet` (exit 0, file untouched), `18-exists-overwrite`.
11. `19-out-dir` (`-v` prints `out/<name>`), `20-out-file` (`-v` prints `custom.xml`).
12. `21-bad-date` (exit 5, silent), `22-bad-issue` (exit 6), `23-unknown-option` (`-vf`),
    `24-missing-argument`, `25-positional-rejected`.
13. `26`/`27` — built-in `.dmtypes` dumps; `28-dump-templates`, `29-dump-templates-bad-dir`.
14. `30-defaults-text`, `31-defaults-xml` — everything from `.defaults` (unknown keys
    ignored; `remarks`, `skillLevelCode`, `issueType`).
15. `32-explicit-defaults-and-dmtypes` — `-d`/`-D` used, the `.defaults` in the directory
    ignored.
16. `33-dmtypes-wildcards` — `040B-C` vs `040*-*`.
17. `34-cli-overrides-defaults` — `-#` replaces all code components from `.defaults`.
18. `35-issue-from-defaults` — `issue 4.2` default → 4.2 output.
19. `36`–`39` — SNS tech names (`-M`, `-P`, `-S` with recursive latest-file search, a
    non-matching lowercase `dmc-` pattern, `-b`).
20. `40-schema-option`, `41-custom-template-dir`, `42-custom-template-dir-missing-type`.
21. `43-sb-original-issue-date`, `44-brex-generate-rules`, `45-prompt-is-noop`.
22. `46-type-not-for-issue`, `47-unknown-type`, `48-bad-act-code`, `49-bad-brex-code`,
    `50-unknown-maintained-sns`, `51-date-loose-parse`, `52-infoname-variant-from-dmtypes`.
23. `60-issue-<issue>-all-templates` — for each of the 11 issues, every template with all
    metadata; unavailable combinations on stderr.
24. `61-maintained-sns-brex-skeletons` — the eight maintained SNS (§7.3).
25. `62-learn-code-downgrade-crash` — see its `NOTE`.
