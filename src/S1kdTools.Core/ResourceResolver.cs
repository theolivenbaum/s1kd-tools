// SPDX-License-Identifier: MIT

using System.Xml;
using S1kdTools.IO;

namespace S1kdTools;

/// <summary>Factories for <see cref="IResourceResolver"/>.</summary>
public static class ResourceResolvers
{
    /// <summary>A resolver that has nothing.</summary>
    public static IResourceResolver None { get; } = new NoneResolver();

    /// <summary>
    /// Files in one or more directories of <paramref name="fileSystem"/>, searched in order; only a
    /// name's leaf is used. Relative directories are made absolute against the file system's current
    /// directory now. <see cref="IResourceResolver.LocalPath"/> answers only for files on the machine's disk.
    /// </summary>
    public static IResourceResolver Directory(IS1kdFileSystem fileSystem, IEnumerable<string> directories, IEnumerable<string>? extensions = null)
    {
        ArgumentNullException.ThrowIfNull(fileSystem);
        ArgumentNullException.ThrowIfNull(directories);
        var dirs = directories.Where(d => !string.IsNullOrWhiteSpace(d)).Select(fileSystem.GetFullPath).ToList();
        var exts = extensions?.ToList() ?? [];
        return new DirectoryResolver(fileSystem, dirs, exts);
    }

    /// <summary>Files in one or more directories of <paramref name="fileSystem"/>, with no extensions tried.</summary>
    public static IResourceResolver Directory(IS1kdFileSystem fileSystem, params string[] directories) =>
        Directory(fileSystem, (IEnumerable<string>)directories, null);

    /// <summary>The library's embedded resources under <paramref name="prefix"/>.</summary>
    public static IResourceResolver Embedded(string prefix = "") => new EmbeddedResolver(prefix);

    /// <summary>The first resolver that has a name wins.</summary>
    public static IResourceResolver Compose(params IResourceResolver?[] resolvers) =>
        new ComposedResolver(resolvers.Where(r => r is not null).Cast<IResourceResolver>().ToList());

    /// <summary>A resolver over a delegate.</summary>
    public static IResourceResolver FromDelegate(Func<string, Stream?> open)
    {
        ArgumentNullException.ThrowIfNull(open);
        return new DelegateResolver(open);
    }

    private sealed class NoneResolver : IResourceResolver
    {
        public Stream? Open(string name) => null;
        public string? LocalPath(string name) => null;
    }

    private sealed class DirectoryResolver(IS1kdFileSystem fs, List<string> directories, List<string> extensions) : IResourceResolver
    {
        public Stream? Open(string name)
        {
            string? path = Find(name);
            return path is null ? null : fs.OpenRead(path);
        }

        public string? LocalPath(string name) => Find(name) is { } path ? fs.GetPhysicalPath(path) : null;

        private string? Find(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            int cut = Math.Max(name.LastIndexOf('/'), name.LastIndexOf('\\'));
            string leaf = cut >= 0 ? name[(cut + 1)..] : name;
            if (leaf.Length == 0) return null;

            foreach (var dir in directories)
            {
                string candidate = Path.Combine(dir, leaf);
                if (fs.FileExists(candidate)) return candidate;

                foreach (var ext in extensions)
                {
                    string upper = candidate + ext.ToUpperInvariant();
                    if (fs.FileExists(upper)) return upper;
                    string lower = candidate + ext.ToLowerInvariant();
                    if (fs.FileExists(lower)) return lower;
                }
            }

            return null;
        }
    }

    private sealed class EmbeddedResolver(string prefix) : IResourceResolver
    {
        private readonly string _prefix = prefix.TrimEnd('/');

        public Stream? Open(string name) =>
            EmbeddedResources.Open(_prefix.Length == 0 ? name : _prefix + "/" + name);

        public string? LocalPath(string name) => null;
    }

    private sealed class ComposedResolver(List<IResourceResolver> resolvers) : IResourceResolver
    {
        public Stream? Open(string name)
        {
            foreach (var r in resolvers)
            {
                var s = r.Open(name);
                if (s is not null) return s;
            }
            return null;
        }

        public string? LocalPath(string name)
        {
            foreach (var r in resolvers)
            {
                string? path = r.LocalPath(name);
                if (path is not null) return path;
                using var s = r.Open(name);
                if (s is not null) return null;
            }
            return null;
        }
    }

    private sealed class DelegateResolver(Func<string, Stream?> open) : IResourceResolver
    {
        public Stream? Open(string name) => open(name);
        public string? LocalPath(string name) => null;
    }
}

/// <summary>An <see cref="XmlResolver"/> that resolves stylesheet imports and documents through an <see cref="IResourceResolver"/>.</summary>
public sealed class ResourceXmlResolver : XmlResolver
{
    /// <summary>The base URI given to a stylesheet that has no address of its own.</summary>
    public const string OpaqueBaseUri = "s1kd-resource:///";

    private readonly IResourceResolver _resources;
    private readonly IS1kdFileSystem? _fileSystem;

    /// <summary>
    /// Names resolve through <paramref name="resources"/> by leaf; a <c>file:</c> URI it does not have is
    /// read from <paramref name="fileSystem"/> when one is given (never from anywhere else).
    /// </summary>
    public ResourceXmlResolver(IResourceResolver resources, IS1kdFileSystem? fileSystem = null)
    {
        _resources = resources ?? throw new ArgumentNullException(nameof(resources));
        _fileSystem = fileSystem;
    }

    public override Uri ResolveUri(Uri? baseUri, string? relativeUri) =>
        new(baseUri ?? new Uri(OpaqueBaseUri), relativeUri ?? "");

    public override object GetEntity(Uri absoluteUri, string? role, Type? ofObjectToReturn)
    {
        ArgumentNullException.ThrowIfNull(absoluteUri);

        string local = absoluteUri.IsAbsoluteUri ? Uri.UnescapeDataString(absoluteUri.AbsolutePath) : absoluteUri.OriginalString;
        if (absoluteUri.IsAbsoluteUri && absoluteUri.IsFile) local = absoluteUri.LocalPath;
        int cut = Math.Max(local.LastIndexOf('/'), local.LastIndexOf('\\'));
        string leaf = cut >= 0 ? local[(cut + 1)..] : local;

        var stream = _resources.Open(leaf);
        if (stream is not null) return stream;

        if (_fileSystem is not null && _fileSystem.PathOf(absoluteUri) is { } path && _fileSystem.FileExists(path))
            return _fileSystem.OpenRead(path);

        throw new FileNotFoundException($"'{leaf}' was not found by the resource resolver.", leaf);
    }
}
