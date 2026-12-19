# s1kd-refs — list, resolve and update references between CSDB objects

Version string: `s1kd-refs (s1kd-tools) 5.2.3`

## 1. Purpose

`refs` lists the references found inside CSDB objects (data modules, publication
modules, DMLs, comments, DDNs, SCORM content packages …): data module, PM,
comment, DML, SCORM, external publication, ICN, hotspot, CSN/IPD, source and
repository-source references, and dispatch file names. Each reference is turned
into a *code* (e.g. `DMC-EX-A-00-00-01-00A-040A-D_001-00_EN-CA`) and optionally
*matched* to a file in a CSDB directory. It can also list where an object is
used (`-w`), update reference metadata from the matched objects (`-U`, `-I`),
tag unmatched references (`-X`), and run a command for each match (`-e`).

## 2. Synopsis and options

```
s1kd refs [options] [<object>...]
```

### Option parsing

- Every argument is compared **exactly** against the option spellings below.
  There is **no bundling** of short flags: `-Mc` is an unknown option.
  There is no `--opt=value` form.
- Options taking an argument consume the **next** argument verbatim (even if it
  starts with `-`, e.g. `-b -`).
- Options and file names may be interleaved; all options apply to all files.
- An argument that starts with `-`, is longer than one character and is not a
  known option is an error: stderr `refs: ERROR: Unknown option: <arg>`, exit 2,
  nothing else is done.
- A lone `-` is an input file meaning stdin.
- A value-taking option at the end of the arguments: stderr
  `refs: ERROR: -d requires an argument` (exit 2). For `-d`, `-t`, `-k` and `-b`
  the message always names the short letter (`-d`, `-t`, `-k`, `-b`) even if
  the long form was used; for `-3`, `-j`, `-J` and `-e` it names the option as
  typed (e.g. `refs: ERROR: --exec requires an argument`).
- Options are processed left to right; `-h`/`--version` act immediately when
  reached (print and exit 0), so an error in an *earlier* argument wins, and
  later arguments are never looked at. `-b` is validated the moment it is
  parsed (exit 4 on a bad value, see below).
- The libxml2 parser options listed in the upstream manpage (`--dtdload`,
  `--huge`, `--net`, `--noent`, `--parser-errors`, `--parser-warnings`,
  `--xinclude`, `--xml-catalog`) are **not** accepted: they are unknown options
  (exit 2).

### Options

| option | arg | effect |
|---|---|---|
| `-a`, `--all` | | Unmatched references are printed to **stdout** in the normal (matched) format instead of being reported as errors. |
| `-B`, `--ipd` | | Select IPD references (`catalogSeqNumberRef`, `csnref` elements). |
| `-b`, `--ipd-sns` | `<SNS>` | SNS for non-chapterized IPDs, form `SYS-SUBSUB-ASSY` (e.g. `ZD-00-35`), or `-` = take the SNS from the containing DM. See §4.8. |
| `-C`, `--com` | | Select comment references. |
| `-c`, `--content` | | Only look inside the content section (§4.3). |
| `-D`, `--dm` | | Select data module references. |
| `-d`, `--dir` | `<dir>` | Directory searched for matching files (default `.`). |
| `-E`, `--epr` | | Select external publication references. |
| `-e`, `--exec` | `<cmd>` | Run `<cmd>` for each matched object (§4.11). |
| `-F`, `--overwrite` | | With `-U`/`-I`/`-X`: write the modified object back to its file instead of stdout. |
| `-f`, `--filename` | | Prefix each line with the source object name (§5.2). |
| `-G`, `--icn` | | Select ICN references. |
| `-H`, `--hotspot` | | Select hotspots (§4.9). |
| `-h`, `-?`, `--help` | | Print help to stdout, exit 0. |
| `-I`, `--update-issue` | | Like `-U` but also update issue/language/issue date; implies `-U` and `-i`. |
| `-i`, `--ignore-issue` | | Leave issue info out of the codes (match the latest issue). |
| `-J`, `--namespace` | `<prefix=URI>` | Register a namespace for the hotspot XPath; repeatable. Text before the first `=` is the prefix, the rest the URI (no `=` → empty URI). |
| `-j`, `--hotspot-xpath` | `<xpath>` | XPath used to find a hotspot target in an XML ICN. Default: `/X3D//*[@DEF=$id]|//*[@id=$id]`. |
| `-K`, `--csn` | | Select CSN item references (§4.8). |
| `-k`, `--ipd-dcv` | `<pattern>` | Disassembly-code-variant pattern for IPD DMCs (default `%`). |
| `-L`, `--dml` | | Select DML references. |
| `-l`, `--list` | | Inputs are lists of file names (§3.2). |
| `-M`, `--no-match` | | Do not match anything; every reference is unmatched. Implies `-a`. |
| `-m`, `--strict-match` | | A file matches only if its name minus extension equals the code exactly. |
| `-N`, `--omit-issue` | | Codes omit issue info (files named without issue, cf. `-N` of the `new*` tools). |
| `-n`, `--lineno` | | Like `-f` plus a line number (§5.2). Implies `-f`. |
| `-o`, `--output-valid` | | Write each object that has no unmatched references to stdout (§4.10). |
| `-P`, `--pm` | | Select publication module references. |
| `-q`, `--quiet` | | Decrease verbosity by one. |
| `-R`, `--recursively` | | Also list references in each matched object, recursively (§4.7). |
| `-r`, `--recursive` | | Search `-d` directory recursively when matching. |
| `-S`, `--smc` | | Select SCORM content package references. |
| `-s`, `--include-src` | | Also print the source object itself as a "reference". |
| `-T`, `--fragment` | | Select referred fragments. **In the oracle this selects nothing** (§8). |
| `-t`, `--format` | `<fmt>` | Custom output format (§5.4). |
| `-U`, `--update` | | Update address items (titles) of matched references (§4.10). |
| `-u`, `--unmatched` | | Do not print matched references (only unmatched ones). |
| `-v`, `--verbose` | | Increase verbosity by one. |
| `-w`, `--where-used` | | List the objects that reference the given objects (§4.6). |
| `-X`, `--tag-unmatched` | | Insert `<?unmatched?>` into each unmatched reference element (§4.10). |
| `-x`, `--xml` | | XML report (§5.3). |
| `-Y`, `--repository` | | Select `repositorySourceDmIdent`. |
| `-Z`, `--source` | | Select `sourceDmIdent` / `sourcePmIdent`. |
| `-3`, `--externalpubs` | `<file>` | Use this `.externalpubs` file. |
| `-^`, `--remove-deleted` | | Remove elements marked deleted before listing (§4.2). |
| `--version` | | Print `s1kd-refs (s1kd-tools) 5.2.3`, exit 0. |

