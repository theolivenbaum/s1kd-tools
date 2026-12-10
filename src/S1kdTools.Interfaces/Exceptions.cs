// SPDX-License-Identifier: MIT

namespace S1kdTools.Editing
{
    /// <summary>Raised when an edit command cannot be applied to the document it addresses.</summary>
    public sealed class EditCommandException(string message) : Exception(message);

    /// <summary>
    /// An edit made against a revision that is no longer the current one could not be
    /// put on top of what the document became meanwhile.
    /// </summary>
    public sealed class EditConflictException(string message) : Exception(message);
}

namespace S1kdTools
{
    /// <summary>No implementation of <see cref="IS1kdTools"/> could be found: S1kdTools.Core is not loaded.</summary>
    public sealed class S1kdToolsNotAvailableException(string message) : Exception(message);
}
