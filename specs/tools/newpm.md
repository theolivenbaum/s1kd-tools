# s1kd-newpm — create a new publication module

Version line: `newpm (4.0.0)` (note: different format from `newdm`).

Shared behaviour: `specs/tools/new-common.md` ("common §n"). Transcripts:
`specs/examples/newpm/`.

## 1. Purpose

Creates an S1000D publication module from the built-in `pm.xml` template, with the PM
code and metadata from options and `.defaults`, and a `dmRef` in its (single) `pmEntry`
for each data module file named on the command line. Optionally down-issues it.

## 2. Synopsis and options

```
s1kd newpm [options] [<dmodule>...]
```

**getopt-style parsing** (common §2): long options are exact; other `-…` arguments are
clusters of short options (`-vN`, `-#EX-12345-00001-00`, `-I2024-01-02`,
`07-bundled-short-options`). In a cluster a value option takes the rest of the cluster,
or the next argument. `-h`/`-?` inside a cluster print help and exit 0 immediately
(`-vh`). An unknown letter: `newpm: ERROR: Unknown option: -<c>`, exit **8**; `--foo`
gives `Unknown option: --`; `--` alone likewise. A missing value:
`newpm: ERROR: -<c> requires an argument` (short letter even for the long form, e.g.
`--code` → `-#`), exit **8**. Every other argument (including a lone `-`) is a data module
file to reference.

Help (`-h`, `-?`, `--help`; `01-help`):

```
Usage: s1kd-newpm [options] [<dmodule>...]

Options:
  -$, --issue <issue>         Specify which S1000D issue to use.
  -@, --out <path>            Output to specified file or directory.
  -%, --templates <dir>       Use template in specified directory.
  -~, --dump-templates <dir>  Dump built-in template to directory.
  -D, --include-date          Include issue date in referenced data modules.
  -d, --defaults <file>       Specify the .defaults file name.
  -f, --overwrite             Overwrite existing file.
  -i, --include-issue         Include issue info in referenced data modules.
  -l, --include-lang          Include language info in referenced data modules.
  -N, --omit-issue            Omit issue/inwork from file name.
  -p, --prompt                Prompt the user for each value.
  -q, --quiet                 Don't report an error if file exists.
  -v, --verbose               Print file name of pub module.
  -T, --include-title         Include titles in referenced data modules.
  --version                   Show version information.
  <dmodule>...                Data modules to include in new PM.

In addition, the following pieces of meta data can be set:
  -#, --code <code>           Publication module code
  -a, --act <ACT>             ACT data module code
  -b, --brex <BREX>           BREX data module code
  -C, --country <country>     Country ISO code
  -c, --security <sec>        Security classification
  -I, --date <date>           Issue date
  -L, --language <lang>       Language ISO code
  -m, --remarks <remarks>     Remarks
  -n, --issno <iss>           Issue number
  -R, --rpccode <CAGE>        Responsible partner company code
  -r, --rpcname <RPC>         Responsible partner company enterprise name
  -s, --short-title <title>   Short PM title
  -t, --title <title>         Publication module title
  -w, --inwork <inwork>       Inwork issue
  -z, --issue-type <type>     Issue type
```

