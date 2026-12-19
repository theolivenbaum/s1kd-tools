# S1kdTools.Cli

`s1kd`: one command-line program with the 35 s1kd tools for [S1000D](http://www.s1000d.org)
technical-publication data as sub-commands — creating data modules, publication modules and
the other CSDB objects, editing their metadata, checking them against schemas, BREX and
applicability rules, producing filtered instances, managing references, acronyms, ICNs and
units, and rendering through XSL-FO.

This is an **independent, MIT-licensed implementation**, written from written specifications
and by comparing its behaviour with a compiled reference program; it shares no code with the
original s1kd-tools. The options, messages, exit codes and output formats of each tool follow
that program's; the few deliberate differences (crashes of the reference program turned into
clean errors) are listed in the repository's `PROGRESS.md`. Built on
[S1kdTools.Core](https://www.nuget.org/packages/S1kdTools.Core), where the tools themselves live
(`S1kdTools.Tools`, runnable in-process by a library host); this program is the edge that reads its
surroundings: the files on disk relative to the current directory, `LANG` for the language and country of
new objects, the system temporary directory and clock. Objects citing the official S1000D schema URLs are
validated against the schemas embedded in
[S1kdTools.Schemas](https://www.nuget.org/packages/S1kdTools.Schemas) — no schema files beside them and no
network needed.

## Install

```
dotnet tool install --global S1kdTools.Cli
```

## Usage

```
s1kd <tool> [options] [files]
s1kd                         # lists the tools
s1kd <tool> -h               # a tool's options
s1kd <tool> --version
```

Examples:

```
s1kd newdm -# EX-A-00-00-00-00A-040A-D -t "Example"      # a new data module
s1kd metadata -n issueNumber DMC-EX-A-00-00-00-00A-040A-D_000-01_EN-CA.XML
s1kd brexcheck -b BREX.XML DMC-*.XML
s1kd instance -s version:prodattr=A -O out DMC-*.XML         # filter by applicability
s1kd render -s stylesheet.xsl -t pdf -o out.pdf DMC-….XML    # XSL-FO, in process
```

**Multi-call:** started under a name such as `s1kd-metadata` (a renamed or copied
executable), the program runs that tool directly, so scripts written for the separate
`s1kd-<tool>` commands keep working.

## Tools

acronyms, addicn, appcheck, aspp, brexcheck, defaults, dmrl, flatten, fmgen, icncatalog,
index, instance, ls, metadata, mvref, neutralize, newcom, newddn, newdm, newdml, newimf,
newpm, newsmc, newupf, pdfdiff, pdfdump, ref, refs, render, repcheck, sns, syncrefs, uom,
upissue, validate.

`render`, `pdfdiff` and `pdfdump` have no counterpart among the original command-line tools:
`render` lays out XSL-FO in process (FOP.Sharp) to PDF, text, Markdown or HTML; `pdfdiff` and
`pdfdump` read rendered PDFs back to compare them.

## Licence

MIT.
