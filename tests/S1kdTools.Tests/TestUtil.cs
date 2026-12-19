// SPDX-License-Identifier: MIT

using System.Text;
using S1kdTools.Tools;

namespace S1kdTools.Tests;

internal static class TestUtil
{
    /// <summary>The workspace root (the directory holding S1kdTools.slnx).</summary>
    public static string Root { get; } = FindRoot();

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "S1kdTools.slnx"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Workspace root not found.");
    }

    public static string Sample(params string[] parts) => Path.Combine([Root, .. parts]);

    /// <summary>A fresh scratch directory.</summary>
    public static string TempDir()
    {
        string dir = Path.Combine(Path.GetTempPath(), "s1kd-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    public sealed record Result(int Exit, string Out, string Err);

    /// <summary>Runs a tool in-process with the given stdin text.</summary>
    public static Result RunTool(Tool tool, string? stdin, params string[] args)
    {
        var o = new StringWriter { NewLine = "\n" };
        var e = new StringWriter { NewLine = "\n" };
        var io = new ToolIO(o, e, ToolIO.StdinFrom(stdin ?? ""));
        int exit = tool.Run(args, io);
        return new Result(exit, o.ToString(), e.ToString());
    }

    /// <summary>Runs the host's dispatch in-process.</summary>
    public static Result Dispatch(string invokedName, params string[] args)
    {
        var o = new StringWriter { NewLine = "\n" };
        var e = new StringWriter { NewLine = "\n" };
        int exit = Program.Dispatch(invokedName, args, new ToolIO(o, e, ToolIO.StdinFrom("")));
        return new Result(exit, o.ToString(), e.ToString());
    }

    /// <summary>Runs <paramref name="action"/> with the current directory set to <paramref name="dir"/>.</summary>
    public static T InDirectory<T>(string dir, Func<T> action)
    {
        lock (CwdLock)
        {
            string saved = Directory.GetCurrentDirectory();
            Directory.SetCurrentDirectory(dir);
            try { return action(); }
            finally { Directory.SetCurrentDirectory(saved); }
        }
    }

    public static readonly object CwdLock = new();

    public static string Utf8(byte[] bytes) => new UTF8Encoding(false).GetString(bytes);
}
