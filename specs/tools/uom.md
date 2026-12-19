# s1kd-uom — convert and preformat units of measure in quantity data

Version string: `s1kd-uom (s1kd-tools) 1.20.0`

## 1. Purpose

`uom` converts the values of S1000D quantity markup (`quantity`,
`quantityGroup`, `quantityValue`, `quantityTolerance`, and Issue 3.0 `qty`,
`qtygrp`, `qtyvalue`, `qtytolerance`) from one unit of measure to another using a
table of conversion formulas (`.uom`), optionally adding the converted quantity
after the original (`-d`), and can *preformat* quantities into plain display text
(`-p`) using a display table (`.uomdisplay`).

## 2. Synopsis and options

```
s1kd uom [-dflqv,.h?] [-D <fmt>] [-F <fmt>] [-u <uom> -t <uom> [-e <expr>] [-F <fmt>] ...]
         [-p <fmt> [-P <path>]] [-s <name>|-S <path> ...] [-U <path>] [<object>...]
```

Parsing: exact match per argument, **no bundling**. Unknown option: stderr
`s1kd-uom: ERROR: Unknown option: <arg>`, exit 2. Missing value:
`s1kd-uom: ERROR: -u requires an argument` (short letter), exit 2. Options are
processed left to right and **order matters** for `-u/-t/-e/-F`.

| option | arg | effect |
|---|---|---|
| `-D`, `--duplicate-format` | `<fmt>` | Format around duplicate quantities (implies `-d`; first `-D` wins). |
| `-d`, `--duplicate` | | Keep the original and add the converted quantity after it (§4.4). |
| `-e`, `--formula` | `<expr>` | Formula for the current `-u` conversion. Before any `-u`: error (below), exit 2. |
| `-F`, `--format` | `<fmt>` | Number format: after a `-u`, for that conversion; before any `-u`, the global default. (Later global `-F` overrides earlier.) |
| `-f`, `--overwrite` | | Overwrite input files (not stdin). |
| `-h`, `-?`, `--help` | | Help, exit 0. |
| `-l`, `--list` | | Operands (or stdin) are lists of objects. |
| `-P`, `--uomdisplay` | `<path>` | Custom `.uomdisplay` file. |
| `-p`, `--preformat` | `<fmt>` | Preformat quantities using display format `<fmt>` (`SI`, `euro`, `imperial`, or one defined in the display file). |
| `-q`, `--quiet` | | Verbosity −1 (unbounded). |
| `-S`, `--set` | `<path>` | Add the conversions listed in a file (§4.2). Repeatable. |
| `-s`, `--preset` | `<name>` | Add a built-in set: `SI`, `imperial`, `US` (§7). Repeatable. |
| `-t`, `--to` | `<uom>` | Target unit for the current `-u`. Before any `-u`: error, exit 2. |
| `-U`, `--uom` | `<path>` | Custom `.uom` file. |
| `-u`, `--from` | `<uom>` | Start a new conversion from `<uom>`. |
| `-v`, `--verbose` | | Verbosity +1. |
| `-,`, `--dump-uom` | | Print the conversion table and exit (§5). |
| `-.`, `--dump-uomdisplay` | | Print the built-in display table and exit. |
| `--version` | | Print version. |

`-t`/`-e` without a preceding `-u`: stderr (unless quiet)
`s1kd-uom: ERROR: -t: Unit conversions must be specified as: -u <uom> -t <uom> [-e <expr>] [-F <fmt>]`
(`-e:` for `-e`), exit 2. When several `-t`/`-e`/`-F` follow one `-u` the last
wins.

### Help, exact

```
Usage: s1kd-uom [-dflqv,.h?] [-D <fmt>] [-F <fmt>] [-u <uom> -t <uom> [-e <expr>] [-F <fmt>] ...] [-p <fmt> [-P <path>]] [-s <name>|-S <path> ...] [-U <path>] [<object>...]

  -D, --duplicate-format <fmt>  Custom format for duplicate quantities (-d).
  -d, --duplicate               Include conversions as duplicate quantities in parenthesis.
  -e, --formula <expr>          Specify formula for a conversion.
  -F, --format <fmt>            Number format for converted values.
  -f, --overwrite               Overwrite input objects.
  -h, -?, --help                Show help/usage message.
  -l, --list                    Treat input as list of CSDB objects.
  -P, --uomdisplay <path>       Use custom UOM display file.
  -p, --preformat <fmt>         Preformat quantity data.
  -q, --quiet                   Quiet mode.
  -S, --set <path>              Apply a custom set of conversions.
  -s, --preset <name>           Apply a predefined set of conversions.
  -t, --to <uom>                UOM to convert to.
  -U, --uom <path>              Use custom .uom file.
  -u, --from <uom>              UOM to convert from.
  -v, --verbose                 Verbose output.
  -,, --dump-uom                Dump default .uom file.
  -., --dump-uomdisplay         Dump default UOM preformatting file.
  --version                     Show version information.
  <object>                      CSDB object to convert quantities in.
```

