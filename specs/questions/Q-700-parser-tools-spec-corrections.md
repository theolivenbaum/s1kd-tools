# Q-700: appcheck, ref, neutralize, addicn — places where the oracle differs from the spec
Status: answered
Tool/area: appcheck, ref, neutralize, addicn (specs/tools/{appcheck,ref,neutralize}.md, specs/cli.md §7.2)

## Question

The reimplementation follows the oracle in each case below. Please confirm and fold the
behaviour into the specs.

### appcheck (specs/tools/appcheck.md)

1. **§4.7 `valuePattern` is an attribute**, not a child element: a `condType` (or
   `productAttribute`) with `valuePattern="[0-9]+"` accepts `20`; a child element
   `<valuePattern>[0-9]+</valuePattern>` is ignored (no pattern, so every value is checked
   against the enumerations and `20` is "not a defined value").
2. **§4.6 verbosity is not clamped.** `-q -q` gives a level below quiet: `validate` then runs
   with neither `-q` nor `-v` and prints its own errors (`s1kd-oracle appcheck -q -q -a DM.XML`
   shows `validate: ERROR: … No matching ID for …` lines that `-q` alone suppresses).
3. **§4.6 an empty `-e` command** (`-e ''`, `-e '  '`) validates nothing: status 0, no
   "Custom validator" message.
4. **§4 `-~` looks up the ACT as well as the CCT** (the report gets `<act>` before `<cct>`
   even when `-C` names the CCT), like `-s`.

### ref (specs/tools/ref.md)

5. **§4.6 table, 4.2/4.1/4.0**: `issueDate` is *kept* in `pmRefAddressItems`
   (`s1kd-oracle ref -$ 4.1 -t -d PMC-….XML`); an `infoNameVariant` with no `infoName` is
   dropped, not merged.
6. **§4.6, ≤ 3.0**: `refdm` keeps a (valueless) `language` only for 3.0 and 2.3; 2.2, 2.1 and
   2.0 drop it (not only 2.0). `-d` is dropped for `refdm` (no `issdate`), kept for `pmRef`
   (`pmRefAddressItems/issdate`). `pmRef` drops `issueInfo`/`language`. The 3.0
   `srcdmaddres` loses `xlink:href`; `refdm`, `pmRef`, `commentRef`, `dmlRef`,
   `sourcePmIdent`, `repositorySourceDmIdent` and 2.x `sourceDmIdent` keep it; a CSN reference
   loses it at 4.0 and below. A missing figure/item variant becomes a space in
   `catalogSeqNumberValue`/`refcsn` (`00000001 004 `). The attributes of the empty
   `issno`/`language` follow the order of the source `issueInfo`/`language` attributes
   (`<issno inwork="" issno=""/>` for a DML whose `issueInfo` has `inWork` first).
   A `DME-` reference at ≤ 3.0 crashes like SMC (exit 134).
7. **§4.7 `-T`**: references built from text are never converted by `-$`; with `-u` their
   `xlink:href` is empty; and each pattern is a pass of its own over a freshly selected node
   set, so with `-x '//text()'` the `.externalpubs` code `ABC` is found again inside the
   `externalPubCode` text `ABC-12345` created by the earlier code (nested `externalPubRef`).
8. **§4.3 issue/language from a code**: the issue is read only when the suffix starts with
   `_` + digit (else the warning); it is then `_` + 1–3 characters other than `-`/`_`, `-`,
   exactly 2 such characters — anything else gives no `issueInfo` and *no* warning
   (`…_001-0_EN-CA`, `…_1-2`). The language after the second `_` is likewise 1–3 characters,
   `-`, 2 characters (`E-CAN` → `e`/`CA`; `EN-C` → nothing, no warning).
9. **§4.3 files**: with `-i`/`-l` and a readable file that has no `issueInfo`/`language`,
   the output has `<issueInfo issueNumber="" inWork="00"/>` / `<language languageIsoCode=""
   countryIsoCode=""/>`. A file with a non-standard name is read for its ident even when no
   option is given (`s1kd-oracle ref odd-name.xml` gives a `dmRef`).

### neutralize (specs/tools/neutralize.md)

10. **§4.3 the root's own no-namespace attributes also become `dm:`/`pm:` attributes with
    empty values** (`<dmodule id="root">` → `<dm:dmodule dm:id="">`). The root declares
    `xmlns:dm`/`pm`, `rdf`, `dc`, `xlink` only; `xmlns:xsi` appears (last) only when an
    `xsi:` attribute needs it, otherwise on `rdf:Description`.
11. **§4.2 identifier**: the `_` before the issue is written even when there is no issue
    element (`P-Q_EX-…-D-H10A_`).
12. **§4.1**: `internalRef` gets no `xlink:title` when `targetTitle` exists but is empty, even
    if the element has text. A `dmRefIdent` (or `pmRefIdent`) without `dmCode` (`pmCode`)
    gives `href="URN:S1000D:DMC-"` (`PMC-`).

### addicn / cli.md

