# Core: the Metadata library

Reading and writing named metadata items ("keys") on CSDB objects. This is the engine
behind `s1kd metadata` (`specs/tools/metadata.md` covers the command line: option
parsing, listing formats, `-w`/`-W` conditions, `-c` files, `-e`/`-F`, the file-system keys
`path`, `format`, `modified`, exit codes and messages). It is upstream
`s1kd-metadata.c`'s `metadata[]` table and its `show_*`/`edit_*`/`create_*` functions.
Namespace `S1kdTools`.

---

## 1. API

```
public sealed record MetadataKey(string Name, string XPath, string Description, bool Editable);

public static class Metadata
{
    public const string DefaultDateFormat = "%Y-%m-%d";
    public static readonly IReadOnlyList<MetadataKey> Keys;
    public static readonly IReadOnlyList<string> IcnKeys;          // code, issueNumber, securityClassification, type

    public static bool    IsKnown(string name);
    public static string? Get(XmlDocument doc, string key);
    public static string? Get(XmlDocument doc, string key, string? dateFormat);
    public static bool    HasNode(XmlDocument doc, string key);
    public static string? GetConditionContent(XmlDocument doc, string key, string? dateFormat);
    public static bool    Set(XmlDocument doc, string key, string value);
    public static string? GetIcn(string fileName, string key);
    public static string  Strftime(string fmt, DateTime t);
}
```

- `Keys` — the 72 keys of §3 in table order (the order `metadata -H` lists them in).
  `Name`, `Description` (exactly the `-H` text) and `Editable` are observable; `XPath` is the
  locator (§2.1) as an XPath 1.0 string — any expression with the same meaning will do, it is
  not printed by any tool.
- `IsKnown(name)` — `name` is one of the 72 (case-sensitive). The file-system keys `path`,
  `format`, `modified` are **not** keys of this library (the CLI handles them).
- `Get` — the value, or **null** when the key's node is absent or the value cannot be formed.
  Unknown key → `ArgumentException` (`Unknown metadata key: <key>`).
- `Get(doc, key, dateFormat)` — as `Get`, with `dateFormat` (strftime, §5) used by
  `issueDate`; null means the default `%Y-%m-%d`. Other keys ignore it. The format is
  per-call (thread-local in the original).
- `HasNode` — whether the key's locator finds a node (used when listing all keys: a key is
  listed only if its node exists, even when its value comes out empty). Unknown key → false.
- `GetConditionContent` — the string a `-w`/`-W` condition compares against (§6). Unknown
  key or absent node → null.
- `Set` — apply a value. True when applied. Unknown key → `ArgumentException`. If the node is
  present, run the key's *edit* rule; if absent, run its *create* rule; a key with neither, or
  whose rule rejects the value, returns false. The document is modified in place; the caller
  saves it.
- `GetIcn(fileName, key)` — keys derivable from an ICN file name (§7).
- `Strftime` — §5.

## 2. The engine

### 2.1 Locating

Each key has a *locator*: one or more alternative node patterns (the modern Issue 4.x+
form and the legacy Issue 2.x/3.0 SGML-derived form, sometimes others). The node used is
the **first node in document order** matching **any** alternative. If that node is an
attribute, its **owner element** is used instead; if it is a text node, its parent element.
The resulting element is handed to the key's *show* (get) or *edit* (set) rule, which looks
at the element's (local) name to decide which form it is dealing with.

Because "first in document order" is global, patterns like "any element with an `assyCode`
attribute" normally find the object's own identification (the `identAndStatusSection`
comes first) but would find a reference's code in a document that lacked its own.

Notation below: "**first** `X`" = the first element named `X` anywhere; "**first** `@a`" = the
first element anywhere carrying attribute `a`; alternatives are joined with "or" and are
resolved together by document order.

### 2.2 Rule vocabulary

- *attr a* — show: the value of attribute `a` of the element, `""` if absent. edit: set `a`
  (creating it if needed).
- *text* — show: the element's text content (all descendant text concatenated). edit: replace
  the element's content with one text node holding the value.
- *legacy-element-or-attr* — "if the element is the legacy element `e`, use *text*; otherwise
  *attr a*". Written `e`→text / *attr a*.

## 3. The key table

72 keys. "≤3.0" is the legacy form. **E** = editable (has an edit or a create rule; this is
`MetadataKey.Editable`). "Create" describes what `Set` does when the node is absent.
Descriptions are the exact `-H` strings.

