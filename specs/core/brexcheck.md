# Core: `BrexCheck` — checking objects against BREX data modules

Namespace `S1kdTools`, assembly `S1kdTools.Core`.

## 1. Purpose

The library half of `s1kd-brexcheck` (see `specs/tools/brexcheck.md` for the CLI):
evaluate the computable business rules of one or more BREX (Business Rules
EXchange) data modules against a CSDB object and produce the XML report the tool
prints with `-x`. It is also what `S1kdTools.Interfaces.IS1kdBrex` is implemented
with (the glue calls `DefaultBrexDmc` and `CheckDefault`) and what
`S1kdTools.Editor.Server`'s `DocumentCheck` calls directly
(`BrexCheck.DefaultBrexDmc(doc)` and
`BrexCheck.CheckDefault(doc, BrexCheckOptions.Values | BrexCheckOptions.Notations, out report)`,
then reads `//brexCheck/document/brex/error` — `@fail`, `objectUse`, `objectPath`,
`object/@xpath` — and `//xpathError`).

The library does **no I/O** except loading the built-in default BREX modules from
embedded resources, and it prints nothing (the `NormalLog`/`VerboseLog` flags are
accepted and ignored by the library; the CLI does its own printing).

## 2. Public API (signatures)

```csharp
namespace S1kdTools;

[Flags]
public enum BrexCheckOptions
{
    None        = 0,
    Values      = 1,   // check objectValue rules (-c)
    Sns         = 2,   // check SNS rules (-S)
    StrictSns   = 4,   // strict SNS mode (-t)
    UnstrictSns = 8,   // unstrict SNS mode (-u)
    Notations   = 16,  // check notation rules (-n)
    NormalLog   = 32,  // accepted, no effect in the library
    VerboseLog  = 64,  // accepted, no effect in the library
}

public sealed class BrexSeverityLevels
{
    public BrexSeverityLevels(System.Xml.XmlDocument doc);
    public System.Xml.XmlDocument Document { get; }
    public bool IsFailure(string severity);
    public string? Type(string severity);
}

public readonly struct BrexModule
{
    public BrexModule(System.Xml.XmlDocument document, string path);
    public System.Xml.XmlDocument Document { get; }
    public string Path { get; }
}

public static class BrexCheck
{
    public static int Check(XmlDocument doc, XmlDocument brex, BrexCheckOptions opts, out XmlDocument report);
    public static int Check(XmlDocument doc, XmlDocument brex, BrexCheckOptions opts,
                            string docPath, string brexPath, out XmlDocument report);
    public static int Check(XmlDocument doc, IReadOnlyList<BrexModule> brexChain, BrexCheckOptions opts,
                            string docPath, bool layered, out XmlDocument report);
    public static int Check(XmlDocument doc, IReadOnlyList<BrexModule> brexChain, BrexCheckOptions opts,
                            string docPath, bool layered, BrexSeverityLevels? brsl, out XmlDocument report);
    public static int Check(XmlDocument doc, IReadOnlyList<BrexModule> brexChain, BrexCheckOptions opts,
                            string docPath, out XmlDocument report);
    public static int CheckDefault(XmlDocument doc, BrexCheckOptions opts, out XmlDocument report);
    public static string DefaultBrexDmc(XmlDocument doc);
    public static XmlDocument? LoadDefaultBrex(string code);
}
```

(`XmlDocument` is `System.Xml.XmlDocument`; `IReadOnlyList<T>` is
`System.Collections.Generic`.)

## 3. Semantics of each member

### 3.1 `Check` overloads

All overloads return the **number of counted errors** (0 = the object conforms) and
set `report` to a fresh report document (§5). They differ only in defaults:

| overload | docPath | chain | layered | brsl |
|---|---|---|---|---|
| `(doc, brex, opts, out report)` | `"-"` | one module, path `"-"` | `false` | none |
| `(doc, brex, opts, docPath, brexPath, out report)` | given | one module, path `brexPath` | `false` | none |
| `(doc, chain, opts, docPath, layered, out report)` | given | given | given | none |
| `(doc, chain, opts, docPath, layered, brsl, out report)` | given | given | given | given (may be null) |
| `(doc, chain, opts, docPath, out report)` | given | given | `chain.Count > 1` | none |