Verbosity levels: quiet 0, normal 1 (default), verbose 2, debug 3; each `-q`
subtracts one, each `-v` adds one (so `-v -q` is normal). Behaviour by level:
unmatched errors are printed at level ≥ 1; SUCCESS/FAILURE summaries and the
where-used INFO line at ≥ 2; the "Updating reference" line at ≥ 3.

**Type selection.** If none of `-B -C -D -E -G -H -K -L -P -S -T -Y -Z` is given,
all types are selected. Otherwise only the given ones. `dispatchFileName` /
`ddnfilen` are listed **regardless** of the type selection.

### Help output (`-h`), exact

```
Usage: s1kd-refs [-aBCcDEFfGHIiKLlMmNnoPqRrSsTUuvwXxYZ^h?] [-b <SNS>] [-d <dir>] [-t <fmt>] [-k <pattern>] [-3 <file>] [<object>...]

Options:
  -a, --all              Print unmatched codes.
  -B, --ipd              List IPD references.
  -b, --ipd-sns <SNS>    The SNS for non-chapterized IPDs.
  -C, --com              List comment references.
  -c, --content          Only show references in content section.
  -D, --dm               List data module references.
  -d, --dir <dir>        Directory to search for matches in.
  -E, --epr              List external pub refs.
  -e, --exec <cmd>       Execute <cmd> for each CSDB object matched.
  -F, --overwrite        Overwrite updated (-U) or tagged (-X) objects.
  -f, --filename         Print the source filename for each reference.
  -G, --icn              List ICN references.
  -H, --hotspot          List hotspot matches in ICNs.
  -I, --update-issue     Update references to the latest matched object (implies -U -i).
  -i, --ignore-issue     Ignore issue info when matching.
  -J, --namespace <ns=URL>   Register a namespace for the hotspot XPath.
  -j, --hotspot-xpath <xpath>  XPath to use for matching hotspots (-H).
  -K, --csn              List CSN references.
  -L, --dml              List DML references.
  -l, --list             Treat input as list of CSDB objects.
  -M, --no-match         Do not attempt to match references to CSDB objects.
  -m, --strict-match     Be more strict when matching filenames of objects.
  -N, --omit-issue       Assume filenames omit issue info.
  -n, --lineno           Print the source filename and line number for each reference.
  -o, --output-valid     Output valid CSDB objects to stdout.
  -P, --pm               List publication module references.
  -q, --quiet            Quiet mode.
  -R, --recursively      List references in matched objects recursively.
  -r, --recursive        Search for matches in directories recursively.
  -S, --smc              List SCORM content package references.
  -s, --include-src      Include the source object as a reference.
  -T, --fragment         List referred fragments in other DMs.
  -t, --format <fmt>     The format to use when printing references.
  -U, --update           Update address items in matched references.
  -u, --unmatched        Show only unmatched references.
  -v, --verbose          Verbose output.
  -w, --where-used       List places where an object is referenced.
  -X, --tag-unmatched    Tag unmatched references.
  -x, --xml              Output XML report.
  -Y, --repository       List repository source DMs.
  -Z, --source           List source DM or PM.
  -3, --externalpubs <file>  Use custom .externalpubs file.
  -^, --remove-deleted   List refs with elements marked as "delete" removed.
      --version          Show version information.
  <object>               CSDB object to list references in.
```

(Each line ends with `\n`; there is an empty line after the usage line.)

## 3. Inputs

### 3.1 Objects

Each non-option argument is a file to read. With no file arguments, stdin is read
(source name `-`). A file that cannot be read or is not well-formed XML is
**silently skipped** (contributes nothing, no message, not counted as unmatched).
If **stdin** is not well-formed XML: stderr `refs: ERROR: stdin does not contain
valid XML.` and exit 3 immediately (if `-x` was given, the XML header and
`<results>` have already been written to stdout).

Documents are parsed preserving whitespace. DTD internal subsets are accepted;
entities are **not** resolved for reference purposes (see ICNs, §4.4).

### 3.2 Lists (`-l`)

Each input argument is a text file listing object paths, one per line; with no
argument the list is read from stdin. For each line, the text up to the first TAB
is taken (the rest ignored), trailing CR/LF removed; empty lines are skipped. A
listed path that cannot be read is skipped silently. A list file that cannot be
opened: stderr `refs: ERROR: Could not read list: <path>` and processing
continues (exit status not affected).