### 3.1 Identification codes

| key | description | located at (4.x / ≤3.0) | show | edit | E | create |
|---|---|---|---|---|---|---|
| `modelIdentCode` | Model identification code | first `@modelIdentCode` or `modelic` | `modelic`→text / attr | same | E | – |
| `systemDiffCode` | System difference code | first `@systemDiffCode` or `sdc` | `sdc`→text / attr | same | E | – |
| `systemCode` | System code | first `@systemCode` or `chapnum` | `chapnum`→text / attr | same | E | – |
| `subSystemCode` | Subsystem code | first `@subSystemCode` or `section` | `section`→text / attr | same | E | – |
| `subSubSystemCode` | Subsubsystem code | first `@subSubSystemCode` or `subsect` | `subsect`→text / attr | same | E | – |
| `assyCode` | Assembly code | first `@assyCode` or `subject` | `subject`→text / attr | same | E | – |
| `disassyCode` | Disassembly code | first `@disassyCode` or `discode` | `discode`→text / attr | same | E | – |
| `disassyCodeVariant` | Disassembly code variant | first `@disassyCodeVariant` or `discodev` | `discodev`→text / attr | same | E | – |
| `infoCode` | Information code | first `@infoCode` or `incode` | `incode`→text / attr | same | E | – |
| `infoCodeVariant` | Information code variant | first `@infoCodeVariant` or `incodev` | `incodev`→text / attr | same | E | – |
| `itemLocationCode` | Item location code | first `@itemLocationCode` or `itemloc` | `itemloc`→text / attr | same | E | – |
| `learnCode` | Learn code | first `@learnCode` | attr `learnCode` | attr | E | – |
| `learnEventCode` | Learn event code | first `@learnEventCode` | attr `learnEventCode` | attr | E | – |
| `pmIssuer` | Issuing authority of the PM | first `@pmIssuer` or `pmissuer` | `pmissuer`→text / attr | same | E | – |
| `pmNumber` | PM number | first `@pmNumber` or `pmnumber` | `pmnumber`→text / attr | same | E | – |
| `pmVolume` | Volume of the PM | first `@pmVolume` or `pmvolume` | `pmvolume`→text / attr | same | E | – |
| `senderIdent` | Issuing authority | first `@senderIdent` or `sendid` | `sendid`→text / attr | same | E | – |
| `receiverIdent` | Receiving authority | first `@receiverIdent` or `recvid` | `recvid`→text / attr | same | E | – |
| `yearOfDataIssue` | Year of data issue | first `@yearOfDataIssue` or `diyear` | `diyear`→text / attr | same | E | – |
| `seqNumber` | Sequence number | first `@seqNumber` or `seqnum` | `seqnum`→text / attr | same | E | – |
| `dmCode` | Data module code | first `dmCode` or `avee` | DM code (§4.1) | §4.1 | E | – |
| `pmCode` | Publication module code | first `pmCode` or `pmc` | PM code (§4.2) | §4.2 | E | – |
| `commentCode` | Comment code | first `commentCode` or `ccode` | comment code (§4.3) | – | | – |
| `ddnCode` | Data dispatch note code | first `ddnCode` or `ddnc` | DDN code (§4.3) | – | | – |
| `dmlCode` | Data management list code | first `dmlCode` or `dmlc` | DML code (§4.3) | – | | – |
| `code` | CSDB object code | first of `dmCode`, `avee`, `pmCode`, `pmc`, `commentCode`, `ccode`, `ddnCode`, `ddnc`, `dmlCode`, `dmlc` | by element name: dmCode/avee → DM code; pmCode/pmc → PM code; commentCode/ccode → comment; ddnCode/ddnc → DDN; dmlCode/dmlc → DML | DM or PM code only; for any other element edit **fails** | E | – |
| `act` | ACT data module code | first `dmCode` inside `applicCrossRefTableRef/dmRef/dmRefIdent` | DM code | DM code | E | §3.6 |
| `brex` | BREX data module code | first `dmCode` inside `brexDmRef/dmRef/dmRefIdent`, or `avee` inside `brexref/refdm` | DM code | DM code | E | – |
| `sourceDmCode` | Source DM code | first `dmCode` child of `sourceDmIdent`, or `avee` in `srcdmaddres/dmc` | DM code | DM code | E | – |
| `sourcePmCode` | Source PM code | first `pmCode` child of `sourcePmIdent` | PM code | PM code | E | – |

