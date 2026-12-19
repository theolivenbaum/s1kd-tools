// SPDX-License-Identifier: MIT

namespace S1kdTools.Tools;

/// <summary>The usage texts of the object-creation tools (their <c>-h</c> output).</summary>
internal static class CreationHelp
{
    public const string Newdm = """
        Usage: s1kd-newdm [options]

        Options:
          -$, --issue <issue>               Specify which S1000D issue to use.
          -@, --out <path>                  Output to specified file or directory.
          -%, --templates <dir>             Use templates in specified directory.
          -~, --dump-templates <dir>        Dump default templates to a directory.
          -,, --dump-dmtypes-xml            Dump default dmtypes XML.
          -., --dump-dmtypes                Dump default dmtypes text file.
          -!, --no-infoname                 Do not include an info name.
          -B, --generate-brex-rules         Generate BREX rules from .defaults file.
          -D, --dmtypes <dmtypes>           Specify .dmtypes file name.
          -d, --defaults <defaults>         Specify .defaults file name.
          -f, --overwrite                   Overwrite existing file.
          -j, --brexmap <map>               Use a custom .brexmap file.
          -M, --maintained-sns <SNS>        Use one of the maintained SNS.
          -N, --omit-issue                  Omit issue/inwork from filename.
          -P, --sns-levels <levels>         Levels of SNS to include in tech name.
          -p, --prompt                      Prompt the user for each value.
          -q, --quiet                       Don't report an error if file exists.
          -S, --sns <BREX>                  Get tech name from BREX SNS.
          -v, --verbose                     Print file name of new data module.
          --version                         Show version information.

        In addition, the following pieces of meta data can be set:
          -#, --code <code>                 Data module code
          -a, --act <ACT>                   ACT data module code
          -b, --brex <BREX>                 BREX data module code
          -C, --country <country>           Country ISO code
          -c, --security <sec>              Security classification
          -I, --date <date>                 Issue date
          -i, --infoname <info>             Info name
          -k, --skill <skill>               Skill level
          -L, --language <lang>             Language ISO code
          -m, --remarks <remarks>           Remarks
          -n, --issno <iss>                 Issue number
          -O, --origcode <CAGE>             Originator CAGE code.
          -o, --origname <orig>             Originator enterprise name
          -R, --rpccode <CAGE>              Responsible partner company CAGE code.
          -r, --rpcname <RPC>               Responsible partner company enterprise name
          -s, --schema <schema>             Schema
          -T, --type <type>                 DM type (descript, proced, frontmatter, etc.)
          -t, --techname <tech>             Tech name
          -V, --infoname-variant <variant>  Info name variant
          -w, --inwork <inwork>             Inwork issue
          -z, --issue-type <type>           Issue type
        """ + "\n";

    public const string Newpm = """
        Usage: s1kd-newpm [options] [<dmodule>...]

        Options:
          -$, --issue <issue>         Specify which S1000D issue to use.
          -@, --out <path>            Output to specified file or directory.
          -%, --templates <dir>       Use template in specified directory.
          -~, --dump-templates <dir>  Dump built-in template to directory.
          -D, --include-date          Include issue date in referenced data modules.
          -d, --defaults <file>       Specify the .defaults file name.
          -f, --overwrite             Overwrite existing file.
          -i, --include-issue         Include issue info in referenced data modules.
          -l, --include-lang          Include language info in referenced data modules.
          -N, --omit-issue            Omit issue/inwork from file name.
          -p, --prompt                Prompt the user for each value.
          -q, --quiet                 Don't report an error if file exists.
          -v, --verbose               Print file name of pub module.
          -T, --include-title         Include titles in referenced data modules.
          --version                   Show version information.
          <dmodule>...                Data modules to include in new PM.

        In addition, the following pieces of meta data can be set:
          -#, --code <code>           Publication module code
          -a, --act <ACT>             ACT data module code
          -b, --brex <BREX>           BREX data module code
          -C, --country <country>     Country ISO code
          -c, --security <sec>        Security classification
          -I, --date <date>           Issue date
          -L, --language <lang>       Language ISO code
          -m, --remarks <remarks>     Remarks
          -n, --issno <iss>           Issue number
          -R, --rpccode <CAGE>        Responsible partner company code
          -r, --rpcname <RPC>         Responsible partner company enterprise name
          -s, --short-title <title>   Short PM title
          -t, --title <title>         Publication module title
          -w, --inwork <inwork>       Inwork issue
          -z, --issue-type <type>     Issue type
        """ + "\n";

