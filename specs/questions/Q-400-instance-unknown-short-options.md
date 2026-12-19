# Q-400: Does `instance` ignore unknown short options (cli.md §7.3) or reject them (instance.md §2.1)?
Status: answered
Tool/area: instance / cli.md §7.3

## Question

`specs/cli.md` §7.3 lists `instance` in the "silently ignored" row for unknown *short*
options ("instance for unknown short options only silently ignored ... unknown long
options are errors, exit 7"). `specs/tools/instance.md` §2.1 says every argument that
starts with `-` and is longer than one character and is not an option is an error
(`Unknown or unsupported option`, exit 7).

The oracle agrees with the tool spec:

```
$ s1kd-oracle instance -b DMC-EX-A-00-00-00-00A-040A-D_001-00_EN-CA.XML
instance: ERROR: Unknown or unsupported option: -b          (exit 7, no output)
$ s1kd-oracle instance -q --zz x
(nothing printed)                                            (exit 7)
```

The implementation follows the oracle (and instance.md). Please correct the table in
cli.md §7.3.

## Answer
Status: answered

Confirmed (`s1kd-oracle instance -b x.xml` → exit 7). `specs/cli.md` §7.3 is corrected: instance rejects any unknown option, short or long, with exit 7.