### 3.3 `.externalpubs`

If `-3 <file>` is given that file is read; otherwise `.externalpubs` is searched
for in the current directory and then each parent directory up to the root; the
first found is used. A missing or malformed file is silently ignored. Format:

```
<externalPubs>
  <externalPubRef>
    <externalPubRefIdent>
      <externalPubCode>ABC</externalPubCode>
      <externalPubTitle>ABC Manual</externalPubTitle>
    </externalPubRefIdent>
  </externalPubRef>
  …
</externalPubs>
```

It is only used by `-U`/`-I` (§4.10).

## 4. Behaviour

### 4.1 Overall run

1. Parse options. Pick the output mode with this precedence: `-t` (custom) >
   `-x` (XML) > `-w` (where-used) > `-n` (source + line) > `-f` (source) >
   plain. `-e` then overrides the print mode for matched references (exec mode).
2. If `-x`: write `<?xml version="1.0"?>\n<results>` to stdout.
3. Process each input (or stdin / the stdin list) as in §4.2 or, with `-w`, §4.6.
4. If `-x`: write `</results>\n`.
5. Exit 1 if any reference was unmatched (summed over all inputs, including
   recursive ones), else 0.

### 4.2 Listing the references of one object

1. With `-R`: if this path was already listed in this run, skip it (loop guard,
   compares the path string exactly).
2. With `-s`: print the object itself as a matched reference whose code and file
   name are both the path, with no node (in `-x` mode: empty `<ref></ref>`,
   `line="0"`, `xpath=""`). This happens before parsing, so it is printed even for
   unreadable files.
3. Parse the document (see §3.1).
4. With `-o`: keep an untouched copy of the document (taken *before* `-^`).
5. With `-^`: remove every element whose `change` attribute is `delete`, or, if
   `change` is absent/empty, whose `changeType` is `delete` (with its subtree).
6. Context: the document element, or with `-c` the first element (in document
   order, anywhere) named `content`, `dmlContent`, `dml`, `ddnContent` or
   `delivlst`; if there is none, nothing is listed.
7. Collect, in **document order**, every descendant of the context that is one of
   the nodes in the table of §4.4. Attribute nodes count: an element's attributes
   come after the element itself and before its children (so a `graphic`'s
   hotspots are reported before the graphic's own ICN attribute, and a
   `catalogSeqNumberRef` element before its `item` attribute).
8. Handle each node (§4.4–§4.9); count the unmatched ones.
9. With `-o`: if the count is 0, write the untouched copy to stdout (§5.5).
10. With `-U`/`-I`/`-X`: write the (modified) document — to the source file with
    `-F` (unless the source is stdin), otherwise to stdout (§5.5).
11. At verbosity ≥ 2 (and not inside where-used): stderr
    `refs: FAILURE: Unmatched references in <path>` or
    `refs: SUCCESS: No unmatched references in <path>`.

### 4.3 Matching a code to a file

Unless `-M`, a code is resolved by scanning the `-d` directory (default `.`):

- Every entry is considered. With `-r`, subdirectories are descended into; without
  it, only regular files of that directory are considered.
- A file **matches** when the code is a case-insensitive *prefix* of its base
  name, where a `?` in the code matches any single character.
- Among all matching files the one with the greatest base name under
  case-insensitive ordinal comparison wins (so the latest issue / inwork is
  picked). Ties (same base name in two directories): the first one encountered
  wins (directory enumeration order, unspecified).
- The returned path is `<dir>/<name>` (for nested directories
  `<dir>/<sub>/<name>`); if `<dir>` is exactly `.` no prefix is written; if
  `<dir>` already ends in `/` no extra `/` is added. E.g. `-d sub/` gives
  `sub/FILE.ZIP`, `-r` with no `-d` gives `sub/deep/ICN-….PNG`.
- With `-m` the winner is then rejected unless the position of the **last** `.`
  in its base name equals the code length (i.e. name minus last extension equals
  the code length; the comparison is on length only, the prefix test already
  passed).
- If the directory does not exist nothing matches.

### 4.4 Reference kinds and their codes

| node (element unless `@`) | selected by | code |
|---|---|---|
| `dmRef`, `refdm`, `addresdm` | `-D` | DM code (§4.4.1) |
| `pmRef`, `refpm` | `-P` | PM code (§4.4.2) |
| `scormContentPackageRef` | `-S` | SMC code (§4.4.3) |
| `infoEntityRef` | `-G` | value of its `infoEntityRefIdent` attribute, verbatim (empty if absent) |
| `commentRef` | `-C` | comment code (§4.4.4) |
| `dmlRef` | `-L` | DML code (§4.4.5) |
| `@infoEntityIdent`, `@boardno` (on any element) | `-G` | the attribute value (§4.4.6) |
| `externalPubRef`, `reftp` | `-E` | text of the first of `externalPubRefIdent/externalPubCode`, `externalPubRefIdent/externalPubTitle`, `pubcode` (document order); if none, the whole text content of the element |
| `dispatchFileName`, `ddnfilen` | always | text content |
| `sourceDmIdent`, `sourcePmIdent` | `-Z` | as a DM / PM reference built from that ident (§4.4.7) |
| `repositorySourceDmIdent` | `-Y` | as a DM reference built from that ident |
| `graphic` that has a `hotspot` child | `-H` | hotspot handling (§4.9) |
| `dmRef/@referredFragment`, `refdm/@target` | `-T` | collected but ignored: nothing printed, never unmatched |
| `catalogSeqNumberRef`, `csnref` | `-B` | IPD code (§4.8) |
| `catalogSeqNumberRef/@item`, `catalogSeqNumberRef/@catalogSeqNumberValue`, `@refcsn` | `-K` | CSN item (§4.8) |

