# s1kd-instance

## 1. Purpose

Creates *instances* of S1000D CSDB objects (data modules, publication modules and
other objects): it removes content that is not applicable to a user-supplied set of
applicability definitions (product attributes and conditions), optionally simplifies
or removes the applicability annotations that remain, resolves references into
Common Information Repositories (CIRs), resolves references to container data
modules, and rewrites identification/status metadata (code, extension, issue,
language, titles, applicability, originator, …). The output is the filtered object,
written to stdout, to a named file, or to an automatically named file in a directory.

The library half of the tool (the `Instance` API used by other tools and by the
libs1kd-style programmatic interface) is specified in `specs/core/instance.md`. The
meaning of *evaluating* an applicability statement against a set of definitions is
specified in `specs/core/applicability.md`; this document only uses the terms
defined there (see §4.1).

Program name for messages: most messages are prefixed `instance: ` (the tool's
sub-command name), but a few are prefixed `s1kd-instance: ` — each message below is
quoted with its exact prefix. Version: `s1kd-instance (s1kd-tools) 14.0.0`.

## 2. Synopsis and options

```
s1kd instance [options] [<object>...]
```

### 2.1 Option parsing

* Every argument is matched **whole** against the option table. There is no bundling
  of short flags (`-aT` is an *unknown option*), no `--long=value` form
  (`--assign=x` is an unknown option) and no `--` end-of-options marker.
* An option that takes a value consumes the **next argument**, whatever it is (even
  if it starts with `-`). If there is no next argument:
  `instance: ERROR: <opt> requires an argument` on stderr, exit **1**
  (`<opt>` is the option exactly as typed, e.g. `-s` or `--assign`).
* Any other argument that starts with `-` and is longer than one character is an
  unknown option: `instance: ERROR: Unknown or unsupported option: <arg>`, exit **7**.
  Processing stops at the first such argument (nothing is output).
* A lone `-` and every argument not starting with `-` is an input file.
* Options are processed left to right; `-q` only silences messages produced after it
  has been seen during parsing (all messages produced during processing honour it).
* `-h`, `-?`, `--help` print the help text (below) to stdout and exit 0 immediately
  (later arguments are not examined). `--version` prints
  `s1kd-instance (s1kd-tools) 14.0.0` and exits 0.
* `-D <type>` acts immediately when it is reached during parsing (see §7.1).

### 2.2 Exact `-h` output

See `specs/examples/instance/01-help/expected.stdout` (byte-exact). It begins:

```
Usage: s1kd-instance [options] [<object>...]

Options:
  -s, --assign <ident>:<type>=<value>   Applicability definition.
```

and lists every option below in the order shown in that file, ending with
`  <object>...                           Source CSDB object(s).`

### 2.3 Option table

| short | long | arg | effect |
|---|---|---|---|
| `-s` | `--assign` | `<ident>:<type>=<value>` | Add a user applicability definition (§4.2). Repeatable. |
| `-a` | `--reduce` | | Remove annotations that are unambiguously resolved (§4.4). |
| `-A` | `--simplify` | | Remove resolved *parts* of annotations, then reduce (§4.4). |
| `-9` | `--prune` | | Prune mode: only false parts are removed (§4.4). **Only has an effect together with `-a` or `-A`** (deviation, §8). |
| `-T` | `--tag` | | Instead of removing non-applicable elements, insert a `<?notApplicable?>` processing instruction as their first child. |
| `-J` | `--clean-display-text` | | When `-A`/prune removes part of an annotation, also remove that annotation's display text. |
| `-6` | `--clean-annotations` | | Remove annotations that are no longer referenced. |
| `-#` | `--remove-duplicate-annotations` | | Make references to duplicate annotations point at the first one. |
| `-^` | `--remove-deleted` | | Remove elements marked deleted; with `-w`, skip objects whose issue type is `deleted`. |
| `-U` | `--security-classes` | `<classes>` | Remove content elements whose `securityClassification` is not in `<classes>`; with `-w`, skip whole objects. |
| `-K` | `--skill-levels` | `<levels>` | As `-U`, for `skillLevelCode`. |
| `-c` | `--code` | `<code>` | New object code (DM or PM only). |
| `-e` | `--extension` | `<producer>-<code>` | Add/overwrite the code extension (DME/PME). |
| `-E` | `--no-extension` | | Remove the code extension. |
| `-t` | `--techname` | `<name>` | New `techName` (DM) / `pmTitle` (PM) / `commentTitle`. |
| `-i` | `--infoname` | `<name>` | New `infoName` (created if missing). |
| `-V` | `--infoname-variant` | `<variant>` | New `infoNameVariant` (created if missing). |
| `-!` | `--no-infoname` | | Remove `infoName` and `infoNameVariant` (unless `-i`/`-V` given). |
| `-l` | `--language` | `<lang>-<COUNTRY>` | New language/country. |
| `-n` | `--issue` | `<NNN>-<NN>` | New issue number and in-work number. |
| `-I` | `--date` | `YYYY-MM-DD` or `-` | New issue date; `-` is today (local time). |
| `-z` | `--issue-type` | `<type>` | New issue type. |
| `-u` | `--security` | `<sec>` | New security classification. |
| `-m` | `--remarks` | `<text>` | Replace the remarks (empty string removes them). |
| `-R` | `--cir` | `<file>` or `*` | Resolve CIR references using the given CIR; `*` = search for all CIRs. Repeatable. |
| `-x` | `--xsl` | `<file>` | Custom CIR-resolution XSLT (§7.1). |
| `-D` | `--dump` | `<CIR type>` | Print a built-in CIR XSLT and exit (**off limits to the clean room**). |
| `-d` | `--dir` | `<dir>` | Directory searched for CIRs, ACTs, CCTs, PCTs, containers, sources. Default `.`. |
| `-r` | `--recursive` | | Search `-d` recursively. |
| `-S` | `--no-source-ident` | | Never add a `sourceDmIdent`/`sourcePmIdent`. |
| `-3` | `--no-repository-ident` | | Never add `repositorySourceDmIdent`. |
| `-W` | `--set-applic` | | Replace the whole-object applicability with the `-s` definitions. |
| `-y` | `--update-applic` | | Combine (AND) the `-s` definitions into the whole-object applicability. |
| `-Y` | `--applic` | `<text>` | As `-y`, with `<text>` as the new display text. |
| `-g` | `--set-orig` | | Set the originator to this tool (`S1KDI` / `s1kd-instance tool`). |
| `-G` | `--custom-orig` | `<spec>` | Set originator / responsible partner company (§4.9). |
| `-k` | `--skill` | `<level>` | Set the skill level of the instance (DM only). |
| `-C` | `--comment` | `<text>` | Insert an XML comment. |
| `-X` | `--comment-xpath` | `<xpath>` | Where `-C` inserts its comment. Default `/`. |
| `-M` | `--fix-acronyms` | | Keep acronyms valid after filtering (§4.12). |
| `-j` | `--clean-ents` | | Remove unused unparsed external entity declarations. |
| `-Z` | `--add-required` | | Insert required "no…" elements into groups emptied by filtering. |
| `-w` | `--whole-objects` | | Skip objects that are not applicable as a whole (§4.3). |
| `-0` | `--print-non-applic` | | Implies `-w`; print the names of skipped objects to stdout. |
| `-H` | `--list-properties` | `standalone`\|`applic`\|`all` | Print a properties report and exit (§4.15). Any other value means `standalone`. Only the first `-H` counts. |
| `-L` | `--list` | | Inputs are lists of object file names (§3). |
| `-%` | `--read-only` | | Make written files read-only. |
| `-P` | `--pct` | `<file>` | PCT to read the `-p` product from. |
| `-p` | `--product` | `<id>` or `<ident>:<type>=<value>` | Filter on a PCT product (§4.2). |
| `-1` | `--act` | `<file>` | ACT to use (for per-object PCT lookup and `-H`). |
| `-2` | `--cct` | `<file>` | CCT to use (only used by `-H`). |
| `-o` | `--out` | `<file>` | Write the instance to `<file>`. |
| `-O` | `--outdir` | `<dir>` | Write to `<dir>` with an automatic name (§4.13); created if absent. |
| `-5` | `--print` | | Print each written file name (with `-o`/`-O`). |
| `-N` | `--omit-issue` | | Omit `_<issue>-<inwork>` from automatic names. |
| `-F` | `--flatten-alts` | | Flatten `*Alts` elements with one child (§4.11). |
| `-4` | `--flatten-alts-refs` | | `-F` plus rewrite `internalRefTargetType` (§4.11). |
| `-Q` | `--resolve-containers` | | Resolve references to container DMs (§4.10). |
| `-@` | `--update-instances` | | Inputs are existing instances; regenerate them from their sources (§4.14). |
| `-8` | `--reapply` | | Add the object's own whole-object applicability to the definitions. |
| `-7` | `--dry-run` | | Do everything except write files / stdout XML (names still printed by `-5`). |
| `-f` | `--overwrite` | | Overwrite existing output files; without `-o`/`-O`, overwrite the input file. |
| `-q` | `--quiet` | | Suppress all messages. |
| `-v` | `--verbose` | | Informational messages (only two exist, §5). |
| `-h`,`-?` | `--help` | | Help. |
| | `--version` | | Version. |

