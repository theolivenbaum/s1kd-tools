# s1kd-acronyms — list, mark up and remove acronyms

Version string: `s1kd-acronyms (s1kd-tools) 2.0.0`

## 1. Purpose

`acronyms` works with S1000D `acronym` markup in three modes:

1. **List** (default): collect the unique acronyms used in data modules and print
   them as text or XML (plain, `definitionList` or `table`).
2. **Mark up** (`-m`, `-M`): find terms from an acronym list (`.acronyms`, or an
   S1000D terminology repository) in the text of data modules and insert
   `acronym` / `acronymTerm` markup, optionally asking the user interactively which
   definition to use (`-i`, `-I`) or deferring the choice (`-!`).
3. **Remove** markup: `-D` (keep the term) or `-P` (preformat as
   "definition (term)").

## 2. Synopsis and options

```
s1kd acronyms [-dlpqtvx^] [-n <#>] [-o <file>] [-T <types>] [<dmodule>...]
s1kd acronyms [-flqv] [-i|-I|-!] [-m|-M <list>] [-o <file>] [-X <xpath>] [<dmodule>...]
s1kd acronyms [-D|-P] [-flqv] [-o <file>] [<dmodule>...]
```

Parsing: exact match per argument. **Unknown options are silently ignored** (any
`-…` argument not listed, including bundles such as `-px` and libxml2 parser
options). Missing value: `s1kd-acronyms: ERROR: -T requires an argument` (always
the short letter: `-n`, `-T`, `-o`, `-M`, `-X`), exit 2. `-h`/`--version` act when
reached.

Mode precedence: `-P` > `-D` > markup (`-m`/`-M` given) > list.

| option | arg | effect |
|---|---|---|
| `-D`, `--delete` | | Remove acronym markup (§4.4). |
| `-d`, `--deflist` | | List mode: XML output as `definitionList` (implies `-x`). |
| `-f`, `--overwrite` | | Markup/delete/preformat: write each result back to its file. |
| `-h`, `-?`, `--help` | | Help, exit 0. |
| `-I`, `--always-ask` | | Interactive, and ask for every occurrence. |
| `-i`, `--interactive` | | Interactive: ask when a term has several definitions. |
| `-l`, `--list` | | Operands (or stdin) are lists of file names. |
| `-M`, `--acronym-list` | `<list>` | Mark up using this list file. |
| `-m`, `--markup` | | Mark up using `.acronyms` (searched upwards from the current directory; if none, `.acronyms` in the current directory). |
| `-n`, `--width` | `<#>` | Minimum spaces in pretty text output (default 2; non-integer → 0). |
| `-o`, `--out` | `<file>` | Write output to `<file>`. |
| `-P`, `--preformat` | | Replace markup by "definition (term)" (§4.4). |
| `-p`, `--pretty` | | Pretty text (aligned columns) / indented XML. |
| `-q`, `--quiet` | | Verbosity −1 (each, unbounded). |
| `-T`, `--types` | `<types>` | List mode: keep only acronyms whose type is a substring of `<types>` (§4.1). |
| `-t`, `--table` | | List mode: XML output as `table` (implies `-x`). |
| `-v`, `--verbose` | | Verbosity +1. |
| `-X`, `--select` | `<xpath>` | Markup: text nodes to search (first `-X` wins). |
| `-x`, `--xml` | | List mode: XML output. |
| `-!`, `--defer-choice` | | Interactive markup but emit all candidates in a `chooseAcronym` element instead of asking. |
| `-^`, `--remove-deleted` | | List mode: ignore elements marked `change`/`changeType="delete"`. |
| `--version` | | Print version. |

If both `-d` and `-t` are given, the last one wins. `-m` after `-M` replaces the
list by `.acronyms`, and vice versa (last wins).

### Help, exact

