# Q-502: refs, acronyms, uom, icncatalog — oracle behaviour the specs did not state
Status: answered
Tool/area: refs, acronyms, uom, icncatalog (specs/tools/{refs,acronyms,uom,icncatalog}.md)

## Question

The wave-3 reference-tools implementer saw these behaviours in the oracle and
implemented them to match. They were noted as "worth a spec note":

1. refs `-X` tags only element references, CSN items (the owner) and hotspots. An ICN
   attribute reference is counted as unmatched but not tagged.
2. refs: matched hotspots are printed even with `-U`.
3. refs where-used: `?` is a wildcard only in the *target* code. A reference's own
   `_???-??` does not match a real issue.
4. refs `-w -` takes `-` as a literal code and does not read stdin.
5. acronyms list mode: the normalised acronym carries its in-scope namespace
   declarations. A 4.x term/definition keeps its attributes (e.g. `id`); a 3.0
   `acroterm`/`acrodef` keeps none. `-d`/`-t` use the text values.
6. acronyms markup targets only true text nodes (not CDATA, not text inside entity
   references).
7. uom `-,` with requests keeps the newline after the root (`…</uom>\n` + the stdout
   newline).
8. icncatalog's empty catalog template ends with a newline (`<icnCatalog />\n`).

Please confirm and fold into the specs.

## Answer

Each item was checked against the original and re-run on `s1kd-oracle`. Seven are
confirmed and are now in the specs. Item 6 is **not** right as stated; the spec now
gives the actual rule.

| # | verdict | spec section changed |
|---|---|---|
| 1 | Confirmed. The spec already implied it ("for attribute-based references, nothing is tagged…"). It now lists what can be tagged and says plainly that an unmatched ICN attribute counts (exit 1) but is not tagged. Oracle check: `s1kd-oracle refs -X -G -H DM.XML`. | `tools/refs.md` §4.10 "Tag (`-X`)" |
| 2 | Confirmed. Hotspots are never updated, so a matched hotspot is printed on stdout even with `-U`/`-I`, before the document. | `tools/refs.md` §4.9 "Matched" bullet |
| 3 | Confirmed, with one addition. The comparison covers the length of the **shorter** code, not "the length of the reference's code". So a short target such as `DMC-EX` agrees with every reference that starts with it. `?` is a wildcard only in the target; in the reference's code it is an ordinary character. There is a worked example (language-only reference not listed for a target with a real issue). | `tools/refs.md` §4.6 step 4 |
| 4 | Confirmed. In where-used mode `-` is the literal code `-`, and so is `refs -w` with no target. Nothing matches it; exit 0. Targets on stdin need `-l`. | `tools/refs.md` §4.6 step 2 |
| 5 | Confirmed. Also stated: the `acronym`'s own other attributes (e.g. `id`) are dropped, and the declarations go after the type attribute. In `-d`/`-t` both term and definition are flattened to text. | `tools/acronyms.md` §4.1 step 1 and step 4 (`-d`/`-t`) |
| 6 | **Not as stated.** CDATA is *not* skipped, and entity-reference text is not simply skipped. The selection follows the XPath data model: a run of adjacent text, CDATA and entity-reference text in one element is one text node. Only the run's **first physical node** is scanned and split; the rest of the run is untouched. If that first node is inside an entity reference and contains a match, the oracle crashes (exit 134). The output also writes every CDATA section as plain text and expands every entity reference, whether or not anything was marked up. | `tools/acronyms.md` §4.2 step 2 (new "What 'a text node' is here" bullet), §4.2 step 5, §7 |
| 7 | Confirmed, and it applies to every dump. The full `-,`, the narrowed `-,` and `-.` all write a newline after the declaration and keep the built-in document's newline after the root, so they end `\n\n`. | `tools/uom.md` §5 "Dumps" |
| 8 | Confirmed. The template is `<?xml version="1.0"?>`, newline, `<icnCatalog/>`, newline, and content after the catalog's root is kept. So `-C` output ends `<icnCatalog />\n\n`. A catalog file with nothing after its root ends with a single `\n`. | `tools/icncatalog.md` §3.1, §5, §7 |
