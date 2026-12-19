// SPDX-License-Identifier: MIT

using System.Text;

namespace S1kdTools.IO;

/// <summary>
/// A file system held in memory: for tests, previews, and hosts whose CSDB lives in a database or
/// an object store (load the objects in, run the operation, read the results out). Paths are
/// virtual, <c>/</c>-separated (<c>\</c> is read as <c>/</c>), case-sensitive, absolute from
/// <c>/</c>; relative ones resolve against <see cref="CurrentDirectory"/>. Enumeration is in
/// ordinal order. Thread-safe.
/// </summary>
public sealed class InMemoryFileSystem : IS1kdFileSystem
{
    private sealed record Entry(byte[] Data, DateTimeOffset Written);

    private readonly object _gate = new();
    private readonly SortedDictionary<string, Entry> _files = new(StringComparer.Ordinal);
    private readonly SortedSet<string> _directories = new(StringComparer.Ordinal) { "/" };
    private readonly TimeProvider _clock;
    private string _currentDirectory = "/";

    /// <summary>An empty file system (only <c>/</c>); write times come from <paramref name="clock"/> (default: the system clock).</summary>
    public InMemoryFileSystem(TimeProvider? clock = null) => _clock = clock ?? TimeProvider.System;

    /// <summary>The directory relative paths resolve against (default <c>/</c>); set it to an existing directory.</summary>
    public string CurrentDirectory
    {
        get { lock (_gate) return _currentDirectory; }
        set
        {
            string p = GetFullPath(value);
            lock (_gate)
            {
                if (!_directories.Contains(p)) throw new DirectoryNotFoundException($"Could not find a part of the path '{p}'.");
                _currentDirectory = p;
            }
        }
    }

    /// <inheritdoc />
    public string GetFullPath(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        string cwd;
        lock (_gate) cwd = _currentDirectory;
        return VirtualPaths.Normalize(path, cwd);
    }

    /// <summary>Adds (or replaces) a file, creating its directories.</summary>
    public InMemoryFileSystem AddFile(string path, byte[] content)
    {
        ArgumentNullException.ThrowIfNull(content);
        string p = GetFullPath(path);
        lock (_gate)
        {
            AddDirectoryLocked(VirtualPaths.Parent(p)!);
            if (_directories.Contains(p)) throw new IOException($"'{path}' is a directory.");
            _files[p] = new Entry((byte[])content.Clone(), _clock.GetUtcNow());
        }
        return this;
    }

    /// <summary>Adds (or replaces) a file holding <paramref name="text"/> as UTF-8 (no BOM), creating its directories.</summary>
    public InMemoryFileSystem AddFile(string path, string text) => AddFile(path, new UTF8Encoding(false).GetBytes(text));

    /// <summary>The bytes of a file.</summary>
    public byte[] GetBytes(string path)
    {
        string p = GetFullPath(path);
        lock (_gate)
            return _files.TryGetValue(p, out var e) ? (byte[])e.Data.Clone() : throw NotFound(GetFullPath(path));
    }

    /// <summary>A file's content as UTF-8 text.</summary>
    public string GetText(string path) => new UTF8Encoding(false).GetString(GetBytes(path));

    /// <summary>Every file (full paths), in ordinal order.</summary>
    public IReadOnlyList<string> AllFiles()
    {
        lock (_gate) return _files.Keys.ToList();
    }

    /// <inheritdoc />
    public bool FileExists(string path)
    {
        if (path is null) return false;
        string p = GetFullPath(path);
        lock (_gate) return _files.ContainsKey(p);
    }

    /// <inheritdoc />
    public bool DirectoryExists(string path)
    {
        if (path is null) return false;
        string p = GetFullPath(path);
        lock (_gate) return _directories.Contains(p);
    }

