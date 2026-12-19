// SPDX-License-Identifier: MIT

namespace S1kdTools.IO;

/// <summary>
/// The file system the library reads and writes CSDB objects, configuration files and generated
/// output through. Core never touches the disk except through one of these, so a host decides
/// where "files" are: the real disk (<c>PhysicalFileSystem</c>, optionally confined to a root
/// directory), memory (<c>InMemoryFileSystem</c>), or anything else that implements this.
///
/// Paths are strings. An implementation accepts both <c>/</c> and its own separator, resolves
/// relative paths against <see cref="CurrentDirectory"/>, and returns paths from enumeration in
/// the same form the directory was given (the directory joined with the entry's name).
/// Missing files and directories are reported the way <c>System.IO</c> reports them:
/// <see cref="FileNotFoundException"/> / <see cref="DirectoryNotFoundException"/> (both
/// <see cref="IOException"/>s).
/// </summary>
public interface IS1kdFileSystem
{
    /// <summary>The directory relative paths are resolved against.</summary>
    string CurrentDirectory { get; }

    /// <summary>The absolute, normalised form of <paramref name="path"/> (no file system access).</summary>
    string GetFullPath(string path);

    /// <summary>Whether <paramref name="path"/> names an existing file.</summary>
    bool FileExists(string path);

    /// <summary>Whether <paramref name="path"/> names an existing directory.</summary>
    bool DirectoryExists(string path);

    /// <summary>Opens an existing file for reading. The caller disposes the stream.</summary>
    Stream OpenRead(string path);

    /// <summary>
    /// Creates or truncates a file and opens it for writing; its directory must exist. The
    /// content is the file's once the stream is disposed. The caller disposes the stream.
    /// </summary>
    Stream Create(string path);

    /// <summary>Creates a directory and any missing parents; nothing happens when it exists.</summary>
    void CreateDirectory(string path);

    /// <summary>Deletes a file; nothing happens when it does not exist.</summary>
    void DeleteFile(string path);

    /// <summary>Moves (renames) a file.</summary>
    void MoveFile(string source, string destination, bool overwrite = false);

    /// <summary>The files in <paramref name="directory"/> (and its subdirectories when <paramref name="recursive"/>).</summary>
    IEnumerable<string> EnumerateFiles(string directory, bool recursive = false);

    /// <summary>The subdirectories of <paramref name="directory"/> (and theirs when <paramref name="recursive"/>).</summary>
    IEnumerable<string> EnumerateDirectories(string directory, bool recursive = false);

    /// <summary>
    /// The files and subdirectories of <paramref name="directory"/>, in the order the file system
    /// keeps them (not sorted).
    /// </summary>
    IEnumerable<string> EnumerateEntries(string directory);

    /// <summary>Moves (renames) a directory and everything in it.</summary>
    void MoveDirectory(string source, string destination);

    /// <summary>When the file was last written.</summary>
    DateTimeOffset GetLastWriteTime(string path);

    /// <summary>Whether the file is read-only (cannot be written by this process).</summary>
    bool IsReadOnly(string path);

    /// <summary>Makes the file read-only (on Unix: removes every write permission bit) or writable again.</summary>
    void SetReadOnly(string path, bool readOnly);

    /// <summary>
    /// Creates a symbolic link at <paramref name="path"/> pointing to <paramref name="target"/>.
    /// File systems without links throw <see cref="NotSupportedException"/> (the default).
    /// </summary>
    void CreateSymbolicLink(string path, string target) =>
        throw new NotSupportedException("This file system has no symbolic links.");

    /// <summary>
    /// The path of <paramref name="path"/> on the machine's own disk, when there is one; null
    /// otherwise (the default). Only third-party components that insist on a real path (font
    /// directories handed to the PDF renderer, a PDF opened by the PDF reader) use it.
    /// </summary>
    string? GetPhysicalPath(string path) => null;
}
