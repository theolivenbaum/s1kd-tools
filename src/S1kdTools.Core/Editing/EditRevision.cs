using System.Security.Cryptography;
using System.Text;

namespace S1kdTools.Editing;

/// <summary>
/// The name of one revision of a document's text, so an edit can say which text its
/// paths were projected from.
///
/// A block's path is only valid against the revision it was projected from. A host
/// where several people edit one object therefore has to know, for every edit, what
/// its author was looking at; this is that name. It is the text's hash rather than a
/// counter so that two servers, or one server after a restart, agree on it without
/// keeping anything.
/// </summary>
public static class EditRevision
{
    /// <summary>The revision of <paramref name="xml"/>: 16 hex digits of its SHA-256.</summary>
    public static string Of(string? xml)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(xml ?? ""));
        return Convert.ToHexString(hash, 0, 8).ToLowerInvariant();
    }
}
