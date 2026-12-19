namespace S1kdTools.Editing;

/// <summary>
/// A three-way merge of text: put the changes one author made to a revision on top
/// of what the document became meanwhile.
///
/// <b>Why text, and not the commands.</b> A command addresses its element by a
/// positional path, and a concurrent insert renumbers the paths after it - so
/// replaying "set the text of <c>para[3]</c>" against a document someone has since
/// added a paragraph to edits the wrong paragraph, silently. The text the command
/// produced has no such problem: it is the base with a few characters changed, and
/// those characters are found again in the current document by the ordinary diff3
/// argument. A WYSIWYG edit is applied to the revision its author saw, the result is
/// diffed against that revision, and the difference is what is merged.
///
/// <b>Overlaps are refused, not guessed.</b> Two edits to the same stretch of text
/// are a conflict, and the caller is told so (it re-projects and the author sees the
/// other person's version). Edits that only touch at a boundary are both kept.
/// </summary>
public static class TextMerge
{
    /// <summary>One change against a base text: replace <see cref="Length"/> characters at <see cref="Start"/> with <see cref="Text"/>.</summary>
    public readonly record struct Hunk(int Start, int Length, string Text)
    {
        /// <summary>The first base offset after the replaced range.</summary>
        public int End => Start + Length;
    }

    // Past this many cells the line LCS costs more than a coarser hunk is worth.
    private const long MaxLineCells = 4_000_000;

    /// <summary>
    /// Merge <paramref name="ours"/> (an edit of <paramref name="baseText"/>) into
    /// <paramref name="theirs"/> (what <paramref name="baseText"/> became meanwhile).
    /// </summary>
    /// <returns>Whether the two edits could both be kept. <paramref name="merged"/> is null when not.</returns>
    public static bool TryMerge(string baseText, string ours, string theirs, out string? merged)
    {
        baseText ??= "";
        ours ??= "";
        theirs ??= "";

        if (string.Equals(baseText, theirs, StringComparison.Ordinal)) { merged = ours; return true; }
        if (string.Equals(baseText, ours, StringComparison.Ordinal)) { merged = theirs; return true; }
        if (string.Equals(ours, theirs, StringComparison.Ordinal)) { merged = ours; return true; }

        List<Hunk> other = Diff(baseText, theirs);

        // A change both sides made is one change, kept once. It is common rather than
        // rare: the editor re-serializes the document it edits, so the first edit by
        // each of two authors rewrites the same declaration and empty-element tags.
        var made = new HashSet<Hunk>(other);
        List<Hunk> mine = Diff(baseText, ours).Where(h => !made.Contains(h)).ToList();

        // Both lists are sorted and non-overlapping, so a single sweep finds a clash.
        int j = 0;
        foreach (Hunk h in mine)
        {
            while (j < other.Count && Before(other[j], h)) j++;

            for (int k = j; k < other.Count && !Before(h, other[k]); k++)
            {
                if (Clash(h, other[k])) { merged = null; return false; }
            }
        }

        var all = new List<(Hunk Hunk, int Order)>(mine.Count + other.Count);
        all.AddRange(other.Select(h => (h, 0)));
        all.AddRange(mine.Select(h => (h, 1)));

        // Theirs before ours at the same point: an insertion both made at one offset
        // keeps the one already in the document first, which is what its author sees.
        all.Sort((a, b) => a.Hunk.Start != b.Hunk.Start ? a.Hunk.Start.CompareTo(b.Hunk.Start) : a.Order.CompareTo(b.Order));

        var sb = new System.Text.StringBuilder(theirs.Length + ours.Length - baseText.Length + 16);
        int at = 0;
        foreach (var (hunk, _) in all)
        {
            sb.Append(baseText, at, hunk.Start - at);
            sb.Append(hunk.Text);
            at = hunk.End;
        }
        sb.Append(baseText, at, baseText.Length - at);

        merged = sb.ToString();
        return true;
    }

    // a lies wholly before b, with nothing of b touching it.
    private static bool Before(Hunk a, Hunk b) => a.End < b.Start || (a.End == b.Start && a.Length > 0 && b.Length > 0);

    private static bool Clash(Hunk a, Hunk b)
    {
        // Two insertions at one point: both kept, in a fixed order.
        if (a.Length == 0 && b.Length == 0) return false;

        // An insertion at the edge of a replaced range is next to it, not in it.
        if (a.Length == 0) return a.Start > b.Start && a.Start < b.End;
        if (b.Length == 0) return b.Start > a.Start && b.Start < a.End;

        return a.Start < b.End && b.Start < a.End;
    }