Repeated value options: the **last** occurrence wins (`-c`, `-e`, `-t`, `-o`, `-O`,
`-d`, …), except `-s` and `-R` (accumulate), `-H` (first wins) and `-x` (see §7.1).

The upstream C option `-~`/`--dependencies` (inject CCT dependency tests) is **not
supported** — it is an unknown option (exit 7). `-2` is accepted but only used by
`-H`.

## 3. Inputs

* Each positional argument is a CSDB object file; `-` (or no arguments at all) means
  stdin. Files are processed in argument order, independently; definitions from `-s`
  persist across files, per-object ones do not (§4.2).
* Objects are XML files of any S1000D type; no type check is made. Issue 3.0 element
  names (`dmaddres`, `status`, `refapplic`, `inlineapplics`, …) are recognised where
  noted.
* `-L`: every positional argument (or stdin when none) is a *list file*: one path per
  line; each line is trimmed of surrounding white space and empty lines are skipped.
  A list file that does not exist: `instance: ERROR: Could not read list file:
  <file>`, exit **2** immediately.
* A missing input file: `instance: ERROR: Could not read source object: <file>`; the
  file is skipped and the final exit status is **2**.
* An input that is not well-formed XML: `instance: ERROR: <file> does not contain
  valid XML.` (`<file>` is `-` for stdin); skipped, final exit status **6**.
* Files located by search (`-R *`, ACT/PCT via references, containers, sources for
  `-@`) are looked for in the `-d` directory (default `.`), recursively with `-r`.
  Their paths are reported as the directory joined to the file name with `/`, so
  with the default directory a found file is reported as `./<name>`.

### 3.1 Locating a referenced data module by code

Used for ACTs, CCTs, PCTs, container targets, CIRs of `-@`, and sources of `-@`.
Given a `dmRefIdent` (or any element with a `dmCode`/`avee` child), build the
prefix

```
DMC-<modelIdentCode>-<systemDiffCode>-<systemCode>-<subSystemCode><subSubSystemCode>-<assyCode>-<disassyCode><disassyCodeVariant>-<infoCode><infoCodeVariant>-<itemLocationCode>
```

(attribute values; learn codes, extension, issue and language are ignored) and list
the files in the search directory whose name **starts with** that prefix
(case-sensitive) and that are named like a data module (`DMC-…`; `DME-` files are
never found this way). If several match, the original intends "the latest issue"
but does not sort: of the matches in directory-listing order, the last of the first
run sharing the same code prefix is taken — in practice **the last match in
directory-listing order**. A clean implementation that sorts the candidates by name
and takes the last one agrees with the oracle whenever the directory listing is
already in name order (and gives the intended "latest issue" otherwise).

For a PM source (`sourcePmIdent`), the prefix is
`PMC-<modelIdentCode>-<pmIssuer>-<pmNumber>-<pmVolume>` and only `PMC-…` names count.

## 4. Behaviour

### 4.1 Terms

* **definitions** (*defs*): the set of `assert`-like records `{ident, type, values,
  userDefined, perDm}` built from `-s`, `-p`, `-@` and `-8`. A record holds a single
  value, or a list of values once a second distinct value is added for the same
  `(ident, type)`.
* **evaluate S assuming X**: evaluate the applicability statement S (an `assert`,
  an `evaluate`, or the first `assert`/`evaluate` child of an `applic`) against the
  definitions as defined in `specs/core/applicability.md`, where any assertion whose
  property has no definition evaluates to X. An `applic` with neither child
  evaluates to X.
* An `applic` statement is **definitely true** if it evaluates true assuming false;
  **possibly true** if it evaluates true assuming true; **false** if it evaluates false
  assuming true.
* The **annotation group** is the first `referencedApplicGroup` in the document, or
  (issue 3.0) the first `inlineapplics`. An element is **annotated** if it has
  `applicRefId` (or, issue 3.0, `refapplic`); the referenced annotation is the first
  element, at any depth below the group, whose `id` equals that value.
* The **whole-object applicability** is the `applic` child of `dmStatus`/`pmStatus`
  (issue 3.0: `status`/`pmstatus` where noted).

### 4.2 Building the definitions

`-s ident:type=value`:

* Must match: one or more non-`:` characters, `:`, `prodattr` or `condition`, `=`,
  then at least one character that is neither `|` nor `~` (anything may follow). The
  value is everything after the first `=` that follows the first `:` (so it may
  contain `|`, `=` or `:`). Otherwise:
  `s1kd-instance: ERROR: Malformed applicability definition: "<arg>". Definitions must be in the form of "<ident>:<type>=<value>".`
  and exit **4** before any file is processed.
* All `-s` are user-defined (`userDefined=true`). The first `-s` for a given
  `(ident, type)` creates a single-valued record; a later one with a different value
  turns it into a value list (both values); a value already in the list is ignored.
  The number of distinct `(ident, type)` records created by `-s` is **napplics**
  (used by `-W/-y/-Y`).

`-p product` (product filtering):

* With `-P pct`: the PCT is read once at start (unreadable/not XML →
  `instance: ERROR: Could not read PCT <file>`, exit **2**). The product's `assign`
  elements are added to the definitions as user-defined, global (not per-object)
  values, merging like `-s`. If nothing was assigned:
  `instance: WARNING: No product matching '<product>' in PCT '<pct>'.` (processing
  continues unfiltered by product).
* Without `-P`: for **each object**, the ACT is the `-1` file if given, otherwise the
  data module referenced by the object's `applicCrossRefTableRef/dmRef/dmRefIdent`
  (issue 3.0 `actref/refdm`), located per §3.1; the PCT is the data module referenced
  by the ACT's `productCrossRefTableRef/dmRef/dmRefIdent` (`pctref/refdm`). If either
  cannot be found or read, nothing happens silently. The product's assigns are added
  as *per-object* (perDm) user-defined values and removed again after that object.
  If the PCT was found but nothing matched:
  `s1kd-instance: WARNING: No product matching '<product>' in PCT '<path>'.`
  (note the different prefix; `<path>` is as found, e.g. `./DMC-…XML`).
* Product selection: if `<product>` has the `ident:type=value` shape (same pattern as
  `-s`), the assigns used are those of **every** `product` that has an `assign` with
  exactly that `applicPropertyIdent`, `applicPropertyType` and `applicPropertyValue`
  (so a key matching several products assigns all of their values, merged into
  lists). Otherwise it is the `assign` children of the `product` whose `id` equals
  `<product>`. Assigns missing any of the three attributes (or with an empty one) are
  ignored.
* `-p` without a value-bearing product (`-p` empty string) does nothing.

Definitions loaded from an instance (`-@`) or from the object itself (`-8`) are
`userDefined=false`, perDm; a non-user-defined value can never modify a user-defined
record (it is ignored if the record already exists as user-defined), while a
user-defined value may extend any record.

### 4.3 Per-object pipeline

For each input object, in this order:

1. (`-@`) resolve the instance's source and load its settings (§4.14).
2. Read the object (errors per §3).
3. (`-8`) add the object's whole-object assertions to the definitions (as for `-@`,
   §4.14).
4. (`-p` without `-P`) load the product per object (§4.2).
5. (`-w`/`-0`) **whole-object check**. The object is skipped (no output at all) if
   any of these holds:
   * its whole-object applicability (`dmStatus/applic` or `pmStatus/applic`) exists
     and is false (evaluates false assuming true);
   * `-U` was given and `dmStatus/security/@securityClassification` exists and is
     not a substring of the `-U` argument;
   * `-K` was given and `dmStatus/skillLevel/@skillLevelCode` exists and is not a
     substring of the `-K` argument;
   * `-^` was given and the object's issue type (`issueType` of `dmStatus`,
     `pmStatus`, `commentStatus`, `dmlStatus`, `scormContentPackageStatus`; issue 3.0
     `issno/@type`) is `deleted`.

   For a skipped object: with `-0` its name (as given on the command line, or `-`)
   is printed on stdout followed by a newline; with `-v`,
   `instance: INFO: Ignoring non-applicable object: <file>` on stderr.
   Note: the `-U`/`-K` used here are always the command-line ones, never those loaded
   by `-@`.