A node whose kind is not selected is skipped. Child-element look-ups below mean
"first matching child"; for 3.0-era (Issue < 4.0) markup the alternative names
are given after `/`.

#### 4.4.1 DM code

Prefix: if `dmRefIdent/identExtension` (3.0: `dmcextension`) exists,
`DME-<extensionProducer>-<extensionCode>-` (3.0: child elements `dmeproducer`,
`dmecode`; missing values are empty), else `DMC-`.

Body, from `dmRefIdent/dmCode` (3.0: `dmc/avee` or `avee`), only if it has a
`modelIdentCode` (3.0 `modelic`):

`MIC-SDC-SYS-SUBSUBSUB-ASSY-DISDISV-INFINFV-ILC` where each part is the
attribute (4.x) or child element (3.0) value, empty if missing:

| part | 4.x attribute | 3.0 element |
|---|---|---|
| MIC | modelIdentCode | modelic |
| SDC | systemDiffCode | sdc |
| SYS | systemCode | chapnum |
| SUB, SUBSUB (concatenated) | subSystemCode, subSubSystemCode | section, subsect |
| ASSY | assyCode | subject |
| DIS, DISV (concatenated) | disassyCode, disassyCodeVariant | discode, discodev |
| INF, INFV (concatenated) | infoCode, infoCodeVariant | incode, incodev |
| ILC | itemLocationCode | itemloc |

If the `dmCode` has a `learnCode` attribute, append `-<learnCode><learnEventCode>`.
If there is no `dmCode` or no model ident code, the body is empty (code is just
the prefix plus issue/language parts).

Issue and language (shared by DM, PM and SMC; issue element is
`dmRefIdent/issueInfo` / 3.0 `issno`, language is `dmRefIdent/language` / 3.0
`language`):

- Unless `-N`:
  - if there is an issue element (and not `-i`): `_<issueNumber>-<inWork>`
    (4.x attributes `issueNumber`, `inWork`; 3.0 attributes `issno`, `inwork`).
    For DMs a missing inWork defaults to `00`; for PMs it stays empty
    (`_001-`).
  - else if there is a language element: `_???-??` (wildcards, so any issue
    matches).
- If there is a language element: `_<LANG>-<country>` with the language
  (`languageIsoCode`, 3.0 `language`) **upper-cased** and the country
  (`countryIsoCode`, 3.0 `country`) as written.

So `-i` turns an issue into `_???-??` when a language is present and drops it
otherwise; `-N` drops it entirely. Examples:
`DMC-EX-A-00-00-02-00A-040A-D_002-01_EN-CA`, with `-i`
`DMC-EX-A-00-00-02-00A-040A-D_???-??_EN-CA`, with `-N`
`DMC-EX-A-00-00-02-00A-040A-D_EN-CA`;
`DME-12345-XYZ-EX-A-00-00-03-00A-040A-D-H10A_???-??_EN-CA`.

#### 4.4.2 PM code

Prefix `PME-<extensionProducer>-<extensionCode>-` if `pmRefIdent/identExtension`
exists (attributes), else `PMC-`. Then from `pmRefIdent/pmCode` (3.0 `pmc`, child
elements `modelic`, `pmissuer`, `pmnumber`, `pmvolume`):
`MIC-ISSUER-NUMBER-VOLUME` (always written, empty parts if missing), then issue
and language as in §4.4.1 (no inWork default).

#### 4.4.3 SMC code

Prefix `SME-` if `scormContentPackageRefIdent/identExtension` exists, followed by
`<producer>-<code>-` only if both attributes are present; else `SMC-`. Then, only
if all four attributes `modelIdentCode`, `scormContentPackageIssuer`,
`scormContentPackageNumber`, `scormContentPackageVolume` of
`scormContentPackageRefIdent/scormContentPackageCode` are present,
`MIC-ISSUER-NUMBER-VOLUME`. Issue part only if both issueNumber and inWork exist;
language part only if both language and country exist (otherwise as §4.4.1).

#### 4.4.4 Comment code

`COM-<modelIdentCode>-<senderIdent>-<yearOfDataIssue>-<seqNumber>-<commentType>`
from `commentRefIdent/commentCode` (empty parts if missing; `commentType` kept
as written, e.g. `q`), then `_<LANG>-<country>` if `commentRefIdent/language`
exists (language upper-cased). No issue part.

#### 4.4.5 DML code

`DML-<modelIdentCode>-<senderIdent>-<DMLTYPE>-<yearOfDataIssue>-<seqNumber>` from
`dmlRefIdent/dmlCode`, with `dmlType` **upper-cased**; then
`_<issueNumber>-<inWork>` if `dmlRefIdent/issueInfo` exists (not affected by
`-i`/`-N`).

#### 4.4.6 ICN attribute

The code is the attribute's literal value (the entity *name*; the entity is not
resolved to its system identifier). With `-i`, the value is cut at the position
three characters before its **last** hyphen (only if that position is ≥ 0):
`ICN-EX-A-000000-A-00001-A-001-01` → `ICN-EX-A-000000-A-00001-A-` (the trailing
hyphen stays; it then prefix-matches any issue). `infoEntityRef` is not affected
by `-i`.

#### 4.4.7 Source idents

