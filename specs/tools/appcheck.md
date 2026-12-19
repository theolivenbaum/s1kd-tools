# s1kd-appcheck

## 1. Purpose

Validates the applicability of S1000D CSDB objects: it checks that filtering an
object for each relevant combination of applicability property values yields a
valid object (no broken cross-references, passes the validators), and optionally
checks that the properties and values used are defined in the ACT/CCT, that nested
annotations are subsets of their parents, that no annotation is redundant, and that
no annotation duplicates another. Results go to stderr as messages and, optionally,
to stdout as an XML report.

Version string: `s1kd-appcheck (s1kd-tools) 6.9.2`. All messages are prefixed
`s1kd-appcheck: `.

Terms "evaluate … assuming X" and set membership are those of
`specs/core/applicability.md`.

## 2. Synopsis and options

```
s1kd appcheck [options] [<object>...]
```

Exact `-h` output: `specs/examples/appcheck/01-help/expected.stdout`. It is:

```
Usage: s1kd-appcheck [options] [<object>...]

Options:
  -A, --act <file>        User-specified ACT.
  -a, --all               Validate against all property values.
  -b, --brexcheck         Validate against BREX.
  -C, --cct <file>        User-specified CCT.
  -c, --custom            Perform a customized check.
  -D, --duplicate         Check for duplicate applicability annotations.
  -d, --dir <dir>         Search for ACT/CCT/PCT in <dir>.
  -e, --exec <cmd>        Commands used to validate objects.
  -F, --valid-filenames   List valid files.
  -f, --filenames         List invalid files.
  -h, -?, --help          Show help/usage message.
  -i, --ignore <id:type>  Ignore an applicability property when validating.
  -K, --filter <cmd>      Command used to create objects.
  -k, --args <args>       Arguments used to create objects.
  -l, --list              Treat input as list of CSDB objects.
  -N, --omit-issue        Assume issue/inwork numbers are omitted.
  -n, --nested            Check nested applicability annotations.
  -o, --output-valid      Output valid CSDB objects to stdout.
  -P, --pct <file>        User-specified PCT.
  -p, --progress          Display a progress bar.
  -q, --quiet             Quiet mode.
  -R, --redundant         Check for redundant applicability annotations.
  -r, --recursive         Search for ACT/CCT/PCT recursively.
  -s, --strict            Check that all properties are defined.
  -T, --summary           Print a summary of the check.
  -t, --products          Validate against product instances.
  -u, --unstrict-nested   Perform a nested check in unstrict mode.
  -v, --verbose           Verbose output.
  -X, --xml-with-errors   Output an XML report, including all details on errors.
  -x, --xml               Output a simpler XML report.
  -8, --deep-copy-nodes   The XML report will include a deep copy of invalid nodes.
  -~, --dependencies      Check CCT dependencies.
  -^, --remove-deleted    Validate with elements marked as "delete" removed.
  -#, --threads <x[,y]>   Number of threads to use.
      --version           Show version information.
  <object>...             CSDB object(s) to check.
```

### 2.1 Parsing

* `-h`, `-?`, `--help` (anywhere, processed in order) print help, exit 0;
  `--version` prints the version, exit 0. `--zenity-progress` is accepted and ignored.
* Long options are matched whole (no `--opt=value`). Unknown long option:
  `s1kd-appcheck: ERROR: Unknown option: <arg>`, exit **1**.
* Short options **may be bundled** (`-nRD`, `-cs`). A short option that takes a value
  takes the rest of the cluster if non-empty (`-Afile`), otherwise the next argument;
  missing → `s1kd-appcheck: ERROR: -<c> requires an argument` (long:
  `s1kd-appcheck: ERROR: --act requires an argument`), exit **1**. An unknown letter
  in a cluster: `s1kd-appcheck: ERROR: Unknown option: -<c>`, exit 1.
* `-` and non-option arguments are objects. No `--` handling.

### 2.2 Options

