# Core: the Instance library (applicability filtering API)

## 1. Purpose

`S1kdTools.Instance` is the programmatic, libs1kd-style half of `s1kd-instance`: a
static class that filters a CSDB object by a set of applicability definitions and
exposes the building blocks the tool is made of (stripping, cleaning, simplifying,
CIR resolution, PCT loading, alts flattening, containers, auto-naming, whole-object
applicability, originator/skill setters, properties report …). The CLI behaviour
built on it is in `specs/tools/instance.md`; the evaluation of statements (`EvalApplic`,
`EvalAssert`, `IsApplic`, `SameAnnotation`, set membership of `|`/`~` value strings)
is in `specs/core/applicability.md`.

The upstream C library exposes only `s1kdNewApplicability`, `s1kdFreeApplicability`,
`s1kdAssign`, `s1kdDocFilter` and `s1kdFilter`; in .NET these are
`new Applicability()`, (GC), `Applicability.Assign`, `Instance.Filter`, and
`Instance.Filter` on a parsed string respectively. Consumers inside this repository
(`S1kdTools.Interfaces`, `S1kdTools.Editor.Server`, samples) do **not** call
`Instance`; its consumers are the CLI tools (`instance`, `appcheck`, `aspp`) and the
libs1kd parity tests. The members below are nevertheless public in the original and
should exist with these signatures so that the parity tests port unchanged.

## 2. Public API (signatures only)

Namespace `S1kdTools`.

```
public enum FilterMode { Default = 0, Reduce = 1, Simplify = 2, Prune = 3 }

public static class Instance
{
    // libs1kd entry point
    public static XmlDocument Filter(XmlDocument doc, Applicability app, FilterMode mode);

    // filtering building blocks (defs = a definitions element, see §3)
    public static void StripApplic(XmlNode defs, XmlNode? referencedApplicGroup, XmlNode node, bool tagNonApplic = false);
    public static void CleanApplicStmts(XmlNode defs, XmlNode referencedApplicGroup, bool remTrue);
    public static void CleanApplic(XmlNode? referencedApplicGroup, XmlNode node);
    public static bool SimplApplic(XmlNode defs, XmlNode node, bool remTrue, bool cleanDispText = false);
    public static void SimplApplicEvals(XmlNode? node);
    public static XmlNode? SimplApplicClean(XmlNode defs, XmlNode? referencedApplicGroup, bool remTrue, bool cleanDispText = false);
    public static XmlNode? RemSupersets(XmlNode defs, XmlNode? referencedApplicGroup, XmlNode root, bool simpl);
    public static XmlNode? RemDuplAnnotations(XmlDocument doc, XmlNode? referencedApplicGroup);
    public static XmlNode? RemUnusedAnnotations(XmlDocument doc, XmlNode? referencedApplicGroup);

    // CIR resolution
    public static string? GetCirXslResource(string cirType);
    public static IReadOnlyCollection<string> SupportedCirTypes { get; }
    public static string? DumpCirXsl(string cirType);
    public static bool ResolveCir(XmlDocument dm, XmlNode defs, XmlDocument cir, bool addSource, string? customXslText = null);
    public static bool IsCir(string path);

    // product / definitions
    public static int LoadApplicFromPct(XmlElement defs, XmlDocument pct, string product, bool perDm = false);
    public static void DefineApplicValue(XmlElement defs, string ident, string type, string value, bool perDm, bool userDefined);
    public static void ClearPerDmApplic(XmlElement defs);

    // structural helpers
    public static void FlattenAlts(XmlDocument doc, bool fixAltsRefs);
    public static void ResolveContainers(XmlDocument doc, XmlNode defs,
        Func<XmlNode, (XmlDocument doc, string path)?> resolveRef, Action<string>? warn = null);
    public static string? AutoName(string src, XmlDocument dm, string dir, bool noIss);

    // update-instances
    public static XmlNode? FindSourceIdent(XmlDocument inst);
    public static void LoadApplicFromInst(XmlElement defs, XmlDocument doc);
    public static string? LoadSkillFromInst(XmlDocument doc);
    public static string? LoadSecFromInst(XmlDocument doc);
    public static IReadOnlyList<XmlNode> TakeCirsFromInst(XmlDocument doc);

    // metadata
    public static void AddSource(XmlDocument source);
    public const string DefaultOrigCode = "S1KDI";
    public const string DefaultOrigName = "s1kd-instance tool";
    public static void SetOrig(XmlDocument doc, string? origSpec);
    public static void SetSkill(XmlDocument doc, string skill);
    public static XmlNode? GetWholeDmApplic(XmlDocument dm);
    public static bool CheckWholeDmApplic(XmlDocument dm, XmlNode defs);
    public static bool IsDeleted(XmlDocument doc);
    public static bool CreateInstance(XmlDocument doc, XmlNode defs, string? skills, string? securities, bool delete);
    public static void SetApplic(XmlDocument doc, XmlNode defs, int napplics, string newText, bool combine);
    public static void SimplWholeApplic(XmlNode defs, XmlDocument doc, bool remTrue);
    public static void InsertComment(XmlDocument doc, string text, string path);
    public static void CleanEntities(XmlDocument doc);
    public static void FixAcronymsPre(XmlDocument doc);
    public static void FixAcronymsPost(XmlDocument doc);
    public static void Autocomplete(XmlDocument doc);
    public static void RemoveEmptyPmEntries(XmlDocument doc);

    // properties report
    public enum ListPropsMethod { Standalone, Applic, All }
    public static XmlDocument BuildPropertiesReport(
        IEnumerable<string> paths, ListPropsMethod method,
        Func<string, XmlDocument?> readObject,
        Func<XmlDocument, XmlDocument?>? findAct = null,
        Func<XmlDocument, XmlDocument?>? findCct = null,
        Func<XmlDocument, XmlDocument?>? findPct = null);
}
```

