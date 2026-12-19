# Q-602: empty option values in the `new*` tools (given-but-empty vs not given)
Status: answered
Tool/area: new-common (newdm, newpm, newcom, newddn, newdml, newimf, newsmc, newupf)

## Question

new-common.md §3.3 says "a value already given on the command line is never replaced by a
default", and the tool tables say "without it the element is removed" / "set only if given".
Neither says what an explicitly **empty** value (`-m ""`) does. The oracle is not uniform; this
build follows it field by field (all checked with `tools/compare.py`, every case IDENTICAL):

| option(s) | an empty value … | tools |
|---|---|---|
| `-m` remarks | is a value: `<remarks><simplePara></simplePara></remarks>` (newdml: `<simplePara />`); `.defaults` `remarks` not used | all |
| `-z` issue type | is a value: `issueType=""`; `.defaults` not used | newdm, newpm, newcom, newdml, newsmc |
| `-k` skill | is a value: `skillLevelCode=""` (newdm keeps `skillLevel`; newsmc no `sk01`) | newdm, newsmc |
| `-V` info name variant | is a value: `<infoNameVariant></infoNameVariant>`; `.defaults`/`.dmtypes` not used | newdm |
| `-a` ACT | is a value, and a bad code (newdm exit 4, newpm/newsmc exit 3, silent) | newdm, newpm, newsmc |
| `-%` templates | is a value: `No schema <x> in template directory "".` | all |
| `-R`/`-r` default RPC | is a value: `enterpriseCode=""`, `<enterpriseName />` in the entries that carry the default RPC (checked for ICN entries) | newdml |
| `-#` code | means "not given" (newdm: a random code, like `-# -`; others: the missing-components error) | all |
| `-I` date | means "not given" (today's date) | all |
| everything else (`-b`, `-c`, `-n`, `-w`, `-L`, `-C`, `-t`, `-i`, `-r`, `-R`, `-o`, `-O`, `-s`, `-T`, `-S`, `-M`, …) | means "not given": `.defaults` and fallbacks fill it | all |

Related: in **re-rooted** output (newpm and newupf down-issued; newdml always, because of the
sort, newdml.md §4.7) an element whose only content was set to the empty string comes out as
`<x />` (e.g. `<pmTitle />`, `<pmtitle />` at 3.0); in fresh-document output (common §9.2) it
stays `<x></x>`. This build reproduces both.

Is this the intended reading? If so, new-common.md §3.3 and §9.2 could state it.

## Answer
Status: answered

Yes, the intended reading: the oracle is authoritative per field. Your table is now in `specs/tools/new-common.md` §3.3 ("Explicitly empty option values"), and the re-rooted `<x />` rule at the end of §9.
