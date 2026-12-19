# s1kd-newsmc — create a new SCORM content package

Version line: `s1kd-newsmc (s1kd-tools) 4.0.0`

Shared behaviour: `specs/tools/new-common.md` ("common §n"). Transcripts:
`specs/examples/newsmc/`.

## 1. Purpose

Creates an S1000D SCORM content package (`scormContentPackage`) from the built-in
`scormcontentpackage.xml` template, with a `scoEntryItem` holding a `dmRef` for each data
module named on the command line. It is the `newpm` of SCORM packages.

## 2. Synopsis and options

```
s1kd newsmc [options] [<dmodule>...]
```

Exact-match parsing (common §2; unlike `newpm` there is no bundling). Non-option
arguments are data modules. Unknown option: `newsmc: ERROR: Unknown option: <arg>`,
exit 2. Missing value: `newsmc: ERROR: -<c> requires an argument` (short letter), exit 2.

Help (`01-help`):

```
Usage: s1kd-newsmc [options] [<dmodule>...]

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
  -T, --include-title         Include titles in referenced data modules.
  -v, --verbose               Print file name of SMC.
  --version                   Show version information.
  <dmodule>...                Data modules to include in new SMC.

In addition, the following pieces of meta data can be set:
  -#, --code <code>           SCORM content package code
  -a, --act <ACT>             ACT data module code
  -b, --brex <BREX>           BREX data module code
  -C, --country <country>     Country ISO code
  -c, --security <sec>        Security classification
  -I, --date <date>           Issue date
  -k, --skill <skill>         Skill level
  -L, --language <lang>       Language ISO code
  -m, --remarks <remarks>     Remarks
  -n, --issno <iss>           Issue number
  -R, --rpccode <CAGE>        Responsible partner company code
  -r, --rpcname <RPC>         Responsible partner company enterprise name
  -t, --title <title>         SCORM content package title
  -w, --inwork <inwork>       Inwork issue
  -z, --issue-type <type>     Issue type
```

Options are those of `newpm` (`newpm.md` §2) with these differences: `-k`/`--skill`
(skill level, `.defaults` key `skillLevelCode`, fallback **`sk01`**); `-t`/`--title` sets
`scormContentPackageTitle`; there is no `-s`; `-$` accepts only 7, 6, 5.0, 4.2, 4.1
(`newsmc: ERROR: Unsupported issue: <v>`, exit 5). `.defaults` keys: `modelIdentCode`,
`scormContentPackageIssuer`, `scormContentPackageNumber`, `scormContentPackageVolume`,
`languageIsoCode`, `countryIsoCode`, `securityClassification`, `responsiblePartnerCompany`,
`responsiblePartnerCompanyCode`, `issueNumber`, `inWork`, `brex`, `issue` (validated, with
message), `templates`, `remarks`, `skillLevelCode`, `issueType`, `act`. `-p` is accepted
and ignored.

## 4. Behaviour

Order: parse; `.defaults`; load the template; parse `-#`; required check; fallbacks
(issue 7, `000`, `01`, `01`, skill `sk01`, language common §4); metadata; references;
older issue → default BREX **always** (overrides `-b`, as in `newpm`); down-issue (fresh
document); write.

### 4.1 Code

A leading `SMC-` is removed; split at `-`; fewer than 4 parts:
`newsmc: ERROR: Bad SCORM content package code.`, exit 1. Parts (extra ones ignored),
**truncated**: `modelIdentCode` to 14 characters, `scormContentPackageIssuer` to 5,
`scormContentPackageNumber` to 5, `scormContentPackageVolume` to 2
(`04-prefix-und`: `SMC-EXAMPLEMODELIDENT-1234567-1234567-001` →
`SMC-EXAMPLEMODELID-12345-12345-00_…`). Empty components after defaults:
`newsmc: ERROR: Missing required SMC components: SMC-<a>-<b>-<c>-<d>` (`???`), exit 1.

### 4.2 Metadata

As `newpm.md` §4.2 with the SCORM element names
(`scormContentPackageIdent/scormContentPackageCode` with attributes `modelIdentCode`,
`scormContentPackageIssuer`, `scormContentPackageNumber`, `scormContentPackageVolume`;
`scormContentPackageAddressItems/issueDate`, `…/scormContentPackageTitle`;
`scormContentPackageStatus` for `issueType`, security, RPC, ACT, BREX, remarks), plus:
the first `personSkill` element gets `skillLevelCode` (it is never removed, since the
skill level always has a value).

### 4.3 References

As `newpm.md` §4.4, but each `dmRef` is wrapped in a new `<scoEntryItem>` appended to the
first `scoEntry` child of `content`; error text
`newsmc: ERROR: Could not find referenced data module '<path>'.` (`06-dmrefs`).

### 4.4 ACT and BREX codes

Directory dropped, leading `DMC-` removed; split at `-`; at least 8 fields. Field 1
truncated to 14, 2 to 4, 3 to 3; field 4 ≥ 2 characters; field 5 truncated to 4; field 6
≥ 3 (disassy 2, variant = rest truncated to 3); field 7 ≥ 4; field 8 ≥ 1 (first
character). If a 9th field has ≥ 4 characters it gives the learn code (first 3) and event
(4th); a shorter 9th field and any further fields are ignored. Failure: exit 3, **no
message** (`09-bad-brex`).

### 4.5 Dates

Split style with **at least 3 parts, empty parts allowed** (`-I 2024--` gives empty
month and day); fewer parts: exit 4, no message.

## 5. Outputs

`SMC-<MIC>-<ISSUER>-<NUMBER>-<VOLUME>[_<ISSNO>-<INWORK>]_<LANG>-<COUNTRY>.XML`. Existing
file: `newsmc: ERROR: <path> already exists. Use -f to overwrite.` (`<dir>/<name>` with a
directory `-@`), exit 2. `-v` prints that path. Write failure: unhandled exception
(exit 134).

## 6. Exit codes

| code | when |
|---|---|
| 0 | success; help/version/dump; existing file with `-q` |
| 1 | bad or incomplete SMC code |
| 2 | output exists; unknown option; missing value |
| 3 | bad ACT/BREX code (silent) |
| 4 | bad date (silent) |
| 5 | unsupported issue |
| 6 | template missing in `-%` dir: `newsmc: ERROR: No schema scormcontentpackage in template directory "<dir>".` |
| 7 | `-~` directory missing: `newsmc: ERROR: Cannot dump template to directory: <dir>` |

## 7. Built-in data

`scormcontentpackage.xml` (`15-dump-template`). Down-issue: common §10.2–10.3.

## 9. Test scenarios (`specs/examples/newsmc/`)

`01-help`, `02-version`, `03-basic`, `04-prefix-und` (truncation), `05-all-metadata`,
`06-dmrefs`, `07-bad-code`, `08-missing-components`, `09-bad-brex`, `10-bad-date`,
`11-bad-issue` (4.0 unsupported), `12-exists`, `13-omit-issue-out-dir`,
`14-unknown-option` (`-s`), `15-dump-template`, `16-defaults` (`issue 6` default),
`30-issue-matrix` (`-b` overridden below 7).