The `sourceDmIdent`/`repositorySourceDmIdent` (or `sourcePmIdent`) is treated as
if it were the `dmRefIdent` (`pmRefIdent`) of a `dmRef` (`pmRef`): its children
(`identExtension`, `dmCode`, `issueInfo`, `language`) give the code with the
rules above, including `-i`/`-N`.

### 4.5 Handling one ordinary reference

Given the code (if code construction yields "no code" the node is skipped):

1. Resolve the code to a file (§4.3; with `-M` never resolved).
2. **Matched**:
   - with `-U`/`-I`: update the reference (§4.10); nothing printed;
   - else, unless `-X`: if not `-u`, print it as matched (§5); with `-R`, then
     list the references of the matched file (§4.7).
   - Not counted as unmatched.
3. **Unmatched** (counted):
   - with `-X`: tag it (§4.10);
   - else with `-a` (or `-M`): print it in the matched format with no file name
     (so the code is printed, to stdout);
   - else at verbosity ≥ 1: print an unmatched error (§5).
   - Additionally, with `-U`/`-I`, an unmatched `externalPubRef` is updated from
     `.externalpubs` (§4.10). (A matched one is updated too: step 2.)

### 4.6 Where used (`-w`)

For each input *target* (with `-R`, the same target path is processed at most
once):

1. At verbosity ≥ 2: stderr `refs: INFO: Searching for references to <path>...`.
2. Determine the target code:
   - if the base name starts with `ICN-`: the base name up to its first `.`;
   - else if the path parses as XML: apply `-^` if given, then take the first of
     `dmIdent`, `pmIdent`, `commentIdent`, `dmlIdent`,
     `scormContentPackageIdent` and build the code as if it were the ident of a
     reference of the corresponding kind (so `-i`, `-N` apply);
     if none is found the target is counted as 1 unmatched and nothing else
     happens;
   - else (missing file or not XML) the argument itself is the code (so
     `s1kd refs -w DMC-EX-A-00-00-01-00A-040A-D` works). This includes `-`: in
     where-used mode `-` is **not** stdin but the literal code `-` (which agrees with
     no reference, so nothing is printed, exit 0; `s1kd-oracle refs -w -v - < DM.XML`
     prints only `refs: INFO: Searching for references to -...`). `refs -w` with no
     target at all behaves the same way. Use `-l` to give targets on stdin
     (`… | s1kd refs -w -l`).
3. Scan the `-d` directory (recursively with `-r`) for files whose base name
   classifies (by prefix and `.XML` extension, case-insensitive extension) as a
   comment (`COM-`), DM (`DMC-`), DML (`DML-`), PM (`PMC-`) or SMC
   (`SMC-`/`SME-`), restricted to the selected types (`-C`, `-D`, `-L`, `-P`,
   `-S`; default all). The order is the directory enumeration order (not
   sorted).
4. For each candidate, list its references (§4.2) considering the kinds
   comment, DM, DML, PM, SMC, ICN, source, repository, IPD and external pub
   (not hotspots, fragments, CSN items), with the target code: a reference is
   considered only if its own code agrees with the target code, character by
   character, case-insensitively, over the length of the **shorter** of the two (a
   reference code without issue/language thus agrees with a target that has them,
   and a short target such as `DMC-EX` agrees with every reference whose code starts
   with it). A `?` is a wildcard **only in the target code**: it matches any
   character of the reference's code. A `?` in the reference's own code (the
   `_???-??` given to a reference that has a language but no issue, §4.4.1) is an
   ordinary character, so it does **not** match a real issue in the target: with a
   target whose ident is `…-D_003-00_EN-CA`, a reference written with only
   `<language languageIsoCode="en" countryIsoCode="CA"/>` (code `…-D_???-??_EN-CA`)
   is not listed, while one written with no issue and no language (code `…-D`) is.
   With the target code `DMC-EX-A-00-00-0?-00A-040A-D`, both are listed. Its code is then **replaced by the target code** and resolved in the
   `-d` directory.
   - matched: print the candidate path on its own line (`<src>\n`); in `-x`/`-t`
     mode the usual record is printed with the target code. With `-R`, run
     where-used on the candidate (find who uses the user).
   - unmatched (the target code names no existing file): stderr
     `refs: ERROR: <src>: Unmatched reference: <code>`; counted.
   The SUCCESS/FAILURE verbose lines are not printed in this mode.
5. With `-l`, each listed path is a target.

### 4.7 Recursive listing (`-R`)

After printing a matched reference (not with `-U`/`-X`), the matched file's
references are listed with the same options (its own output lines follow
immediately, depth first). Every path is listed at most once per run (the loop
guard of §4.2), so `-R` output for a ref that was already visited is just the
matched line.

### 4.8 IPD (`-B`) and CSN item (`-K`) references

**IPD code** for a `catalogSeqNumberRef`/`csnref` element:

- If it has `catalogSeqNumberValue` (4.0) or `refcsn` (3.0) the value is parsed
  as a fixed-width CSN (below); MIC, SDC and ILC are unknown.
- Otherwise the attributes `modelIdentCode`, `systemDiffCode`, `systemCode`,
  `subSystemCode`, `subSubSystemCode`, `assyCode`, `figureNumber`,
  `figureNumberVariant`, `itemLocationCode` are used.
- If `-b` was given, or the reference uses a CSN value, missing parts are filled
  from the containing data module's own code (the `dmCode` under
  `dmodule/identAndStatusSection/dmAddress/dmIdent`, or 3.0
  `dmodule/idstatus/dmaddres/dmc/avee`): MIC and SDC from it, ILC becomes `?`.
  With `-b -`, missing SYS, SUB, SUBSUB, ASSY are also taken from that DM code;
  with `-b SYS-XY-ASSY` they are taken from the given SNS.
