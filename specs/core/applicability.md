# Core: applicability evaluation

How S1000D applicability annotations (`assert` / `evaluate`) are evaluated against a set
of defined property values, plus the CCT dependency rewrite. Used by `instance`, `appcheck`,
`aspp`, `ls`, `refs` and others; their specs say how they *build* the definitions (from
`-s` options, an ACT/CCT/PCT, a PCT product, …). This file is the evaluation core, which is
upstream's `is_applic`/`eval_*` from `tools/common`. Namespace `S1kdTools`.

Related: `Csdb.IsInRange` / `Csdb.IsInSet` (`foundation.md` §3.4) and
`XmlUtils.RemoveDeleteElements` (`foundation.md` §2.5, upstream `rem_delete_elems`).

---

## 1. API

```
public sealed class Applicability
{
    public Applicability();
    public XmlElement Definitions { get; }
    public void Assign(string ident, string type, string value);
    public bool Eval(XmlNode node, bool assume);

    public static bool IsApplic(XmlNode defs, string? ident, string? type, string? value, bool assume);
    public static bool EvalAssert(XmlNode defs, XmlNode assert, bool assume);
    public static bool EvalEvaluate(XmlNode defs, XmlNode evaluate, bool assume);
    public static bool EvalApplic(XmlNode defs, XmlNode node, bool assume);
    public static bool SameAnnotation(XmlNode a, XmlNode b);
    public static void AddCctDepends(XmlDocument doc, XmlDocument cct, string? id);
}
```

- `new Applicability()` creates a private document whose root is an empty `<assigns>`
  element, exposed as `Definitions`.
- `Assign(ident, type, value)` appends
  `<assign applicPropertyIdent="ident" applicPropertyType="type" applicPropertyValues="value"/>`
  (no de-duplication: a second `Assign` of the same property is shadowed, see §2).
- `Eval(node, assume)` = `EvalApplic(Definitions, node, assume)`.

The static functions take any *definitions element* `defs` — the instance tool builds its
own (§4).

## 2. The definitions shape

`defs` is an element whose **element children** each define one property. A child is
recognised only by its attributes; its element name is irrelevant (`assign` from `Assign`,
`assert` from the tools). Non-element children are ignored.

- `applicPropertyIdent` — the property identifier;
- `applicPropertyType` — `prodattr` or `condition` (any string; compared exactly);
- **single value**: `applicPropertyValues` = the one defined value;
- **multiple values**: no `applicPropertyValues` attribute; instead child elements (the
  tools use `<value>`) whose text content is each a defined value.

Identity is the pair (ident, type), compared case-sensitively. If several children define
the same pair, **only the first** counts.

## 3. Semantics

`assume` selects between two questions:

- `assume = true` — "could this be applicable?": a property the user did not define is
  *assumed* to match. Used to find content that can be removed (not applicable for sure).
- `assume = false` — "is this certainly applicable?": an undefined property makes the test
  *fail*. Used to find annotations that are unambiguously true and can be dropped.

### 3.1 `IsApplic(defs, ident, type, value, assume)`

`value` is the *asserted* value string (it may be a set `a|b` and/or contain ranges `a~c`).

1. If any of `ident`, `type`, `value` is null → return `assume`.
2. Find the first child of `defs` with matching ident and type. None → return `assume`.
3. If that child has `applicPropertyValues` *v* (even empty) → return `IsInSet(v, value)`:
   the defined value must lie in the asserted set.
4. Otherwise (multi-valued definition): if `assume` is true → true iff **any** child of the
   definition (every child node, by its text content) satisfies `IsInSet(childText, value)`;
   if `assume` is false → **false** (a multi-valued property is never "certainly" one value).

### 3.2 `EvalAssert(defs, assert, assume)`

Reads, from the `assert` element, the ident (`applicPropertyIdent`, else the Issue 3.0
spelling `actidref`), the type (`applicPropertyType`, else `actreftype`) and the values
(`applicPropertyValues`, else `actvalues`); a missing attribute is null. Returns
`IsApplic(defs, ident, type, values, assume)`. So an assert with no values attribute (or no
ident/type) evaluates to `assume`. (Upstream picks whichever of the two spellings comes first
in document order; the original prefers the 4.x spelling. They differ only on an assert
carrying both.)

### 3.3 `EvalEvaluate(defs, evaluate, assume)`

1. Operator: attribute `andOr`, else Issue 3.0 `operator`. If neither exists → **false**.
2. The operator is AND if its value is exactly `and`; **any other value is OR**.
3. `result = assume`. For each child, in order, whose local name is `assert` or `evaluate`
   (other children — text, comments, other elements — are skipped): `result =
   EvalApplic(defs, child, assume)`; stop at the first false under AND, the first true under OR.