`layered` only affects the report's `layered` attribute; the chain is always used as
given (resolving which BREX reference which is the caller's job — the CLI does it).

The algorithm, in this order:

1. Create the report root and its configuration attributes (§5.1), and one
   `document` element with `path` = `docPath`.
2. If `Sns` is set: run the SNS check (§3.4) once against the **merged** SNS rules of
   the whole chain. It appends one `sns` element. A failed SNS check adds **1** to
   the error count (however many levels are wrong — only the first wrong level is
   reported anyway).
3. If `Notations` is set: run the notation check (§3.5) once against the merged
   notation rules of the whole chain. Each invalid notation adds 1.
4. For **each module of the chain, in order**: evaluate its structure object rules
   (§3.2), appending one `brex` element per module (with `path` = the module's
   `Path`). Each counted violation adds 1.

`doc` is not modified. Nothing is thrown for a bad rule (an unevaluable object path
becomes an `xpathError`, §3.2).

### 3.2 Structure object rules

**Which rules.** From the BREX module, take, in document order, every
`structureObjectRule` that is a descendant of a `contextRules` element which either
has no `rulesContext` attribute or whose `rulesContext` equals (exact string
comparison) the object's schema URL — the value of the root element's
`xsi:noNamespaceSchemaLocation` attribute (namespace
`http://www.w3.org/2001/XMLSchema-instance`), or `""` when absent. The Issue 3.0 and
earlier vocabulary is handled too: `objrule` elements under `contextrules`, where the
filtering attribute is `context`. (Both kinds are collected in one document-order
pass.)

For each rule:

* the object path is the text content of the rule's child `objectPath` (or `objpath`),
  used verbatim (surrounding whitespace and newlines included — XPath ignores them);
* the use text is the text of `objectUse` (or `objuse`), `""` if absent;
* the flag is the `allowedObjectFlag` attribute of that `objectPath` element, or
  `objappl` on `objpath`; an empty attribute counts as absent.

**Evaluating the object path.** The path is evaluated as an XPath **1.0** node-set
expression against the object document (context = document node, no namespace
prefixes registered, no variables, no extension functions). If evaluation fails for
any reason — syntax error, an XPath 2.0 function (`matches()`, …), an EXSLT or other
prefixed function (`str:tokenize`, …), a namespace prefix such as `xlink:` (no prefix
is bound), or an expression that does not return a node-set (`count(//x) > 0`) —
the rule is skipped and an `xpathError` element is appended to the `brex` element
(§5.3). xpathErrors are **not** errors: they do not count and do not set `fail`.
Note that the object document's own namespace declarations do not bind prefixes for
the path either.

**Deciding a violation** (`matched` = number of nodes the path selects):

| flag | violated when |
|---|---|
| `"0"` (object not allowed) | `matched > 0` |
| `"1"` (object required) | `matched == 0` |
| anything else (`"2"`, absent, other) | never, by the flag |

If the flag did not already make the rule violated and `Values` is set, the value
check runs: the rule is violated when at least one matched node fails the value test
(§3.3). A rule with no `objectValue` (or `objval`) children, or a path that matched
nothing, always passes the value check.

**Severity.** The rule's `brSeverityLevel` attribute if non-empty, else the
`defaultBrSeverityLevel` attribute of the first `brex` element of the BREX module if
non-empty, else none.

**Counting.** A violation counts as an error unless a severity is known **and** a
`BrexSeverityLevels` was supplied **and** `brsl.IsFailure(severity)` is false — then
the error is still reported but with `fail="no"` and is not counted.

**Which nodes are listed** in the error (§5.2): every matched node, in document
order, except that when `Values` is set and the rule has objectValues, a node whose
value *passes* the value test is omitted. (So with `-c` a flag-0 rule violated by a
node with an allowed value lists nothing for that node.)

### 3.3 Value test

A node's value is the attribute value for an attribute node, otherwise its text
content (string-value). The node passes if it matches **any** of the rule's
`objectValue`/`objval` children:

* allowed value: `valueAllowed`; for the 3.0 vocabulary, `val1`, or `val1~val2` when
  `val2` is also present (an attribute that is present but empty still counts as
  present). Missing → `""`.
* form: `valueForm` (or `valtype`):
  * `range` — S1000D range/set notation, `Csdb.IsInSet(value, allowed)`
    (`specs/core/foundation.md` §3.4: `a|b|c`, each member possibly `x~y`, numeric
    comparison when all three parse as numbers, else ordinal string comparison;
    `"05.0"` is in `1~5`);
  * `pattern` — a regular expression that must match the **whole** value. The oracle
    uses .NET `System.Text.RegularExpressions` syntax anchored at both ends, not XSD
    regex syntax; XSD-only constructs (`\i`, `\c`, character-class subtraction
    `[a-z-[aeiou]]`) behave as .NET interprets them. An invalid pattern never
    matches;
  * anything else / absent — exact, case-sensitive string equality.

### 3.4 SNS check

Only for objects whose root element is named `dmodule`; for any other root (or when
no BREX in the chain has an `snsRules` element, or the object has no
`dmIdent/dmCode`) the result is `<sns><noErrors /></sns>` and passes.

Merged rules: the first `snsRules` element (anywhere) of each module of the chain,
in chain order, placed side by side under one group. The object's codes are the
`systemCode`, `subSystemCode`, `subSubSystemCode` and `assyCode` attributes of the
first `dmCode` under a `dmIdent`.

The check walks down four levels. A *context* starts as the whole group. For each
level in turn — system (`snsSystem`), subsystem (`snsSubSystem`), subsubsystem
(`snsSubSubSystem`), assembly (`snsAssy`) — decide whether to check it:

* **strict** (`StrictSns`; wins over unstrict if both are set): always check.
* **unstrict** (`UnstrictSns`): check only if the context has at least one
  descendant element of that level's name.
* **normal**: check if the code is not the "general" code — for subsystem and
  subsubsystem the general code is `0`; for system and assembly it is `00` or
  `0000` — **or** if the context has at least one descendant of that level's name.

When a level is checked, look for the first **descendant** (not only child) of the
context of that level's name whose child `snsCode` text equals the code. If found it
becomes the new context; if not, the check fails at this level and stops. When a
level is not checked the context is unchanged and the next level is considered.

On failure the result is `<sns><error><code>LEVEL</code><invalidValue>VALUE</invalidValue></error></sns>`
with LEVEL and VALUE:

| level | `code` | `invalidValue` |
|---|---|---|
| system | `systemCode` | `SS` (e.g. `99`) |
| subsystem | `subSystemCode` | `SS-s` (e.g. `00-1`) |
| subsubsystem | `subSubSystemCode` | `SS-ss` (e.g. `42-13`) |
| assembly | `assyCode` | `SS-ss-AA` (e.g. `42-12-04`) |

See `specs/examples/brexcheck/07-sns` for all three modes on five codes.

### 3.5 Notation check

If the object has **no DOCTYPE** at all, nothing is checked and **no** `notations`
element is emitted. Otherwise a `notations` element is always emitted.

Merged rules: the first `notationRuleList` of each module of the chain, in order.

Notations checked: the notation names referenced by the `NDATA` keyword of unparsed
entity declarations in the object's internal DTD subset, each name once, in order of
first use. Declared-but-unused notations are not checked.

A notation passes if some `notationRule` has a child `notationName` whose text equals
the name **and** whose `allowedNotationFlag` attribute is present and not `"0"`.
Otherwise an error is appended:

```
<error><invalidNotation>NAME</invalidNotation><objectUse>…</objectUse></error>
```

where the `objectUse` element (copied with its content) comes from the **first
`notationRule` of the merged list in document order** — not the rule naming the
notation; the element is omitted if that rule has no `objectUse`. If no errors,
`<notations><noErrors /></notations>`.

Known deviations of the oracle from the upstream manpage (reproduce them):
* a `notationName` with **no** `allowedNotationFlag` does **not** allow the notation
  (the manpage says omitted means allowed);
* the `objectUse` is always the first rule's, even for an explicitly excluded
  notation. See `specs/examples/brexcheck/08-notations`.

### 3.6 `CheckDefault(doc, opts, out report)`

`code = DefaultBrexDmc(doc)`; `brex = LoadDefaultBrex(code)`; if null throws
`InvalidOperationException("No default BREX found for {code}.")` (cannot happen for
the codes `DefaultBrexDmc` returns). Then
`Check(doc, brex, opts, doc.BaseURI, code, out report)`: the report's
`document/@path` is the document's `BaseURI` (`""` for a document loaded from a
string, a `file://` URI for one loaded from a file) and `brex/@path` is the code.