### 3.2 Issue, language, dates

| key | description | located at | show | edit | E |
|---|---|---|---|---|---|
| `issueNumber` | Issue number (NNN) | `issueInfo` with `@issueNumber`, or `issno` with `@issno` | attr `issueNumber`, else attr `issno` | **always** sets `issueNumber` (even on a legacy `issno`, adding a 4.x attribute; same upstream) | E |
| `inWork` | Inwork issue number (NN) | `issueInfo` with `@inWork`, or **any** `issno` | attr `inWork`, else `inwork`, else `00` | always sets `inWork` (same upstream) | E |
| `issueInfo` | Issue info (NNN-NN) | first `issueInfo` or `issno` | `<issueNumber or issno>-<inWork or inwork, default 00>`; a missing issue number gives `-00` | – | |
| `issueType` | Issue type (new, changed, deleted...) | `dmStatus` or `pmStatus` with `@issueType`, or `issno` with `@type` | `issno`→ attr `type` / attr `issueType` | same | E |
| `languageIsoCode` | Language ISO code (en, fr, es...) | `language` with `@languageIsoCode` or `@language` | attr `languageIsoCode` if present, else `language` | same choice | E |
| `countryIsoCode` | Country ISO code (CA, US, GB...) | `language` with `@countryIsoCode` or `@country` | attr `countryIsoCode` if present, else `country` | same choice | E |
| `language` | Language and country ISO codes (en-CA, en-US, fr-FR, ...) | first `language` | `<languageIsoCode or language>-<countryIsoCode or country>` (each `""` if missing) | – | |
| `issueDate` | Issue date of the CSDB object | first `issueDate` or `issdate` | §5: attributes `year`, `month`, `day` parsed as integers and formatted with the date format; **null** if any is missing/non-numeric or the date is invalid (e.g. month 13) | §5 | E |
| `issue` | Issue of S1000D | the root element | §4.4 | §4.4 | E |
| `schema` | S1000D schema name | the root element | §4.4 | – | |
| `schemaUrl` | XML schema URL | the root element | §4.4 | §4.4 | E |
| `type` | Name of the root element of the document | the root element | its qualified name (`dmodule`, `pm`, `comment`, `ddn`, `dml`, `icnMetadataFile`, …) | – | |
| `url` | URL of the document | the document | **always null** in the library (listed by `-H`; shows as empty) | – | |

### 3.3 Titles and names

| key | description | located at | show | edit | E | create |
|---|---|---|---|---|---|---|
| `techName` | Technical name of a data module | first `techName` or `techname` | text | text | E | – |
| `infoName` | Information name of a data module | first `infoName` or `infoname` | text | text; **empty value removes the element** | E | new `infoName` (or `infoname` when the found technical name is `techname`) inserted right after the first `techName`/`techname`; fails if there is none |
| `infoNameVariant` | Information name variant of a data module | first `infoNameVariant` | text | as infoName (empty removes) | E | new `infoNameVariant` right after the first `infoName` (4.x name only); fails if none |
| `title` | Title of a CSDB object | first of `dmTitle`, `dmtitle`, `pmTitle`, `pmtitle`, `commentTitle`, `ctitle`, `icnTitle` | for `dmTitle`/`dmtitle`: text of its first `techName`/`techname` (or `""`), then if it has an `infoName`/`infoname`: ` - <info>`, then if it also has `infoNameVariant`: `, <variant>`. Others: text | – | | – |
| `pmTitle` | Title of a publication module | first `pmTitle` or `pmtitle` | text | text | E | – |
| `shortPmTitle` | Short title of a publication module | first `shortPmTitle` | text | text | E | – |
| `commentTitle` | Title of a comment | first `commentTitle` or `ctitle` | text | text | E | new `commentTitle` right after the first `issueDate` inside `commentAddressItems`; fails if none |
| `icnTitle` | Title of an IMF | first `icnTitle` inside `imfAddressItems` | text | text | E | – |

### 3.4 Status