6. (`-M`) acronym pre-pass (§4.12).
7. Source ident (§4.8): only if `-S` is not given **and** at least one of `-e`, `-c`,
   `-n`, `-l` was given with a non-empty value (this holds in `-@` mode too).
8. CIR resolution for each CIR in order (§4.7).
9. Applicability filtering (§4.4), then `-U`/`-K`/`-^` element filtering (§4.5).
10. Metadata setters (§4.6) in this order: `-e`, `-E`, `-c`, `-t/-i/-V/-!`, `-l`,
    `-W/-y/-Y` (§4.6.6), `-n`, `-I`, `-z`, `-u`, `-g/-G`, `-k`, `-m`.
11. (`-C`) insert the comment (§4.6.12).
12. If the root element is `pm`: remove empty PM entries (§7.2.4) — always, with or
    without filtering.
13. (`-j`) clean entities (§4.6.13).
14. (`-Z`) add required elements (§7.2.3).
15. (`-M`) acronym post-pass (§4.12).
16. (`-F`/`-4`) flatten alts (§4.11).
17. (`-Q`) resolve containers (§4.10).
18. Remove per-object definitions (those from step 1, 3 and 4).
19. Output (§5).

### 4.4 Applicability filtering

Nothing in this section happens if the document has no annotation group. Steps a–f
only happen if there is at least one definition; g and h happen regardless.

a. **Strip**: walk the whole document in document order. For each annotated element
   whose annotation exists and is *false*: with `-T`, insert the processing
   instruction `<?notApplicable?>` as its first child and do not descend into it;
   otherwise remove the element (its subtree goes with it; the white space around it
   stays). An annotated element whose annotation does not exist is left alone.
   Note that this walk also visits the annotation group itself, the
   `identAndStatusSection` and everything else, not only `content`.

The following only with `-a` or `-A` ("reduce/simplify"); `-9` sets *prune*.
Let *remTrue* = not prune.

b. **Clean statements**: remove every child element of the group that is false, and
   (if remTrue) every child element that is definitely true. (Children are tested as
   `applic` statements.)
c. If the group now has no child elements, remove it.
d. **Clean references**: every element in the document that has an `applicRefId`
   whose value no longer matches an `id` inside the group (or all of them, if the
   group was removed) loses its `applicRefId`. (`refapplic` is *not* cleaned.)
e. If `-A` or prune (and the group still exists): **simplify** (§4.4.1).
f. If remTrue (and the group still exists): **remove supersets** (§4.4.2) — with the
   *simpl* flag set when `-A` was **not** given.

g. (`-#`) **duplicates**: collect every `assert` or `evaluate` that is a direct child
   of an `applic` directly inside a `referencedApplicGroup`, in document order. For
   each pair i < j whose statements are the *same annotation* (canonical-XML
   comparison, `specs/core/applicability.md`), every element in the document whose
   `applicRefId` equals the `id` of statement j's `applic` gets the `id` of statement
   i's `applic` instead (only if statement j's applic has a non-empty `id`). The
   duplicate `applic` itself is **kept**. If the group has no child elements it is
   removed; otherwise every element whose `applicRefId` equals an ancestor's
   `applicRefId` loses its `applicRefId`.
h. (`-6`) **unused**: remove every `applic` child of the group whose `id` is not the
   value of any `applicRefId` attribute in the document (for an `inlineapplics` group,
   any `refapplic` attribute). If the group is left with no child elements, remove it.

#### 4.4.1 Simplify

Walk the group recursively (document order, children of a removed node are not
visited):

* an `applic` that is false, or (if remTrue) definitely true, is removed;
* an `evaluate` that evaluates false assuming true, or (if remTrue) true assuming
  false, is removed; with `-J` the `displayText`/`displaytext` of its nearest `applic`
  ancestor is removed first;
* an `assert` likewise (evaluated on its own).

Then collapse evaluations, bottom-up: every `evaluate` with fewer than two child
elements is replaced by its first `assert` child, or failing that its first
`evaluate` child, or removed if it has none (the replacement is inserted where the
`evaluate` was). Finally, if the group has no `applic` child left, the group is
removed.

#### 4.4.2 Remove supersets

For each `applic` child of the group (snapshot), decide whether it is a *superset*
of the definitions, and if so remove it:

1. Work on copies of the definitions and of the annotation. If *simpl* is set, first
   simplify the copy as in §4.4.1 (remTrue = true, no `-J`) and collapse its
   evaluations.