### 3.7 `DefaultBrexDmc(doc)`

Looks at the root's `xsi:noNamespaceSchemaLocation` (the full URL string) and
returns the code of the S1000D-issued default BREX, by the first matching row
(substring tests, in this order):

| schema URL | result |
|---|---|
| empty / absent, or contains `S1000D_7` | `DMC-S1000D-J-04-10-0301-00A-022A-D` |
| contains `S1000D_6` | `DMC-S1000D-H-04-10-0301-00A-022A-D` |
| contains `S1000D_5-0` | `DMC-S1000D-G-04-10-0301-00A-022A-D` |
| contains `S1000D_4-2` | `DMC-S1000D-F-04-10-0301-00A-022A-D` |
| contains `S1000D_4-1` | `DMC-S1000D-E-04-10-0301-00A-022A-D` |
| contains `S1000D_4-0` (also matches `S1000D_4-0-1`) | `DMC-S1000D-D-04-10-0301-00A-022A-D` |
| anything else (3.0, 2.x, unknown URLs) | `DMC-AE-A-04-10-0301-00A-022A-D` |

Note the Issue 4.0 BREX (`DMC-S1000D-A-…`, version 005-00 from patch 4.0.1) is never chosen automatically.

### 3.8 `LoadDefaultBrex(code)`