| key | description | located at | show | edit | E | create |
|---|---|---|---|---|---|---|
| `securityClassification` | Security classification (01, 02...) | `security` with `@securityClassification` or `@class` | the attribute that exists (4.x preferred) | same | E | – |
| `responsiblePartnerCompany` | Name of the RPC | first `enterpriseName` child of `responsiblePartnerCompany`, or `rpc` with `@rpcname` | `rpc` → attr `rpcname`; else text of `enterpriseName` | same | E | on the first `responsiblePartnerCompany` (or `rpc`): `rpc` → set `rpcname`; else append a new `enterpriseName` child holding the value; fails if neither exists |
| `responsiblePartnerCompanyCode` | NCAGE code of the RPC | `responsiblePartnerCompany` with `@enterpriseCode`, or an `rpc` with non-empty text | `rpc` → text; else attr `enterpriseCode` | same | E | on the first `rpc`/`responsiblePartnerCompany`: `rpc` → text; else set `enterpriseCode` |
| `originator` | Name of the originator | as RPC with `originator`/`orig`/`origname` | as RPC | as RPC | E | as RPC |
| `originatorCode` | NCAGE code of the originator | as RPC code with `originator`/`orig` | as RPC code | as RPC code | E | as RPC code |
| `applic` | Whole data module applicability | first `simplePara` in `applic/displayText`, or `p` in `applic/displaytext` | text | text | E | – |
| `authorization` | Authorization for a DDN | first `authorization` or `authrtn` | text | text | E | – |
| `skillLevelCode` | Skill level code of the data module | `skillLevel` with `@skillLevelCode` in `dmStatus`, or `skill` with `@skill` in `status` | `skill` → attr `skill`; else `skillLevelCode` | same | E | §3.6 |
| `qualityAssurance` | Quality assurance status | first `qualityAssurance` or `qa` | `secondVerification` if it has a `secondVerification`/`secver` child; else `firstVerification` if it has a `firstVerification`/`firstver` child; else `unverified` | – | | – |
| `firstVerificationType` | First verification type | `firstVerification` with `@verificationType`, or `firstver` with `@type` | 4.x → `verificationType`; legacy → `type` | value `unverified`: remove **all** children of the parent QA element and add an empty `unverified` (or `unverif` for legacy); else set the attribute | E | §3.6 |
| `secondVerificationType` | Second verification type | `secondVerification`/`secver` likewise | likewise | value `unverified`: remove the second-verification element; else set the attribute | E | §3.6 |
| `reasonForUpdate` | Reason for update | first `reasonForUpdate` or `rfu` | text of its first `simplePara` or `p` child (null if none) | text of that child (fails if none) | E | §3.6 |
| `remarks` | General remarks | first `remarks` that is a child of `dmStatus`, `status`, `pmStatus`, `pmstatus`, `commentStatus`, `dmlStatus`, `ddnStatus`, `scormContentPackageStatus` or `imfStatus` | as reasonForUpdate | as reasonForUpdate | E | §3.6 |
| `commentPriority` | Priority code of a comment | `commentPriority` with `@commentPriorityCode`, or `priority` with `@cprio` | `priority` → `cprio`; else `commentPriorityCode` | same | E | – |
| `commentResponse` | Response type of a comment | `commentResponse` with `@responseType`, or `response` with `@rsptype` | `response` → `rsptype`; else `responseType` | same | E | – |
| `commentType` | Type of a comment | first `@commentType`, or `ctype` with `@type` | `ctype` → `type`; else `commentType` | same | E | – |

### 3.5 Source identification

| key | description | located at | show | edit | E |
|---|---|---|---|---|---|
| `source` | Full source DM or PM identification | first `sourceDmIdent`, `sourcePmIdent` or `srcdmaddres` | §4.5 | – | |
| `sourceIssueNumber` | Source DM or PM issue number | `issueInfo/@issueNumber` in `sourceDmIdent`/`sourcePmIdent`, or `issno/@issno` in `srcdmaddres` | as issueNumber | as issueNumber | E |
| `sourceInWork` | Source DM or PM inwork issue number | `issueInfo/@inWork` there, or any `issno` in `srcdmaddres` | as inWork | as inWork | E |
| `sourceLanguageIsoCode` | Source DM or PM language ISO code | `language/@languageIsoCode` there, or `language/@language` in `srcdmaddres` | as languageIsoCode | same | E |
| `sourceCountryIsoCode` | Source DM or PM country ISO code | likewise for country | as countryIsoCode | same | E |

### 3.6 Create rules not described inline