`Applicability` (owned by `specs/core/applicability.md`) is used here only through
`new Applicability()`, `Assign(ident, type, value)` and `XmlElement Definitions`.

## 3. The definitions element

Every member taking `defs` takes an element whose element children are the
definitions. Two shapes occur and both must be accepted by evaluation:

* from `Applicability`: one `assign` child per `Assign` call, attributes
  `applicPropertyIdent`, `applicPropertyType`, `applicPropertyValues` (one value);
  repeated assigns of the same property are separate children;
* from the tool / `DefineApplicValue`: one `assert` child per `(ident, type)` with
  either an `applicPropertyValues` attribute (one value) or, once a second distinct
  value is added, no such attribute and one `<value>` child element per value;
  plus `userDefined="true|false"` and optionally `perDm="true"`.

The element's own name is irrelevant. "Evaluate S assuming X" below means
`Applicability.EvalApplic(defs, S, X)` (undefined properties evaluate to X).
`EvalApplicStmt(defs, applic, X)` (internal) evaluates the first `assert` child of
`applic`, else its first `evaluate` child, else returns X.

## 4. Semantics

### 4.1 `Filter(doc, app, mode)`

Returns a deep **clone** of `doc`, filtered; `doc` is never modified.

1. If `app.Definitions` has no element child → return the clone.
2. If the clone has no root element, or has no `referencedApplicGroup` (first in
   document order; `inlineapplics` is *not* considered here), or the group has no
   element child → return the clone.
3. `StripApplic(defs, group, root)` (no tagging).
4. If `mode >= Reduce`:
   1. `CleanApplicStmts(defs, group, remTrue: mode < Prune)`;
   2. if the group has no element child, remove it;
   3. `CleanApplic(group-or-null, root)` (always);
   4. if `mode >= Simplify` and the group exists:
      `group = SimplApplicClean(defs, group, remTrue: mode == Prune)`;
   5. if `mode != Prune` and the group exists:
      `group = RemSupersets(defs, group, root, simpl: mode < Simplify)`.

Note the `remTrue` passed in step 4.4 is `mode == Prune` — the opposite of the CLI's
`-A` (which passes "not prune"). This is the upstream libs1kd behaviour and is kept:

