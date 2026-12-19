// SPDX-License-Identifier: MIT

using System.Diagnostics;
using System.Reflection;
using System.Text;
using S1kdTools.Tools;

namespace S1kdTools;

/// <summary>The <c>s1kd</c> host: chooses a tool and runs it.</summary>
public static class Program
{
    public static int Main(string[] args)
    {
        var encoding = new UTF8Encoding(false);
        var stdout = new StreamWriter(Console.OpenStandardOutput(), encoding) { AutoFlush = true, NewLine = "\n" };
        var stderr = new StreamWriter(Console.OpenStandardError(), encoding) { AutoFlush = true, NewLine = "\n" };
        Console.SetOut(stdout);
        Console.SetError(stderr);

        try
        {
            var io = new ToolIO(stdout, stderr, Console.OpenStandardInput, Console.OpenStandardOutput, OptionsFromEnvironment());
            return Dispatch(InvokedName(), args, io);
        }
        finally
        {
            stdout.Flush();
            stderr.Flush();
        }
    }

    /// <summary>
    /// The options the command-line program runs the tools with. The program is the only place that
    /// reads its surroundings: the machine's disk with the process's current directory, <c>LANG</c> for
    /// the language and country of new objects, the system's temporary directory and clock. The
    /// schemas are the official ones embedded in the library.
    /// </summary>
    public static S1kdToolsOptions OptionsFromEnvironment()
    {
        var (language, country) = Creation.LocaleDefaults.FromLang(Environment.GetEnvironmentVariable("LANG"));
        return new S1kdToolsOptions
        {
            FileSystem = IO.PhysicalFileSystem.Default,
            Language = language,
            Country = country,
            TempDirectory = Path.GetTempPath(),
            Clock = TimeProvider.System,
        };
    }

    /// <summary>The name the executable was started under, without directory or extension.</summary>
    public static string InvokedName()
    {
        try
        {
            string? path = Process.GetCurrentProcess().MainModule?.FileName;
            if (!string.IsNullOrEmpty(path)) return Path.GetFileNameWithoutExtension(path);
        }
        catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
        {
        }
        return "s1kd";
    }

    /// <summary>The dispatch algorithm, given the invoked name and the arguments.</summary>
    public static int Dispatch(string invokedName, IReadOnlyList<string> args, ToolIO io)
    {
        if (invokedName.StartsWith("s1kd-", StringComparison.Ordinal) && ToolRegistry.Find(invokedName) is { } multi)
            return multi.Run(args, io);

        if (args.Count == 0)
        {
            io.Out.Write(HelpText());
            return 0;
        }

        string command = args[0];

        if (command is "-h" or "--help" or "help")
        {
            io.Out.Write(HelpText());
            return 0;
        }

        if (command == "--version")
        {
            io.Out.Write(VersionText());
            return 0;
        }

        var tool = ToolRegistry.Find(command);
        if (tool is null)
        {
            io.Err.Write($"s1kd: unknown tool '{command}'\nRun 's1kd help' for the list of available tools.\n");
            return 127;
        }

        return tool.Run(args.Skip(1).ToList(), io);
    }

    /// <summary>The top-level help, exactly.</summary>
    public static string HelpText()
    {
        var sb = new StringBuilder();
        sb.Append("s1kd-tools \u2014 tools for S1000D data (C# port)\n\n");
        sb.Append("Usage: s1kd <tool> [options] [files]\n\n");
        sb.Append("Available tools:\n");
        foreach (var tool in ToolRegistry.All)
            sb.Append("  ").Append(tool.Name.PadRight(14)).Append(' ').Append(tool.Description).Append('\n');
        sb.Append("\nRun 's1kd <tool> --help' for tool-specific options.\n");
        return sb.ToString();
    }

    /// <summary>The host's version line.</summary>
    public static string VersionText()
    {
        var version = typeof(Program).Assembly.GetName().Version ?? new Version(0, 1, 0, 0);
        return $"s1kd-tools (C# port) {version}\n";
    }
}
