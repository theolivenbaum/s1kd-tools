// SPDX-License-Identifier: MIT

using S1kdTools.IO;

namespace S1kdTools.Schemas;

/// <summary>Factories for <see cref="IS1kdSchemaProvider"/>.</summary>
public static class SchemaProviders
{
    /// <summary>A provider that has nothing.</summary>
    public static IS1kdSchemaProvider None { get; } = new DelegateProvider(_ => null);

    /// <summary>The official S1000D schemas embedded in <c>S1kdTools.Schemas</c>.</summary>
    public static IS1kdSchemaProvider Official => S1000DSchemas.Default;

    /// <summary>The first provider that has a location wins; null entries are skipped.</summary>
    public static IS1kdSchemaProvider Compose(params IS1kdSchemaProvider?[] providers)
    {
        ArgumentNullException.ThrowIfNull(providers);
        var list = providers.Where(p => p is not null).Cast<IS1kdSchemaProvider>().ToList();
        return new DelegateProvider(uri =>
        {
            foreach (var p in list)
                if (p.Open(uri) is { } s) return s;
            return null;
        });
    }

    /// <summary>A provider over a delegate.</summary>
    public static IS1kdSchemaProvider FromDelegate(Func<Uri, Stream?> open)
    {
        ArgumentNullException.ThrowIfNull(open);
        return new DelegateProvider(open);
    }

    /// <summary>
    /// Schemas in directories of a file system, found from a location's URL path: for
    /// <c>http://host/S1000D_7/xml_schema_flat/proced.xsd</c> each directory is tried for
    /// <c>S1000D_7/xml_schema_flat/proced.xsd</c>, then <c>xml_schema_flat/proced.xsd</c>, then
    /// <c>proced.xsd</c> — so a directory can mirror the site or hold one issue's flat folder.
    /// Directories are searched in order.
    /// </summary>
    public static IS1kdSchemaProvider FromFileSystem(IS1kdFileSystem fileSystem, IEnumerable<string> directories)
    {
        ArgumentNullException.ThrowIfNull(fileSystem);
        ArgumentNullException.ThrowIfNull(directories);
        var dirs = directories.Where(d => !string.IsNullOrWhiteSpace(d)).ToList();
        return new DelegateProvider(uri =>
        {
            if (!uri.IsAbsoluteUri) return null;
            var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries).Select(Uri.UnescapeDataString).ToArray();
            if (segments.Length == 0 || segments.Any(s => s is "." or "..")) return null;
            foreach (var dir in dirs)
            {
                for (int skip = 0; skip < segments.Length; skip++)
                {
                    string candidate = dir.TrimEnd('/', '\\') + "/" + string.Join("/", segments[skip..]);
                    if (fileSystem.FileExists(candidate)) return fileSystem.OpenRead(candidate);
                }
            }
            return null;
        });
    }

    /// <summary>Schemas from an <see cref="IResourceResolver"/>, asked for by the location's file name.</summary>
    public static IS1kdSchemaProvider FromResolver(IResourceResolver resolver)
    {
        ArgumentNullException.ThrowIfNull(resolver);
        return new DelegateProvider(uri =>
        {
            string path = uri.IsAbsoluteUri ? Uri.UnescapeDataString(uri.AbsolutePath) : uri.OriginalString;
            int cut = path.LastIndexOf('/');
            string leaf = cut >= 0 ? path[(cut + 1)..] : path;
            return leaf.Length == 0 ? null : resolver.Open(leaf);
        });
    }

    private sealed class DelegateProvider(Func<Uri, Stream?> open) : IS1kdSchemaProvider
    {
        public Stream? Open(Uri location) => open(location ?? throw new ArgumentNullException(nameof(location)));
    }
}