4. Return `result`. Hence an `evaluate` with no assert/evaluate children returns `assume`;
   under AND with all true → true; under OR with none true → false.

Nesting is unbounded (recursive).

### 3.4 `EvalApplic(defs, node, assume)`

By the node's local name: `assert` → `EvalAssert`; `evaluate` → `EvalEvaluate`; anything
else (including an `applic` element itself, or `displayText`) → **false**. Callers evaluate
the assert/evaluate children of an `applic`; an `applic` with only `displayText` is not
evaluated by this API.

### 3.5 Truth table summary

| statement | defined as | assume=true | assume=false |
|---|---|---|---|
| `version=A` | `version=A` | T | T |
| `version=A` | `version=B` | F | F |
| `version=A` | (undefined) | T | F |
| `version=A|B` | `version=B` | T | T |
| `temp=20~30` | `temp=25` | T | T |
| `temp=20~100` | `temp=30` | T (numeric) | T |
| `version=A` | multi `{A, C}` | T | F |
| `version=X` | multi `{A, C}` | F | F |
| assert without values attr | anything | T | F |
| `evaluate` without operator | anything | F | F |
| `evaluate and` of (`version=A` defined A, `weather=cold` undefined) | | T | F |
| `evaluate or` of (`version=Z` defined A, `weather=cold` defined cold) | | T | T |

## 4. Who builds definitions, and from what

Not part of this API but needed to understand it. The tools build `defs` from several
sources; the evaluation above does not distinguish them:

- **User-defined** values (`-s ident:type=value` in `instance`, `appcheck`, `aspp`, `ls`, …)
  are recorded with `userDefined="true"`; values derived from an ACT/CCT/PCT product, or from
  an object's own annotations (`appcheck`), with `userDefined="false"`; per-object values with
  `perDm="true"` (cleared between objects).
- Defining the same property again: if the new value differs and the definition may be modified
  (a user-defined definition is never modified by a non-user-defined one), a single-valued
  definition becomes multi-valued (`<value>first</value><value>new</value>`, attribute removed);
  a multi-valued one gains a `<value>` unless already present.
- An ACT (product attributes), CCT (conditions) or PCT (products) is consulted by the tools to
  validate idents and enumerate values; `appcheck` additionally calls `AddCctDepends`.
- **Unknown properties** — asserted idents with no definition — are handled purely by `assume`
  (§3). Whether an ident is *declared* in an ACT/CCT is a tool check (`appcheck`), not part of
  evaluation.

See `specs/core/instance.md`, `specs/tools/instance.md` and `specs/tools/appcheck.md` for the details of each.

## 5. `SameAnnotation(a, b)`