- If MIC, SDC, SYS, SUB, SUBSUB, ASSY and figure number are all known, the code
  is `DMC-MIC-SDC-SYS-SUBSUBSUB-ASSY-<fig><dcv>-941A-<ILC>` where the figure
  number variant defaults to `0`, `<dcv>` is the `-k` pattern with **every** `%`
  replaced by the first character of the variant (no escaping; `%%` gives the
  character twice), and a missing ILC is `?`. E.g. `-b ZD-00-35` on
  `<catalogSeqNumberRef figureNumber="01" item="004"/>` in
  `DMC-EX-A-00-00-00-00AA-100A-D` gives `DMC-EX-A-ZD-00-35-010-941A-?`;
  `-k %A` gives `…-010A-941A-?`.
- Otherwise the "code" is the generic `Fig <fig><figvar>` (`??` if no figure
  number), e.g. `Fig 01`.

**CSN value parsing** by total length (system, assy widths): 16 → (3,4),
15 → (2,4), 14 → (3,2), 13 → (2,2); other lengths give nothing. Layout:
system, subsystem (1), subsubsystem (1), assy, figure (2), figure variant (1),
item (3), item variant (1). Blank (all-whitespace) fields are "missing", except
the figure number which is always kept. E.g. `ZD00350101A004A` → system `ZD`,
sub `0`, subsub `0`, assy `3501`, figure `01`, variant `A`.

**`-b` syntax**: `-` or 1–3 chars of `[0-9A-Z]`, `-`, one char, one char, `-`,
1–4 chars of `[0-9A-Z]` (upper case only; trailing characters after the assy
are ignored). Invalid: stderr `refs: ERROR: Invalid non-chapterized IPD SNS: <s>`,
exit 4 immediately.

**CSN item** (`-K`, node is the `item`, `catalogSeqNumberValue` or `refcsn`
attribute): the IPD code of the owning element is computed as above; the
fragment is `Item <item><itemVariant>` from the owning element's `item` and
`itemVariant` attributes (empty if absent — so 3.0/4.0 CSN values give
`Item ` with a trailing space). The ISN is never added (§8). Matching, printing
and counting are as for an ordinary reference but with this fragment
(`DMC-…-941A-?#Item 004`); `-X` tags the owning element.

### 4.9 Hotspots (`-H`)

For a `graphic` with at least one `hotspot` child:

- Hotspots considered: every `hotspot/@applicationStructureIdent` or
  `hotspot/@apsid` beneath the graphic (hotspots without one are ignored). If
  there are none, nothing happens.
- The ICN code is the graphic's `infoEntityIdent` (or `boardno`) value, with the
  `-i` rule of §4.4.6; it is resolved to a file (§4.3). If a file is found and it
  parses as XML (e.g. SVG, X3D) it is used (after `-^`); otherwise (no file, or a
  binary file such as PNG) every hotspot is unmatched.
- For each hotspot, the `-j` XPath is evaluated against the ICN document with
  variable `$id` bound to the APS ID string and the `-J` namespaces registered.
  If it selects at least one node the hotspot is matched. An XPath that fails to
  compile/evaluate counts as no match.
- Matched: printed (unless `-u`/`-X`) with fragment = APS ID and file = the ICN
  file. **`-U`/`-I` do not suppress this**: hotspots are never updated, so a matched
  hotspot is printed on stdout even in update mode, ahead of the written document
  (`s1kd-oracle refs -U -H DM.XML` prints `ICN-….SVG#h1` and then the document). Unmatched: as §4.5 with fragment = APS ID; the "file" column in `-a`
  mode is the ICN file if it was read, else nothing; `-X` tags the `hotspot`
  element.
- Each unmatched hotspot counts 1.

### 4.10 Modifying modes

**Tag (`-X`)**: a `<?unmatched?>` processing instruction is inserted as the
**first child** of the unmatched reference element (for attribute-based
references, nothing is tagged except as stated for CSN items and hotspots). So the
only things ever tagged are element references (`dmRef`, `pmRef`, `commentRef`,
`dmlRef`, `scormContentPackageRef`, `externalPubRef`, `infoEntityRef`, the source
idents, `refdm`/`refpm` …), the element owning an unmatched CSN item, and unmatched
`hotspot` elements. An unmatched **ICN attribute** reference (`graphic`/`symbol`
`infoEntityIdent`, `boardno`, …) is counted as unmatched (exit 1) but its element
gets **no** `<?unmatched?>` (`s1kd-oracle refs -X -G -H DM.XML` on a DM with one
unresolvable `graphic` and one `graphic` with an unmatched hotspot tags only the
`hotspot`). The
document is then written (stdout or `-F`). Matched references are not printed
in this mode.

**Update (`-U`)** of a matched reference, reading the matched file:

- `dmRef`: any existing `dmRefAddressItems` is removed and a new one appended as
  last child: `<dmRefAddressItems><dmTitle><techName>T</techName>[<infoName>I</infoName>][<infoNameVariant>V</infoNameVariant>]</dmTitle>[<issueDate …/>]</dmRefAddressItems>`.
  techName/infoName are the first `dmAddressItems/dmTitle/techName|infoName`
  (3.0 `dmaddres/dmtitle/techname|infoname`) of the target (techName empty if
  absent), infoNameVariant the first `infoNameVariant` anywhere.
