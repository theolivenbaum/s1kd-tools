// SPDX-License-Identifier: MIT

using System.Xml;
using S1kdTools.IO;

namespace S1kdTools;

/// <summary>
/// Source line numbers for the elements of a document: the line on which each element's start tag ends.
/// </summary>
public sealed class LineInfo
{
    private readonly Dictionary<XmlElement, int> _lines = new(ReferenceEqualityComparer.Instance);

    private LineInfo() { }

    /// <summary>Pairs the elements of <paramref name="doc"/> with the start tags found in <paramref name="source"/>.</summary>
    public static LineInfo Build(XmlDocument doc, string source)
    {
        var info = new LineInfo();
        var lines = ScanStartTagLines(source);
        int i = 0;

        foreach (XmlElement element in AllElements(doc))
        {
            if (i >= lines.Count) break;
            info._lines[element] = lines[i++];
        }

        return info;
    }

    /// <summary>As <see cref="Build"/>, reading the source from a file; empty if it cannot be read.</summary>
    public static LineInfo BuildFromFile(XmlDocument doc, IS1kdFileSystem fileSystem, string path)
    {
        string text;
        try
        {
            text = fileSystem.ReadAllText(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return new LineInfo();
        }
        return Build(doc, text);
    }

    /// <summary>The line of <paramref name="element"/>, or 0 when unknown.</summary>
    public int LineOf(XmlElement? element) =>
        element is not null && _lines.TryGetValue(element, out int line) ? line : 0;

    /// <summary>The line of an element, or of an attribute's owner; 0 for anything else.</summary>
    public int LineOfNode(XmlNode? node) => node switch
    {
        XmlAttribute a => LineOf(a.OwnerElement),
        XmlElement e => LineOf(e),
        _ => 0,
    };

    private static IEnumerable<XmlElement> AllElements(XmlNode node)
    {
        foreach (XmlNode child in node.ChildNodes)
        {
            if (child is XmlElement e)
            {
                yield return e;
                foreach (var d in AllElements(e)) yield return d;
            }
            else if (child.NodeType == XmlNodeType.EntityReference)
            {
                foreach (var d in AllElements(child)) yield return d;
            }
        }
    }

    private static List<int> ScanStartTagLines(string s)
    {
        var result = new List<int>();
        int line = 1;
        int i = 0;
        int n = s.Length;

        void Advance(int to)
        {
            for (; i < to && i < n; i++) if (s[i] == '\n') line++;
        }

        int Find(string what, int from)
        {
            int k = s.IndexOf(what, from, StringComparison.Ordinal);
            return k;
        }

        while (i < n)
        {
            int lt = s.IndexOf('<', i);
            if (lt < 0) break;
            Advance(lt);

            if (string.CompareOrdinal(s, i, "<!--", 0, 4) == 0)
            {
                int end = Find("-->", i + 4);
                if (end < 0) break;
                Advance(end + 3);
            }
            else if (string.CompareOrdinal(s, i, "<![CDATA[", 0, 9) == 0)
            {
                int end = Find("]]>", i + 9);
                if (end < 0) break;
                Advance(end + 3);
            }
            else if (string.CompareOrdinal(s, i, "<?", 0, 2) == 0)
            {
                int end = Find("?>", i + 2);
                if (end < 0) break;
                Advance(end + 2);
            }
            else if (string.CompareOrdinal(s, i, "<!", 0, 2) == 0)
            {
                // DOCTYPE (possibly with an internal subset) or another declaration.
                int k = i + 2;
                int depth = 0;
                char quote = '\0';
                for (; k < n; k++)
                {
                    char c = s[k];
                    if (quote != '\0') { if (c == quote) quote = '\0'; continue; }
                    if (c == '"' || c == '\'') { quote = c; continue; }
                    if (c == '[') depth++;
                    else if (c == ']') depth--;
                    else if (c == '<' && depth > 0 && string.CompareOrdinal(s, k, "<!--", 0, 4) == 0)
                    {
                        int end = Find("-->", k + 4);
                        if (end < 0) { k = n; break; }
                        k = end + 2;
                    }
                    else if (c == '>' && depth <= 0) break;
                }
                if (k >= n) break;
                Advance(k + 1);
            }
            else if (i + 1 < n && s[i + 1] == '/')
            {
                int end = s.IndexOf('>', i);
                if (end < 0) break;
                Advance(end + 1);
            }
            else
            {
                // Element start tag: find the closing '>' outside quotes.
                int k = i + 1;
                char quote = '\0';
                for (; k < n; k++)
                {
                    char c = s[k];
                    if (quote != '\0') { if (c == quote) quote = '\0'; continue; }
                    if (c == '"' || c == '\'') { quote = c; continue; }
                    if (c == '>') break;
                }
                if (k >= n) break;
                Advance(k);
                result.Add(line);
                Advance(k + 1);
            }
        }

        return result;
    }
}