    /// <inheritdoc />
    public Stream OpenRead(string path)
    {
        string p = GetFullPath(path);
        lock (_gate)
        {
            if (_files.TryGetValue(p, out var e)) return new MemoryStream(e.Data, writable: false);
            if (_directories.Contains(p)) throw new UnauthorizedAccessException($"Access to the path '{GetFullPath(path)}' is denied.");
            if (!_directories.Contains(VirtualPaths.Parent(p)!)) throw new DirectoryNotFoundException($"Could not find a part of the path '{GetFullPath(path)}'.");
            throw NotFound(GetFullPath(path));
        }
    }

    /// <inheritdoc />
    public Stream Create(string path)
    {
        string p = GetFullPath(path);
        lock (_gate)
        {
            if (_directories.Contains(p)) throw new UnauthorizedAccessException($"Access to the path '{GetFullPath(path)}' is denied.");
            if (!_directories.Contains(VirtualPaths.Parent(p)!)) throw new DirectoryNotFoundException($"Could not find a part of the path '{GetFullPath(path)}'.");
            if (_readOnly.Contains(p)) throw new UnauthorizedAccessException($"Access to the path '{GetFullPath(path)}' is denied.");
            _files[p] = new Entry([], _clock.GetUtcNow());
        }
        return new CommitStream(this, p);
    }

    /// <inheritdoc />
    public void CreateDirectory(string path)
    {
        string p = GetFullPath(path);
        lock (_gate) AddDirectoryLocked(p);
    }

    private void AddDirectoryLocked(string p)
    {
        var chain = new List<string>();
        for (string? d = p; d is not null; d = VirtualPaths.Parent(d))
        {
            if (_files.ContainsKey(d)) throw new IOException($"'{d}' is a file.");
            chain.Add(d);
        }
        foreach (var d in chain) _directories.Add(d);
    }

    /// <inheritdoc />
    public void DeleteFile(string path)
    {
        string p = GetFullPath(path);
        lock (_gate)
        {
            if (_directories.Contains(p)) throw new UnauthorizedAccessException($"Access to the path '{GetFullPath(path)}' is denied.");
            if (!_directories.Contains(VirtualPaths.Parent(p)!)) throw new DirectoryNotFoundException($"Could not find a part of the path '{GetFullPath(path)}'.");
            _files.Remove(p);
            _readOnly.Remove(p);
        }
    }

    /// <inheritdoc />
    public void MoveFile(string source, string destination, bool overwrite = false)
    {
        string s = GetFullPath(source), d = GetFullPath(destination);
        lock (_gate)
        {
            if (!_files.TryGetValue(s, out var e)) throw NotFound(s);
            if (!_directories.Contains(VirtualPaths.Parent(d)!)) throw new DirectoryNotFoundException($"Could not find a part of the path '{GetFullPath(destination)}'.");
            if (_directories.Contains(d) || !overwrite && _files.ContainsKey(d) && s != d)
                throw new IOException($"The file '{destination}' already exists.");
            _files.Remove(s);
            _files[d] = e;
            if (_readOnly.Remove(s)) _readOnly.Add(d);
        }
    }

    /// <inheritdoc />
    public IEnumerable<string> EnumerateFiles(string directory, bool recursive = false) => Enumerate(directory, recursive, files: true);

    /// <inheritdoc />
    public IEnumerable<string> EnumerateDirectories(string directory, bool recursive = false) => Enumerate(directory, recursive, files: false);

    private List<string> Enumerate(string directory, bool recursive, bool files)
    {
        string p = GetFullPath(directory);
        List<string> found;
        lock (_gate)
        {
            if (!_directories.Contains(p)) throw new DirectoryNotFoundException($"Could not find a part of the path '{GetFullPath(directory)}'.");
            string prefix = p == "/" ? "/" : p + "/";
            IEnumerable<string> keys = files ? _files.Keys : _directories.Where(k => k != "/");
            found = keys.Where(k => k.StartsWith(prefix, StringComparison.Ordinal) && (recursive || k.IndexOf('/', prefix.Length) < 0))
                .Select(k => k[prefix.Length..]).ToList();
        }
        string given = directory.Replace('\\', '/').TrimEnd('/');
        bool absolute = directory.StartsWith('/') || directory.StartsWith('\\');
        return found.Select(rest => given.Length == 0 ? (absolute ? "/" + rest : rest) : given + "/" + rest).ToList();
    }