| short | long | arg | effect | `.defaults` key |
|---|---|---|---|---|
| `-#` | `--code` | PMC | PM code (§4.1) | `modelIdentCode`, `pmIssuer`, `pmNumber`, `pmVolume` |
| `-$` | `--issue` | issue | Target issue (all 11, common §6); bad: `newpm: ERROR: Unsupported issue: <v>`, exit 5 | `issue` |
| `-@` | `--out` | path | common §8 | |
| `-%` | `--templates` | dir | Use `<dir>/pm.xml` | `templates` |
| `-~` | `--dump-templates` | dir | Write `pm.xml` into `<dir>`, exit 0; missing dir: `newpm: ERROR: Cannot dump template to directory: <dir>`, exit 7 | |
| `-D` | `--include-date` | | copy the DM's `issueDate` into each reference | |
| `-d` | `--defaults` | file | `.defaults` to read | |
| `-f` | `--overwrite` | | overwrite | |
| `-i` | `--include-issue` | | copy the DM's `issueInfo` into each reference | |
| `-l` | `--include-lang` | | copy the DM's `language` into each reference | |
| `-N` | `--omit-issue` | | no `_<issno>-<inwork>` in the file name | |
| `-p` | `--prompt` | | accepted, **ignored** | |
| `-q` | `--quiet` | | existing file: exit 0 silently | |
| `-v` | `--verbose` | | print the file name | |
| `-T` | `--include-title` | | copy the DM's `dmTitle` into each reference | |
| `-a` | `--act` | code | ACT reference (§4.3) | `act` |
| `-b` | `--brex` | code | BREX reference (§4.3) | `brex` |
| `-C` | `--country` | text | `countryIsoCode` | `countryIsoCode` |
| `-c` | `--security` | text | security classification (fallback `01`) | `securityClassification` |
| `-I` | `--date` | date | common §5, split style, **exactly 3** parts; bad: exit 4, no message | |
| `-L` | `--language` | text | `languageIsoCode` | `languageIsoCode` |
| `-m` | `--remarks` | text | remarks (else the element is removed) | `remarks` |
| `-n` | `--issno` | text | issue number (fallback `000`) | `issueNumber` |
| `-R` | `--rpccode` | text | RPC enterprise code | `responsiblePartnerCompanyCode` |
| `-r` | `--rpcname` | text | RPC enterprise name | `responsiblePartnerCompany` |
| `-s` | `--short-title` | text | `shortPmTitle` | |
| `-t` | `--title` | text | `pmTitle` | |
| `-w` | `--inwork` | text | in-work (fallback `01`) | `inWork` |
| `-z` | `--issue-type` | text | `pmStatus/@issueType` | `issueType` |

`--version` prints `newpm (4.0.0)`.

## 3. Inputs

- `.defaults` (common §3); keys above. There are no keys for the titles.
- Data module files given as arguments (any XML; §4.4).

## 4. Behaviour

Order: parse; read `.defaults`; **load the template** (so a bad `-%` is reported before a
bad code); parse `-#`; check components; fallbacks (issue 7, `000`, `01`, `01`, language
common §4); set metadata; add references; older issue → default BREX + down-issue; name,
write.

### 4.1 PM code

A leading `PMC-` (case-sensitive) is removed; the rest is split at `-` and must give
**exactly 4** parts → `modelIdentCode`, `pmIssuer`, `pmNumber`, `pmVolume`, taken as is
(no width limits). Otherwise `newpm: ERROR: Bad publication module code.`, exit 1
(`09-bad-pmc`). If any component is empty after code and defaults:
`newpm: ERROR: Missing required PMC components: PMC-<MIC>-<ISSUER>-<NUMBER>-<VOLUME>`
with `???` for empty ones, exit 1 (`10-missing-components`).

### 4.2 Metadata