Returns a fresh parsed copy of a built-in BREX for exactly one of these eight codes
(exact, case-sensitive match, no issue/language suffix), else `null`:

| code | built-in file (identical copies in `specs/s1000d/default-brex/`) |
|---|---|
| `DMC-S1000D-J-04-10-0301-00A-022A-D` | `DMC-S1000D-J-04-10-0301-00A-022A-D_001-00_EN-US.XML` (Issue 7) |
| `DMC-S1000D-H-04-10-0301-00A-022A-D` | `DMC-S1000D-H-04-10-0301-00A-022A-D_001-00_EN-US.XML` (Issue 6) |
| `DMC-S1000D-G-04-10-0301-00A-022A-D` | `DMC-S1000D-G-04-10-0301-00A-022A-D_001-00_EN-US.XML` (Issue 5.0) |
| `DMC-S1000D-F-04-10-0301-00A-022A-D` | `DMC-S1000D-F-04-10-0301-00A-022A-D_001-00_EN-US.XML` (Issue 4.2) |
| `DMC-S1000D-E-04-10-0301-00A-022A-D` | `DMC-S1000D-E-04-10-0301-00A-022A-D_012-00_EN-US.XML` (Issue 4.1) |
| `DMC-S1000D-D-04-10-0301-00A-022A-D` | `DMC-S1000D-D-04-10-0301-00A-022A-D_006-00_EN-US.XML` (Issue 4.0/4.0.1) |
| `DMC-S1000D-A-04-10-0301-00A-022A-D` | `DMC-S1000D-A-04-10-0301-00A-022A-D_005-00_EN-US.XML` (Issue 4.0, patch 4.0.1) |
| `DMC-AE-A-04-10-0301-00A-022A-D` | `DMC-AE-A-04-10-0301-00A-022A-D_003-00.XML` (AECMA, 2.x/3.0) |

The files are S1000D-issued data and must be embedded byte-for-byte from
`specs/s1000d/default-brex/`. Parsing preserves whitespace (as all XML reading does,
`specs/core/foundation.md` §2.1).

### 3.9 `BrexSeverityLevels`