2. For every `assert` in the copy (document order) whose `(ident, type)` has a
   definition and which is true assuming true: if it has a values attribute and its
   parent is an `evaluate` with an `andOr`/`operator`, and the operator is not `and`
   **or** the assert is true assuming false, then remove the assert from the copy and
   remove its values (every value in the set given by the assert's
   `applicPropertyValues`, `|`-separated, with `~` ranges — see the applicability
   spec's set membership) from the copied definition; a definition left with no value
   is deleted.
3. If the copy has no `assert` left, the result is the *original* annotation
   evaluated assuming true with the reduced definitions; otherwise the copy evaluated
   assuming false with the reduced definitions.

Afterwards references are cleaned as in step d, and the group is removed if empty.

Worked results for the fixture in `specs/examples/instance/03-…` (`-s
version:prodattr=A`): see examples 03–08 and 13 — they are the most reliable
statement of these rules.

### 4.5 Element filtering by security, skill, deletion

After applicability filtering:

* `-U <classes>`: every element below a `content` element (any depth) that has a
  `securityClassification` attribute whose value is **not a substring** of
  `<classes>` is removed. (`-U 0102` keeps `01`, `02` and also `1`, `10`, `2`; the
  test is plain substring containment.)
* `-K <levels>`: the same for `skillLevelCode`.
* `-^`: remove deleted elements anywhere in the document: every element with
  `changeType="delete"` (S1000D 4.x) or `change="delete"` (issue 3.0) is removed
  (shared helper `XmlUtils.RemoveDeleteElements`, `specs/core/foundation.md` §2.5).

When the object was loaded through `-@`, the instance's own security classification
and skill level replace `-U`/`-K` here (§4.14).

### 4.6 Metadata setters

Each setter acts on the first matching element in document order. Unless stated,
"DM/PM" means S1000D 4.x names; issue 3.0 names in brackets.

1. **`-e P-C`** (extension): split the argument at every `-`; producer = first part,
   code = second part (missing parts are empty; parts after the second are ignored).
   If an `identExtension` exists in `dmIdent`/`pmIdent` (`dmcextension` in
   `dmaddres`) it is updated, otherwise a new one is inserted **immediately before**
   the `dmCode`/`pmCode` (`dmc`). 4.x: attributes `extensionProducer`,
   `extensionCode`. 3.0: child elements `dmeproducer`, `dmecode` are *appended*.
   No code element → nothing.
2. **`-E`**: remove the `identExtension` (`dmcextension`).
3. **`-c code`**: only for `dmCode` and `pmCode`; for other object types nothing
   happens (silently).
   * DM: the whole argument must consist of hyphen-separated fields:
     modelIdentCode (1–14 characters other than `-`); systemDiffCode (1–4); systemCode
     (1–3); then exactly two characters (any characters) = subSystemCode and
     subSubSystemCode; assyCode (1–4 non-hyphen); then exactly two characters =
     disassyCode followed by 1–3 non-hyphen characters = disassyCodeVariant; then
     exactly three characters = infoCode followed by one character = infoCodeVariant;
     then one character = itemLocationCode; optionally followed by `-`, three
     characters = learnCode and one character = learnEventCode. Example:
     `EX-A-00-00-00-00B-040A-D` or `EX-A-00-00-00-00A-040A-D-T81A`. All eleven
     attributes are set; learn attributes only when present (existing learn
     attributes are not removed).
   * PM: `MIC-ISSUER-NUMBER-VV`: modelIdentCode (1–14 non-hyphen), pmIssuer (1–5),
     pmNumber (1–5), then exactly two characters = pmVolume, nothing else.
   * No match: `s1kd-instance: ERROR: Bad data module code: <code>.` (or
     `… Bad publication module code: <code>.`), the code is left unchanged, the exit
     status is **not** affected. A source ident is still added (§4.3 step 7).
4. **Titles** (`-t`, `-i`, `-V`, `-!`): the target for `-t` is the first of
   `dmAddressItems/dmTitle/techName`, `pmAddressItems/pmTitle`,
   `commentAddressItems/commentTitle` (3.0: `dmaddres/dmtitle/techname`,
   `pmaddres/pmtitle`, `cstatus/ctitle`); if none exists, **none of `-t -i -V -!`
   does anything**. `-t` replaces its text content. `-i` replaces the text of
   `dmTitle/infoName` (`infoname`), or appends a new `infoName` (`infoname`) to the
   `dmTitle` if missing. Without `-i`, `-!` removes the `infoName`. `-V` replaces the
   text of `dmTitle/infoNameVariant` or appends a new one (4.x name always); without
   `-V`, `-!` removes `infoNameVariant`.
5. **`-l lang-COUNTRY`**: target the first `language` child of `dmIdent`, `dmaddres`,
   `pmIdent`, `pmaddres`, `commentIdent`, `cstatus`, `updateIdent`; only acted on when
   its parent is `dmIdent`/`pmIdent` (attributes `languageIsoCode`, `countryIsoCode`)
   or `dmaddres`/`pmaddres` (attributes `language`, `country`). The argument is split
   at the first `-`; language is lower-cased, country upper-cased (empty if no `-`).
6. **`-W` / `-y` / `-Y text`** (whole-object applicability). Only if at least one
   `-s` was given (napplics > 0; definitions from `-p` alone do **not** trigger it).
   * For `-y`/`-Y` (combine): first *simplify the whole-object applic* — take the
     user-defined definitions only; simplify a copy of `dmStatus/applic` or
     `pmStatus/applic` as in §4.4.1 with remTrue = not prune. If the `applic` itself
     would be removed, it is replaced by
     `<applic><displayText><simplePara>All</simplePara></displayText></applic>`;
     otherwise evaluations are collapsed. The result replaces the original.
   * Then the target is the first `dmStatus/applic`, `pmStatus/applic`,
     `status/applic`, `pmstatus/applic`. A new `<applic>` is inserted after it; for
     `-Y` with non-empty text it gets `<displayText><simplePara>text</simplePara></displayText>`
     (3.0: `displaytext`/`p`). With `-y`/`-Y`, if the old applic has an `assert`,
     `evaluate` or `expression` child, an `<evaluate andOr="and">` (3.0 `operator`) is
     added holding copies of all old element children except the display text; the
     new definitions go inside it. If napplics > 1, a further
     `<evaluate andOr="and">` is added to receive them. Then, for each user-defined
     record in definition order: single value → `<assert applicPropertyIdent=…
     applicPropertyType=… applicPropertyValues=…/>` (3.0 `actidref`, `actreftype`,
     `actvalues`); value list → `<evaluate andOr="or">` with one such assert per value.
     Finally the old `applic` is removed. All new elements are created without
     indentation (see example 18–20). `-W` overwrites (no combine, no simplify);
     `-y` combines with no display text; `-Y` combines with display text. When `-W`
     and `-y`/`-Y` are both given, `-W` wins (overwrite) and `-Y` still supplies the
     display text.
7. **`-n NNN-NN`**: must be 1–3 ASCII digits, `-`, 1–2 ASCII digits (nothing else); target the first `issueInfo` of
   `dmIdent`, `pmIdent`, `dmlIdent`, `imfIdent`, `updateIdent` or `issno` of
   `dmaddres`, `pmaddres`, `dml`. Sets `issueNumber`/`inWork` (3.0 `issno`/`inwork`)
   to the two parts **as typed** (not zero-padded). If no target exists nothing is
   checked or set. Bad format:
   `s1kd-instance: ERROR: Invalid format for issue/in-work number.`, the object is
   still output unchanged in this respect, and the final exit status becomes **1**.
8. **`-I date`**: validated before any file is processed: `-`, or exactly four digits,
   `-`, two digits, `-`, two digits (no calendar check), else `instance: ERROR: Bad issue date: <date>`, exit **8**.
   Sets `year`, `month`, `day` on the first `issueDate` (3.0 `issdate`).
9. **`-z type`**: on the first `dmStatus`, `pmStatus`, `commentStatus`, `dmlStatus`,
   `scormContentPackageStatus` set `issueType`; on 3.0 `issno` set `type`.
10. **`-u sec`**: first `security` element; if its parent is `dmStatus`/`pmStatus`
    set `securityClassification`, otherwise `class`.
11. **`-g` / `-G`**: §4.9. **`-k level`**: only if the root is `dmodule`; if a
    `skillLevel` exists, set its `skillLevelCode`; otherwise insert a new
    `<skillLevel skillLevelCode="…"/>` immediately after the **last in document order**
    of `qualityAssurance`, `systemBreakdownCode`, `functionalItemCode`,
    `dmStatus/functionalItemRef` (nothing if none exists). **`-m text`**: on the first
    `dmStatus`, `pmStatus`, `commentStatus`, `dmlStatus`, `status`, `pmstatus`,
    `cstatus`: remove its `remarks` child; if text is non-empty append
    `<remarks><simplePara>text</simplePara></remarks>` (3.0 statuses: `p`) as its
    last child.
12. **`-C text`**: the comment `<!--text-->` is inserted at the first node matched by
    the `-X` XPath (default `/`, the document node): before that node's first child,
    or as its only child. No match → nothing. **Bug:** with the default `/` and an
    input that has an XML declaration, the insertion before the declaration is
    rejected and the oracle **crashes** (unhandled exception printed to stderr,
    exit status 134 / abort); without a declaration the comment becomes the first
    node of the document (even before a DOCTYPE). See example 51 and §8.
13. **`-j`**: for every unparsed (NDATA) entity declared in the internal DTD subset
    whose name is not the exact value of any attribute in the document, remove its
    `<!ENTITY name …>` declaration (and white space following it) from the internal
    subset text. Notations and parsed entities are untouched.

### 4.7 CIR resolution (`-R`, `-x`, `-3`)

The CIR list is: each `-R <file>` in order, then (if `-R *` was given anywhere) every
CIR found in the search directory (§3), in directory-listing order, keeping only one
file per data module code (as in §3.1). A file counts as a CIR if it is named like a
data module and contains a `commonRepository`, `techRepository` or `techrep` element
anywhere. (An `illustratedPartsCatalog` DM is therefore never found by `*`, but can
be given explicitly.)

For each CIR, for each object:

1. If the file does not exist: `instance: WARNING: Could not find CIR <file>.`, skip.
2. If it is not well-formed: `instance: ERROR: <file> is not a valid CIR data
   module.`, skip, final exit status **6**.
3. The stylesheet: the `-x` attached to this CIR if any (unreadable →
   `instance: ERROR: Could not read XSLT <file>`, skip, exit status **2**); otherwise
   the *default custom* XSLT if set; otherwise the built-in one for the CIR type.
   `-x` attaches to the most recent preceding `-R <file>` (it replaces an earlier
   `-x` for the same `-R`); a `-x` before any explicit `-R <file>` sets the default
   custom XSLT (first such `-x` wins), which then applies to **every** CIR that has no
   attached `-x` (including those found by `*`). The default custom XSLT is read at
   start: unreadable → `instance: ERROR: Could not read XSLT <file>`, exit **2**.
4. **Applicability on the CIR**: if the CIR has a `content` element and a
   `referencedApplicGroup`, the CIR's `content` is stripped (§4.4 step a, no `-T`)
   with the current definitions, so that only applicable repository entries remain.
5. **CIR type**: the *last* child element of `content/commonRepository`, of
   `content/techRepository`, of `content/techrep`, or `content/illustratedPartsCatalog`
   — the first of these in document order; if none, the root element. Its element
   name is the type. With no custom XSLT and no built-in for the type, nothing is
   done for this CIR (no repository ident either).
6. **Transform**: a temporary document `<mux>OBJECT-ROOT CIR-ROOT</mux>` is built
   (copies of the object's root element and the CIR's root element, white space
   preserved) and transformed by the stylesheet with no parameters. The object's root
   element is replaced by the first element child of the result's `mux` element. (A
   custom XSLT must therefore reproduce `mux` and its first child; the CIR is
   available as `/mux/*[2]`.) The object's DOCTYPE and other prolog nodes are kept.
7. **Repository ident**: unless `-3`, the object is a `pm`, or the object contains an
   issue 3.0 `idstatus`, a `<repositorySourceDmIdent>` is inserted **immediately
   before** the object's first `security` element, containing copies of the children
   (including white-space text) of the CIR's `dmIdent`. Several CIRs give several
   idents, each inserted just before `security`, i.e. in resolution order. (If the
   CIR has no `dmIdent` or the object no `security`, nothing.) This happens for every
   resolved CIR whether or not anything was actually substituted, and for every CIR
   with a custom XSLT.

The built-in resolution rules for each CIR type are in §7.1.

### 4.8 Source ident