| mode | statements removed by 4.1 | parts removed by 4.4 | supersets |
|---|---|---|---|
| Default | — | — | — |
| Reduce | false and definitely-true | — | yes, with pre-simplification |
| Simplify | false and definitely-true | only **false** parts | yes, without pre-simplification |
| Prune | false only | false **and true** parts (and whole definitely-true annotations) | no |

In Prune mode, annotations removed in step 4.4 do **not** have their references
cleaned (no `CleanApplic` afterwards), so content keeps `applicRefId`s that point to
nothing (see example `instance-library/04-test.xml-Prune`).

### 4.2 Building blocks

* `StripApplic(defs, group, node, tag)` — recursive walk from `node` (document
  order, children snapshotted before recursion). An element with a non-empty
  `applicRefId` (or else `refapplic`) whose referenced annotation exists (first
  descendant of `group`, at any depth, with that `id`; none when `group` is null) and
  evaluates false assuming true is removed (or, with `tag`, gets
  `<?notApplicable?>` — a processing instruction with empty data — inserted as its
  first child), and its subtree is not visited.
* `CleanApplicStmts(defs, group, remTrue)` — removes each element child of `group`
  that `EvalApplicStmt(…, true)` makes false, or, if `remTrue`, that
  `EvalApplicStmt(…, false)` makes true.
* `CleanApplic(group, node)` — every element at or below `node` with an
  `applicRefId` attribute that does not match an `id` below `group` (all of them if
  `group` is null) loses the attribute.
* `SimplApplic(defs, node, remTrue, cleanDispText)` — if `node` is an `applic` that
  is (remTrue and definitely true) or false: remove it, return **true**. If an
  `evaluate` or `assert` that evaluates (remTrue and true assuming false) or (false
  assuming true): with `cleanDispText` remove the `displayText`/`displaytext` child
  of its nearest `applic` ancestor, remove the node, return false. Otherwise recurse
  into a snapshot of the children; return false.
* `SimplApplicEvals(node)` — post-order: every `evaluate` with fewer than two element
  children is replaced by its first `assert` child, else its first `evaluate` child
  (moved to where the evaluate was), or simply removed.
* `SimplApplicClean(defs, group, remTrue, cleanDispText)` — `SimplApplic` on the
  group, then `SimplApplicEvals`; if no `applic` child remains, remove the group and
  return null; else return the group. Null in → null out.
* `RemSupersets(defs, group, root, simpl)` — for each `applic` child of `group`
  (snapshot): if it is a superset (below), remove it. Then `CleanApplic(group, root)`;
  if `group` has no element child, remove it and return null; else return it.
  *Superset test*: on a deep copy of `defs` and of the annotation; if `simpl`,
  `SimplApplic(copyDefs, copyApplic, true)` and `SimplApplicEvals` first; then for
  each `assert` in the copy (document order) whose `(ident, type)` (`applicPropertyIdent`/
  `actidref`, `applicPropertyType`/`actreftype`) matches a definition (the first child
  of copyDefs with equal `applicPropertyIdent` and `applicPropertyType` attributes)
  and that evaluates true assuming true: if it has a values attribute
  (`applicPropertyValues`/`actvalues`) and its parent `evaluate` has `andOr`/`operator`,
  and (that operator is not `and`, or the assert is true assuming false): remove the
  assert from the copy and remove the assert's values from that definition — for a
  single-valued definition the value is dropped if it is in the assert's value set; for
  a `<value>`-list definition each value child in the set is dropped; the definition is
  deleted when it has neither a value attribute nor value children. Result: if the
  copy has no `assert` left, `EvalApplicStmt(reducedDefs, originalApplic, true)`,
  else `EvalApplicStmt(reducedDefs, copy, false)`.
* `RemDuplAnnotations(doc, group)` — as `-#` in the tool spec §4.4 g. Returns the
  group, or null if it was removed (no element children) or null was passed.
* `RemUnusedAnnotations(doc, group)` — as `-6` (§4.4 h). Same return convention.

### 4.3 CIR