```
Usage:
  s1kd-acronyms -h?
  s1kd-acronyms [-dlpqtvx^] [-n <#>] [-o <file>] [-T <types>] [<dmodule>...]
  s1kd-acronyms [-flqv] [-i|-I|-!] [-m|-M <list>] [-o <file>] [-X <xpath>] [<dmodule>...]
  s1kd-acronyms [-D|-P] [-flqv] [-o <file>] [<dmodule>...]

Options:
  -D, --delete               Remove acronym markup.
  -d, --deflist              Format XML output as definitionList.
  -f, --overwrite            Overwrite data modules when marking up acronyms.
  -h, -?, --help             Show usage message.
  -I, --always-ask           Prompt for all acronyms in interactive mode.
  -i, --interactive          Markup acronyms in interactive mode.
  -l, --list                 Input is a list of file names.
  -M, --acronym-list <list>  Markup acronyms from specified list.
  -m, --markup               Markup acronyms from .acronyms file.
  -n, --width <#>            Minimum spaces after term in pretty printed output.
  -o, --out <file>           Output to <file> instead of stdout.
  -P, --preformat            Remove acronym markup by preformatting it.
  -p, --pretty               Pretty print text/XML output.
  -q, --quiet                Quiet mode.
  -T, --types <types>        Only search for acronyms of these types.
  -t, --table                Format XML output as table.
  -v, --verbose              Verbose output.
  -X, --select <xpath>       Use custom XPath to markup elements.
  -x, --xml                  Output XML instead of text.
  -^, --remove-deleted       List acronyms with elements marked as "delete" removed.
  --version                  Show version information.
  <dmodule>                  Data module(s) to process.
```

## 3. Inputs

- Operands are data modules; with **no** operands stdin is read (one module, or
  with `-l` a list). With `-l`, each list line contributes the text before the
  first TAB/CR/LF; blank lines skipped. Unopenable list: `s1kd-acronyms: ERROR:
  Could not read list file: <path>` (unless quiet).
- Unreadable module: `s1kd-acronyms: ERROR: Could not read file: <path>` (unless
  quiet), skipped, exit status unaffected. Verbose messages (before reading):
  `s1kd-acronyms: INFO: Searching for acronyms in <path>...` (list),
  `… Marking up acronyms in <path>...`, `… Deleting acronym markup in <path>...`,
  `… Preformatting acronyms in <path>...`.

### 3.1 The acronym list (`.acronyms` / `-M`)

An XML document. Either a plain list:

```
<acronyms>
  <acronym acronymType="at01">
    <acronymTerm>DM</acronymTerm>
    <acronymDefinition>Data Module</acronymDefinition>
  </acronym>
  <acronym><acronymTerm>CSDB</acronymTerm>
    <acronymDefinition id="acr-csdb">Common Source Database</acronymDefinition></acronym>
</acronyms>
```

or any document containing a `terminologyRepository` whose `terminologySpec`
children (each with `terminologyIdent/@terminologyIdentNumber` and
`terminologyTerm`) are used. Each entry is inserted *as written* (attributes and
children copied), so it may carry `acronymType`, ids on the definition, etc.
Unreadable: `s1kd-acronyms: ERROR: Could not read acronyms list: <path>` (unless
quiet), exit 1.

## 4. Behaviour

### 4.1 List mode

1. For each module (after `-^` if given), extract every `acronym` element anywhere
   (document order), normalising each to `<acronym [acronymType=…]><acronymTerm>…
   </acronymTerm><acronymDefinition>…</acronymDefinition></acronym>`: only the
   type attribute is kept (`acronymType`, or Issue 3.0 `acrotype` renamed — **with
   its value lost: `acronymType=""`** in the oracle), then the term (`acronymTerm`
   or 3.0 `acroterm`, renamed) and the definition (`acronymDefinition` / 3.0
   `acrodef`), whose content (text and child elements) is copied. All modules'
   acronyms are concatenated in input order. Details that affect `-x` output:
   - The `acronym` element's other attributes (e.g. its `id`) are dropped. A 4.x
     `acronymTerm`/`acronymDefinition` is copied **with all its attributes** (`id`,
     and namespaced ones too), so `<acronymTerm id="t1">` stays `<acronymTerm
     id="t1">`. A 3.0 `acroterm`/`acrodef` is renamed with **no** attributes.
   - The new `acronym` element carries a declaration for **every namespace in
     scope** at the source `acronym`, except the `xml` namespace, written after its
     type attribute. So an acronym from a module whose root declares `xmlns:xsi` is
     written `<acronym acronymType="at01" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">`,
     and one declared in a root with `xmlns:xsi` and `xmlns:foo` gets both, in
     the source's declaration order. The children do not repeat them.
   (`s1kd-oracle acronyms -x` on a 4.x module and a 3.0 module shows all of this.)