When enabled (§4.3 step 7): the source ident is a copy of the object's identity
before any metadata change: the first `dmIdent` → `sourceDmIdent`, `pmIdent` →
`sourcePmIdent`, issue 3.0 `dmaddres` → `srcdmaddres`, containing copies of all
children (with white space) of the ident. An existing `dmStatus/sourceDmIdent`,
`pmStatus/sourcePmIdent` or `status/srcdmaddres` is removed first. The new element is
inserted immediately before the first (in document order) of
`dmStatus/repositorySourceDmIdent`, `dmStatus/security`, `pmStatus/security`,
`status/security`; if none exists, nothing is added. Because it is added before CIR
resolution, repository idents end up between it and `security`.

### 4.9 Originator (`-g`, `-G`)

`-g` sets the originator code **and** name to their defaults (code `S1KDI`, name
`s1kd-instance tool`) and leaves the RPC untouched. It is *not* the same as `-G -`,
which sets only the code to its default (the name field is absent, so unchanged) —
Q-401.

Spec `ORIGCODE[/ORIGNAME[|RPCCODE[/RPCNAME]]]`, cut strictly in sequence: ORIGCODE is
everything up to the first `/` (a `|` before the first `/` is part of the code);
ORIGNAME from there up to the next `|`; RPCCODE up to the next `/`; RPCNAME the rest
(which may contain `/`). An empty or absent field means "leave unchanged"; a field equal
to `-` means that field's default. Examples: `12345|67890/P` → code `12345|67890`,
name `P`; `|x` → code `|x`; `1/2/3|4/5/6` → code `1`, name `2/3`, RPC code `4`, RPC
name `5/6`.

Target: the first `originator` (3.0 `orig`); if absent and an RPC
(`responsiblePartnerCompany`, 3.0 `rpc`) exists, a new `originator` (`orig`) is
inserted right after the RPC; if neither exists nothing happens. The RPC is the first
`responsiblePartnerCompany`/`rpc` (never created).

* 4.x: code → attribute `enterpriseCode`; name → text of the `enterpriseName` child
  (appended if missing).
* 3.0: code → the element's text content; name → attribute `origname` (orig) or
  `rpcname` (rpc).

Examples (example 52): `12345/Company Name` sets orig code and name; `12345` only the
code; `/Company Name` only the name; `/|67890/Partner` only the RPC;
`-/-|67890/Partner` orig defaults + RPC; `12345/Company Name|-/-` RPC defaults.

### 4.10 Containers (`-Q`)

After everything else, for every `dmRef/dmRefIdent` in the object (snapshot, document
order): locate the referenced DM (§3.1); skip silently if not found or not XML. If it
has a `content` element with a `container` child, it is a container:

1. If the container document has no `referencedApplicGroup`, build one in memory: a
   new `referencedApplicGroup` is inserted after the `content/refs` element (or as the
   first child of `content`). For each `container/refs/dmRef/dmRefIdent` in order,
   locate that DM; if found and it contains an `applic` element (the first anywhere
   in it — normally its whole-object applicability), copy that `applic` into the
   group with `id="app-NNNN"` (four-digit counter starting at `app-0001`, incremented
   only on success) and set the container's `dmRef`'s `applicRefId` to it.
2. Strip the container document (§4.4 step a) with the current definitions.
3. If exactly one `container/refs/dmRef` remains, the object's `dmRef` is replaced by
   a copy of it with its `applicRefId` removed. Otherwise:
   `instance: WARNING: Could not resolve container <path>` (`<path>` as found by the
   search, e.g. `./DMC-…XML`), and the reference is left as is.

Deviation: when the object being processed is *itself* a container, the C tool adds
the referenced DMs' applicability to it before filtering; the oracle does **not**
(the object is output unchanged by `-Q`). See example 35–37.

### 4.11 Flattening alts (`-F`, `-4`)

The alts elements are: `assocWarningMalfunctionAlts`, `bitMessageAlts`,
`commonInfoDescrParaAlts`, `correlatedFaultAlts`, `detectedFaultAlts`, `dialogAlts`,
`dmNodeAlts`, `dmSeqAlts`, `electricalEquipAlts`, `figureAlts`, `harnessAlts`,
`isolatedFaultAlts`, `isolationProcedureEndAlts`, `isolationStepAlts`,
`levelledParaAlts`, `messageAlts`, `multimediaAlts`, `observedFaultAlts`,
`proceduralStepAlts`, `taskDefinitionAlts`, `warningMalfunctionAlts`, `wireAlts`.

An alts element with exactly one child element is replaced by (a copy of) that child,
which receives the alts element's `id` (if any; it replaces a child `id`) followed by
the child's other attributes; its content is processed recursively. An alts element
with any other number of children is copied unchanged (its content still processed).
Everything else is copied.

With `-4`, additionally **every** `internalRefTargetType` attribute of every
`internalRef` is rewritten from the *original* (unflattened) document: the target is
the element whose `id` equals the ref's `internalRefId`; `figureAlts` → `irtt01`,
`multimediaAlts` → `irtt03`, `levelledParaAlts` → `irtt07`, `proceduralStepAlts`,
`isolationStepAlts` or `isolationProcedureEndAlts` → `irtt08`; **any other target
(or none) → the attribute becomes empty** (`internalRefTargetType=""`). This is a bug
of the original (example 48 shows a ref to an `acronym` losing its value).
`internalRef`s without the attribute are not given one.

### 4.12 Acronyms (`-M`)

Pre-pass (before CIR resolution and filtering):

* Every `acronym` is wrapped in a temporary element `s1kd_instance_acronym` whose
  `internalRefId` attribute is: the `acronymDefinition/@id` if some `internalRefId`
  in the document equals it; else the acronym's own `@id` if referenced; else
  `acronymDefinition/@id` if present; else `@id`; else empty.
* Every `acronymTerm` that is not inside an `acronym` is replaced by such a wrapper
  with its `internalRefId` (copied as is) containing a copy of the first `acronym`
  in the document whose `id`, or whose `acronymDefinition/@id`, equals it (or nothing,
  if none).

Post-pass (after filtering): for each wrapper, if an earlier wrapper (in document
order, `preceding` axis) has the same `internalRefId`, it becomes
`<acronymTerm internalRefId="ID">TERM</acronymTerm>` where TERM is the string value of
the wrapped `acronym/acronymTerm`; otherwise it is replaced by its wrapped `acronym`.
Net effect: after filtering, the first surviving occurrence of each acronym is the
full `acronym` and later ones are `acronymTerm` references.

Quirks (example 50): an `acronymTerm` whose target does not exist disappears
entirely; acronyms without any id all share the empty key, so every id-less acronym
after the first becomes `<acronymTerm internalRefId="">…</acronymTerm>`.

### 4.13 Output naming (`-o`, `-O`, `-f`, `-N`, `-5`)

Target selection per object: `-O dir` → automatic name in `dir` (the directory is
created if missing; failure → `instance: ERROR: Could not create directory <dir>`,
exit 7); else `-o file`; else with `-f` and a real input file → the input file
(overwrite in place; for `-@` the instance file); else stdout.

Automatic name: the directory prefix is `dir/` unless `dir` is exactly `.` (then no
prefix). The name is built from the *final* (post-metadata) identity:

| type (ident element) | name |
|---|---|
| DM (`dmIdent`, 3.0 `dmaddres`) | `DMC-MIC-SDC-SC-SSSSS-AC-DCDCV-ICICV-ILC[-LCLEC]_III-WW_LL-CC.XML`; with an extension `DME-PRODUCER-CODE-MIC-…` |
| PM (`pmIdent`, `pmaddres`) | `PMC-MIC-ISSUER-NUMBER-VV_III-WW_LL-CC.XML`; extension → `PME-PRODUCER-CODE-…` |
| update file (`updateIdent`) | as DM with `UPF-` / `UPE-` |
| DML (`dmlIdent`, `dml` with `dmlc`) | `DML-MIC-SENDER-Type-YYYY-SEQ_III-WW.XML` |
| comment (`commentIdent`, `cstatus`) | `COM-MIC-SENDER-YYYY-SEQ-Type_LL-CC.XML` |
| DDN (`ddnIdent`, `ddn`) | `DDN-MIC-SENDER-RECEIVER-YYYY-SEQ.XML` |
| IMF (`imfIdent`) | `IMF-ICN_III-WW.XML` (ICN = `imfIdentIcn`) |

Details: the learn part `-LCLEC` only when both learn attributes exist and are
non-empty; language is upper-cased (country as is), so `en`/`CA` → `EN-CA`; DML type
and comment type have their first letter upper-cased; `inWork` empty → `00`;
`_III-WW` is omitted with `-N` (and never present for COM/DDN). If the object has no
recognisable ident element, its code element, or (for DM/PM/DML/IMF/UPF) its issue
element, or (for DM/PM/COM/UPF) its language, the automatic name is the input file's
base name in that directory. An ident type not in the table:
`instance: ERROR: Cannot automatically name unsupported object types.`, exit **6**
(cannot normally happen).

