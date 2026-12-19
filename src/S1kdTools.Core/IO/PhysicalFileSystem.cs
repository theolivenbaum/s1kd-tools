// SPDX-License-Identifier: MIT

namespace S1kdTools.IO;

/// <summary>
/// The machine's own disk. The only place in this library that calls <c>System.IO.File</c> and
/// <c>System.IO.Directory</c>.
///
/// Three forms:
/// <list type="bullet">
/// <item><see cref="Default"/> — paths are the operating system's, relative ones resolved against
/// the process's current directory, exactly as <c>System.IO</c> would (what the CLI uses).</item>
/// <item><see cref="At"/> — the same, but relative paths resolve against a fixed directory rather
/// than the process's (a library host that must not depend on, or change, the current directory).</item>
/// <item><see cref="Rooted"/> — confined to one directory: the paths are virtual,
/// <c>/</c>-separated and absolute from that directory (<c>/csdb/DMC-….XML</c>); <c>..</c> never
/// climbs above it. (Symbolic links inside the root are followed by the operating system.)</item>
/// </list>
/// </summary>
public sealed class PhysicalFileSystem : IS1kdFileSystem
{
    private readonly string? _root;            // rooted: the physical root directory (full path, no trailing separator)
    private readonly string? _workingDirectory; // At: the fixed physical directory; Rooted: the virtual current directory

    private PhysicalFileSystem(string? root, string? workingDirectory)
    {
        _root = root;
        _workingDirectory = workingDirectory;
    }

    /// <summary>The disk, with relative paths resolved against the process's current directory.</summary>
    public static PhysicalFileSystem Default { get; } = new(null, null);

    /// <summary>The disk, with relative paths resolved against <paramref name="currentDirectory"/>.</summary>
    public static PhysicalFileSystem At(string currentDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(currentDirectory);
        return new PhysicalFileSystem(null, System.IO.Path.GetFullPath(currentDirectory));
    }