2. **Unique + sort**: an acronym is dropped when its term equals the term of *some*
   earlier acronym, its definition equals the definition of *some* earlier acronym
   (not necessarily the same one), and it either has no type or its type equals the
   type of some earlier acronym ("earlier" = earlier in the concatenated list).
   The survivors are sorted by term, then type, then definition, each as text in
   **code-point order** (upper case before lower case: `ABC`, `Abd`, …, `ZZZ`,
   `abc`).
3. **Types** (`-T t`): keep an acronym only if it has a type attribute and the type
   is a **substring** of `t` (so `-T at01at02` keeps both types, `-T at0` keeps
   neither `at01` nor `at02`, and an empty type — from 3.0 — is kept by every `-T`).
4. Output:
   - text (default): per acronym `TERM\tTYPE\tDEFINITION\n` where TYPE is the type
     value or four spaces if the attribute is absent (an empty type prints nothing).
     With `-p`: `TERM` + spaces to `longest term length − len(TERM) + n` + `TYPE` (or
     4 spaces) + `n` spaces + `DEFINITION` + `\n` (n = `-n`, default 2). Text
     output never has an XML declaration; with no acronyms nothing is printed.
     Term/definition use the elements' text content.
   - `-x`: `<acronyms>` document as built above.
   - `-d`: `<definitionList>` with one `<definitionListItem><listItemTerm>TERM
     </listItemTerm><listItemDefinition><para>DEF</para></listItemDefinition>
     </definitionListItem>` per acronym (type dropped).
   - `-t`: `<table><tgroup cols="2"><tbody>` with one `<row><entry><para>TERM
     </para></entry><entry><para>DEF</para></entry></row>` per acronym.
   - In `-d` and `-t`, TERM and DEF are the **text content** of the term and the
     definition (all descendant text concatenated). Child elements are not copied
     and attributes are not kept: `Alpha <emphasis>Bravo</emphasis> Charlie`
     becomes `<para>Alpha Bravo Charlie</para>`.
   - XML is serialised `<?xml version="1.0" encoding="utf-8"?>` immediately followed
     by the root (no newline), unindented; with `-p` indented by two spaces, one
     element per line (declaration on its own line). Empty: `<acronyms />`.
     stdout adds `\n`; `-o` writes the file without it. Text with `-o` is written
     exactly (UTF-8, no BOM).

### 4.2 Markup mode

1. Read the list; sort its entries by **term length, longest first** (stable for
   equal lengths). For a plain list only `acronym` children of the `acronyms` root
   are kept and sorted; for a terminology repository its `terminologySpec`s.