* `GetCirXslResource(type)` — the embedded resource name `instance/<type>.xsl` for
  the 16 supported types (`accessPointRepository`, `applicRepository`,
  `cautionRepository`, `circuitBreakerRepository`, `controlIndicatorRepository`,
  `enterpriseRepository`, `functionalItemRepository`, `einlist`, `partRepository`,
  `illustratedPartsCatalog`, `supplyRepository`, `toolRepository`,
  `warningRepository`, `zoneRepository`, `hazardRepository`,
  `terminologyRepository`), else null. Case-sensitive. `SupportedCirTypes` is that key
  set. `DumpCirXsl` returns the stylesheet text (the clean room describes the
  stylesheets from `specs/tools/instance.md` §7.1 and may embed its own; the returned
  text need not match byte-for-byte except that it must be a usable stylesheet).
* `ResolveCir(dm, defs, cir, addSource, customXsl)` — tool spec §4.7 steps 4–7.
  Returns false (and changes nothing) when there is no custom XSLT and the type is
  unsupported, or the type node cannot be found; true otherwise. `addSource` adds the
  `repositorySourceDmIdent` (skipped for issue 3.0 objects, detected by an
  `idstatus` element; the "not for PMs" rule is the caller's). Note: the CIR document
  `cir` **is modified** (stripped by applicability).
* `IsCir(path)` — reads the file; true if it contains a `commonRepository`,
  `techRepository` or `techrep` element anywhere; false on read/parse error.

### 4.4 Definitions

* `DefineApplicValue(defs, ident, type, value, perDm, userDefined)` — finds the
  **last** child element with equal `applicPropertyIdent` and `applicPropertyType`.
  None: append `<assert applicPropertyIdent applicPropertyType applicPropertyValues
  userDefined="true|false" [perDm="true"]/>`. Existing: modification is allowed if
  `userDefined` is true or the existing record's `userDefined` is not `"true"`. If the
  record is single-valued and the new value differs (and allowed): the attribute is
  replaced by two `<value>` children (old, new). If list-valued: append `<value>`
  unless some child already has that text (or not allowed). Existing records keep
  their `perDm`/`userDefined` flags.
* `LoadApplicFromPct(defs, pct, product, perDm)` — tool spec §4.2; every accepted
  `assign` is defined with `userDefined: true`. Returns the number of assigns
  accepted (0 = no match).
* `ClearPerDmApplic(defs)` — removes every child element having a `perDm` attribute.

### 4.5 Other members

* `FlattenAlts(doc, fixAltsRefs)` — tool spec §4.11; the root element is replaced in
  place (prolog/DOCTYPE kept).
* `ResolveContainers(doc, defs, resolveRef, warn)` — tool spec §4.10. `resolveRef`
  maps a `dmRefIdent` node to the referenced document and its path, or null;
  `warn(path)` is called when a container does not resolve to exactly one ref. The
  container documents passed in are modified (annotations added, stripped).
* `AutoName(src, dm, dir, noIss)` — tool spec §4.13; returns the path (no directory
  prefix when `dir == "."`), the base name of `src` in `dir` for objects without a
  usable ident, or null for an unsupported type.
* `FindSourceIdent(inst)` — first `sourceDmIdent`, `sourcePmIdent` or `srcdmaddres`.
* `LoadApplicFromInst(defs, doc)` — for each `assert` inside the first `applic`
  descendant of every `identAndStatusSection` that has no `evaluate` ancestor with
  `andOr="or"`, and has non-empty ident, type and values:
  `DefineApplicValue(defs, ident, type, values, perDm: true, userDefined: false)`.
* `LoadSkillFromInst` — value of the first `skillLevel/@skillLevelCode` or
  `skill/@skill`, else null. `LoadSecFromInst` — first
  `security/@securityClassification` or `security/@class`, else null.
* `TakeCirsFromInst(doc)` — removes every `repositorySourceDmIdent` from `doc` and
  returns them (document order).
* `AddSource` (§4.8), `SetOrig` (§4.9), `SetSkill`, `SetApplic`, `SimplWholeApplic`,
  `InsertComment`, `CleanEntities` (§4.6), `FixAcronymsPre/Post` (§4.12),
  `Autocomplete` (§7.2.3), `RemoveEmptyPmEntries` (§7.2.4) — exactly as the tool
  spec sections cited. `SetApplic(doc, defs, napplics, text, combine)` writes only
  `userDefined="true"` records. `SimplWholeApplic(defs, doc, remTrue)` uses only
  records whose `userDefined` is not `"false"`.
* `GetWholeDmApplic` — first `dmStatus/applic` or `pmStatus/applic`.
  `CheckWholeDmApplic` — true if none, else `EvalApplicStmt(defs, applic, true)`.
  `IsDeleted` — issue type is `deleted` (tool spec §4.3 step 5).
  `CreateInstance(doc, defs, skills, securities, delete)` — the whole-object check of
  tool spec §4.3 step 5 (null skills/securities = no test).
* `BuildPropertiesReport` — tool spec §4.15: `readObject(path)` returning null skips
  the path; `findAct` is called only for non-standalone methods, `findCct`/`findPct`
  only when an ACT was found. Returns the sorted report document.

### 4.6 Error behaviour

No member throws for "not found" conditions; they do nothing or return null/false.
Malformed stylesheets (custom CIR XSLT) propagate the XSLT engine's exception.
`InsertComment` at the document node of a document that has an XML declaration
throws `InvalidOperationException` (the tool does not catch it — tool spec §8.5).

## 5. Test scenarios (libs1kd parity)

Captured with a small harness over the original library:
`specs/examples/instance-library/NN-*/` — each has the input, `call.txt` (the call
made) and `expected.stdout` (the result serialised by the shared serialiser, no
trailing newline).

1. **test_instance** (`01`–`04`): the libs1kd fixture `test.xml` (two annotations,
   `app-A` = version A, `app-B` = version B; paras `A` (app-A), `B` (app-B), `C`, `D`)
   filtered with `version:prodattr=A`:
   * Default: `B` para removed, group and `applicRefId="app-A"` kept.
   * Reduce: group removed, `A` para loses `applicRefId`.
   * Simplify: same as Reduce for this fixture.
   * Prune: group removed but `A` keeps `applicRefId="app-A"` (dangling).
   * In every mode the `B` para is gone and the input document still has it.
2. **test_instance_2** (`09`): `<root/>` filtered → `<?xml version="1.0"
   encoding="utf-8"?><root />`.
3. Empty definitions (`10`): an identical copy.
4. Richer fixture (`05`–`08`, same file as the tool examples): shows the table in
   §4.1 — notably Simplify keeps `version="A" and climate="hot"` intact and reduces
   `B or hot` to `hot`, while Prune reduces both to `hot` and leaves three dangling
   references (`app-A`, `app-AB`, `app-A-dup`).
5. `Filter` on a document with only `inlineapplics` → unchanged copy.
6. `LoadApplicFromPct(defs, pct, "prod-A")` with a PCT whose `prod-A` assigns
   `version=A` → returns 1; `defs` gets `<assert applicPropertyIdent="version"
   applicPropertyType="prodattr" applicPropertyValues="A" userDefined="true"/>`.
7. `LoadApplicFromInst` on an instance whose `dmStatus/applic` asserts version A →
   a `version` record with value `A`, `userDefined="false"`, `perDm="true"`.
8. `AutoName("ignored.XML", dm, ".", false)` for a DM `EX-A-00-00-00-00A-040A-D`,
   issue 002-01, en-CA → `DMC-EX-A-00-00-00-00A-040A-D_002-01_EN-CA.XML`.
9. `SetOrig` on issue 3.0 `<dmodule><idstatus><status><rpc>OLD</rpc></status></idstatus></dmodule>`
   with `12345/Company|67890/Partner` → a new `<orig origname="Company">12345</orig>`
   immediately after `<rpc rpcname="Partner">67890</rpc>`.
10. `FlattenAlts(doc, false)` on a doc with a one-child `figureAlts id="fig-1"` and a
    two-child `multimediaAlts` → `<figure id="fig-1" …>`, multimediaAlts kept.