    /// <inheritdoc />
    public IEnumerable<string> EnumerateEntries(string directory) =>
        Enumerate(directory, false, files: true).Concat(Enumerate(directory, false, files: false))
            .OrderBy(p => p, StringComparer.Ordinal).ToList();

    /// <inheritdoc />
    public void MoveDirectory(string source, string destination)
    {
        string s = GetFullPath(source), d = GetFullPath(destination);
        lock (_gate)
        {
            if (!_directories.Contains(s)) throw new DirectoryNotFoundException($"Could not find a part of the path '{s}'.");
            if (_directories.Contains(d) || _files.ContainsKey(d)) throw new IOException($"Cannot create '{destination}' because a file or directory with the same name already exists.");
            if (!_directories.Contains(VirtualPaths.Parent(d)!)) throw new DirectoryNotFoundException($"Could not find a part of the path '{GetFullPath(destination)}'.");
            if (d.StartsWith(s + "/", StringComparison.Ordinal)) throw new IOException($"Cannot move '{source}' into itself.");
            string Re(string p) => p == s ? d : d + p[s.Length..];
            foreach (var dir in _directories.Where(p => p == s || p.StartsWith(s + "/", StringComparison.Ordinal)).ToList())
            {
                _directories.Remove(dir);
                _directories.Add(Re(dir));
            }
            foreach (var (file, entry) in _files.Where(kv => kv.Key.StartsWith(s + "/", StringComparison.Ordinal)).ToList())
            {
                _files.Remove(file);
                _files[Re(file)] = entry;
            }
            foreach (var ro in _readOnly.Where(p => p.StartsWith(s + "/", StringComparison.Ordinal)).ToList())
            {
                _readOnly.Remove(ro);
                _readOnly.Add(Re(ro));
            }
        }
    }

    private readonly HashSet<string> _readOnly = new(StringComparer.Ordinal);

    /// <inheritdoc />
    public bool IsReadOnly(string path)
    {
        string p = GetFullPath(path);
        lock (_gate)
        {
            if (!_files.ContainsKey(p) && !_directories.Contains(p)) throw NotFound(GetFullPath(path));
            return _readOnly.Contains(p);
        }
    }

    /// <inheritdoc />
    public void SetReadOnly(string path, bool readOnly)
    {
        string p = GetFullPath(path);
        lock (_gate)
        {
            if (!_files.ContainsKey(p) && !_directories.Contains(p)) throw NotFound(GetFullPath(path));
            if (readOnly) _readOnly.Add(p);
            else _readOnly.Remove(p);
        }
    }

    /// <inheritdoc />
    public DateTimeOffset GetLastWriteTime(string path)
    {
        string p = GetFullPath(path);
        lock (_gate)
            return _files.TryGetValue(p, out var e) ? e.Written : throw NotFound(GetFullPath(path));
    }

    private static FileNotFoundException NotFound(string path) => new($"Could not find file '{path}'.", path);

    private void Commit(string path, byte[] data)
    {
        lock (_gate) _files[path] = new Entry(data, _clock.GetUtcNow());
    }

    /// <summary>A writable stream whose content becomes the file's when flushed and on disposal.</summary>
    private sealed class CommitStream(InMemoryFileSystem owner, string path) : MemoryStream
    {
        private bool _committed;

        public override void Flush()
        {
            base.Flush();
            owner.Commit(path, ToArray());
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && !_committed)
            {
                _committed = true;
                owner.Commit(path, ToArray());
            }
            base.Dispose(disposing);
        }
    }
}
