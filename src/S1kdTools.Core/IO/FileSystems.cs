// SPDX-License-Identifier: MIT

namespace S1kdTools.IO;

/// <summary>Combinators over <see cref="IS1kdFileSystem"/>.</summary>
public static class FileSystems
{
    /// <summary>
    /// The same file system seen from another current directory: relative paths resolve against
    /// <paramref name="currentDirectory"/> (itself relative to <paramref name="fileSystem"/>'s), and
    /// enumeration returns paths in the form the directory was given. What a tool's "work in this
    /// directory" option uses instead of changing the process's current directory.
    /// </summary>
    public static IS1kdFileSystem WithCurrentDirectory(this IS1kdFileSystem fileSystem, string currentDirectory)
    {
        ArgumentNullException.ThrowIfNull(fileSystem);
        ArgumentException.ThrowIfNullOrEmpty(currentDirectory);
        if (fileSystem is RelativeFileSystem r) fileSystem = r.Inner;
        return new RelativeFileSystem(fileSystem, fileSystem.GetFullPath(currentDirectory));
    }

    private sealed class RelativeFileSystem(IS1kdFileSystem inner, string cwd) : IS1kdFileSystem
    {
        public IS1kdFileSystem Inner => inner;

        private string R(string path)
        {
            ArgumentNullException.ThrowIfNull(path);
            if (path.Length == 0) return cwd;
            return Path.IsPathRooted(path) || path.StartsWith('/') ? path : cwd.TrimEnd('/', '\\') + "/" + path;
        }

        private IEnumerable<string> Back(IEnumerable<string> found, string directory)
        {
            string resolved = R(directory);
            if (ReferenceEquals(resolved, directory)) return found;
            return found.Select(p => p.StartsWith(resolved, StringComparison.Ordinal) ? directory + p[resolved.Length..] : p);
        }

        public string CurrentDirectory => cwd;
        public string GetFullPath(string path) => inner.GetFullPath(R(path));
        public bool FileExists(string path) => path is not null && inner.FileExists(R(path));
        public bool DirectoryExists(string path) => path is not null && inner.DirectoryExists(R(path));
        public Stream OpenRead(string path) => inner.OpenRead(R(path));
        public Stream Create(string path) => inner.Create(R(path));
        public void CreateDirectory(string path) => inner.CreateDirectory(R(path));
        public void DeleteFile(string path) => inner.DeleteFile(R(path));
        public void MoveFile(string source, string destination, bool overwrite = false) => inner.MoveFile(R(source), R(destination), overwrite);
        public IEnumerable<string> EnumerateFiles(string directory, bool recursive = false) => Back(inner.EnumerateFiles(R(directory), recursive), directory);
        public IEnumerable<string> EnumerateDirectories(string directory, bool recursive = false) => Back(inner.EnumerateDirectories(R(directory), recursive), directory);
        public IEnumerable<string> EnumerateEntries(string directory) => Back(inner.EnumerateEntries(R(directory)), directory);
        public void MoveDirectory(string source, string destination) => inner.MoveDirectory(R(source), R(destination));
        public DateTimeOffset GetLastWriteTime(string path) => inner.GetLastWriteTime(R(path));
        public bool IsReadOnly(string path) => inner.IsReadOnly(R(path));
        public void SetReadOnly(string path, bool readOnly) => inner.SetReadOnly(R(path), readOnly);
        public void CreateSymbolicLink(string path, string target) => inner.CreateSymbolicLink(R(path), target);
        public string? GetPhysicalPath(string path) => inner.GetPhysicalPath(R(path));
    }
}