| short | long | effect |
|---|---|---|
| `-A f` | `--act` | Use this ACT instead of the object's reference. |
| `-a` | `--all` | Mode **all**. |
| `-b` | `--brexcheck` | Also run the BREX check on every filtered instance (§4.6). |
| `-C f` | `--cct` | Use this CCT. |
| `-c` | `--custom` | Mode **custom**: only the checks selected by `-s -n -u -R -D -~`. |
| `-D` | `--duplicate` | Duplicate-annotation check. |
| `-d dir` | `--dir` | Search directory for ACT/CCT/PCT (default `.`). |
| `-e cmd` | `--exec` | Add a custom validator (repeatable; replaces the defaults, §4.6). |
| `-F` | `--valid-filenames` | Print the names of valid objects on stdout. |
| `-f` | `--filenames` | Print the names of invalid objects on stdout. (Last of `-f`/`-F` wins.) |
| `-i id:type` | `--ignore` | Ignore this property in `-s` and in mode all (repeatable). |
| `-K cmd`, `-k args` | `--filter`, `--args` | Accepted, value consumed, **ignored**. |
| `-l` | `--list` | Objects are list files (§3). |
| `-N` | `--omit-issue` | Accepted; ignored (with `-v`: `s1kd-appcheck: WARNING: Option -N is not fully supported in this port.`). |
| `-n` | `--nested` | Nested check, strict. |
| `-o` | `--output-valid` | Print each valid object (as read, after `-^`/`-~` changes) to stdout. |
| `-P f` | `--pct` | Use this PCT (mode products). |
| `-p` | `--progress` | Ignored. |
| `-q` | `--quiet` | Verbosity − 1 (repeatable). |
| `-R` | `--redundant` | Redundant check. |
| `-r` | `--recursive` | Search `-d` recursively. |
| `-s` | `--strict` | Property-definition check. |
| `-T` | `--summary` | Print the summary line (§5). |
| `-t` | `--products` | Mode **products** (pct). |
| `-u` | `--unstrict-nested` | Nested check, unstrict. |
| `-v` | `--verbose` | Verbosity + 1 (repeatable). |
| `-X`, `-x`, `-8` | `--xml-with-errors`, `--xml`, `--deep-copy-nodes` | All three simply enable the XML report on stdout (no extra detail is added). |
| `-~` | `--dependencies` | Add CCT dependency tests to annotations before checking (shared helper `Applicability.AddCctDepends`, see `specs/core/applicability.md`). |
| `-^` | `--remove-deleted` | Remove elements marked deleted (`changeType`/`change` = `delete`) before checking. |
| `-# n` | `--threads` | Value consumed, ignored. |

Mode: the last of `-a`, `-c`, `-t` wins; default **standalone**. Verbosity levels:
quiet 0, normal 1 (default), verbose 2, debug 3. The level is **not clamped**: each
`-q` subtracts 1 and each `-v` adds 1 without limit, so `-q -q` gives level −1 and
`-v -v -v` level 4. Below quiet every message of this tool is suppressed just as at
quiet, but the flag passed to the validators changes (§4.6). A message printed "at
verbosity ≥ X" is printed when the level is X or higher; one printed "at verbosity
> quiet" when it is 1 or higher.

## 3. Inputs

* Objects: positional arguments; none → stdin (`-`).
* `-l`: each argument is a list file (one path per line; lines trimmed of
  space/tab/CR/LF, empty lines skipped); with no argument the list is read from
  stdin. An unreadable list: `s1kd-appcheck: ERROR: Could not read list: <file>`
  (printed at verbosity ≥ normal) and the list is skipped — it does not affect the
  exit status.
* An unreadable or non-XML object: `s1kd-appcheck: ERROR: Could not read object:
  <path>` (verbosity > quiet) and the tool **stops immediately** with exit **2**
  (objects before it have been checked; no XML report or summary is printed).
* ACT: `-A` file, else the DM referenced by the object's first
  `applicCrossRefTableRef/dmRef/dmRefIdent` (3.0 `actref/refdm`). CCT: `-C`, else the
  ACT's `condCrossRefTableRef/dmRef/dmRefIdent` (`cctref/refdm`). PCT: `-P`, else the
  ACT's `productCrossRefTableRef/dmRef/dmRefIdent` (`pctref/refdm`). A user file that
  cannot be read counts as not found (no message).