- `pmRef`: `pmRefAddressItems` replaced by
  `<pmRefAddressItems><pmTitle>T</pmTitle>[<issueDate …/>]</pmRefAddressItems>`
  (title from `pmAddressItems/pmTitle`, 3.0 `pmaddres/pmtitle`).
- `refdm` (3.0): its `dmtitle` is replaced (same position; if none, inserted after
  the last of `avee`/`issno`, else appended) by
  `<dmtitle><techname>…</techname>[<infoname>…</infoname>]</dmtitle>`.
- `externalPubRef` (matched or not, needs an `.externalpubs`): replaced by a copy
  of the first `externalPubRef` in `.externalpubs` whose
  `externalPubRefIdent/externalPubCode` equals the reference's code; if none, left
  alone.
- Other kinds (`pmRef` 3.0 `refpm`, ICNs, comments …) are not modified.

**Update issue (`-I`)** additionally (and implies `-i`, so the latest issue is
matched):

- `dmRef`/`pmRef`: in `dmRefIdent`/`pmRefIdent`, the existing `issueInfo` is
  removed and the target's first `issueInfo` (or 3.0 `issno`, converted: element
  renamed `issueInfo`, `issno`→`issueNumber`, `inwork`→`inWork` or `inWork="00"`
  if absent, `type` dropped) is appended at the end; then likewise `language`
  (3.0 `language`/`country` attributes converted to `languageIsoCode`/
  `countryIsoCode`). The target's first `issueDate` (3.0 `issdate`, renamed) is
  appended as last child of the new address items.
- `refdm`: `issno` and `language` are replaced in place (new `issno` placed after
  the old one or after `avee`; 4.x sources converted to 3.0 names).

With `-U` the document is always written (even if nothing changed); `-U` never
prints matched references; unmatched ones are still reported (or printed with
`-a`/`-M`).

**Output valid (`-o`)**: after an object's references were processed, if none was
unmatched, the copy taken before any modification is written to stdout. Matched
references are still printed normally (before the document).

### 4.11 Exec (`-e`)

For each matched reference, instead of printing it, every `{}` in `<cmd>` is
replaced by the matched file path (no quoting) and the result is run with
`/bin/sh -c` (`cmd.exe /c` on Windows), waiting for it to finish; its output goes
straight to the process's stdout/stderr. With `-a`/`-M`, unmatched references are
"executed" too, with the code substituted. Unmatched errors are still printed as
in plain mode. The command's exit status is ignored.

## 5. Outputs

All lines end with `\n`. `<display>` below is the matched file path, or the code
if unmatched; `#<frag>` is appended when the reference has a fragment (hotspot APS
ID, CSN item).

### 5.1 Plain

- matched (and `-a` unmatched): `<display>[#<frag>]` on stdout.
- unmatched: stderr `refs: ERROR: Unmatched reference: <code>[#<frag>]`.

### 5.2 `-f` and `-n`

- `-f`: stdout `<src>: <display>[#<frag>]`; unmatched stderr
  `refs: ERROR: <src>: Unmatched reference: <code>[#<frag>]`.
- `-n`: stdout `<src> (<line>): <display>[#<frag>]`; stderr
  `refs: ERROR: <src> (<line>): Unmatched reference: <code>[#<frag>]`.
- `<src>` is the path as given (or `-` for stdin). **`<line>` is always `0`** in
  the oracle (§8).

### 5.3 XML report (`-x`)

stdout: `<?xml version="1.0"?>\n<results>` + records + `</results>\n`. A record:

```
<TAG><ref>OUTER-XML\n</ref><source line="0" xpath="XPATH">SRC</source><code>CODE</code>[<fragment>FRAG</fragment>][<filename>FILE</filename>]</TAG>
```

- `TAG` is `found` for matched references **and for unmatched references printed
  because of `-a`/`-M`**, and `missing` for unmatched references otherwise (these
  go to stdout too, not stderr).
- `OUTER-XML` is the serialization of the reference element (for an attribute
  node, of its owner element) in .NET style: attributes in double quotes, empty
  elements as `<x />` (space before `/>`), followed by a newline. For `-s` the
  `<ref>` is empty and there is no newline: `<ref></ref>`.
- `XPATH` is the absolute positional path of the node, e.g.
  `/dmodule[1]/content[1]/description[1]/para[1]/dmRef[1]`, ending in
  `/@attr` for attribute nodes (same algorithm as the core `XPathOf`).
- `<filename>` only when matched. `<fragment>` only when there is one.
- `&`, `<`, `>`, `"` in xpath, src, code, fragment and filename are escaped as
  `&amp; &lt; &gt; &quot;`.
- No newlines between records.

### 5.4 Custom format (`-t <fmt>`)

The format is expanded and a newline appended. Matched references go to stdout;
unmatched to stderr, prefixed with `refs: ERROR: Unmatched reference: `.

- `%%` → `%`.
- `%name%` → variable: `src`, `ref` (`<display>[#<frag>]`), `code`, `fragment`
  (empty if none), `file` (empty if unmatched), `line` (always 0), `xpath`.
  Unknown names expand to nothing. A `%` with no closing `%` ends the expansion
  (rest of the format dropped).
- `\n`, `\t`, `\0` → newline, tab, NUL. Any other backslash is written literally
  and the following character processed normally.
- Everything else is copied.

### 5.5 Document output

Modified documents (`-U`, `-I`, `-X`) and valid documents (`-o`) written to stdout
are serialised with an XML declaration `<?xml version="1.0" encoding="utf-8"?>`
(always, replacing any original declaration), no indentation added, original
whitespace preserved (including whitespace after the root element), empty
elements as `<x />`, and then **one extra `\n`**. Nothing is inserted between
the declaration and the root element: if the input had a newline after its own
declaration it is kept, if the input had no declaration the root follows
`?>` directly (`<?xml version="1.0" encoding="utf-8"?><dmodule>…`). With `-F` the file is written
the same way but without the extra newline (UTF-8, no BOM). The DOCTYPE is kept.