Writing: if the target file exists and `-f` was not given:
`instance: WARNING: <target> already exists. Use -f to overwrite.` (the object is not
written and not printed by `-5`; exit status unaffected). Otherwise the file is
written (unless `-7`); write failure → `instance: ERROR: Could not write <target>`,
exit status 2. With `-%` the written file is made read-only. With `-5` the target
path is printed on stdout (also under `-7`). Stdout output: the serialised document
followed by `\n`; files are written without that extra newline. Note that white space
outside the root element is part of the document (the shared reader preserves it),
so an input ending in a newline produces a file ending in a newline and stdout output
ending in two (`</dmodule>\n\n`). `-7` suppresses stdout XML too.

### 4.14 Updating instances (`-@`, `-8`)

With `-@`, each input is an existing *instance*:

1. A missing file: `instance: ERROR: Could not read source object: <file>`, exit
   **2** immediately. Not XML: `instance: ERROR: <file> does not contain valid XML.`,
   skip, status 6.
2. Its source is found from its first `sourceDmIdent`, `sourcePmIdent` or
   `srcdmaddres` (§3.1). Not found:
   `instance: ERROR: Could not find source object for instance <file>`, skip, status
   **3**.
3. `-v`: `instance: INFO: Updating instance <file> from source <source>...`
4. Settings loaded from the instance: every `assert` inside the first `applic`
   (any depth) of `identAndStatusSection` that has no `evaluate` ancestor with
   `andOr="or"` adds its single `applicPropertyValues` (as one literal value) as a
   non-user-defined per-object definition; the security classification
   (`security/@securityClassification` or `@class`) replaces `-U` for the
   element filter (§4.5); the skill level (`skillLevel/@skillLevelCode` or
   `skill/@skill`) replaces `-K`; each `repositorySourceDmIdent` of the instance is
   located as a DM (§3.1) and, if found, appended to this object's CIR list.
5. The **source** is then processed as a normal object (§4.3) and the output target
   is computed as if the input were the instance (so `-f` overwrites the instance).

**Major deviation:** the C tool also reloads the instance's metadata (extension,
code, language, issue, titles, issue type, security, originator, skill, remarks,
whole-object applicability) and re-applies it. The oracle does **not**: the updated
instance carries the *source's* identification and status (no `identExtension`, no
`sourceDmIdent` unless `-e/-c/-n/-l` are given again, the source's whole-object
applicability). See example 45.

`-8`: after reading each object, its own whole-object assertions (rule 4 above,
applied to the object itself) are added as per-object definitions.

### 4.15 Properties report (`-H`)

`-H` is handled before anything else (after definitions are parsed): no filtering is
done, other processing options are ignored. Inputs: positional files (or `-`), each
treated as a list file with `-L` (a missing list file is silently skipped here).
Unreadable/non-XML objects are silently skipped.

Report: `<properties method="standalone|applic|all">` containing one
`<object path="FILE">` per readable object, printed as one serialised document (no
indentation) followed by `\n`; exit 0.

* **standalone**: for every `assert` anywhere in the object (whole-object and
  content), a `<property ident="…" type="…">` (attributes from
  `applicPropertyIdent`/`applicPropertyType`, 3.0 `actidref`/`actreftype`) is created
  on first sight; each `|`-separated piece of its values attribute that is not yet the
  text of a child of the property is appended as `<value>piece</value>` (no range
  expansion).
* **applic** / **all**: ACT = `-1` file or the object's ACT reference; CCT = `-2` or
  the ACT's `condCrossRefTableRef`; PCT = `-P` or the ACT's
  `productCrossRefTableRef` (each located per §3.1; missing → that part is skipped).
  Properties are created for each `assert` below `content` or `inlineapplics` only.
  When a property is created, its description is added once: for `prodattr`, the
  ACT's `productAttribute` (3.0 `prodattr`) with that `id`; for `condition`, the CCT's
  `cond` (3.0 `condition`) with that `id` provides the description and its
  `condTypeRefId` (`condtyperef`) names the `condType` (`conditiontype`) that provides
  values. Then: `pattern` attribute from `@valuePattern` (`@pattern`) of the value
  provider; child elements `name`, `descr` (3.0 `description`), `displayName`
  (`displayname`) copied as text from the description element when present (in that
  order); then for each `enumeration` (`enum`) of the value provider, each
  `|`-separated piece of `applicPropertyValues` (`actvalues`) not yet present among
  the property's children's texts becomes `<value label="L">piece</value>` (label
  from `enumerationLabel`, attribute omitted if none). In **applic** mode a value is
  kept only if the object's whole-object applicability (if any) is possibly true when
  that single value is the only definition.
* Products (any mode with a PCT): for each `product` of the PCT a `<product>` with
  `ident` = the product's `id` (omitted if none). In **applic** mode it contains
  copies of its assigns as `<assign applicPropertyIdent=… applicPropertyType=…
  applicPropertyValue=…/>` and is kept only if the whole-object applicability is
  definitely true for that product's assigns; in **all** mode it is empty.
* Finally each `object`'s `property` children are sorted by `ident` then `type`
  (text sort), followed by its `product` children (in original order).

Examples 41–43 show all three modes on the same CSDB.

## 5. Outputs

* XML output uses the shared serialiser (`XmlUtils.ToXmlString`/`SaveDoc`,
  `specs/core/foundation.md`): XML declaration
  `<?xml version="1.0" encoding="utf-8"?>`, no indentation added, existing white
  space preserved, empty elements written `<x />`, DOCTYPE kept (an empty internal
  subset is written as `<!DOCTYPE name []>`), attributes in original order. Elements
  created by the tool have no surrounding white space (so they appear glued to
  neighbours, e.g. `</sourceDmIdent><security …/>`). Removed elements leave their
  surrounding white space (blank lines).
* Multiple objects to stdout are written one after the other, each followed by `\n`.
* Messages (all to stderr, suppressed by `-q`):

| message | when |
|---|---|
| `instance: ERROR: <opt> requires an argument` | missing option value |
| `instance: ERROR: Unknown or unsupported option: <arg>` | unknown option |
| `s1kd-instance: ERROR: Malformed applicability definition: "<arg>". Definitions must be in the form of "<ident>:<type>=<value>".` | bad `-s` |
| `instance: ERROR: Could not read PCT <file>` | bad `-P` |
| `instance: ERROR: Could not read XSLT <file>` | bad `-x` |
| `instance: ERROR: Could not read list file: <file>` | `-L` |
| `instance: ERROR: Bad issue date: <date>` | `-I` |
| `instance: ERROR: Could not read source object: <file>` | missing input |
| `instance: ERROR: <file> does not contain valid XML.` | bad input |
| `instance: ERROR: Could not find source object for instance <file>` | `-@` |
| `instance: INFO: Updating instance <file> from source <src>...` | `-@ -v` |
| `instance: INFO: Ignoring non-applicable object: <file>` | `-w -v` |
| `instance: WARNING: No product matching '<p>' in PCT '<pct>'.` | `-P -p` |
| `s1kd-instance: WARNING: No product matching '<p>' in PCT '<path>'.` | per-object `-p` |
| `instance: WARNING: Could not find CIR <file>.` | `-R` |
| `instance: ERROR: <file> is not a valid CIR data module.` | `-R` |
| `instance: WARNING: No built-in XSLT for CIR type: <type>` | `-D` unknown |
| `s1kd-instance: ERROR: Bad data module code: <code>.` | `-c` |
| `s1kd-instance: ERROR: Bad publication module code: <code>.` | `-c` |
| `s1kd-instance: ERROR: Invalid format for issue/in-work number.` | `-n` |
| `instance: WARNING: Could not resolve container <path>` | `-Q` |
| `instance: WARNING: <target> already exists. Use -f to overwrite.` | output |
| `instance: ERROR: Could not create directory <dir>` | `-O` |
| `instance: ERROR: Cannot automatically name unsupported object types.` | `-O` |
| `instance: ERROR: Could not write <target>` | output |

## 6. Exit codes

| code | name | when |
|---|---|---|
| 0 | success | |
| 1 | missing args | option without value (immediate); bad `-n` format (final status) |
| 2 | missing file | missing input (final status); unreadable `-P`, default `-x`, `-L` list file, `-@` input (immediate); unreadable per-CIR `-x`, write failure (final status) |
| 3 | missing source | `-@` source not found (final status) |
| 4 | bad applic | malformed `-s` |
| 6 | bad XML | input/CIR not well-formed (final status); unsupported auto-name type |
| 7 | bad arg | unknown option; `-D` unknown type; `-O` directory creation failure |
| 8 | bad date | malformed `-I` |