## 3. Inputs

### 3.1 `.uom` (conversion table)

```
<uom>
  <convert from="cm" to="cm"/>                                 identity rule
  <convert from="in" to="cm" formula="$value * 2.54"/>         conversion
  <convert from="kg" to="g" formula="$value * 1000" format="#,##0.0"/>
</uom>
```

Location: `-U <path>`; else `.uom` in the current directory or a parent; else the
built-in table. An unreadable/malformed file silently falls back to the built-in
table. The built-in table is printed by `s1kd uom -,` (data; reproduce it exactly,
see `examples/uom/01`): about 70 identity rules (`from` = `to`, no formula) first,
then ~315 conversion rules with formulas.

### 3.2 `.uomdisplay` (display table)

```
<uomDisplay>
  <format name="SI" decimalSeparator="," groupingSeparator=" "/>
  <format name="euro" decimalSeparator="," groupingSeparator="."/>
  <format name="imperial" decimalSeparator="." groupingSeparator=","/>
  <groupTypePrefixes>
    <minimum>a minimum of </minimum>
    <maximum>a maximum of </maximum>
    <minimumRange>from </minimumRange>
    <maximumRange> to </maximumRange>
  </groupTypePrefixes>
  <uoms>
    <uom name="m2"> m<superScript>2</superScript></uom>
    <uom name="degF"> °F</uom>
    …
  </uoms>
  <!-- (a currencies section, commented out in the built-in file) -->
</uomDisplay>
```

Location: `-P <path>`; else `.uomdisplay` in the current directory or a parent;
else built-in (`s1kd uom -.`, data, `examples/uom/02`).

### 3.3 Objects

Operands; none → stdin (never overwritten). `-l`: lists, one path per line — only
**trailing** TAB/CR/LF are removed (a line `X.XML<TAB>note` is taken whole and
fails to open); blank lines skipped. Unopenable list: `s1kd-uom: WARNING: Could not
read list: <path>` (unless quiet). An unreadable object is silently skipped. Verbose:
`s1kd-uom: INFO: Converting units in <path>...` (`-` for stdin).

## 4. Behaviour

### 4.1 Selecting the conversions

