#!/usr/bin/env python3
"""Provenance audit (dirty side): how much of the reimplementation is textually identical to the original?

    tools/cleanroom/provenance-audit.py [-v]

Collects every "substantial" line (>= 50 characters after whitespace normalisation,
not a comment, using or namespace line) of the reimplementation's C# and XSLT
(src/S1kdTools.Core, src/S1kdTools.Cli) and of the original (original/src C# and XSLT,
original/reference XSLT), and reports the lines that occur in both, grouped by kind.
Identical public signatures, S1000D element lists and message texts are expected: the
spec prescribes them. What deserves a look is the "other" group (-v lists it).
"""
import collections, pathlib, re, sys

ROOT = pathlib.Path(__file__).resolve().parents[2]


def lines(root, exts):
    out = collections.defaultdict(set)
    for p in (ROOT / root).rglob('*'):
        if p.suffix.lower() in exts and 'bin' not in p.parts and 'obj' not in p.parts:
            for l in p.read_text(errors='replace').splitlines():
                s = re.sub(r'\s+', ' ', l.strip())
                if len(s) >= 50 and not s.startswith(('//', '///', '*', 'using ', 'namespace ')):
                    out[s].add(str(p.relative_to(ROOT)))
    return out


def kind(s):
    if re.match(r'^(public|internal|protected)\b', s):
        return 'public/internal signature (prescribed by specs/core/*)'
    if s.startswith('<'):
        return 'XSLT/XML line (S1000D element vocabulary)'
    if re.search(r'"[^"]{25,}"', s):
        return 'message or string literal (program output)'
    if re.match(r'^(private )?(static )?(readonly )?[\w<>\[\]?,. ]+\(.*\)\s*(=>|\{)?\s*$', s) and '=' not in s.split('(')[0]:
        return 'private signature'
    return 'other'


orig = lines('original/src', {'.cs', '.xsl', '.xslt'})
orig.update(lines('original/reference/tools', {'.xsl'}))
new = lines('src/S1kdTools.Core', {'.cs', '.xsl', '.xslt'})
new.update(lines('src/S1kdTools.Cli', {'.cs'}))
common = [s for s in new if s in orig]
groups = collections.defaultdict(list)
for s in common:
    groups[kind(s)].append(s)
print(f"substantial lines in the reimplementation: {len(new)}")
print(f"identical to a line of the original:       {len(common)} ({100 * len(common) / max(1, len(new)):.1f}%)")
for k, v in sorted(groups.items(), key=lambda kv: -len(kv[1])):
    print(f"  {len(v):5}  {k}")
if '-v' in sys.argv:
    print("\n'other' lines:")
    for s in sorted(groups['other'], key=len, reverse=True):
        print("  " + s[:160])