Wraps a parsed `.brseveritylevels` document (format: root `brSeverityLevels`, children
`brSeverityLevel` with attribute `value`, optional attribute `fail`, and text = the
user-defined type name; the upstream schema is `severity.xsd`, but nothing is
validated). Lookups scan every `brSeverityLevel` element in the document (any depth)
in document order and use the first whose `value` equals the argument exactly.

* `IsFailure(sev)`: `false` only if a matching entry has `fail` exactly `"no"`;
  otherwise (`fail="yes"`, absent, other text, or no matching entry) `true`.
* `Type(sev)`: the matching entry's text content (possibly `""`), or `null` if none.
* `Document`: the wrapped document.

### 3.10 `BrexModule`

Plain pair of a parsed BREX document and the string recorded as its `brex/@path`.
`default(BrexModule)` has null members.

## 4. Invariants

* One `brex` element per chain entry, in chain order, even when two entries are the
  same document.
* Report element order inside `document`: `sns` (if `Sns`), then `notations` (if
  `Notations` and the object has a DOCTYPE), then the `brex` elements.
* Inside a `brex` element, `xpathError` and `error` elements appear interleaved in
  rule order. `<noErrors />` appears **only when the `brex` element would otherwise be
  empty** — a `brex` element holding only xpathErrors has no `noErrors`.
* Matched nodes are reported shallow (§5.2) regardless of options; there is no deep
  copy in the oracle (the CLI's `-8` is a no-op).

## 5. The report document

Built with whitespace preserved and no indentation; serialised by the CLI with the
shared serialiser (`specs/cli.md` §10): `<?xml version="1.0" encoding="utf-8"?>`
immediately followed by the root, no newlines between elements, empty elements as
`<name />` (space before `/>`), attributes in insertion order.

### 5.1 Root

```
<brexCheck layered="yes|no" checkObjectValues="yes|no" snsCheck="no|normal|strict|unstrict" notationCheck="yes|no">
```

Attribute order exactly as shown. `snsCheck` is `no` unless `Sns` is set; then
`strict` if `StrictSns`, else `unstrict` if `UnstrictSns`, else `normal`.

### 5.2 An `error` in a `brex`

Children and attributes, in this order:

1. Attributes: if a severity is known, `brSeverityLevel="SEV"`, then — only when a
   brsl was supplied and the severity does not fail — `fail="no"`. If no severity is
   known: `fail="yes"`. (So a known severity with no brsl, or with a failing brsl
   entry, has **no** `fail` attribute.)
2. If a brsl was supplied and a severity is known: `<type>TYPE</type>` where TYPE is
   `Type(sev)` or `""` when unknown. An empty type serialises as `<type></type>`
   (open and close tag), not `<type />`.
3. A deep copy of the rule's `brDecisionRef` child, if any (all its attributes, e.g.
   `reasonForUpdateRefIds`, `changeType`, are copied).
4. `<objectPath allowedObjectFlag="F">PATH</objectPath>` — PATH is the verbatim text;
   the attribute only when a flag was found (it is written as `allowedObjectFlag`
   even when the source attribute was the 3.0 `objappl`).
