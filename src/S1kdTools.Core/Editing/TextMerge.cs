// SPDX-License-Identifier: MIT

using System.Text;

namespace S1kdTools.Editing;

/// <summary>Three-way text merging over a line diff with character-trimmed hunks.</summary>
public static class TextMerge
{
    /// <summary>Replace <see cref="Length"/> characters at <see cref="Start"/> with <see cref="Text"/>.</summary>
    public readonly record struct Hunk(int Start, int Length, string Text)
    {
        public int End => Start + Length;
    }

    private const long LcsLimit = 4_000_000;

    /// <summary>The hunks turning <paramref name="a"/> into <paramref name="b"/>: sorted, non-overlapping.</summary>
    public static List<Hunk> Diff(string a, string b)
    {
        a ??= "";
        b ??= "";
        var hunks = new List<Hunk>();
        if (string.Equals(a, b, StringComparison.Ordinal)) return hunks;

        int min = Math.Min(a.Length, b.Length);
        int p = 0;
        while (p < min && a[p] == b[p]) p++;
        int s = 0;
        while (s < min - p && a[a.Length - 1 - s] == b[b.Length - 1 - s]) s++;

        while (p > 0 && a[p - 1] != '\n') p--;
        // A suffix that is the whole of a starts at a line start (the start of the text).
        while (s > 0 && s < a.Length && a[a.Length - s - 1] != '\n') s--;

        string oldMid = a.Substring(p, a.Length - s - p);
        string newMid = b.Substring(p, b.Length - s - p);
        var oldLines = Lines(oldMid);
        var newLines = Lines(newMid);

        if (oldLines.Count <= 1 || newLines.Count <= 1 || (long)oldLines.Count * newLines.Count > LcsLimit)
        {
            AddTrimmed(hunks, oldMid, newMid, p);
            return hunks;
        }

        int n = oldLines.Count, m = newLines.Count;
        var lcs = new int[n + 1, m + 1];
        for (int i = n - 1; i >= 0; i--)
            for (int j = m - 1; j >= 0; j--)
                lcs[i, j] = string.Equals(oldLines[i], newLines[j], StringComparison.Ordinal)
                    ? lcs[i + 1, j + 1] + 1
                    : Math.Max(lcs[i + 1, j], lcs[i, j + 1]);

        int oi = 0, nj = 0, offset = p;
        int runStart = -1, runLength = 0;
        var runText = new StringBuilder();

        void Flush()
        {
            if (runStart < 0) return;
            AddTrimmed(hunks, a.Substring(runStart, runLength), runText.ToString(), runStart);
            runStart = -1;
            runLength = 0;
            runText.Clear();
        }

        while (oi < n || nj < m)
        {
            if (oi < n && nj < m && string.Equals(oldLines[oi], newLines[nj], StringComparison.Ordinal))
            {
                Flush();
                offset += oldLines[oi].Length;
                oi++;
                nj++;
            }
            else if (nj < m && (oi == n || lcs[oi, nj + 1] >= lcs[oi + 1, nj]))
            {
                if (runStart < 0) runStart = offset;
                runText.Append(newLines[nj]);
                nj++;
            }
            else
            {
                if (runStart < 0) runStart = offset;
                runLength += oldLines[oi].Length;
                offset += oldLines[oi].Length;
                oi++;
            }
        }
        Flush();
        return hunks;
    }

