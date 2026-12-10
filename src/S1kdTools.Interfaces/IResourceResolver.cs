// SPDX-License-Identifier: MIT

namespace S1kdTools;

/// <summary>
/// Where a name a CSDB object refers to — an imported stylesheet, an illustration,
/// anything else fetched by name — turns into bytes.
///
/// The tools resolve names from disk by default, because that is where a CSDB
/// usually is. A CSDB that lives somewhere else — a content management system, an
/// object store, a database, a zip — supplies one of these instead, and nothing
/// else changes:
///
/// <code>
/// var icns = ResourceResolvers.FromDelegate(name =>
///     _store.TryOpen("icn/" + name, out Stream? s) ? s : null);
/// </code>
///
/// Only <see cref="Open"/> has to be implemented. <see cref="LocalPath"/> is an
/// optimisation with a default of "there isn't one".
/// </summary>
public interface IResourceResolver
{
    /// <summary>
    /// Open <paramref name="name"/>, or return null when this resolver does not
    /// have it. The caller disposes the stream.
    /// </summary>
    /// <param name="name">
    /// The name as the document refers to it — a stylesheet's file name, an ICN's
    /// identifier. Treat it as untrusted: it came out of a file.
    /// </param>
    Stream? Open(string name);

    /// <summary>
    /// A path on the local file system for <paramref name="name"/>, when there
    /// happens to be one. Null otherwise, which is the default.
    ///
    /// It is an optimisation, and only that. A resolver that already has the file
    /// on disk says so here, and its bytes are never read into memory: the name is
    /// passed on and whatever opens it opens the file. A resolver that answers null
    /// has its bytes read once and held for as long as the operation needs them,
    /// which for a page preview is one layout.
    /// </summary>
    string? LocalPath(string name) => null;
}