    /// <summary>
    /// The hunks that turn <paramref name="a"/> into <paramref name="b"/>, sorted and
    /// non-overlapping, each as small as a line diff then a character trim makes it.
    /// </summary>
    public static List<Hunk> Diff(string a, string b)
    {
        var hunks = new List<Hunk>();
        if (string.Equals(a, b, StringComparison.Ordinal)) return hunks;

        int prefix = 0, limit = Math.Min(a.Length, b.Length);
        while (prefix < limit && a[prefix] == b[prefix]) prefix++;

        int suffix = 0;
        while (suffix < limit - prefix && a[a.Length - 1 - suffix] == b[b.Length - 1 - suffix]) suffix++;

        // Back off to whole lines, so the line diff below sees whole lines.
        while (prefix > 0 && a[prefix - 1] != '\n') prefix--;
        while (suffix > 0 && a.Length - suffix - 1 >= 0 && a[a.Length - suffix - 1] != '\n') suffix--;

        string oldMid = a.Substring(prefix, a.Length - prefix - suffix);
        string newMid = b.Substring(prefix, b.Length - prefix - suffix);

        string[] oldLines = SplitLines(oldMid);
        string[] newLines = SplitLines(newMid);

        if ((long)oldLines.Length * newLines.Length > MaxLineCells || oldLines.Length <= 1 || newLines.Length <= 1)
        {
            AddTrimmed(hunks, oldMid, newMid, prefix);
            return hunks;
        }

        // LCS over lines.
        int n = oldLines.Length, m = newLines.Length;
        var table = new int[n + 1, m + 1];
        for (int i = n - 1; i >= 0; i--)
            for (int k = m - 1; k >= 0; k--)
                table[i, k] = oldLines[i] == newLines[k] ? table[i + 1, k + 1] + 1 : Math.Max(table[i + 1, k], table[i, k + 1]);

        int oi = 0, ni = 0, oldPos = prefix;
        int runOldStart = -1, runOld = 0;
        var runNew = new System.Text.StringBuilder();

        void Flush(ref int start, ref int oldLen, System.Text.StringBuilder text)
        {
            if (start < 0) return;
            AddTrimmed(hunks, a.Substring(start, oldLen), text.ToString(), start);
            start = -1; oldLen = 0; text.Clear();
        }

        while (oi < n || ni < m)
        {
            if (oi < n && ni < m && oldLines[oi] == newLines[ni])
            {
                Flush(ref runOldStart, ref runOld, runNew);
                oldPos += oldLines[oi].Length;
                oi++; ni++;
            }
            else if (ni < m && (oi == n || table[oi, ni + 1] >= table[oi + 1, ni]))
            {
                if (runOldStart < 0) runOldStart = oldPos;
                runNew.Append(newLines[ni]);
                ni++;
            }
            else
            {
                if (runOldStart < 0) runOldStart = oldPos;
                runOld += oldLines[oi].Length;
                oldPos += oldLines[oi].Length;
                oi++;
            }
        }
        Flush(ref runOldStart, ref runOld, runNew);

        return hunks;
    }

    private static void AddTrimmed(List<Hunk> hunks, string oldText, string newText, int offset)
    {
        int p = 0, limit = Math.Min(oldText.Length, newText.Length);
        while (p < limit && oldText[p] == newText[p]) p++;
        int s = 0;
        while (s < limit - p && oldText[oldText.Length - 1 - s] == newText[newText.Length - 1 - s]) s++;

        if (p > 0 && char.IsHighSurrogate(oldText[p - 1])) p--;
        if (s > 0 && char.IsLowSurrogate(oldText[oldText.Length - s])) s--;

        int length = oldText.Length - p - s;
        string insert = newText.Substring(p, newText.Length - p - s);
        if (length == 0 && insert.Length == 0) return;

        hunks.Add(new Hunk(offset + p, length, insert));
    }

    // Lines keep their terminator, so concatenating them is the original text.
    private static string[] SplitLines(string text)
    {
        var lines = new List<string>();
        int start = 0;
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] == '\n') { lines.Add(text.Substring(start, i - start + 1)); start = i + 1; }
        }
        if (start < text.Length) lines.Add(text.Substring(start));
        return [.. lines];
    }
}