- **`act`** (no ACT reference yet): find the first `originator` child of `dmStatus`; if none,
  fail. Insert after it `applicCrossRefTableRef/dmRef/dmRefIdent/dmCode` (four new elements, no
  attributes) and apply the DM-code edit to the new `dmCode`. **Bug:** if the value is not a
  valid DM code, the empty reference structure is left inserted and `Set` still returns true
  (the edit's failure is ignored).
- **`skillLevelCode`**: find the **last** element in the document that is a `qualityAssurance`,
  `qa`, `systemBreakdownCode`, `sbc`, `functionalItemCode`, `fic`, a `functionalItemRef` child of
  `dmStatus` or an `ein` child of `status`. Insert after it `<skill skill="v"/>` if its parent is
  `status` (Issue 3.0), else `<skillLevel skillLevelCode="v"/>`. Fail if none.
- **`firstVerificationType`**: if the value is not `tabtop`, `onobject` or `ttandoo`, do
  nothing and return **true**. Otherwise find the first `unverified` or `unverif` element (fail
  if none) and replace it with `<firstVerification verificationType="v"/>` (or `<firstver
  type="v"/>`).
- **`secondVerificationType`**: same value test (other values: nothing, true). Find the first
  `firstVerification`/`firstver` (fail if none) and insert after it
  `<secondVerification verificationType="v"/>` (or `<secver type="v"/>`).
- **`remarks`**: take the **last** element in the document that is a child element of a
  `dmStatus`, `status`, `pmStatus`, `pmstatus`, `commentStatus`, `ddnStatus`, `dmlStatus` or
  `scormContentPackageStatus`; insert after it `<remarks><p>v</p></remarks>` if that parent is
  `status` or `pmstatus`, else `<remarks><simplePara>v</simplePara></remarks>`. (Note
  `imfStatus` is searched when reading but not when creating.) Fail if none.
- **`reasonForUpdate`**: as remarks, but the anchor is the last such child that is **not** a
  `productSafety` or `remarks` element, and the new element is `rfu` (`status`/`pmstatus`
  parent) or `reasonForUpdate`, containing `p` or `simplePara`.

New elements are created in no namespace, with no whitespace around them.

## 4. Code formats

### 4.1 Data module code (`dmCode`, `act`, `brex`, `sourceDmCode`, `code`)

**Show.** From a 4.x `dmCode` element's attributes `modelIdentCode`, `systemDiffCode`,
`systemCode`, `subSystemCode`, `subSubSystemCode`, `assyCode`, `disassyCode`,
`disassyCodeVariant`, `infoCode`, `infoCodeVariant`, `itemLocationCode` (and optionally
`learnCode`, `learnEventCode`); or from a legacy `avee` element's children `modelic`, `sdc`,
`chapnum`, `section`, `subsect`, `subject`, `discode`, `discodev`, `incode`, `incodev`,
`itemloc` (text). If any of the eleven is missing → **null**. Format, without a `DMC-` prefix:

```
MIC-SDC-SC-SSCSSSC-AC-DCDCV-ICICV-ILC            e.g. S1KDPDF-A-00-00-00-00A-040A-D
MIC-SDC-SC-SSCSSSC-AC-DCDCV-ICICV-ILC-LCLEC      when both learnCode and learnEventCode exist
```

i.e. subsystem and subsubsystem are concatenated, disassembly code and variant, information
code and variant likewise.

**Edit.** An optional leading `DMC-` is removed. The rest must match **as a whole**:

| field | length | characters |
|---|---|---|
| model ident code | 1–14 | anything but `-` |
| `-` system difference code | 1–4 | not `-` |
| `-` system code | 1–3 | not `-` |
| `-` subsystem, subsubsystem | exactly 1 + 1 | any |
| `-` assembly code | 1–4 | not `-` |
| `-` disassembly code + variant | exactly 2 + 1–3 | 2 any, then not `-` |
| `-` information code + variant | exactly 3 + 1 | any |
| `-` item location code | exactly 1 | any |
| optionally `-` learn code + learn event code | exactly 3 + 1 | any |

No match → the edit fails (false). On a `dmCode`: all eleven attributes set; `learnCode`/
`learnEventCode` set only when the learn part was given (existing ones are **not** removed when
it is absent). On a legacy `avee`: the text of each child element is replaced; a missing child is
skipped silently; learn codes are ignored.

### 4.2 Publication module code (`pmCode`, `sourcePmCode`, `code`)

**Show**: `MIC-ISSUER-NUMBER-VOLUME` from `pmCode` attributes `modelIdentCode`, `pmIssuer`,
`pmNumber`, `pmVolume`, or legacy `pmc` children `modelic`, `pmissuer`, `pmnumber`, `pmvolume`;
null if any is missing. **Edit**: optional `PMC-` removed; must match whole:
model ident code 1–14 non-`-`, `-` issuer 1–5 non-`-`, `-` number 1–5 non-`-`, `-` volume 1–2 of
any character. Then set the four attributes (or child texts).

### 4.3 Comment, DDN and DML codes (read-only)

| key | format | 4.x sources | legacy sources |
|---|---|---|---|
| commentCode | `MIC-SENDER-YEAR-SEQ-TYPE` | `commentCode` attrs `modelIdentCode`, `senderIdent`, `yearOfDataIssue`, `seqNumber`, `commentType` | `ccode` children `modelic`, `sendid`, `diyear`, `seqnum`, `ctype/@type` |
| ddnCode | `MIC-SENDER-RECEIVER-YEAR-SEQ` | `ddnCode` attrs `modelIdentCode`, `senderIdent`, `receiverIdent`, `yearOfDataIssue`, `seqNumber` | `ddnc` children `modelic`, `sendid`, `recvid`, `diyear`, `seqnum` |
| dmlCode | `MIC-SENDER-TYPE-YEAR-SEQ` | `dmlCode` attrs `modelIdentCode`, `senderIdent`, `dmlType`, `yearOfDataIssue`, `seqNumber` | `dmlc` children `modelic`, `sendid`, `dmltype/@type`, `diyear`, `seqnum` |

Null if any part is missing. (For DDN/DML each part may come from the attribute or the legacy
child, whichever exists.)

### 4.4 Schema and issue

The schema URL is the root element's `xsi:noNamespaceSchemaLocation` (XML Schema instance
namespace), or, if that is empty, an un-namespaced attribute called `noNamespaceSchemaLocation`.