13. **cli.md §7.2 lists addicn among the flag-cluster parsers**, but addicn's own spec (and
    the oracle) let `-s`/`-o` take the rest of a cluster (`-fsDM.XML`) — getopt-like
    clusters with whole-argument "Unknown option" reports.

## Answer

Each item was checked against the original and re-run on `s1kd-oracle`. Twelve are
confirmed and folded into the specs. Item 6 is confirmed except for its last sentence
(the DME crash), which does not reproduce.

| # | verdict | spec section changed |
|---|---|---|
| 1 | Confirmed: `valuePattern` (3.0 `pattern`) is read as an attribute of the definition only. A child element is ignored. | `tools/appcheck.md` §4.7 |
| 2 | Confirmed: verbosity is not clamped. `validate`/`brexcheck` get `-q` only at exactly 0 or 1 and `-v` only at exactly 3. At any other level they get no flag, so `-q -q` is louder than `-q`. | `tools/appcheck.md` §2.2 (levels note), §4.6 |
| 3 | Confirmed: an empty or white-space-only `-e` runs nothing and gives status 0. It still replaces the default validators. | `tools/appcheck.md` §4.6 |
| 4 | Confirmed: `-~` does the same ACT-then-CCT lookup as `-s`, and each table found adds its `act`/`cct` to the report. In mode all they still appear only once. | `tools/appcheck.md` §4 (intro) |
| 5 | Confirmed: `issueDate` is kept at 4.2/4.1/4.0, both DM and PM. An `infoNameVariant` without `infoName` is dropped. The old table was wrong. | `tools/ref.md` §4.6 table |
| 6 | Confirmed, except one point. Correct: `refdm` keeps `language` only at 3.0/2.3; `-d` is dropped for `refdm` and kept as `issdate` for `pmRef`; `pmRef` drops issue/language; the `xlink:href` keep/lose list; the CSN space for a missing variant; the attribute order of copied elements (DML issue and comment language from a file). **Not reproduced:** a `DME-` reference at ≤ 3.0 does not crash (`s1kd-oracle ref -$ 3.0 -i -l DME-12345-ABC-EX-A-00-00-01-00A-040A-D_003-00_EN-CA` exits 0). Its `identExtension` is dropped and the rest is converted like `DMC-`. Only SCORM references crash. | `tools/ref.md` §4.6 (table rows 4.0 and ≤ 3.0, new "Details of the ≤ 3.0 conversion" list) |
| 7 | Confirmed: `-T` references are never converted by `-$`; with `-u` their `xlink:href=""`; each pattern is a separate pass over a freshly selected node set (nested `externalPubRef` with `-x '//text()'`). | `tools/ref.md` §4.7 (two new paragraphs after the matching rules) |
| 8 | Confirmed, with two refinements. The issue number part is 1–3 characters other than `-`, so it *may* contain `_`; `inWork` is 2 characters other than `_`. Neither match is anchored at the end, so trailing text is ignored (`_001-00X` gives `001`/`00`). The language is matched the same way, with no digit test. A failed match gives no element and no warning. Only "no digit after `_`" (issue) or "no second `_`" (language) warns. There is now a table of oracle cases, including `_0_1-00_EN-CA` → issue `0_1`, language `1`/`00`. | `tools/ref.md` §4.3 "Common rules" |
| 9 | Confirmed: with a readable file, `-i`/`-l` always produce `issueInfo issueNumber="" inWork="00"` / `language languageIsoCode="" countryIsoCode=""` when the file lacks them. A file with a non-standard name is read for its ident even with no options. Also noted: with no `_` in a file name, the extension stays on the last code field (`itemLocationCode="D.XML"`). | `tools/ref.md` §4.1 step 2, §4.3 DM `-i`/`-l` bullets |
| 10 | Confirmed: the root's un-namespaced attributes become `dm:`/`pm:` attributes with empty values. The root declares `dm`/`pm`, `rdf`, `dc`, `xlink`, and `xsi` (last) only for an `xsi:` attribute on the root; otherwise `xmlns:xsi` stays on `rdf:Description`. Also found: under `-n` an empty `dc:rights` is written `<dc:rights />`. | `tools/neutralize.md` §4.3 (first bullet), §4.2 (rights note), §7 |
| 11 | Confirmed: the `_` before the issue is always written in `dc:identifier`. | `tools/neutralize.md` §4.2 table, identifier row |
| 12 | Confirmed: an empty `targetTitle` gives no `xlink:title`, even when the element has text. A `dmRefIdent`/`pmRefIdent` without `dmCode`/`pmCode` gives `URN:S1000D:DMC-`/`PMC-`. | `tools/neutralize.md` §4.1 table (`internalRef`) and *DMURN*/*PMURN* definitions |
| 13 | Confirmed: `addicn` is not a flag-cluster parser. Its clusters are getopt-like (`-fsDM.XML`), but an unknown letter reports the whole argument (`Unknown option: -fZ`, exit 2). It is now listed as a variant of the getopt-style class; the flag-cluster class is `ref` and `neutralize` only. | `cli.md` §7.2 |