    private static List<string> Lines(string text)
    {
        var lines = new List<string>();
        int start = 0;
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] != '\n') continue;
            lines.Add(text.Substring(start, i + 1 - start));
            start = i + 1;
        }
        if (start < text.Length) lines.Add(text[start..]);
        return lines;
    }

    private static void AddTrimmed(List<Hunk> hunks, string old, string neu, int offset)
    {
        int min = Math.Min(old.Length, neu.Length);
        int q = 0;
        while (q < min && old[q] == neu[q]) q++;
        int r = 0;
        while (r < min - q && old[old.Length - 1 - r] == neu[neu.Length - 1 - r]) r++;

        if (q > 0 && char.IsHighSurrogate(old[q - 1])) q--;
        if (r > 0 && char.IsLowSurrogate(old[old.Length - r])) r--;

        if (old.Length - q - r == 0 && neu.Length - q - r == 0) return;
        hunks.Add(new Hunk(offset + q, old.Length - q - r, neu.Substring(q, neu.Length - q - r)));
    }

    /// <summary>
    /// Merges <paramref name="ours"/> and <paramref name="theirs"/>, both edited from
    /// <paramref name="baseText"/>. False (and a null result) when the two edits overlap.
    /// </summary>
    public static bool TryMerge(string baseText, string ours, string theirs, out string? merged)
    {
        baseText ??= "";
        ours ??= "";
        theirs ??= "";

        if (string.Equals(baseText, theirs, StringComparison.Ordinal)) { merged = ours; return true; }
        if (string.Equals(baseText, ours, StringComparison.Ordinal)) { merged = theirs; return true; }
        if (string.Equals(ours, theirs, StringComparison.Ordinal)) { merged = ours; return true; }

        var other = Diff(baseText, theirs);
        var theirSet = new HashSet<Hunk>(other);
        var mine = Diff(baseText, ours).Where(h => !theirSet.Contains(h)).ToList();

        int k0 = 0;
        foreach (var h in mine)
        {
            while (k0 < other.Count && Before(other[k0], h)) k0++;
            for (int k = k0; k < other.Count && !Before(h, other[k]); k++)
            {
                if (Clash(h, other[k]))
                {
                    merged = null;
                    return false;
                }
            }
        }

        // Bug B4 fixed: a pure insertion or deletion of whole lines can come out of the trim
        // straddling a line boundary ("l2\n" deleted is trimmed to "2\nl"), and then an edit to
        // that line by the other side no longer overlaps it and the two merge into garbage. So the
        // check is repeated with every such hunk slid back onto its line boundaries; a clash there
        // is a conflict too. The merge itself is built from the hunks as diffed.
        var alignedMine = mine.Select(h => LineAligned(baseText, h)).ToList();
        var alignedOther = other.Select(h => LineAligned(baseText, h)).ToList();
        for (int i = 0; i < alignedMine.Count; i++)
        {
            for (int k = 0; k < alignedOther.Count; k++)
            {
                if (alignedMine[i] == mine[i] && alignedOther[k] == other[k]) continue;
                if (Clash(alignedMine[i], alignedOther[k]))
                {
                    merged = null;
                    return false;
                }
            }
        }

        // Rank: at one offset an insertion goes before a replacement that starts there (so the
        // cursor never runs backwards, which crashed the reference implementation: bug B3), and
        // theirs before ours.
        var all = other.Select(h => (Hunk: h, Rank: 0))
            .Concat(mine.Select(h => (Hunk: h, Rank: 1)))
            .OrderBy(x => x.Hunk.Start)
            .ThenBy(x => x.Hunk.Length == 0 ? 0 : 1)
            .ThenBy(x => x.Rank)
            .ToList();

        var sb = new StringBuilder(baseText.Length + 64);
        int at = 0;
        foreach (var (hunk, _) in all)
        {
            if (hunk.Start < at)
            {
                // Two hunks overlap in a way the clash test did not catch; refuse rather than garble.
                merged = null;
                return false;
            }
            sb.Append(baseText, at, hunk.Start - at);
            sb.Append(hunk.Text);
            at = hunk.End;
        }
        sb.Append(baseText, at, baseText.Length - at);
        merged = sb.ToString();
        return true;
    }

    /// <summary>
    /// A pure insertion or deletion slid, without changing what it does, to the nearest placement
    /// where it covers whole lines (it starts at a line start and its text ends with a newline).
    /// Any other hunk, or one with no such placement, is returned as it is.
    /// </summary>
    private static Hunk LineAligned(string a, Hunk h)
    {
        bool AtLineStart(int i) => i == 0 || a[i - 1] == '\n';

        if (h.Length == 0 && h.Text.Length > 0)
        {
            // Insertion of t at p: it can move left while a[p-1] equals t's last character, and
            // right while a[p] equals t's first, the text rotating as it goes.
            if (AtLineStart(h.Start) && h.Text[^1] == '\n') return h;
            Hunk? left = null, right = null;
            string t = h.Text;
            for (int p = h.Start; p > 0 && a[p - 1] == t[^1];)
            {
                t = a[p - 1] + t.Substring(0, t.Length - 1);
                p--;
                if (AtLineStart(p) && t[^1] == '\n') { left = new Hunk(p, 0, t); break; }
            }
            t = h.Text;
            for (int p = h.Start; p < a.Length && a[p] == t[0];)
            {
                t = t.Substring(1) + a[p];
                p++;
                if (AtLineStart(p) && t[^1] == '\n') { right = new Hunk(p, 0, t); break; }
            }
            return Nearest(h, left, right);
        }

        if (h.Length > 0 && h.Text.Length == 0)
        {
            // Deletion of a[s, e): it can move left while a[s-1] == a[e-1], right while a[s] == a[e].
            bool Whole(int s, int e) => AtLineStart(s) && a[e - 1] == '\n';
            if (Whole(h.Start, h.End)) return h;
            Hunk? left = null, right = null;
            for (int s = h.Start, e = h.End; s > 0 && a[s - 1] == a[e - 1];)
            {
                s--; e--;
                if (Whole(s, e)) { left = new Hunk(s, h.Length, ""); break; }
            }
            for (int s = h.Start, e = h.End; e < a.Length && a[s] == a[e];)
            {
                s++; e++;
                if (Whole(s, e)) { right = new Hunk(s, h.Length, ""); break; }
            }
            return Nearest(h, left, right);
        }

        return h;
    }

    private static Hunk Nearest(Hunk h, Hunk? left, Hunk? right)
    {
        if (left is null) return right ?? h;
        if (right is null) return left.Value;
        return h.Start - left.Value.Start <= right.Value.Start - h.Start ? left.Value : right.Value;
    }

    private static bool Before(Hunk x, Hunk y) =>
        x.End < y.Start || (x.End == y.Start && x.Length > 0 && y.Length > 0);

    private static bool Clash(Hunk x, Hunk y)
    {
        if (x.Length == 0 && y.Length == 0) return false;
        if (x.Length == 0) return y.Start < x.Start && x.Start < y.End;
        if (y.Length == 0) return x.Start < y.Start && y.Start < x.End;
        return x.Start < y.End && y.Start < x.End;
    }
}

/// <summary>Carrying an edit made against an older revision over to the current text.</summary>
public static class EditRebase
{
    public static string Apply(string baseXml, IReadOnlyList<EditCommand> commands, string currentXml, EditProfile? profile = null)
    {
        var session = EditSession.Parse(baseXml, profile);
        session.Apply(commands);
        return Merge(baseXml, session.Xml, currentXml);
    }

    public static string Merge(string baseXml, string editedXml, string currentXml)
    {
        if (!TextMerge.TryMerge(baseXml, editedXml, currentXml, out string? merged) || merged is null)
            throw new EditConflictException(
                "Somebody else changed this part of the document at the same time. Their version is shown; make the change again if it still applies.");

        try
        {
            XmlUtils.ReadMem(merged);
        }
        catch (System.Xml.XmlException)
        {
            throw new EditConflictException(
                "This change and one made at the same time by somebody else do not combine into a well-formed document. Their version is shown; make the change again if it still applies.");
        }

        return merged;
    }
}