- `schemaUrl` show: that URL, `""` if none. Edit: set the **namespaced**
  `xsi:noNamespaceSchemaLocation` to the value.
- `schema`: the URL's last `/`-separated segment with everything from its **last** `.` removed
  (`…/descript.xsd` → `descript`); null if there is no URL.
- `issue` show: the first match in the URL of `S1000D_<digits>-<digits>`, as `<d>.<d>`
  (`S1000D_4-2` → `4.2`, `S1000D_4-0-1` → `4.0`); null if no URL or no match.
  **Bug:** Issue 6 and 7 URLs (`S1000D_6`, `S1000D_7`) have no hyphen, so `issue` is null (the
  key is still listed, with an empty value). Confirm: put `S1000D_6` in a schema URL and run
  `s1kd-oracle metadata -n issue`.
- `issue` edit: requires a URL whose end is a file name ending in `.xsd` (else false); the value
  must be one of `2.0 2.1 2.2 2.3 3.0 4.0 4.1 4.2 5.0 6 7` (else false — the CLI reports
  `Invalid value for issue: <v>`). The URL becomes
  `http://www.s1000d.org/S1000D_<v with . → ->/xml_schema_flat/<file>.xsd` (`6` → `S1000D_6`),
  written to whichever attribute held it. Only the URL changes — the document is not converted.

### 4.5 `source`

From the source identification element: its code element (first `dmCode`, `pmCode` or `dmc/avee`
child), its `issueInfo`/`issno` child and its `language` child; null if any is missing. Format
`DMC-<DM code>_<issueNumber>-<inWork>_<language>-<country>` or `PMC-<PM code>_…` (when the code
element is `pmCode`), using the show rules of §3.2 (inWork defaults to `00`); the language and
country are as stored (no case change). A code that cannot be formed contributes `""`.

## 5. Dates

`Strftime(fmt, t)` — a strftime subset, culture-invariant (English names):

| spec | output | spec | output |
|---|---|---|---|
| `%Y` | year, 4 digits | `%H` `%M` `%S` | hour/minute/second, 2 digits |
| `%y` | year mod 100, 2 digits | `%I` | 12-hour clock 01–12 |
| `%m` | month 01–12 | `%p` | `AM`/`PM` |
| `%d` | day 01–31 | `%j` | day of year 001–366 |
| `%e` | day, space-padded to 2 | `%B` `%b` `%h` | `March`, `Mar`, `Mar` |
| `%F` | `%Y-%m-%d` | `%A` `%a` | `Tuesday`, `Tue` |
| `%T` | `%H:%M:%S` | `%%` `%n` `%t` | `%`, newline, tab |