Requested conversions are collected in option order: each `-u` (with its `-t`,
`-e`, `-F`), and the entries of each `-s` preset / `-S` file (each `convert`
child of the set file's root; others ignored). Unknown preset: warning
`s1kd-uom: WARNING: No such preset: <name>.`; unreadable set file: `s1kd-uom:
WARNING: Could not read set of conversions: <path>` (unless quiet).

If any were requested, the table is **narrowed**:

1. Every child of the table root that is not a `convert` element (including
   whitespace text) is removed. Each `convert` rule is kept only if some requested
   conversion has the same `from` and the same `to` (a request without `-t` uses
   `to = from`); the first such request is consumed, and its `formula`/`format` (if
   given) overwrite the rule's.
2. Remaining (unmatched) requests: those with a formula (`-e`) are appended as new
   rules; others warn (unless quiet): `s1kd-uom: WARNING: No conversion defined for
   <from> -> <to>.` or, without `-t`, `s1kd-uom: WARNING: No target UOM given for
   <from>.`

If nothing was requested the table is used as is — the first rule for each unit is
then the identity rule, so nothing is converted (but `-F` and display options still
apply as below).

### 4.2 Converting

Rule lookup: for each `from` unit, the **first** `convert` rule with that `from`
(in table order) is used.

Within the document, in document order:

- **Value elements**: `quantityValue`, `qtyvalue`, `quantityTolerance`,
  `qtytolerance`, and `quantity` elements without element children.
- The unit of a value element: its own `quantityUnitOfMeasure` or `qtyuom`; else its
  parent's, if the parent is a `quantityGroup` (`quantityUnitOfMeasure`) or
  `qtygrp` (`qtyuom`); else the `quantityTypeSpecifics` of the nearest ancestor-or-
  self `quantity`.
- If that unit has a rule **with a formula**, and the element's trimmed text parses
  as a number (invariant culture, decimal point, exponent allowed), the text is
  replaced by `format(formula(value))`. Otherwise the value is untouched.
- Then, for **every** element carrying `quantityUnitOfMeasure`, `qtyuom` or
  `quantityTypeSpecifics` whose value has a rule, the attribute is set to the rule's
  `to` (even if no value was converted, e.g. text `abc`).

**Formula language** (XPath-1.0 arithmetic): numbers (`1.5`, `1e+5`), `$value`
(the original value), `$pi` (= 3.14159265359), any other `$name` = 0, binary
`+ -`, `* div mod`, unary `-`, parentheses; usual precedence, left associative.
Unparseable numbers give NaN; trailing garbage is ignored.

**Number format**: the rule's `format`, else the global `-F`, else `0.##`. It is a
picture with `0` (digit), `#` (optional digit), `.` (decimal point), `,`
(grouping) — formatted with .NET custom numeric formatting in the invariant
culture (rounding half away from zero on the decimal representation). NaN prints
`NaN`. Examples: 12 in→cm `30.48`; 0.5 in→cm `1.27`; with `-F 0.0000` `30.4800`;
212 degF→degC `100`; `#,##0.0` on 1234567891 → `1,234,567,891.0`.

### 4.3 3.0 markup

`qty`/`qtygrp`/`qtyvalue`/`qtytolerance` with `qtyuom` are converted by the same
rules (`examples/uom/10`). `-d` and `-p` only handle 4.x `quantity`.

### 4.4 Duplicates (`-d`, `-D`)

Instead of converting in place, for each outermost `quantity` element (document
order; nested quantities are not visited separately): a deep copy is converted as
above; if at least one value was converted by a rule whose `from` ≠ `to`, the
following is inserted immediately after the original quantity:

```
<s1kd-uom_DUPLICATE>PREFIX<quantity …converted copy…/>POSTFIX</s1kd-uom_DUPLICATE>
```

PREFIX/POSTFIX default to ` (` and `)`. With `-D <fmt>`: PREFIX is the text before
the first `%` and POSTFIX the text after the `%` and the character following it
(`%s` by convention); `\n` and `\t` become newline/tab, `\` + other char gives that
char. The original quantity is left unconverted. **The `s1kd-uom_DUPLICATE`
wrapper element stays in the output** in the oracle (§8).

### 4.5 Preformatting (`-p <fmt>`)

After conversion, every outermost `quantity` element is replaced by its rendering
(a sequence of text nodes and copied elements, inserted in its place):

- Separators: the `format[@name=<fmt>]` of the display table; if none,
  decimal `.` and grouping `,`.
- If the quantity has a `wrapInto` child with an element child, the rendering is
  placed inside a shallow copy (element + attributes) of that first element child.
- Body: for each child of the quantity in order:
  - `quantityGroup`: a prefix by `quantityGroupType`: `minimum` → `minimumRange` text
    if a later sibling `quantityGroup` exists, else `minimum`; `maximum` →
    `maximumRange` if an earlier sibling `quantityGroup` exists, else `maximum`;
    other → nothing. Then its `quantityValue`/`quantityTolerance` children separated
    by single spaces, then the group's unit display (below).
  - `quantityValue`: formatted value, then its own unit display.
  - `quantityTolerance`: sign (`plus` → `+`, `minus` → `-`, otherwise `± ` with a
    trailing space), formatted value, its own unit display.
  - `wrapInto`: skipped; other elements: copied; non-blank text: copied.
  - If the quantity has `quantityTypeSpecifics`, append ` ` + its value (e.g.
    ` USD`).
- **Unit display** of an element with `quantityUnitOfMeasure`: the children (text and
  elements such as `superScript`) of `uoms/uom[@name=<unit>]` if present, else
  ` <unit>`. Elements without the attribute display nothing.
- **Value formatting**: trim; an optional leading `-`; integer part and optional
  fraction part must be ASCII digits, otherwise the value is output unchanged
  (e.g. `abc`, or a value already containing grouping commas). Leading zeros of the
  integer part are removed (keeping one), digits grouped in threes from the right
  with the grouping separator (only if there are more than 3), then the decimal
  separator and the fraction digits unchanged. E.g. SI: `1234567.891` →
  `1 234 567,891`, `2000` → `2 000`, `0.5` → `0,5`.

Example (SI): `<quantity><quantityGroup quantityGroupType="minimum"
quantityUnitOfMeasure="kg"><quantityValue>1234567.891</quantityValue></quantityGroup><quantityGroup
quantityGroupType="maximum" quantityUnitOfMeasure="kg"><quantityValue>2000</quantityValue></quantityGroup></quantity>`
→ `from 1 234 567,891 kg to 2 000 kg`.

## 5. Outputs

Objects: with `-f` and a file, rewritten in place (UTF-8, no BOM); otherwise
stdout + `\n`. Serialisation: `<?xml version="1.0" encoding="utf-8"?>` immediately
followed by the document as parsed (whitespace kept), empty elements `<x />`.

Dumps (`-,`, `-.`): the table document serialised the same way + `\n`. `-,` prints
the **narrowed** table if conversions were requested (e.g. `s1kd uom -u kg -t lbm -,`
→ `<uom><convert from="kg" to="lbm" formula="$value * 2.205" /></uom>`, whitespace
inside the root gone), and always starts from the built-in table (`-U`/`.uom`
ignored). In every dump (full, narrowed, and `-.`) the declaration is followed by a
newline, and the **newline that follows the root in the built-in document is kept**.
So the output ends with `</uom>` + `\n` (the document's own) + `\n` (the stdout
newline), i.e. a blank line at the end, and the narrowed dump is exactly
`<?xml version="1.0" encoding="utf-8"?>\n<uom><convert … /></uom>\n\n`
(`s1kd-oracle uom -u kg -t lbm -, | od -c`). `-.` likewise ends `</uomDisplay>\n\n`. `-.` prints
the built-in display table (`-P`/`.uomdisplay` ignored). `-,` wins over `-.`.

## 6. Exit codes

| code | when |
|---|---|
| 0 | success (warnings, unreadable files and lists included) |
| 2 | unknown option, missing value, `-t`/`-e` before `-u` |

(The upstream exit 1 "no conversion" is never produced.)

## 7. Built-in data

- `.uom` table — dump with `s1kd uom -,`.
- `.uomdisplay` table — dump with `s1kd uom -.`.
- Presets (not dumpable; contents, `from → to`):
  - **SI**: degF→degC, ft→m, ft2→m2, ft3→m3, in→cm, in2→cm2, in3→cm3, in4→cm4,
    lbm→kg, mi→km, mi/h→km/h, mi2→km2, mi3→km3, lbf.ft→N.m, lbf.in→N.m,
    lbf/ft→N/m, lbf/in→N/m, tonUK→kg, tonUS→kg, yd→m, yd2→m2, yd3→m3.
  - **US**: cm→in, cm2→in2, cm3→in3, cm4→in4, degC→degF, kg→lbm, km→mi,
    km2→mi2, km3→mi3, km/h→mi/h, L→galUS, m→ft, m2→ft2, m3→ft3, mm→in,
    mm2→in2, mm3→in3, N.m→lbf.ft, N/m→lbf/ft.
  - **imperial**: cm→in, cm2→in2, cm3→in3, cm4→in4, degC→degF, kg→lbm, km→mi,
    km/h→mi/h, L→galUK, m→ft, m2→ft2, m3→ft3, mm→in, mm2→in2, mm3→in3,
    N.m→lbf.ft, N/m→lbf/ft.
  Each preset is a `<uom>` document of `<convert from to/>` elements (no formulas),
  processed like `-S`.

## 8. Known deviations / bugs

- `-d` leaves `s1kd-uom_DUPLICATE` wrapper elements in the output.
- `-l` does not cut list lines at a TAB.
- Number formatting follows .NET custom numeric format semantics rather than
  XSLT `format-number` in edge cases.
- Unit attributes are rewritten even when a value cannot be converted.
- Preformatting ignores the commented-out currency table; `quantityTypeSpecifics`
  is rendered as ` <code>`.

## 9. Test scenarios (`specs/examples/uom/`)

1. `01-dump-uom`, `02-dump-uomdisplay` — the built-in data.
2. `03-dump-narrowed` — narrowed table with format override; `-U` ignored by `-,`.
3. `04-convert-single` — value + tolerance, group-level unit, `-F` per rule, two
   conversions; `abc` value with unit still rewritten.
4. `05-presets` — SI, US on 3.0 markup, imperial plus an unknown preset.
5. `06-custom-formula-and-warnings` — `-e`, `$pi`, unknown variable, `mod`, unary
   minus; missing conversion and missing target warnings; quiet.
6. `07-custom-set-and-uom-file` — `-S`, unreadable set, `-U` with a formula+format
   rule applied without `-u`, `-U` plus `-u -F`.
7. `08-duplicate` — default affixes; `-D "\t[%s]\n"`; first `-D` wins.
8. `09-preformat` — SI/euro/imperial/unknown, after conversion, with `-d`, custom
   display file (missing range prefixes concatenate).
9. `10-issue30-and-attribute-forms`.
10. `11-list-stdin-overwrite`.
11. `12-config-search` — `.uom` and `.uomdisplay` found in the parent directory.
12. `13-help-and-errors`.