2. For each module: for each list entry in that order with a non-empty term
   (`acronymTerm`, or `terminologyTerm`):
   - Select the target text nodes (re-evaluated for each entry): by default every
     text node that is a direct child of `para`, `notePara`, `warningAndCautionPara`,
     `attentionListItemPara`, `title`, `listItemTerm`, `term`, `termTitle`,
     `emphasis`, `changeInline`, `change`; or the `-X` XPath.
   - **What "a text node" is here** (the selection follows the XPath data model,
     but the scan and split work on the document's own nodes): a run of adjacent
     character-data children of one element counts as **one** XPath text node. The
     run may mix text, CDATA sections and the text of entity references, which the
     document keeps unexpanded. Only the **first physical node** of the run is
     scanned and split, using its own value. The rest of the run is left as it is:
     - `<para>ABC <![CDATA[ABC two]]></para>`: only `ABC ` is scanned, so only the
       first `ABC` is marked up.
     - `<para><![CDATA[ABC]]> tail ABC</para>`: the CDATA is scanned (CDATA is
       not skipped) and marked up; the `ABC` in ` tail ABC` is not.
     - `<para>x &e; y</para>`: only `x ` is scanned, so a term in `&e;` or in ` y`
       is not marked up.
     - Text after an element starts a new run: in `<para>&e;<emphasis>q</emphasis>
       ABC four</para>`, ` ABC four` is scanned.
     - If the first physical node is text **inside an entity reference** (the
       element's content starts with `&e;`), that node is read-only. When its
       value contains a match, the oracle **crashes** (unhandled
       `InvalidOperationException: This node is read-only`, exit 134, no output).
       When it contains no match, nothing happens.
     Test with `s1kd-oracle acronyms -m T.XML`, where `T.XML` declares
     `<!ENTITY e "see ABC here">` in its internal subset and the `.acronyms` defines
     `ABC`.
   - In each text node scan positions `i` from 0 while `i + len(term) <= len(text)`.
     A match needs: the character before (`i == 0` counts as a space) is one of
     space, `(`, `/`, `"`, `'`, newline; the substring equals the term exactly
     (case-sensitive); the character after (end of text counts as a space) is one of
     space, `.`, `,`, `)`, `/`, `?`, `!`, `:`, `"`, `'`, newline.
   - On a match: the text before stays; then the **chosen entry** (§4.3) is inserted
     as a deep copy (for a terminology entry, the `terminologySpec` element itself);
     if the choice is "ignore", an `<ignoredAcronym>TERM</ignoredAcronym>` is inserted
     instead; then a new text node with the rest, which is scanned next from its
     position 0. Text inside inserted elements is not in the target set (unless `-X`
     selects it), so longer terms shield the shorter ones inside them.
3. **Resolution pass** over the whole document (all `acronym` elements, including
   ones that existed before):
   - an `acronym` is a *repeat* if some earlier `acronym` (document order) has equal
     `acronymTerm` text, equal `acronymDefinition` text and the same type (both
     absent, or equal). A repeat becomes `<acronymTerm internalRefId="R"
     …term attributes…>…term content…</acronymTerm>` where R is the id of the
     **first** such earlier acronym's definition (see below).
   - otherwise it becomes `<acronym …its attributes…><acronymTerm…/>
     <acronymDefinition id="D">…definition content…</acronymDefinition></acronym>`
     (other attributes of the definition are dropped). D is the definition's own
     `id` if it had one in the list/document; otherwise `acr-NNNN` where NNNN is the
     4-digit, zero-padded ordinal of this `acronym` among all `acronym` elements of
     the document after the pass (counting every surviving `acronym`, including
     those with kept ids; `from` the enclosing `dmodule`).
   - `ignoredAcronym` elements are replaced by their text.
   - `terminologySpec` elements become `<terminologyRef
     terminologyIdentNumber="…"/>` (the number from its `terminologyIdent`).
   - `chooseAcronym` contents are resolved the same way (their `acronym` children
     are counted too, see `examples/acronyms/09`).
4. **Issue 3.0** (first element child of the root is `idstatus`): `acronymTerm` →
   `acroterm`, `acronymDefinition` → `acrodef`, attribute `acronymType` →
   `acrotype` and `internalRefId` → `xrefid` — **in the oracle the renamed
   attributes have empty values** (`acrotype=""`, `xrefid=""`); see §8.
5. The transformed root replaces the original root (DOCTYPE and prolog kept). The
   root is rebuilt by the resolution pass, so inside it every **CDATA section is
   written as ordinary (escaped) text** and every **entity reference is replaced by
   its expanded text**, whether or not anything was marked up. The DOCTYPE still
   declares the entity. (`<para><![CDATA[no term]]></para>` comes out as
   `<para>no term</para>`, and `<para>&e; ABC three</para>` with `e` = `see it` as
   `<para>see it ABC three</para>`.)
   Namespace declarations on rewritten elements are emitted after their other
   attributes (e.g. `<dmodule xsi:noNamespaceSchemaLocation="x.xsd"
   xmlns:xsi="…">`).
6. Output: with `-f` (and a file) back to the file; else `-o` file; else stdout +
   `\n`. Serialisation as usual (`<?xml version="1.0" encoding="utf-8"?>` + document
   with whitespace kept, `<x />`).

### 4.3 Choosing the entry (interactive modes)

Non-interactive: the entry being processed is used.

Interactive (`-i`, `-I`, `-!`): the *candidates* are all `acronym` entries of the
list with the same term text (terminology entries are never candidates).

1. If an "apply to all" choice was recorded earlier in the run for this term: use
   it (or ignore, if "ignore" was recorded) without asking.
2. With `-!`: insert `<chooseAcronym>` containing copies of all candidates (from the
   recorded choices if one exists, else from the list).
3. Else, if `-I`, or there is more than one candidate: prompt (below).
4. Else use the entry.

Prompt (written to **stdout**, interleaved before the document output):

```
Found acronym term <TERM> in the following context:

<CONTENT>

Choose definition:
1) <definition 1>
2) <definition 2>
s) Ignore this one

Add 'a' after your choice to apply to all remaining occurrences of this acronym

Choice: 
```

`<CONTENT>` is the current text node's whole remaining text (as it stands after
earlier splits). At most 9 definitions are listed. The answer is read from stdin:
first character a digit `k` → candidate `k` (if `1 ≤ k ≤` count, else ignore); any
other character or end of input → ignore. If the next character is `a`, the choice
(or "ignore") is recorded for the rest of the run. The rest of the line is
discarded, and a `\n` is written to stdout after the answer.

### 4.4 Delete (`-D`) and preformat (`-P`)

Identity copy of the document root except:

- `-D`: an `acronym` is replaced by the content of its `acronymTerm`/`acroterm`
  (the definition disappears); an `acronymTerm`/`acroterm` element is replaced by
  its content; `chooseAcronym` is replaced by the processing of its first
  `acronym` child (so a `chooseAcronym` holding only `acronymTerm`s becomes empty).
- `-P`: an `acronym` becomes `DEFINITION-CONTENT (TERM-CONTENT)`; `acronymTerm`,
  `acroterm`, `acronymDefinition`, `acrodef` elements elsewhere are replaced by
  their content; `chooseAcronym` as for `-D`.

The transformed root replaces the original root; output as in §4.2.6 (`-f`, `-o`).

## 5. Exit codes

| code | when |
|---|---|
| 0 | success |
| 1 | acronym list unreadable (markup mode) |
| 2 | missing option value |

## 6. Built-in stylesheets (described)

| stylesheet | rule summary |
|---|---|
| extraction | §4.1 step 1 |
| unique | §4.1 step 2 |
| types | §4.1 step 3 (parameter `types`) |
| deflist / table | §4.1 step 4 |
| sort | §4.2 step 1 |
| term + id | §4.2 step 3 (two passes: first marks repeats with a provisional reference and gives first occurrences a provisional or kept id, the second turns provisional ids into `acr-NNNN` and drops the keep-marker) |
| iss30 | §4.2 step 4 |
| delete / preformat | §4.4 |

## 7. Known deviations / bugs

- Issue 3.0 attribute renames (`acrotype` ↔ `acronymType`, `xrefid`) lose their
  values (`""`), in list mode and in markup output.
- Because of the empty type, 3.0 acronyms pass every `-T` filter.
- Deferred choice (`-!`) followed by `-D`/`-P` loses the repeat occurrences
  (`chooseAcronym` containing only `acronymTerm`s becomes empty).
- Interactive prompts share stdout with the document output; answers are read from
  stdin, so a module cannot be piped on stdin in interactive mode.
- Unknown options are ignored.
- Markup scans only the first physical node of each run of adjacent character data
  (§4.2 step 2), so a term after a CDATA boundary or an entity reference in the same
  run is not marked up. A match in entity-reference text that starts an element's
  content crashes the oracle (exit 134). Both are bugs of the original.

## 8. Test scenarios (`specs/examples/acronyms/`)

1. `01-list-text` — de-duplication, code-point sorting, missing type (4 spaces),
   3.0 acronym with empty type.
2. `02-list-pretty-width-remove-deleted` — `-p`, `-n 4`, `-^`, `-n abc` (0).
3. `03-list-types` — substring semantics.
4. `04-list-xml-formats` — `-x`, `-d`, `-t`, pretty variants, empty input.
5. `05-list-out-file-and-list-input` — `-o` text/XML (`expected-files/`), `-l -v`
   with a missing file, unreadable list.
6. `06-markup` — longest-first, delimiters (`DMs`, `xDM` not matched; `(DM)`,
   `"DM"`, `DM/PM`, end of text matched), kept id `acr-csdb`, numbering
   `acr-0001…`, repeats as `acronymTerm internalRefId`, pre-existing acronyms
   renumbered, title/emphasis/notePara searched, namespace attribute order.
7. `07-markup-interactive` — answers `2` then `1a` (third occurrence uses the
   recorded choice without prompting).
8. `08-markup-always-ask` — `-I` with `s`, `1`, then EOF (ignored).
9. `09-markup-defer-then-delete-preformat`.
10. `10-delete-and-preformat`.
11. `11-markup-terminology-xpath-iss30` — terminology repository → `terminologyRef`;
    `-X` (first wins); 3.0 output.
12. `12-markup-overwrite-and-out`.
13. `13-config-in-parent-and-errors` — `.acronyms` in the parent directory; none
    found (exit 1); `-M` missing (exit 1); missing value (exit 2); unknown options
    ignored; help; version.