## 6. Exit codes

| code | when |
|---|---|
| 0 | no unmatched references (also `-h`, `--version`) |
| 1 | at least one unmatched reference (always with `-M` if anything was listed); a where-used target with no ident |
| 2 | unknown option / missing option argument |
| 3 | stdin is not valid XML (not in `-l` mode) |
| 4 | invalid `-b` SNS |

## 7. Built-in data

None. `.externalpubs` is a user file (§3.3).

## 8. Known deviations of the oracle (from upstream C s1kd-refs)

- **Line numbers are always 0** (`-n`, `%line%`, `line=` in `-x`).
- **`-T` does nothing**: referred fragments (`dmRef/@referredFragment`,
  `refdm/@target`) are never listed or matched. Upstream looks the id up in the
  referenced DM.
- **ICN entities are not resolved**: `infoEntityIdent`/`boardno` give the entity
  name, not the basename of its system identifier; `-U` does not rewrite ICN
  entities.
- **CSN items**: no IPD item matching — a CSN item is "matched" when its IPD DM
  file exists; the ISN (`itemSeqNumberValue`, `refisn`) is never printed; for
  CSN-value references (`catalogSeqNumberValue`, `refcsn`) the item is not
  extracted (`Item ` with nothing after it).
- No bundled short options; libxml2 parser options unsupported.
- Exit status 2 here means an option error (upstream: memory exhaustion in `-R`).
- Directory scan order in `-w` is filesystem order.

## 9. Test scenarios

Transcripts are in `specs/examples/refs/` (each has `cmd`, inputs, `expected.*`).
The main fixture `DMC-EX-A-00-00-00-00A-040A-D_001-00_EN-CA.XML` contains one of
each reference kind (source and repository idents, plain dmRef, dmRef with
issue/language, DME with learn code and fragment, pmRef, commentRef, dmlRef, two
externalPubRefs, SMC ref, catalogSeqNumberRef, a graphic with two hotspots, an
infoEntityRef); the CSDB examples add target files.

1. `01-list-all-no-match` — `-M` lists every code (order = document order), exit 1.
2. `02-match-in-directory` — default mode: matched file names to stdout, errors
   for unmatched to stderr; latest issue chosen; SVG hotspot `hs1` matched, `hs9`
   not; PNG ICN matched.
3. `03-filename-column`, `04-lineno-column` — `-f`, `-n` (line 0).
4. `05-xml-report` — `found`/`missing` records.
5. `06-custom-format` — every `%var%`, `%%`, `\t`, unknown variable.
6. `07-ignore-issue`, `08-omit-issue` — `-i` (incl. ICN truncation), `-N`.
7. `09-strict-match` — issue-less ref no longer matches `_002-00…` file.
8. `10-unmatched-only`, `11-all-and-include-src`, `12-quiet-verbose`.
9. `13-xml-report-no-match` — `-x -M`: everything `found`, no `<filename>`.
10. `14-type-selectors` — `-C -L -S -E`, `-Z -Y`, `-B`, `-K`, `-T` (empty).
11. `20-update-titles` (`-U`), `21-update-issue` (`-I`), `22-update-overwrite`
    (`-U -F`, file rewritten, see `expected-files/`), `29-externalpubs-custom-file`
    (`-3`).
12. `23-tag-unmatched` (`-X`), `24-output-valid` (`-o` with and without
    unmatched refs).
13. `25-where-used` — by file, verbose, with `-^`, and by literal code.
14. `26-list-recursively`, `27-remove-deleted`, `28-exec`.
15. `30-old-issue30-refs` — `refdm`, `refpm` (issue without inwork → `_001-`),
    `reftp`, `csnref`, `catalogSeqNumberValue`, `boardno`, `ddnfilen`.
16. `31-dir-and-recursive` — `-d sub`, `-d sub/ -r`, `-r -i`.
17. `32-csn-sns-and-dcv` (`-b`, `-k 'X%%Y'`, `-x -K`), `33-bad-sns` (exit 4).
18. `34-stdin-and-list` — stdin source name `-`, `-l` list with TAB and blank
    lines, unreadable list, invalid stdin (exit 3).
19. `35-help-and-errors` — help, version, bundled option, missing argument,
    parser option, nonexistent input (silently 0).

Further scenarios from the original unit tests:

20. Hotspot with custom XPath: graphic `infoEntityIdent="ICN-EX-A-000000-A-00001-A"`,
    one `hotspot apsid="hs1"`, ICN file `ICN-EX-A-000000-A-00001-A-001-01.XML` =
    `<icn><part ref="hs1"/></icn>`; `refs -H -j '//*[@ref = $id]' -d DIR SRC.XML`
    → exit 0.
21. Same without the ICN file: `refs -H -d DIR SRC.XML` → every hotspot
    `Unmatched reference`, exit 1.
22. `-b -` on `<catalogSeqNumberRef figureNumber="01" item="004"/>` in a DM with
    code `EX-A-00-0-0-00AA-100A-D`, `-K -a` → `DMC-EX-A-00-00-00AA-010-941A-?#Item 004`.
23. `-K -a` with no `-b` → `Fig 01#Item 004`.
24. `-U -I` where the target is a 3.0 DM: issueInfo converted from `issno`.