* Search for a referenced DM: code
  `DMC-MIC-SDC-SC-SSSS-AC-DCDCV-ICICV-ILC` from the `dmCode` attributes (or issue 3.0
  `avee` children `modelic`, `sdc`, `chapnum`, `section`+`subsect`, `subject`,
  `discode`+`discodev`, `incode`+`incodev`, `itemloc`); the search directory is
  turned into an **absolute path**; every file in it (recursively with `-r`) whose
  name is a data-module name (`DMC-…`) and starts with the code (case-insensitive,
  `?` in the code matches any character) is a candidate; the candidate with the
  greatest file name (case-insensitive ordinal comparison) wins. The found path is
  absolute (this is what appears in the report's `act`/`cct`/`pct` `path`).

## 4. Behaviour

For each object, in order:

1. Read it (else exit 2, above). With `-^`, remove deleted elements.
2. Append `<object path="PATH">` to the report.
3. Run the mode (§4.1–4.4). Each sub-check adds report children and an error count.
4. Set `valid="yes|no"` on the report object. With `-f` print PATH if invalid, with
   `-F` if valid (stdout, one per line). With `-o`, if valid, print the object
   (serialised, followed by `\n`). At verbosity ≥ verbose print
   `s1kd-appcheck: SUCCESS: <path> passed the applicability check.` or
   `s1kd-appcheck: FAILED: <path> failed the applicability check.` on stderr.

In every mode except custom, the selected extra checks run first, in this order:
`-~`/`-s` (property definitions; ACT and CCT are looked up for this), `-D`, then
`-n`/`-u`/`-R`. In custom mode only those run.

The lookup made for `-~` is the same as for `-s`: when either is given, the ACT is
looked up first (the `-A` file, else the object's ACT reference) and then the CCT
(`-C`, else through the ACT), and each one found adds its `<act path="…"/>` /
`<cct path="…"/>` to the report object, in that order. So `-~` alone still puts an
`<act>` before the `<cct>` in the report even when `-C` names the CCT and the ACT is
not otherwise needed (`s1kd-oracle appcheck -C <CCT> -c -~ -x DM.XML` on an object
with an ACT reference gives `<object …><act path="/abs/…"/><cct path="<CCT>"/></object>`;
the found ACT's path is absolute, the `-C` path as given). In mode all the `-~`/`-s`
work is done with the tables the mode itself looked up, so each of `act`/`cct` still
appears once (`s1kd-oracle appcheck -A <ACT> -C <CCT> -a -s -x DM.XML`).

### 4.1 Standalone (default)

Property sets are built from **every** `assert` in the object (whole-object
applicability included) that has ident, type and values attributes
(`applicPropertyIdent`/`actidref`, `applicPropertyType`/`actreftype`,
`applicPropertyValues`/`actvalues`): one set per distinct **ident** (the type of the
first occurrence is kept), with the values obtained by splitting the values
attribute at every `|` **and** `~` (so a range `1~5` contributes `1` and `5`, not the
values between), deduplicated, in first-seen order. Then every combination is
checked (§4.5): the Cartesian product of one value per set, with sets in first-seen
order and the **last set varying fastest**. No sets → no combinations → valid.

### 4.2 All (`-a`)

Requires an ACT; if none is found and the object has any `assert`:
`s1kd-appcheck: ERROR: <path> uses computable applicability, but no ACT could be found.`
(verbosity ≥ normal), `<actNotFound/>` is added, 1 error. No ACT and no asserts →
valid. With an ACT: `<act path="…"/>` is added to the report object (and `<cct>`
when found). Property sets: for each `productAttribute` (3.0 `prodattr`) of the ACT
with an `id` that is *used* — some `assert` below `content` or `inlineapplics` has
that ident and type `prodattr` — and not ignored by `-i id:prodattr`: the values of
all its `enumeration/@applicPropertyValues` (3.0 `enum/@actvalues`), split at `|`
and `~`. Then, if a CCT was found, for each `cond`/`condition` with a used `id`
(type `condition`): the enumerations of the element (anywhere in the CCT) whose `id`
equals its `condTypeRefId` (`condtyperef`). Sets with no values are dropped. If no
CCT was found but the object has a `condition` assert:
`s1kd-appcheck: ERROR: <path> uses conditions, but no CCT could be found.`,
`<cctNotFound/>`, 1 error (the combinations are still checked without conditions).
Combinations as in §4.1.

### 4.3 Products (`-t`)

If `-P` is given, that PCT is used (no ACT required; `<pct path="…"/>` added when it
can be read). Otherwise an ACT is required exactly as in §4.2 (`actNotFound`), and
the PCT is found through it. No PCT → no product checks (valid unless other checks
failed). For every `product` of the PCT: an assignment list from each of its
`assign` descendants with ident, type and value (`applicPropertyValue`/`actvalue`);
checked as in §4.5 with `product="ID"` on the `asserts` element when the product has
an `id`.

### 4.4 Custom (`-c`)

Only the extra checks (`-~`, `-s`, `-D`, `-n`/`-u`, `-R`); no combinations.

### 4.5 Checking one combination

Build definitions with one assignment per (ident, type, value). Filter a copy of the
object: walk all elements; an element whose `applicRefId` (else `refapplic`) names an
`applic` with that `id` (anywhere in the object; the last one with that id) that has
an `assert` or `evaluate` child, and whose first such child evaluates **false
assuming false** (i.e. properties not in the combination count as not applicable),
is removed with its subtree. Then the copy is invalid if any `internalRef` with a
non-empty `internalRefId` points to an id that no remaining element carries.
Otherwise the validators run on the copy (§4.6) and it is invalid if their summed
exit status is non-zero.

Report: `<asserts [product="ID"] valid="yes|no">` with one
`<assign applicPropertyIdent applicPropertyType applicPropertyValue/>` per
assignment. When invalid (verbosity ≥ normal):

```
s1kd-appcheck: ERROR: <path> is invalid when:
s1kd-appcheck: ERROR:   <type> <ident> = <value>
```

(one line per assignment, in combination order). Each invalid combination is one
error.

Note: the whole-object applicability is not consulted — combinations for which the
whole object is not applicable are checked like any other (deviation, §7).

### 4.6 Validators

The filtered copy is written to a temporary file named
`s1kd-appcheck-<32 hex>.XML` in the system temp directory, then:

* if no `-e` was given: the `validate` tool is run on it (in-process, with `-q` at
  verbosity exactly quiet (0) or normal (1), `-v` at exactly debug (3), and **no
  flag at any other level** — verbose (2), but also below quiet (`-q -q`, −1) and
  above debug (4 and up)), then with `-b` the `brexcheck` tool with
  `-c -l -d <dir> [-r] [-q|-v] <tmp>` (same flag rule). Consequence: `-q -q` makes
  the validators *louder* than `-q`. `s1kd appcheck -q -q -a DM.XML` on an object
  whose filtered copies have validate errors or warnings prints `validate: …` lines
  on stderr that `-q` alone suppresses (compare
  `s1kd-oracle appcheck -q -A <ACT> -a <DM>` with `-q -q`; with the
  `specs/examples/appcheck/08-strict` files the second prints a
  `validate: WARNING: /tmp/s1kd-appcheck-….XML: schema unavailable …` line per
  combination, the first prints nothing);
* otherwise each `-e` command: split on white space; the first word, with an
  optional `s1kd-` prefix, must name a tool of this program (otherwise
  `s1kd-appcheck: ERROR: Custom validator '<word>' is not an available in-process tool.`
  and status 1); the remaining words plus the temp path are its arguments.
  A command that is empty or only white space (`-e ''`, `-e '  '`) has no first word:
  it runs nothing, prints nothing and contributes status 0 — and since any `-e`
  replaces the defaults, `s1kd appcheck -e '' DM.XML` validates nothing at all and
  every combination passes (`s1kd-oracle appcheck -e '' -v DM.XML` prints only the
  `SUCCESS` line, exit 0).

Validator stdout is discarded; their stderr goes to stderr (so at verbosity
*verbose*, `validate` prints e.g.
`validate: WARNING: /tmp/s1kd-appcheck-….XML: schema unavailable (…): schema is not locally resolvable`
— a random file name; see the validate spec for when this happens). A validator that
throws counts as status 1. The temp file is deleted.

### 4.7 Property-definition check (`-s`)

For every `assert` in the object (document order) with ident, type and values
(values from `applicPropertyValues`, else `applicPropertyValue`, else 3.0
`actvalues`/`actvalue`), unless `ident:type` is ignored by `-i`:

* find the definition: type `condition` and a CCT → the `cond`/`condition` with that
  `id`, then the `condType`/`conditiontype` named by its `condTypeRefId`/`condtyperef`
  (the cond itself if it has none); type `prodattr` and an ACT → the
  `productAttribute`/`prodattr` with that `id`. Any other combination (wrong type,
  table missing) → not found.
* not found: `s1kd-appcheck: ERROR: <path>: <type> <ident> is not defined (line 0)`,
  report `<undefined applicPropertyIdent applicPropertyType line="0" xpath="…"/>`,
  1 error.
* found: each value (split at `|` and `~`) must match: if the definition has a
  `valuePattern` **attribute** (3.0 `pattern` attribute), the whole value must match
  that regular expression; a `valuePattern` *child element* is not consulted (the
  definition then counts as having no pattern and the enumeration test below applies,
  so with `<valuePattern>[0-9]+</valuePattern>` as a child of the `condType` and no
  enumeration containing `20`, the value `20` is reported as "not a defined value",
  while `valuePattern="[0-9]+"` on the `condType` accepts it — compare
  `s1kd-oracle appcheck -A <ACT> -C <CCT> -c -s DM.XML` with each form of the CCT);
  otherwise the value must be **exactly equal** (ordinal) to some piece of some
  `enumeration/@applicPropertyValues` (`enum/@actvalues`), where the enumeration
  values are split at `|` and `~`. (Because ranges are split into their end points,
  a value strictly inside an enumerated range such as `2` in `1~5` is reported as
  undefined.) Mismatch:
  `s1kd-appcheck: ERROR: <path>: <value> is not a defined value of <type> <ident> (line 0)`,
  `<undefined … applicPropertyValue="value" line="0" xpath="…"/>`, 1 error each.

`xpath` is the absolute positional path of the `assert` as produced by the shared
`XmlUtils.XPathOf` (`specs/core/foundation.md` §2.4) (`/dmodule[1]/content[1]/…/assert[2]`). Line numbers are always
**0** (the original has no line information).

### 4.8 Nested (`-n`, `-u`) and redundant (`-R`) checks

For every element with `applicRefId` or `refapplic` (document order): let *id* be
that value and *app* the first `applic` in the document with that `id`. Walk up its
ancestors (nearest first); for each ancestor with an annotation *pid*:

* nested (if `-n`/`-u` and both *app* and the ancestor's `applic` exist): the test
  below against the ancestor's annotation;
* redundant (if `-R`): if *id* equals *pid*:
  `s1kd-appcheck: ERROR: <path>: <name> on line 0 has the same applicability as its parent <pname> on line 0 (<id>)`,
  `<redundantApplicError line="0" xpath="…" parentLine="0" parentXpath="…"/>`.

Then (nested only) the same test against the **whole object**, which here means the
first `applic` element of the document (normally `dmStatus/applic`).

Nested test of *app* against a parent annotation P (P's first `assert`/`evaluate`
child; none → pass): let the asserts be every `assert` below *app* (none → pass).

* strict (`-n`): for each assert, definitions = that one assert's ident, type and
  values string (as one value); if P evaluates false assuming true → error for that
  assert.
* unstrict (`-u`): first build definitions from all the asserts together; if P
  evaluates true assuming true with them, pass; otherwise do the strict test.

Error message and report entry per failing assert:

```
s1kd-appcheck: ERROR: <path>: <name> on line 0 is applicable when <type> <ident> = <values>, which is not a subset of the applicability of the parent <pname> on line 0
s1kd-appcheck: ERROR: <path>: <name> on line 0 is applicable when <type> <ident> = <values>, which is not a subset of the applicability of the whole object.
```

`<nestedApplicError applicPropertyIdent applicPropertyType applicPropertyValue line="0" xpath="…" [parentLine="0" parentXpath="…"]/>`
(parent attributes only for the parent form). An element counts at most 1 error for
this whole step however many messages it produced.

### 4.9 Duplicate check (`-D`)

For every pair i < j of `applic` elements in the document (document order, including
the whole-object one), if both have an `assert`/`evaluate` child and their first such
children are the same annotation (canonical comparison, applicability spec):
`s1kd-appcheck: ERROR: <path>: Annotation on line 0 is a duplicate of annotation on line 0.`
and `<duplicateApplicError line="0" xpath="XPATH-j" duplicateOfLine="0" duplicateOfXPath="XPATH-i"/>`.
The whole check counts at most 1 error.

## 5. Outputs

* stderr: messages above (suppressed below their verbosity level).
* stdout: `-f`/`-F` names, `-o` objects, then (with `-x`/`-X`/`-8`) the XML report
  after all objects, as one serialised document without indentation, followed by
  `\n`:

  ```
  <appCheck type="standalone|all|pct|custom" strict="yes|no" checkNestedApplic="yes|no"
            checkRedundantApplic="yes|no" checkDuplicateApplic="yes|no">
    <object path="…" valid="yes|no"> [act] [cct] [pct] [actNotFound] [cctNotFound]
        [undefined…] [duplicateApplicError…] [redundant/nested errors in walk order]
        [asserts…] </object> …
  </appCheck>
  ```

  Child order is the order in which the checks ran (§4).
* `-T`: after everything, on **stderr**:
  `Checked <n> object(s): <passed> passed, <failed> failed.`

## 6. Exit codes

| code | when |
|---|---|
| 0 | all objects valid |
| 1 | some object invalid; bad option / missing option value |
| 2 | an object could not be read (immediate stop) |

(3 "max objects" and 4 "pipe" exist in the C but are never produced.)

## 7. Known deviations / limits of the original

1. Filtering is done in-process with *assume false* and without the whole-object
   check; the C pipes each combination through `s1kd-instance -w -s …` (assume true,
   and a whole object that is not applicable is skipped as valid). Consequence: in
   mode all/products, combinations outside the object's whole-object applicability
   are reported invalid if they break references (examples 05, 07).
2. Broken `internalRef` detection replaces the C's reliance on schema ID/IDREF
   validation; schema validation of the filtered copy only counts if the validate
   tool fails (an unresolvable schema is a warning there, so typically passes).
3. Line numbers are always 0.
4. `-K`, `-k`, `-#`, `-p`, `-N` are no-ops; `-X` and `-8` do not add error details or
   node copies.
5. `-e` commands run only this program's own tools, in-process.
6. Standalone property sets are keyed by ident only (a prodattr and a condition with
   the same ident merge).

## 8. Test scenarios

Transcripts under `specs/examples/appcheck/` (CSDB: ACT `00W`, CCT `00Q` with
condType `hot|cold`, PCT `00P` with products A/hot, B/cold, C/cold; DM `040` whose
`par-0001` (version B and cold) is referenced by an `internalRef`; DM `041` with
nested/redundant/duplicate/undefined annotations).

| # | command | expected |
|---|---|---|
| 01, 02 | `-h`, `--version` | exact text |
| 03, 04 | standalone on 040 | A+cold invalid, B+cold valid; exit 1 |
| 05, 06 | `-a` explicit / found tables | 6 combinations, only B+cold valid |
| 07 | `-t` | prod-A and prod-C invalid |
| 08, 09 | `-c -s` (and `-i colour:prodattr`) on 041 | undefined colour, Z, warm |
| 10, 11 | `-c -n` / `-c -u` on 041 | nested errors (unstrict suppresses the A-or-C para) |
| 12, 13 | `-c -R`, `-c -D` | redundant para; duplicate applic[3] of applic[1] |
| 14 | `-c -nRD -f -T` (bundled) | all of the above, file name, summary |
| 15 | `-F`, `-f -q` | names only |
| 16 | `-c -o` | object echoed |
| 17 | error handling | exit codes 1, 1, 1, 2, 0 |
| 18 | no ACT | `actNotFound` |
| 19 | `-a` with unreadable `-C` | `cctNotFound`, conditions omitted, all invalid |
| 20 | `-l -T` | list with blank/indented lines |
| 21 | `-e` | unknown validator; `s1kd-brexcheck` prefix accepted |
| 22 | upstream example | standalone valid, all invalid for A |
