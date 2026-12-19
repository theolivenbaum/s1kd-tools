// SPDX-License-Identifier: MIT

using S1kdTools.IO;
using S1kdTools.Schemas;

namespace S1kdTools;

/// <summary>
/// Everything the library would otherwise take from its surroundings: where files are, where
/// schemas and other named resources come from, the defaults the environment used to supply, and
/// the clock. The library reads no environment variable, no current directory and no clock of its
/// own; a host passes one of these (the command-line program builds one from its environment).
///
/// Every member is optional; null means the implementation's default, which is safe for a library
/// host: the machine's disk with relative paths against the process's current directory (only
/// where an operation is given paths — pass an in-memory or rooted file system to confine it),
/// the official S1000D schemas embedded in the <c>S1kdTools.Schemas</c> package, no extra
/// resources, language <c>und</c> / country <c>ZZ</c> for new objects, and the system clock.
/// </summary>
public sealed record S1kdToolsOptions
{
    /// <summary>The default options (every member null).</summary>
    public static S1kdToolsOptions Default { get; } = new();

    /// <summary>The file system paths are read from and written to. Null: the machine's disk.</summary>
    public IS1kdFileSystem? FileSystem { get; init; }

    /// <summary>
    /// The schemas objects are validated and edited against. Null: the official S1000D schemas
    /// (embedded). A provider of your own is tried alone — compose it with the official ones to keep them.
    /// </summary>
    public IS1kdSchemaProvider? Schemas { get; init; }

    /// <summary>
    /// Named resources the documents refer to — illustrations (ICNs), stylesheets imported by name —
    /// used where an operation is given no resolver of its own (rendering's external graphics).
    /// Null: none beyond what the operation itself finds.
    /// </summary>
    public IResourceResolver? Resources { get; init; }

    /// <summary>The language of new objects when neither the request nor the project defaults give one (the CLI: from <c>LANG</c>). Null: <c>und</c>.</summary>
    public string? Language { get; init; }

    /// <summary>The country of new objects when neither the request nor the project defaults give one (the CLI: from <c>LANG</c>). Null: <c>ZZ</c>.</summary>
    public string? Country { get; init; }

    /// <summary>
    /// A directory of <see cref="FileSystem"/> for short-lived files that an external program must
    /// read (appcheck's copies for its <c>-e</c> validators; the CLI: the system's temporary
    /// directory). Null: the file system's current directory.
    /// </summary>
    public string? TempDirectory { get; init; }

    /// <summary>The clock for "today" (issue dates, EXSLT dates) and the local time zone. Null: the system clock.</summary>
    public TimeProvider? Clock { get; init; }
}