Any other specifier is copied literally with its `%` (`%Q` → `%Q`); a `%` at the very end is
copied. Example: `%d %B %Y (%a) %j %Q` on 2026-03-17 → `17 March 2026 (Tue) 076 %Q`.
(Upstream uses the C library's strftime, which supports more specifiers and locale names.)

`issueDate` edit: the value must **start** with `Y-M-D` where Y has 1–4 digits and M, D 1–2
digits (anything after is ignored: `2026-03-17T10:00` is accepted); the digit strings are written
**as given** to `year`, `month`, `day` (no zero-padding: `2026-3-5` writes `month="3"`). No
match → false. The date is not validated.

## 6. Condition content (`GetConditionContent`)

For the keys `act`, `brex`, `code`, `commentCode`, `dmCode`, `ddnCode`, `dmlCode`, `issue`,
`issueDate`, `issueInfo`, `language`, `pmCode`, `qualityAssurance`, `reasonForUpdate`, `remarks`,
`schema`, `sourceDmCode`, `sourcePmCode` it is the shown value (§3–5, `issueDate` with the given
format). For every other key it is the **text content of the located element**.

**Bug:** for keys located through an attribute, the located element is the attribute's owner, so
the condition compares against that element's text — usually empty — rather than the attribute
value. `s1kd-oracle metadata -w issueNumber -v 001 -n techName DM.XML` matches nothing (exit 8),
while `-w issueNumber -v ""` matches. Upstream compared the attribute value. The clean room
should reproduce this for parity or record a deliberate fix (and tell the spec owner).

## 7. ICN file names (`GetIcn`)

Only the base name of `fileName` is used (directories stripped). Keys (`IcnKeys`):

| key | value | example for `ICN-S1000DBIKE-AAA-D000000-0-U8025-00555-A-001-01.PNG` |
|---|---|---|
| `type` | always `icn` | `icn` |
| `code` | everything before the first `.` (whole name if none) | `ICN-S1000DBIKE-AAA-D000000-0-U8025-00555-A-001-01` |
| `securityClassification` | after the last `-` up to the next `.` (or the end); null if no `-` | `01` |
| `issueNumber` | the 3 characters ending just before the last `-` — precisely, from (last `-` − 3) up to the first `-` at or after that point; null if the last `-` is at index < 3 or no such `-` | `001` |

Any other key → null. No check that the name really is an ICN.

## 8. Issue differences in one place

The library never asks which issue a document is; it dispatches on element names. Forms:

- **Issue 4.0 and later** (4.0, 4.0.1, 4.1, 4.2, 5.0, 6, 7): codes and statuses in attributes
  (`dmCode/@…`, `issueInfo/@issueNumber`, `language/@languageIsoCode`,
  `security/@securityClassification`, `dmStatus/@issueType`), names in elements
  (`responsiblePartnerCompany/enterpriseName`), verification `firstVerification/@verificationType`,
  paragraphs `simplePara`.
- **Issue 3.0 and earlier** (2.x, 3.0): codes as child elements of `avee`/`pmc`/`ccode`/`ddnc`/
  `dmlc`, `issno/@issno|@inwork|@type`, `language/@language|@country`, `security/@class`,
  `rpc/@rpcname` with the code as text, `firstver/@type`, `skill/@skill`, `p` paragraphs,
  `issdate`, `techname`/`infoname`, `dmtitle`, `pmtitle`, `ctitle`, `displaytext/p`, `rfu`,
  `authrtn`.
- Issue 6/7 differ from 4.x/5.0 only in the schema URL form (see the `issue` bug, §4.4).

## 9. Test scenarios

Use `samples/datasets/pdfdiff-demo/csdb/DMC-S1KDPDF-A-00-00-00-00A-040A-D_EN-CA.XML` (Issue 4.2 DM)
and the Issue 3.0 BREX `specs/s1000d/default-brex/DMC-AE-A-04-10-0301-00A-022A-D_003-00.XML`.

1. 4.2 DM: `dmCode` = `code` = `S1KDPDF-A-00-00-00-00A-040A-D`; `issueInfo` `001-00`; `language`
   `en-CA`; `issue` `4.2`; `schema` `descript`; `title` `Hydraulic power system - General
   description`; `qualityAssurance` `unverified`; `issueDate` `2026-03-17`; `type` `dmodule`;
   `applic` `All aircraft`. Full listing: `s1kd-oracle metadata <DM>`.
2. 3.0 BREX: `dmCode` `AE-A-04-10-0301-00A-022A-D`; `brex` the same; `issueType` `changed`;
   `securityClassification` `01`; `responsiblePartnerCompany` `SIOM`;
   `responsiblePartnerCompanyCode` `SF815`; `qualityAssurance` `firstVerification`;
   `firstVerificationType` `tabtop`; `reasonForUpdate` = text of the first `p` in `rfu`;
   `issue` `3.0`; `applic` absent (its `displaytext` has no `p`).
3. `Get(doc, "learnCode")` on a DM without one → null; `HasNode` false.
4. `Set techName "X"` → techName text `X`. `Set issueNumber "002"`. `Set securityClassification "02"`.
5. `Set dmCode "DMC-X-A-00-00-00-00A-040A-D-H30C"` → all attributes incl. `learnCode="H30"`,
   `learnEventCode="C"`; `Set dmCode "bad"` → false, document unchanged.
6. `Set issueDate "2026-06-25"` → `year="2026" month="06" day="25"`; `"June 25"` → false.
   `Get(doc,"issueDate","%d.%m.%Y")` → `25.06.2026`; `%j` → `176`; `%y` → `26`;
   `Strftime("100%%")` → `100%`; `Strftime("%Q-%Y")` → `%Q-2026`.
7. `Set firstVerificationType "unverified"` on a DM with first+second verification → QA contains
   only `<unverified />`. `Set firstVerificationType "tabtop"` on an unverified DM → `unverified`
   replaced by `<firstVerification verificationType="tabtop" />`; then `Set
   secondVerificationType "onobject"` adds `secondVerification` after it.
8. `Set schemaUrl` to a 4.1 URL then `Get issue` → `4.1`; `Set issue "5.0"` → URL
   `http://www.s1000d.org/S1000D_5-0/xml_schema_flat/descript.xsd`; `Set issue "9.9"` → false.
9. On a DM without `infoName`: `Set infoName "Desc"` creates it right after `techName`;
   `Set infoName ""` on a DM with one removes it.
10. On a DM whose `originator` has only `@enterpriseCode`: `Set originator "ACME"` appends
    `<enterpriseName>ACME</enterpriseName>`; same for `responsiblePartnerCompany`.
11. `Set remarks "R"` on a 4.x DM without remarks → `<remarks><simplePara>R</simplePara></remarks>`
    after the last child of `dmStatus`; `Set reasonForUpdate "U"` → `reasonForUpdate` after the last
    child that is not `productSafety`/`remarks`.
12. `Set skillLevelCode "sk01"` → `<skillLevel skillLevelCode="sk01" />` after `qualityAssurance`
    (or the later of `systemBreakdownCode`/`functionalItemCode`/`functionalItemRef`).
13. `Set title "x"`, `Set issueInfo "x"`, `Set language "x"` → false (read-only).
    `Set commentTitle` on a DM → false (no create anchor).
14. Legacy: on the 3.0 BREX `Set modelIdentCode "ZZ"` replaces the text of the first `modelic`
    (the one in the DM's own `avee`); `Set issueNumber "004"` adds `issueNumber="004"` to `issno`
    and leaves `issno="003"` (so `Get issueNumber` still returns `004` because the 4.x attribute
    is preferred).
15. `GetIcn`: see §7 table; `GetIcn("dir/sub/ICN-…-001-01.PNG","code")` strips the directories;
    unknown key → null.
16. `GetConditionContent(doc,"issueInfo",null)` → `001-00` (composite); `(doc,"techName",null)` →
    the techName text; `(doc,"issueNumber",null)` → `""` (§6 bug); missing node → null.
17. Keys: 72 unique names; editable = all but `commentCode`, `ddnCode`, `dmlCode`, `issueInfo`,
    `language`, `qualityAssurance`, `schema`, `source`, `title`, `type`, `url` (61 editable,
    as `s1kd-oracle metadata -H -E | wc -l` shows).
18. Issue 6 URL → `issue` null (§4.4 bug).
