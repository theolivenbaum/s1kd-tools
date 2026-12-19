# Q-700: appcheck, ref, neutralize, addicn — places where the oracle differs from the spec
Status: open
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