    public const string Newcom = """
        Usage: s1kd-newcom [options]

        Options:
          -$, --issue <issue>         Specify which S1000D issue to use.
          -@, --out <path>            Output to specified file or directory.
          -%, --templates <dir>       Use templates in specified directory.
          -~, --dump-templates <dir>  Dump built-in XML template to directory.
          -d, --defaults <file>       Specify the .defaults file name.
          -f, --overwrite             Overwrite existing file.
          -p, --prompt                Prompt the user for each value.
          -q, --quiet                 Don't report an error if file exists.
          -v, --verbose               Print file name of comment.
          --version                   Show version information.

        In addition, the following pieces of meta data can be set:
          -#, --code <code>           Comment code
          -b, --brex <BREX>           BREX data module code
          -C, --country <country>     Country ISO code
          -c, --security <sec>        Security classification
          -I, --date <date>           Issue date
          -m, --remarks <remarks>     Remarks
          -L, --language <lang>       Language ISO code
          -o, --origname <orig>       Originator
          -P, --priority <code>       Priority code
          -r, --response <type>       Response type
          -t, --title <title>         Comment title
          -z, --issue-type <type>     Issue type
        """ + "\n";

    public const string Newddn = """
        Usage: s1kd-newddn [options] [<files>...]

        Options:
          -$, --issue <issue>               Specify which S1000D issue to use.
          -@, --out <path>                  Output to specified file or directory.
          -%, --templates <dir>             Use templates in specified directory.
          -~, --dump-templates <dir>        Dump built-in XML template to directory.
          -d, --defaults <file>             Specify the .defaults file name.
          -f, --overwrite                   Overwrite existing file.
          -p, --prompt                      Prompt user for values.
          -q, --quiet                       Don't report an error if file exists.
          -v, --verbose                     Print file name of DDN.
          --version                         Show version information.

        In addition, the following metadata can be set:
          -#, --code <code>                 The DDN code (MIC-SENDER-RECEIVER-YEAR-SEQ)
          -a, --authorization <auth>        Authorization
          -b, --brex <BREX>                 BREX data module code
          -I, --date <date>                 Issue date
          -m, --remarks <remarks>           Remarks
          -N, --receiver-country <country>  Receiver country
          -n, --sender-country <country>    Sender country
          -o, --sender <sender>             Sender enterprise name
          -r, --receiver <receiver>         Receiver enterprise name
          -T, --receiver-city <city>        Receiver city
          -t, --sender-city <city>          Sender city
        """ + "\n";

    public const string Newdml = """
        Usage: s1kd-newdml [options] [<object>...]

        Options:
          -$, --issue <issue>         Specify which S1000d issue to use.
          -@, --out <path>            Output to specified file or directory.
          -%, --templates <dir>       Use template in specified directory.
          -~, --dump-templates <dir>  Dump built-in template to directory.
          -d, --defaults <file>       Specify .defaults file name.
          -f, --overwrite             Overwrite existing file.
          -h, -?, --help              Show usage message.
          -i, --info-code <code>      Specify info code for SNS-generated DMRL.
          -l, --list                  Treat input as a list of objects to add to the new list.
          -N, --omit-issue            Omit issue/inwork from filename.
          -p, --prompt                Prompt the user for each value.
          -q, --quiet                 Don't report an error if file exists.
          -S, --sns <BREX>            Create a DMRL from SNS rules.
          -v, --verbose               Print file name of DML.
          --version                   Show version information.
          <object>...                 CSDB object(s) to add to the new list.

        In addition, the following pieces of metadata can be set:
          -#, --code <code>           DML code
          -b, --brex <BREX>           BREX data module code
          -c, --security <sec>        Security classification
          -I, --date <date>           Issue date
          -m, --remarks <remarks>     Remarks
          -n, --issno <iss>           Issue number
          -R, --rpccode <CAGE>        Default RPC code
          -r, --rpcname <RPC>         Default RPC name
          -w, --inwork <inwork>       Inwork issue
          -z, --issue-type <type>     Issue type
        """ + "\n";

    public const string Newimf = """
        Usage: s1kd-newimf [options] <icns>...

        Options:
          -@, --out <path>            Output to specified file or directory.
          -%, --templates <dir>       Use template in specified directory.
          -~, --dump-templates <dir>  Dump built-in template to directory.
          -d, --defaults <file>       Specify .defaults file path.
          -f, --overwrite             Overwrite existing file.
          -N, --omit-issue            Omit issue/inwork numbers from filename.
          -p, --prompt                Show prompts.
          -q, --quiet                 Don't report an error if file exists.
          -v, --verbose               Print file name of IMF.
          --version                   Show version information.
          <icns>                      1 or more ICNs to generate a metadata file for.

        In addition, the following metadata can be set:
          -b, --brex <BREX>           BREX data module code
          -c, --security <sec>        Security classification
          -I, --date <date>           Issue date
          -m, --remarks <remarks>     Remarks
          -n, --issno <iss>           Issue number
          -O, --origcode <CAGE>       Originator CAGE code
          -o, --origname <orig>       Originator
          -R, --rpccode <CAGE>        Responsible partner company CAGE code
          -r, --rpcname <RPC>         Responsible partner company
          -t, --title <title>         ICN title
          -w, --inwork <inwork>       Inwork issue
        """ + "\n";