"Final status" means processing continues with the next object and the last such
error determines the exit code. Exit code 5 (the C's "bad code") is never used.

## 7. Built-in stylesheets

All built-ins are XSLT 1.0 identity transforms (every node not mentioned is copied
unchanged, attributes included) plus the specific rules below. In every CIR rule,
"look up" means: among **all** matching elements in the whole `mux` document — the
object first, then the CIR — take the **first in document order**. (So an entry
present in the object itself wins over the CIR's.) "Process X" means: copy X applying
these same rules recursively. `-D <type>` prints the built-in stylesheet for one of
the sixteen type names below and exits 0; it is forbidden to the clean room, and the
following prose is its specification.

### 7.1 CIR resolution rules (by CIR type)

**accessPointRepository** — each `accessPointRef`: look up the `accessPointSpec`
having an `accessPointIdent` whose `accessPointNumber` equals the ref's
`accessPointNumber`; take that spec's first `accessPointAlts/accessPoint`. Output an
`accessPointRef` with all the ref's attributes, then: if that accessPoint exists, its
`name` and `shortName` (processed, in that order); otherwise the ref's own `name` and
`shortName` children (document order); then the ref's own `refs`. Any other child of
the ref is dropped.

**applicRepository** — each `referencedApplicGroupRef` is renamed
`referencedApplicGroup` (attributes and content kept). Each `applicRef`: look up the
`applicSpec` having an `applicSpecIdent` whose `applicIdentValue` equals the ref's
`applicIdentValue`; take its `applicMapRefId`; find every `applic` below the nearest
`content` ancestor of that spec whose `id` equals it. Output `<applic>` with only the
ref's `id` attribute, containing the children (all node types) of the found
`applic`(s), processed. (If not found: an `applic` with just the `id`, empty.)

**cautionRepository** — each `warningsAndCautionsRef` → `warningsAndCautions`
(attributes and content kept). Each `cautionRef`: look up the `cautionSpec` having a
`cautionIdent` with the same `cautionIdentNumber`. Found: `<caution>` with the ref's
`id` only, containing the spec's `warningAndCautionPara` children (processed).
Not found: the `cautionRef` copied unchanged.

**circuitBreakerRepository** — each `circuitBreakerRef`: look up the
`circuitBreakerSpec` having a `circuitBreakerIdent` with the same
`circuitBreakerNumber`. Output `circuitBreakerRef` with the ref's attributes, then
the spec's `name`, `shortName`, `refs` (in that order) if found; otherwise the ref's
own `name`, `shortName`, `refs` children in document order.

**controlIndicatorRepository** — each `controlIndicatorRef`: look up the
`controlIndicatorSpec` whose own `controlIndicatorNumber` attribute equals the ref's.
Output `controlIndicatorRef` with the ref's attributes, then: found → the spec's
`controlIndicatorName` renamed to `name` (its attributes and content kept), then the
spec's `shortName`; not found → the ref's `name`/`shortName` children. Then the ref's
own `refs`.

**einlist** (issue 3.0 EIN lists) — each `ein`: look up an `einid` whose `einnbr`
equals the ref's `einnbr`, and whose `eintype` equals the ref's (only tested if the
ref has `eintype`), and whose `mfc` equals the ref's (only if the ref has `mfc`).
Its parent must be an `eininfo`. Output `<ein>`; if the `eininfo` exists: the ref's
`id`, then the einid's `einnbr`, `eintype`, `mfc` attributes (where present); then
the `nomen` of the eininfo's first `einalt` if that has one, otherwise the eininfo's
own `nomen`; then the eininfo's `refs`. Otherwise the ref's attributes and content
unchanged.

**enterpriseRepository** — each `responsiblePartnerCompany` and `originator`: look up
the `enterpriseSpec` having an `enterpriseIdent` whose `manufacturerCodeValue`
equals the element's `enterpriseCode`. Found: same element, its attributes, and the
spec's `enterpriseName` (processed) as the only child (the element's own children are
dropped). Not found (including an element with no `enterpriseCode`): copied unchanged.

**functionalItemRepository** — each `functionalItemRef`: look up a
`functionalItemIdent` whose `functionalItemNumber` equals the ref's and, for each of
`functionalItemType`, `installationIdent`, `contextIdent`, `manufacturerCodeValue`,
`itemOriginator` that the **ref** has, whose same attribute is equal. Its parent must
be a `functionalItemSpec`; let *item* be the spec's first
`functionalItemAlts/functionalItem`. Output `functionalItemRef`; if the spec exists:
the ref's `id`, then the ident's `functionalItemNumber`, `functionalItemType`,
`installationIdent`, `contextIdent`, `manufacturerCodeValue`, `itemOriginator`
attributes (where present, in that order); then *item*'s `name` if it has one, else
the spec's `name`; then *item*'s `shortName` if it has one, else the spec's
`shortName`; then the spec's `refs`. Otherwise the ref's attributes and content
unchanged.

**hazardRepository** — each `hazardRef`: look up the `hazardSpec` having a
`hazardIdent` with the same `hazardIdentNumber`. Found: `<hazard>` with the ref's
`id` only, containing the spec's `symbol`, `hazardousClass`, `safetyInformation`
children (in that order, processed). Not found: copied unchanged.

**illustratedPartsCatalog** — each `supportEquipDescr`, `supplyDescr` or
`spareDescr` that has a `catalogSeqNumberRef` child: let R be that child (if several,
each attribute is taken from the first that has it). Let *dmCode* be the first
`dmCode` of the CIR document (its identification). Look up a `catalogSeqNumber` such
that: for each of `modelIdentCode`, `systemDiffCode`, `systemCode`, `subSystemCode`,
`subSubSystemCode`, `assyCode` — R lacks it, or it equals the CSN's attribute, or it
equals *dmCode*'s attribute of the same name; `figureNumber` equals the CSN's
`figureNumber` (required); R's `figureNumberVariant` is absent, or equals the CSN's
`figureNumberVariant`, or equals *dmCode*'s `disassyCodeVariant`; `item` equals the
CSN's `item` (required); R's `itemVariant` is absent or equals the CSN's
`itemVariant`. (R's `itemSeqNumberValue` and `itemLocationCode` are ignored.) Found:
the same element with its attributes, then the CSN's
`itemSeqNumber/partSegment/itemIdentData/descrForPart` elements renamed `name`
(content kept, **attributes dropped**), then the CSN's
`itemSeqNumber/partSegment/itemIdentData/shortName`, then the element's own
`catalogSeqNumberRef`, `natoStockNumber`, `identNumber`, `partRef`,
`functionalItemRef`, `materialSetRef` children in document order, then its
`reqQuantity`. Other children (e.g. `remarks`, old `name`) are dropped. Not found:
copied unchanged.

**partRepository** — two rules, both looking up the `partSpec` having a `partIdent`
whose `partNumberValue` **and** `manufacturerCodeValue` equal those of the element's
`partRef` child:
* `spareDescr` with a `partRef`: found → `spareDescr` with its attributes; the spec's
  `itemIdentData/descrForPart` renamed `name` (attributes dropped); the spec's
  `itemIdentData/shortName`; the element's own `catalogSeqNumberRef`, `identNumber`,
  `partRef`, `functionalItemRef`, `materialSetRef` (document order); the spec's
  `itemIdentData/natoStockNumber`; the element's `reqQuantity`; its `remarks`,
  `footnoteRemarks` (document order); its `embeddedSpareDescr`. Not found → attributes
  and content unchanged.
* `itemSeqNumber` with a `partRef` (IPD): found → `itemSeqNumber` with its
  attributes; its own `quantityPerNextHigherAssy`, `totalQuantity`,
  `removalOrInstallationQuantity`, `partRef` (document order); a new `partSegment`
  containing verbatim copies (not processed) of the spec's `itemIdentData`,
  `procurementData`, `techData`, `partRefGroup` (in that order, where present); then
  its own `partLocationSegment`, `applicabilitySegment`,
  `categoryOneContainerLocation`, `locationRcmdSegment`, `functionalItemRef`,
  `ilsNumber`, `changeAuthorityData`, `genericPartDataGroup` (document order). Any
  existing `partSegment` is dropped. Not found → unchanged.

**supplyRepository** — each `supplyDescr` with a `supplyRef`: look up the
`supplySpec` having a `supplyIdent` whose `supplyNumber` and `supplyNumberType` equal
the ref's. Found → `supplyDescr` with its attributes; the spec's `name`, `shortName`;
the element's own `catalogSeqNumberRef`, `identNumber`, `supplyRef`, `supplyRqmtRef`,
`materialSetRef` (document order); the spec's `natoStockNumber`; the element's
`reqQuantity`; `remarks`, `footnoteRemarks`; `embeddedSupplyDescr`. Not found →
unchanged.

**terminologyRepository** — each `terminologyRef`: look up the `terminologySpec`
having a `terminologyIdent` with the same `terminologyIdentNumber`. Found →
`<acronym>` (no attributes) containing: each of the spec's `terminologyTerm` as
`<acronymTerm>` with its content (attributes dropped); each `terminologyDefinition`
as `<acronymDefinition>` (no attributes) containing the *content* of its first
`terminologyPara` (the para element itself is not output). Not found → unchanged.

**toolRepository** — each `supportEquipDescr` with a `toolRef`: look up the
`toolSpec` having a `toolIdent` whose `toolNumber` equals the ref's and whose
`manufacturerCodeValue` equals the ref's (only tested if the ref has one). Found →
`supportEquipDescr` with its attributes; the spec's `itemIdentData/descrForPart` as
`name` (attributes dropped); `itemIdentData/shortName`; the element's own
`catalogSeqNumberRef`, `identNumber`, `toolRef`, `materialSetRef`; the spec's
`itemIdentData/natoStockNumber`; the element's `reqQuantity`; `remarks`,
`footnoteRemarks`; `embeddedSupportEquipDescr`. Not found → unchanged.

**warningRepository** — as cautionRepository with `warningRef`/`warningSpec`/
`warningIdent`/`warningIdentNumber`/`<warning>` (and the same
`warningsAndCautionsRef` → `warningsAndCautions` rename).

**zoneRepository** — each `zoneRef`: look up the `zoneSpec` having a `zoneIdent` with
the same `zoneNumber`; take its first `zoneAlts/zone`. Output `zoneRef` with the
ref's attributes, then: zone found → the zone's `itemDescr` renamed `name` (content
only, attributes dropped) and the zone's `shortName`; else the ref's own `name`,
`shortName`; then the ref's `refs`.

General notes for all CIR rules:
* Element order in the output is exactly as listed; elements are created without
  indentation, while copied subtrees keep their internal white space (see example 28
  for the exact serialisation: e.g. `<spareDescr><name>…</name><shortName>…</shortName><partRef …/><natoStockNumber …/><reqQuantity>1</reqQuantity></spareDescr>`).
  White-space text children of the original element are **not** carried over by the
  rebuilt elements (only the selected children are).
* The rules are applied to the whole `mux` document, including the CIR copy, but only
  the object half is kept.
* Comparisons are string equality of attribute values; a missing attribute never
  equals anything.
* An unresolved reference is always left as it was.

### 7.2 Other built-in stylesheets

1. **flatten alts** — §4.11.
2. **acronyms pre/post** — §4.12.
3. **add required (`-Z`)**: an empty `reqCondGroup` (no child elements) becomes
   `<reqCondGroup><noConds/></reqCondGroup>` (the group's attributes are dropped); an
   empty `supportEquipDescrGroup` is replaced by `<noSupportEquips/>`, an empty
   `supplyDescrGroup` by `<noSupplies/>`, an empty `spareDescrGroup` by `<noSpares/>`,
   an empty `safetyRqmts` by `<noSafety/>`. "Empty" ignores text/white space.
4. **remove empty PM entries** (always for `pm`): every `pmEntry` that contains no
   `dmRef`, `pmRef`, `externalPubRef` or `xi:include`
   (`http://www.w3.org/2001/XInclude`) at any depth is removed (with its subtree);
   issue 3.0 `pmentry` with no `refdm`, `refpm`, `refextp` or `xi:include` likewise.
   Nested entries are judged individually (an outer entry with content in an inner one
   is kept).
5. **sort properties** — §4.15 last paragraph.

## 8. Known deviations and bugs of the original (oracle)

1. `-9` alone does not simplify (the C makes `-9` imply `-A`); prune only acts with
   `-a`/`-A` (examples 07, 08).
2. `-@` does not restore the instance's own metadata (§4.14, example 45).
3. `-Q` does not add applicability to an object that is itself a container (§4.10).
4. `-~` (CCT dependencies) is not implemented; `-2` affects only `-H`.
5. `-C` with the default `-X /` crashes (exit 134) on documents with an XML
   declaration (§4.6.12).
6. `-4` empties `internalRefTargetType` on refs not targeting alts (§4.11).
7. `-M` loses dangling `acronymTerm`s and merges id-less acronyms (§4.12).
8. `-R *`, ACT/PCT/source lookup do not sort directory listings (§3.1); CIR order
   for `-R *` is directory order (non-deterministic across file systems — examples
   use explicit `-R`).
9. `-G`: the C tokenises with `strtok` (empty fields collapse); the oracle treats an
   empty field as "unchanged", which is what the upstream manual documents.
10. Message prefixes are inconsistent (`instance:` vs `s1kd-instance:`), reproduce
    them as listed.
11. Bundled short options and `--opt=value` are not supported (unlike the C/getopt).
12. The C prints `Customizing <src> ...` messages with `-v`; the oracle prints only the
    two INFO messages in §5.
13. `-U`/`-K` use substring containment, inherited from the C.
14. Filtering never touches `refapplic` cleanup (issue 3.0) beyond stripping.

## 9. Test scenarios

Transcripts are under `specs/examples/instance/` (run each `cmd` in its directory
with `s1kd` = the implementation; compare stdout, stderr, exit code and
`expected-files/`). The fixture `DMC-EX-A-00-00-00-00A-040A-D_001-00_EN-CA.XML`
(examples 03–27, 52) has annotations A, B, A-or-B, A-and-hot, B-or-hot, a duplicate
of A, an unused C, and paras with `securityClassification="02"` and
`skillLevelCode="sk03"`.

| # | scenario | expected |
|---|---|---|
| 01, 02 | `-h`, `--version` | exact text |
| 03 | `-s version:prodattr=A` | B para removed (blank line left); group untouched |
| 04 | `-a` | group keeps only A-and-hot and B-or-hot; refs to removed annotations lose `applicRefId` |
| 05 | `-A` | additionally the version asserts are removed from the two remaining annotations, evaluate collapsed |
| 06 | `-A -J` | as 05 with their display texts removed |
| 07 | `-9 -A` | false parts removed, true kept; A-or-B becomes A |
| 08 | `-9` | same as 03 (deviation) |
| 09 | `-T` | `<?notApplicable?>` in the B para |
| 10, 12 | `-#` with/without `-s` | dup-A para now refers to `app-A` |
| 11 | `-6` | `app-B` and `app-unused` removed from the group |
| 13 | condition `cold` + `-A` | A-and-hot para removed; B-or-hot simplified to the B assert |
| 14 | `-U 01 -K sk01sk02` | the 02 and sk03 paras removed |
| 15, 16 | `-w`/`-0` with version C | no output / file name printed |
| 17 | all metadata setters | see expected output (extension inserted before dmCode, source ident, remarks last) |
| 18–20 | `-W`, `-y`, `-Y` | whole-object applic rebuilt |
| 21 | `-! -t` | infoName removed |
| 22–25 | `-O`, existing file warning, `-N`, `-7`, `-o` | names and warnings |
| 26, 27 | error messages and exit codes | |
| 28–34 | CIR resolution (all built-in types used by the upstream example, `-3`, `*`, applicability inside the CIR, custom XSLT attached / default, errors) | |
| 35–37 | containers | 040A's ref to the 00A container replaced by the 00B ref; warning when nothing/several apply |
| 38–40 | PCT products | |
| 41–43 | `-H` modes | |
| 44 | `-L` | |
| 45, 46 | `-@` | |
| 47 | PM filtering, empty entry removal, PME auto-name | |
| 48–50 | `-M -Z -j -4`, `-F`, acronym quirks | |
| 51 | `-C`/`-X` without XML declaration | |
| 52 | `-G` variants | |
| 53 | stdin input | |

Additional scenarios (not captured):

54. `s1kd instance -C x FILE` where FILE starts with `<?xml …?>` → crash, exit 134
    (decide whether to reproduce; reproducing the message is not required).
55. `-c` on a DML/comment: no change, no message.
56. `-s v:prodattr=1 -s v:prodattr=2 -W` → `<applic><evaluate andOr="or">` with both
    values (napplics = 1, so no outer AND).
57. `-P bad.xml -p x` → `instance: ERROR: Could not read PCT bad.xml`, exit 2.
58. `-n 4-2` → `issueNumber="4" inWork="2"` (not padded).
59. Two inputs to stdout → two documents, each followed by a newline.
60. Library parity (`specs/core/instance.md` §5).
