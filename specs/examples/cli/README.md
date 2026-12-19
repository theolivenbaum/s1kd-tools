# Transcripts: the `s1kd` host

Each directory holds `cmd` (the command line, run from that directory with `s1kd`
as the program name), `expected.stdout`, `expected.stderr` and `expected.exit`,
captured from `s1kd-oracle`. No input files are needed. See `specs/cli.md`.

| dir | shows |
|---|---|
| 1-no-arguments | no arguments prints the top-level help, exit 0 |
| 2-help, 3-help-flag | `help`, `--help` (also `-h`) print the same help |
| 4-version | host version line |
| 5-unknown-tool | unknown sub-command: two lines on stderr, exit 127 |
| 6-option-as-tool | an unrecognised first argument that looks like an option is still "an unknown tool" |
| 7-prefixed-subcommand | a sub-command may be spelled with its `s1kd-` prefix |
| 8-tool-version | a tool's own `--version` |
| 9-no-bundling | most tools do not split bundled short options |
| 10-no-attached-argument | most tools do not recognise `--` |
| 11-case-sensitive-tool | tool names are case-sensitive |