5. `<objectUse>USE</objectUse>` (always present, possibly empty → `<objectUse></objectUse>`).
6. Deep copies of every `objectValue`/`objval` child of the rule, as they are.
7. For each listed node: `<object xpath="P">COPY</object>` where P is
   `XmlUtils.XPathOf(node)` (`specs/core/foundation.md` §2.4; an attribute gives
   `…/@name`, a text node `…/text()[n]`) and COPY is a **shallow** copy: for an
   element or attribute node, the element (the attribute's owner element) with all
   its attributes — including namespace declaration attributes such as
   `xmlns:xsi="…"` — and no children; for a text/comment node, the node itself.

Example (`specs/examples/brexcheck/01-xml-report`):

```
<?xml version="1.0" encoding="utf-8"?><brexCheck layered="no" checkObjectValues="no" snsCheck="no" notationCheck="no"><document path="bad.xml"><brex path="brex.xml"><error fail="yes"><brDecisionRef brDecisionIdentNumber="BREX-TEST-00001" /><objectPath allowedObjectFlag="0">//prohibited</objectPath><objectUse>The prohibited element must not be used.</objectUse><object xpath="/dmodule[1]/content[1]/description[1]/prohibited[1]"><prohibited a="1" /></object></error></brex></document></brexCheck>
```

There is **no** `line` attribute on `object` (the upstream manpage shows one; the
oracle does not produce it).

### 5.3 `xpathError`

`<xpathError xpath="P">PATH</xpathError>` — P is `XPathOf` the rule's `objectPath`
element *in the BREX document*, PATH its verbatim text (`>` and `&` escaped as
usual: `count(//para) &gt; 0`).

### 5.4 `sns` and `notations`

As in §3.4/§3.5. Note the SNS `error` and notation `error` carry no attributes.

## 6. Error behaviour

* Never throws for rule problems; only `CheckDefault` can throw (§3.6).
* Null arguments are not supported.

## 7. Test scenarios

1. Object with no `prohibited` element, BREX forbidding `//prohibited`
   (flag 0) → returns 0; report has `brex/noErrors`, no `brex/error`.
2. Same BREX, object containing `<prohibited>` → returns 1; the error's
   `objectPath` text is `//prohibited` with `allowedObjectFlag="0"`, `objectUse`
   copied, `brDecisionRef/@brDecisionIdentNumber` copied, one `object` whose `xpath`
   ends in `prohibited[1]`.
3. Value rule (flag 2, values `draft`, `final` on `//para/@status`): with `Values`,
   `status="draft"` → 0; `status="bogus"` → 1 with one `object` (the owner `para`).
   Without `Values` → 0 either way.
4. Range `1~5|9`: values `3`, `9`, `05.0` pass; `10` fails. Pattern `[A-Z]{3}`:
   `ABC` passes, `ABCD`, `xyz` fail (`specs/examples/brexcheck/06-values`).
5. SNS: BREX with only `snsSystem/snsCode=42`; dmCode systemCode `42` → 0 and
   `sns/noErrors`; systemCode `99` → 1 with `code`=`systemCode`,
   `invalidValue`=`99`.
6. Notation: DOCTYPE declaring `png` and an entity `NDATA png`, rule
   `allowedNotationFlag="0"` for png → 1, `invalidNotation`=`png`, `objectUse`
   copied. Same BREX, object without DOCTYPE → 0 and no `notations` element.
7. Severity: rule `brSeverityLevel="brsl02"`, brsl with brsl02 `fail="no"` type
   `Warning` → returns 0; error has `brSeverityLevel="brsl02"`, `fail="no"`,
   `<type>Warning</type>`. With brsl01 `fail="yes"` → returns 1, no `fail`
   attribute, `<type>Error</type>`. Without a brsl → returns 1, no `type` element.
   A BREX `defaultBrSeverityLevel="brsl02"` with a rule lacking its own level
   behaves like the rule carrying brsl02.
8. `IsFailure`: brsl01 (`fail="yes"`) true, brsl02 (`fail="no"`) false, unknown true.
   `Type`: `Error`, `Warning`, null.
9. `DefaultBrexDmc`: no schema → J; `S1000D_7`… → J; `S1000D_6` → H; `S1000D_5-0` → G;
   and `LoadDefaultBrex` of each returns non-null. The Issue 7 BREX's
   `dmIdent/dmCode/@systemDiffCode` is `J` and it contains `structureObjectRule`s.
10. Rules with `matches()`, a prefixed function, an unbound namespace prefix, a
    non-node-set expression and a syntax error each produce an `xpathError` and do not
    count (`specs/examples/brexcheck/05-xpath-errors`).
11. `rulesContext` equal to the object's schema URL applies; a different URL does not;
    no `rulesContext` always applies (`specs/examples/brexcheck/09-severity`).
12. Checking a real Issue 4.2 module from `samples/datasets/s1000d-spec/csdb` with
    `CheckDefault(…, Values)` reports BREX-S1-00038 on `/dmodule[1]` for a module at
    issue 008 without a `reasonForUpdate`. Run
    `s1kd-oracle brexcheck -B -x -c <file>` to compare whole reports.