True when two annotations are the same structure. Each node's outer XML is re-parsed
**without** whitespace preservation (whitespace-only text nodes dropped) and the resulting
outer XML strings are compared exactly. So indentation differences do not matter; attribute
order **does** matter. (Upstream compares C14N serialisations instead, which sort attributes
but keep whitespace — so upstream and the original disagree in both directions; the parity
target is the original's rule.) Also significant are
element names, attribute values, text and the `id` attribute: two `applic` elements
that differ only in `id` are *not* the same. Used by tools that merge duplicate annotations
(`instance`, `aspp`).

## 6. `AddCctDepends(doc, cct, id)` — CCT dependency injection

A CCT (`condCrossRefTable`) can say that a value of one condition is only meaningful when some
other test holds:

```
<cond id="cond001"> … <dependency dependencyTest="dep001" forCondValues="running"/> </cond>
<applic id="dep001"> <assert applicPropertyIdent="cond002" applicPropertyType="condition"
                             applicPropertyValues="on"/> </applic>
```

`AddCctDepends` rewrites every assertion in `doc` that uses a dependant value so the
dependency test is ANDed onto it. `doc` is modified in place; `cct` is only read.

### 6.1 Algorithm

1. If either document has no root element, do nothing.
2. Collect the `dependency` elements that are children of a `cond` element anywhere in `cct` —
   all of them when `id` is null, otherwise only those of the `cond` whose `id` equals `id`.
   Process each (in document order) as follows.
3. For a `dependency` *dep* whose parent `cond` has id *C*: *test* = `dep/@dependencyTest`,
   *vals* = `dep/@forCondValues`. Find the first `applic` element anywhere in the CCT with
   `id` = *test*; if none, skip this dependency.
4. For each value *v* of *vals* split on `|` (empty pieces skipped): find (afresh, because the
   previous value's processing may have replaced nodes) every `assert` in `doc` with
   `applicPropertyIdent` = *C* and `applicPropertyType` = `condition`, and apply §6.2 to each
   with *v*.
5. **Sub-dependencies**: for each `assert` inside the dependency-test `applic` (any depth) that
   has an `applicPropertyIdent` and `applicPropertyType="condition"`, call
   `AddCctDepends(doc, cct, thatIdent)` recursively. This processes the dependencies of the
   conditions the test itself uses, which by now also occur in `doc` (step 6.2 copied them
   there). There is no cycle detection: a CCT whose dependencies form a cycle recurses
   without end (stack overflow) — upstream behaves the same.

### 6.2 Adding a dependency to one assertion (for value *forval*)

Let the assertion's values be split on `|` (empty pieces dropped). Build a new
`<evaluate andOr="or">` *E*; for each piece *p* in order:

- if *p* equals *forval* exactly: append to *E* an `<evaluate andOr="and">` containing deep
  copies of the dependency-test `applic`'s **assert/evaluate children** (in order; its
  `displayText` and anything else excluded), followed by a new
  `<assert applicPropertyIdent="C" applicPropertyType="condition" applicPropertyValues="p"/>`;
- otherwise append to *E* such a new assert for *p* alone.

New elements have only those attributes, in that order. Note that ranges are not expanded:
a piece `a~c` matches *forval* only if it is literally equal.

If no piece matched, leave the assertion unchanged. Otherwise replace the assertion:

- Let *op* = the `andOr` attribute of the assertion's parent (absent/empty → none).
- If *E* has exactly one child, **or** *op* is `or`: insert *E*'s children (not *E*) in place
  of the assertion, in order; any of those children that is an `evaluate` whose `andOr` equals
  *op* is itself flattened (its children inserted instead of it).
- Otherwise insert *E* itself in place of the assertion.

The assertion is then removed.

### 6.3 Examples (from the original's tests)

With the CCT above:

1. `<applic><assert cond001=running/></applic>` → `<applic><evaluate andOr="and"><assert cond002=on/><assert cond001=running/></evaluate></applic>`
   (single-child *E* unwrapped; parent has no operator so the `and` evaluate stays).
2. `<applic><assert cond009=x/></applic>` → unchanged.
3. `<applic><assert cond001=running|stopped/></applic>` →
   `<applic><evaluate andOr="or"><evaluate andOr="and"><assert cond002=on/><assert cond001=running/></evaluate><assert cond001=stopped/></evaluate></applic>`.
4. Inside `<evaluate andOr="or">…<assert cond001=running|stopped/>…</evaluate>` the new OR's two
   children are spliced into the existing OR in place of the assert.
5. Inside `<evaluate andOr="and">…<assert cond001=running/>…</evaluate>` the single `and`
   evaluate is flattened into the parent AND: the parent gains `cond002=on` and `cond001=running`
   in place of the assert.
6. Sub-dependency: add `cond002` with `dependency dependencyTest="dep002" forCondValues="on"` and
   `applic id="dep002"` asserting `cond003=ready`. Starting from example 1's input the result
   contains `cond003=ready` (ANDed onto the copied `cond002=on`) and still `cond001=running`.
7. A CCT whose `cond` has no `dependency` → `doc` unchanged.

(`assert cond001=running` abbreviates `<assert applicPropertyIdent="cond001"
applicPropertyType="condition" applicPropertyValues="running"/>`.)

## 7. Test scenarios

1. Define `version=A` (prodattr). `assert version=A` → true for both `assume`s; `assert
   version=B` → false for both.
2. Nothing defined. `assert weather=cold` → `Eval(assume:true)` true, `assume:false` false.
3. Define `version=A`, `weather` undefined: `evaluate and(version=A, weather=cold)` with assume
   false → false; with assume true → true. `evaluate or(version=Z, weather=cold)` with
   `weather=cold` defined → true.
4. Define `temp=25` (condition); `assert temp=20~30` → true (assume false).
5. Define `temp=30`; `assert temp=20~100` → true (numeric comparison; a lexicographic one would
   say false).
6. Multi-valued definition `{A, C}` for `version`: `assert version=A|B` → true with assume true,
   false with assume false.
7. An `evaluate` whose `andOr` is `xor` behaves as OR.
8. Issue 3.0 spellings: `<assert actidref="version" actreftype="prodattr" actvalues="A"/>` inside
   `<evaluate operator="and">` evaluate exactly like the 4.x forms.
9. `SameAnnotation` on two `applic`s differing only in indentation → true; differing in `id` →
   false; differing only in attribute order → false.
10. The seven `AddCctDepends` examples of §6.3.
11. `RemoveDeleteElements` — see `foundation.md` scenario 11.