| element (under `pm/identAndStatusSection`) | rule |
|---|---|
| `pmAddress/pmIdent/pmCode` | the four attributes |
| `pmIdent/language`, `pmIdent/issueInfo` | set |
| `pmAddressItems/issueDate` | set |
| `pmStatus/@issueType` | only with `-z`/`issueType` |
| `pmAddressItems/pmTitle` | text set (always; empty → `<pmTitle></pmTitle>`) |
| `shortPmTitle` | if non-empty: a new `<shortPmTitle>` **appended as the last child** of `pmAddressItems` (after `pmTitle` and the template's trailing whitespace) |
| `pmStatus/security/@securityClassification` | set |
| `pmStatus/responsiblePartnerCompany` | `-r`: a new `enterpriseName` appended; `-R`: attribute `enterpriseCode` |
| ACT | with `-a`: first `applicCrossRefTableRef/dmRef/dmRefIdent/dmCode` set; else the first `applicCrossRefTableRef` removed |
| BREX | with `-b`: first `brexDmRef/dmRef/dmRefIdent/dmCode` set |
| `remarks` | text appended as `simplePara`, or element removed |

### 4.3 ACT and BREX codes

The directory part is dropped and a leading `DMC-` removed. Split at `-`: there must be
**8 fields** (no learn code) or **9 fields** whose 9th has at least 4 characters (learn
code = its first 3, learn event = its 4th — the standard `-H10A` spelling, unlike
`newdm`). Field 4 needs ≥ 2 characters (sub/sub-sub), field 6 ≥ **3** (disassy 2 +
variant = the rest), field 7 ≥ 4 (info 3 + variant 1), field 8 ≥ 1 (item location = its
first character). No width truncation. Failure: exit **3**, **no message**
(`18-bad-brex`). The ACT is applied before the BREX.

### 4.4 References to data modules

For each file argument, in order: if the file does not exist or is not well-formed XML,
`newpm: ERROR: Could not find referenced data module '<path>'.` is printed and the file is
skipped (the exit code is unaffected). Otherwise a `dmRef` is appended to the **first
`pmEntry` child of `content`**:

```
<dmRef><dmRefIdent>[identExtension][dmCode][issueInfo if -i][language if -l]</dmRefIdent>[<dmRefAddressItems>[dmTitle if -T][issueDate if -D]</dmRefAddressItems> if -T or -D]</dmRef>
```

each item being a deep copy of the first `dmIdent/identExtension`, `dmIdent/dmCode`,
`dmIdent/issueInfo`, `dmIdent/language`, `dmAddressItems/dmTitle`,
`dmAddressItems/issueDate` found anywhere in that file (absent ones are skipped; a non-DM
file gives an empty `dmRefIdent`). No whitespace is added; copied elements keep their
internal whitespace (`08-dmrefs`).

### 4.5 Older issues

For an issue older than 7, the issue's default BREX (common §6.2) is set **even if `-b`
was given** (upstream bug, preserved), then the document is down-issued (common §10) by
re-rooting (common §9.2: prolog kept, DOCTYPE `<!DOCTYPE pm []>` kept).

## 5. Outputs

File name: `PMC-<MIC>-<ISSUER>-<NUMBER>-<VOLUME>[_<ISSNO>-<INWORK>]_<LANG>-<COUNTRY>.XML`
(`<LANG>` upper-cased; issue part omitted with `-N`). `-@`, `-f`, `-q`, `-v` per common
§8; the exists message is `newpm: ERROR: <name> already exists. Use -f to overwrite.`
(`<dir>/<name>` with a directory `-@`), exit 2. The XML per common §9 (`03-basic`).

A write failure (e.g. `-@ nodir/x.xml`) is an unhandled exception in the oracle (stack
trace on stderr, exit 134).

## 6. Exit codes

| code | when |
|---|---|
| 0 | success; help/version/dump; existing file with `-q` |
| 1 | bad PM code; missing PM code components |
| 2 | output exists |
| 3 | bad ACT/BREX code (silent) |
| 4 | bad date (silent) |
| 5 | unsupported issue (`-$` or `issue` default; with message) |
| 6 | `pm.xml` missing in the `-%` directory: `newpm: ERROR: No schema pm in template directory "<dir>".` |
| 7 | `-~` directory missing |
| 8 | unknown option; missing option value |

## 7. Built-in data

`pm.xml` (Issue 7 PM template; `19-dump-template`). Down-issue: common §10.

## 8. Known deviations

`-p` ignored; `-b` overridden for older issues; write errors crash; version line format
`newpm (4.0.0)` differs from the other tools.

## 9. Test scenarios (`specs/examples/newpm/`)

1. `01-help`, `02-version`.
2. `03-basic` — `PMC-EX-12345-00001-00_000-01_EN-US.XML`, title set.
3. `04-pmc-prefix-and-defaults-lang` — `PMC-` prefix, `UND-ZZ`.
4. `05-all-metadata` — every option incl. short title, RPC, ACT, BREX, remarks.
5. `06-omit-issue`, `07-bundled-short-options` (`-vN#… -I2024-01-02 -Len -CUS -tBundled`).
6. `08-dmrefs` — a missing file reported and skipped; second PM with `-i -l -T -D`.
7. `09-bad-pmc`, `10-missing-components`, `11-exists`, `12-exists-quiet`.
8. `13-out-dir-and-file`, `14-bad-date`, `15-bad-issue`, `16-unknown-option`,
   `17-missing-argument`, `18-bad-brex`.
9. `19-dump-template`, `20-dump-template-bad-dir`, `21-defaults`, `22-custom-template`
   (custom template used; then a missing template directory, exit 6).
10. `23-long-options`.
11. `30-issue-matrix` — the same PM at every issue (note `-b` overridden below 7 and the
    3.0-and-older vocabulary).
