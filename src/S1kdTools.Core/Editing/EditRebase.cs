namespace S1kdTools.Editing;

/// <summary>
/// An edit made against a revision that is no longer the current one could not be
/// put on top of what the document became meanwhile.
/// </summary>
public sealed class EditConflictException(string message) : Exception(message);

/// <summary>
/// Applying an edit to the revision its author saw, and carrying the result over to
/// the document as it is now.
///
/// This is the whole of what a host needs to let several people edit one object
/// through the block editor: keep the texts it has recently handed out by
/// <see cref="EditRevision"/>, and when an edit names one that is not current, apply
/// it there and merge (<see cref="TextMerge"/>). Paths stay valid because they are
/// resolved against the text they were projected from.
/// </summary>
public static class EditRebase
{
    /// <summary>
    /// The text that results from applying <paramref name="commands"/> to
    /// <paramref name="baseXml"/> and merging that into <paramref name="currentXml"/>.
    /// </summary>
    /// <exception cref="EditCommandException">A command could not be applied to the base.</exception>
    /// <exception cref="EditConflictException">Somebody else changed the same text meanwhile.</exception>
    public static string Apply(string baseXml, IReadOnlyList<EditCommand> commands, string currentXml, EditProfile? profile = null)
    {
        EditSession session = EditSession.Parse(baseXml, profile);
        session.Apply(commands);
        return Merge(baseXml, session.Xml, currentXml);
    }

    /// <summary>
    /// <paramref name="editedXml"/> (an edit of <paramref name="baseXml"/>) carried over
    /// to <paramref name="currentXml"/>.
    /// </summary>
    /// <exception cref="EditConflictException">The two edits overlap, or merging them is not well-formed XML.</exception>
    public static string Merge(string baseXml, string editedXml, string currentXml)
    {
        if (!TextMerge.TryMerge(baseXml, editedXml, currentXml, out string? merged))
        {
            throw new EditConflictException("Somebody else changed this part of the document at the same time. Their version is shown; make the change again if it still applies.");
        }

        try
        {
            XmlUtils.ReadMem(merged!);
        }
        catch (System.Xml.XmlException)
        {
            throw new EditConflictException("This change and one made at the same time by somebody else do not combine into a well-formed document. Their version is shown; make the change again if it still applies.");
        }

        return merged!;
    }
}