    public const string Newsmc = """
        Usage: s1kd-newsmc [options] [<dmodule>...]

        Options:
          -$, --issue <issue>         Specify which S1000D issue to use.
          -@, --out <path>            Output to specified file or directory.
          -%, --templates <dir>       Use template in specified directory.
          -~, --dump-templates <dir>  Dump built-in template to directory.
          -D, --include-date          Include issue date in referenced data modules.
          -d, --defaults <file>       Specify the .defaults file name.
          -f, --overwrite             Overwrite existing file.
          -i, --include-issue         Include issue info in referenced data modules.
          -l, --include-lang          Include language info in referenced data modules.
          -N, --omit-issue            Omit issue/inwork from file name.
          -p, --prompt                Prompt the user for each value.
          -q, --quiet                 Don't report an error if file exists.
          -T, --include-title         Include titles in referenced data modules.
          -v, --verbose               Print file name of SMC.
          --version                   Show version information.
          <dmodule>...                Data modules to include in new SMC.

        In addition, the following pieces of meta data can be set:
          -#, --code <code>           SCORM content package code
          -a, --act <ACT>             ACT data module code
          -b, --brex <BREX>           BREX data module code
          -C, --country <country>     Country ISO code
          -c, --security <sec>        Security classification
          -I, --date <date>           Issue date
          -k, --skill <skill>         Skill level
          -L, --language <lang>       Language ISO code
          -m, --remarks <remarks>     Remarks
          -n, --issno <iss>           Issue number
          -R, --rpccode <CAGE>        Responsible partner company code
          -r, --rpcname <RPC>         Responsible partner company enterprise name
          -t, --title <title>         SCORM content package title
          -w, --inwork <inwork>       Inwork issue
          -z, --issue-type <type>     Issue type
        """ + "\n";

    public const string Newupf = """
        Usage: s1kd-newupf [options] <SOURCE> <TARGET>

        Options:
          -$, --issue <issue>         Specify which S1000D issue to use.
          -@, --out <path>            Output to specified file or directory.
          -%, --templates <dir>       Use templates in specified directory.
          -~, --dump-templates <dir>  Dump built-in template to directory.
          -d, --defaults <file>       Specify the .defaults file name.
          -f, --overwrite             Overwrite existing file.
          -h, -?, --help              Show help/usage message.
          -q, --quiet                 Don't report an error if file exists.
          -v, --verbose               Print file name of new update file.
              --version               Show version information.
        """ + "\n";

    public const string Defaults = """
        Usage: s1kd-defaults [-Ddfisth?] [-b <BREX>] [-j <map>] [-n <name> -v <value> ...] [-o <dir>] [<file>...]

        Options:
          -b, --brex <BREX>    Create from a BREX DM.
          -D, --dmtypes        Convert a .dmtypes file.
          -d, --defaults       Convert a .defaults file.
          -F, --fmtypes        Convert a .fmtypes file.
          -f, --overwrite      Overwrite an existing file.
          -h, -?, --help       Show usage message.
          -i, --init           Initialize a new CSDB.
          -J, --dump-brexmap   Dump default .brexmap file.
          -j, --brexmap <map>  Use a custom .brexmap file.
          -n, --name <name>    Default to set a value for with -v.
          -o, --dir <dir>      Use <dir> instead of current directory.
          -s, --sort           Sort entries.
          -t, --text           Output in the simple text format.
          -v, --value <value>  Value for default specified with -n.
          --version  Show version information.
        """ + "\n";

    public const string Dmrl = """
        Usage: s1kd-dmrl [options] <DML>...

        Options:
          -$, --issue <iss>      Which issue of the spec to use.
          -@, --out <dir>        Output to specified directory.
          -%, --templates <dir>  Custom XML template directory.
          -D, --dmtypes <path>   Specify .dmtypes file name.
          -d, --defaults <path>  Specify .defaults file name.
          -F, --fail             Fail on first error from s1kd-new* commands.
          -f, --overwrite        Overwrite existing CSDB objects.
          -h, -?, --help         Show usage message.
          -m, --use-remarks      Use the remarks for entries in the objects.
          -N, --omit-issue       Omit issue/inwork numbers.
          -q, --quiet            Don't report errors if objects exist.
          -s, --commands         Output s1kd-new* commands only.
          -v, --verbose          Print the names of newly created objects.
              --version          Show version information.
        """ + "\n";
}