    /// <summary>
    /// The directory <paramref name="root"/> as a file system of its own: <c>/</c> is
    /// <paramref name="root"/>, and relative paths resolve against <paramref name="currentDirectory"/>
    /// (a virtual path, default <c>/</c>).
    /// </summary>
    public static PhysicalFileSystem Rooted(string root, string currentDirectory = "/")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        string full = System.IO.Path.TrimEndingDirectorySeparator(System.IO.Path.GetFullPath(root));
        return new PhysicalFileSystem(full, VirtualPaths.Normalize(currentDirectory, "/"));
    }

    /// <summary>The physical root of a rooted file system; null otherwise.</summary>
    public string? Root => _root;

    /// <inheritdoc />
    public string CurrentDirectory => _root is not null ? _workingDirectory! : _workingDirectory ?? Directory.GetCurrentDirectory();

    /// <inheritdoc />
    public string GetFullPath(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (_root is not null) return VirtualPaths.Normalize(path, _workingDirectory!);
        return _workingDirectory is null ? System.IO.Path.GetFullPath(path) : System.IO.Path.GetFullPath(path, _workingDirectory);
    }

    /// <summary>The physical path <paramref name="path"/> stands for.</summary>
    private string Map(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (_root is not null)
        {
            string v = VirtualPaths.Normalize(path, _workingDirectory!);
            return v == "/" ? _root : _root + v.Replace('/', System.IO.Path.DirectorySeparatorChar);
        }
        if (_workingDirectory is not null && !System.IO.Path.IsPathRooted(path)) return System.IO.Path.Combine(_workingDirectory, path);
        return path; // as given: the operating system resolves it, and its messages name it as given
    }

    /// <inheritdoc />
    public string? GetPhysicalPath(string path) => System.IO.Path.GetFullPath(Map(path));

    /// <inheritdoc />
    public bool FileExists(string path) => path is not null && File.Exists(Map(path));

    /// <inheritdoc />
    public bool DirectoryExists(string path) => path is not null && Directory.Exists(Map(path));

    /// <inheritdoc />
    public Stream OpenRead(string path) => File.OpenRead(Map(path));

    /// <inheritdoc />
    public Stream Create(string path) => new FileStream(Map(path), FileMode.Create, FileAccess.Write, FileShare.Read);

    /// <inheritdoc />
    public void CreateDirectory(string path) => Directory.CreateDirectory(Map(path));

    /// <inheritdoc />
    public void DeleteFile(string path) => File.Delete(Map(path));

    /// <inheritdoc />
    public void MoveFile(string source, string destination, bool overwrite = false) => File.Move(Map(source), Map(destination), overwrite);

    /// <inheritdoc />
    public DateTimeOffset GetLastWriteTime(string path)
    {
        string p = Map(path);
        if (!File.Exists(p) && !Directory.Exists(p)) throw new FileNotFoundException($"Could not find file '{path}'.", path);
        return new DateTimeOffset(File.GetLastWriteTimeUtc(p), TimeSpan.Zero);
    }

    /// <inheritdoc />
    public bool IsReadOnly(string path) => File.GetAttributes(Map(path)).HasFlag(FileAttributes.ReadOnly);

    /// <inheritdoc />
    public void SetReadOnly(string path, bool readOnly)
    {
        string p = Map(path);
        var attrs = File.GetAttributes(p);
        File.SetAttributes(p, readOnly ? attrs | FileAttributes.ReadOnly : attrs & ~FileAttributes.ReadOnly);
    }

    /// <inheritdoc />
    public void CreateSymbolicLink(string path, string target) =>
        File.CreateSymbolicLink(Map(path), _root is null ? target : Map(target));

    /// <inheritdoc />
    public void MoveDirectory(string source, string destination) => Directory.Move(Map(source), Map(destination));

    /// <inheritdoc />
    public IEnumerable<string> EnumerateEntries(string directory)
    {
        string mapped = Map(directory);
        var found = Directory.EnumerateFileSystemEntries(mapped);
        return ReferenceEquals(mapped, directory) ? found : Unmap(found, directory, mapped);
    }

    // Flat: what Directory.EnumerateFiles(dir) does (nothing skipped; an unreadable directory throws).
    // Deep: the same, but unreadable subdirectories are skipped rather than ending the walk.
    private static readonly EnumerationOptions Flat = new() { RecurseSubdirectories = false, AttributesToSkip = 0, IgnoreInaccessible = false };
    private static readonly EnumerationOptions Deep = new() { RecurseSubdirectories = true, AttributesToSkip = 0, IgnoreInaccessible = true };

    /// <inheritdoc />
    public IEnumerable<string> EnumerateFiles(string directory, bool recursive = false) =>
        Enumerate(directory, recursive, files: true);

    /// <inheritdoc />
    public IEnumerable<string> EnumerateDirectories(string directory, bool recursive = false) =>
        Enumerate(directory, recursive, files: false);

    private IEnumerable<string> Enumerate(string directory, bool recursive, bool files)
    {
        string mapped = Map(directory);
        var options = recursive ? Deep : Flat;
        var found = files ? Directory.EnumerateFiles(mapped, "*", options) : Directory.EnumerateDirectories(mapped, "*", options);
        return ReferenceEquals(mapped, directory) ? found : Unmap(found, directory, mapped); // as given: the operating system's own form
    }

    /// <summary>Physical paths found under <paramref name="mapped"/>, re-expressed under <paramref name="directory"/> as given.</summary>
    private IEnumerable<string> Unmap(IEnumerable<string> found, string directory, string mapped)
    {
        string prefix = System.IO.Path.TrimEndingDirectorySeparator(mapped);
        string given = directory.TrimEnd('/', System.IO.Path.DirectorySeparatorChar);
        bool absolute = directory.StartsWith('/') || directory.StartsWith(System.IO.Path.DirectorySeparatorChar);
        char sep = _root is not null ? '/' : System.IO.Path.DirectorySeparatorChar;
        return found.Select(p =>
        {
            string rest = p.Length > prefix.Length ? p[(prefix.Length + 1)..] : "";
            if (_root is not null) rest = rest.Replace(System.IO.Path.DirectorySeparatorChar, '/');
            if (given.Length == 0) return absolute ? sep + rest : rest;
            return given + sep + rest;
        });
    }
}

/// <summary>Normalisation of the virtual, <c>/</c>-separated paths of rooted and in-memory file systems.</summary>
internal static class VirtualPaths
{
    /// <summary>
    /// The absolute normalised form of <paramref name="path"/>: <c>\</c> read as <c>/</c>, relative
    /// paths taken from <paramref name="currentDirectory"/>, <c>.</c> and empty segments dropped,
    /// <c>..</c> removing the previous segment (never above <c>/</c>), no trailing <c>/</c>.
    /// </summary>
    public static string Normalize(string path, string currentDirectory)
    {
        ArgumentNullException.ThrowIfNull(path);
        path = path.Replace('\\', '/');
        string combined = path.StartsWith('/') ? path : currentDirectory.Replace('\\', '/').TrimEnd('/') + "/" + path;
        var parts = new List<string>();
        foreach (var seg in combined.Split('/'))
        {
            if (seg.Length == 0 || seg == ".") continue;
            if (seg == "..")
            {
                if (parts.Count > 0) parts.RemoveAt(parts.Count - 1);
                continue;
            }
            parts.Add(seg);
        }
        return "/" + string.Join("/", parts);
    }

    /// <summary>The parent of a normalised path; null for <c>/</c>.</summary>
    public static string? Parent(string normalized)
    {
        if (normalized == "/") return null;
        int cut = normalized.LastIndexOf('/');
        return cut <= 0 ? "/" : normalized[..cut];
    }
}
