// SPDX-License-Identifier: MIT

using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml;
using S1kdTools.Editing;

namespace S1kdTools.Tests;

/// <summary>Loads the captured editing cases under specs/examples/editing and compares results with them.</summary>
internal static class EditingExamples
{
    public static string Root { get; } = TestUtil.Sample("specs", "examples", "editing");

    public static string Dir(params string[] parts) => Path.Combine([Root, .. parts]);

    /// <summary>The case directories under <paramref name="folder"/>, as xUnit member data.</summary>
    public static IEnumerable<object[]> Cases(string folder) =>
        Directory.GetDirectories(Path.Combine(Root, folder))
            .Select(Path.GetFileName)
            .OrderBy(n => n, StringComparer.Ordinal)
            .Select(n => new object[] { n! });

    public static string Read(string path) => File.ReadAllText(path, new UTF8Encoding(false));

    public static List<EditCommand> Commands(string path) =>
        JsonSerializer.Deserialize<List<EditCommand>>(Read(path), EditJson.Options)!;

    public static string Json(object value) => JsonSerializer.Serialize(value, EditJson.Options);

    /// <summary>Asserts two JSON texts are equal as values; on failure reports the first differing path.</summary>
    public static void AssertJsonEqual(string expected, string actual, string what)
    {
        var e = JsonNode.Parse(expected);
        var a = JsonNode.Parse(actual);
        if (JsonNode.DeepEquals(e, a)) return;
        string where = FirstDifference(e, a, "$");
        Assert.Fail($"{what}: JSON differs at {where}");
    }

    /// <summary>
    /// A captured model compared with this build's: exactly, unless the case (<c>&lt;folder&gt;/&lt;case&gt;</c>
    /// under specs/examples/editing) differs on purpose — a DEVIATION file, or an <c>editing/&lt;folder&gt;/&lt;case&gt;</c>
    /// line in deliberate-deviations.txt — where only narrowed insert options may differ (<see cref="AssertModelNarrowed"/>).
    /// </summary>
    public static void AssertModel(string caseKey, string expected, string actual)
    {
        if (TestUtil.IsDeliberateDeviation("editing", caseKey)) AssertModelNarrowed(expected, actual, caseKey);
        else AssertJsonEqual(expected, actual, caseKey + " (not listed as a deliberate deviation)");
    }

    /// <summary>A captured palette compared like <see cref="AssertModel"/> (<see cref="AssertPaletteNarrowed"/> when listed).</summary>
    public static void AssertPalette(string caseKey, string expected, string actual, params string[] mustDrop)
    {
        if (TestUtil.IsDeliberateDeviation("editing", caseKey)) AssertPaletteNarrowed(expected, actual, caseKey, mustDrop);
        else AssertJsonEqual(expected, actual, caseKey + " (not listed as a deliberate deviation)");
    }

    /// <summary>
    /// Insert options deliberately narrowed (REVIEW-data F14): the actual model equals the captured
    /// one in everything but <c>insertSiblings</c>/<c>insertChildren</c>, and each of those lists is
    /// an ordered sub-list of the captured one — the catalogue now offers less, never more.
    /// </summary>
    public static void AssertModelNarrowed(string expected, string actual, string what)
    {
        var e = JsonNode.Parse(expected);
        var a = JsonNode.Parse(actual);
        string? narrowing = CheckNarrowed(e, a, "$");
        if (narrowing is not null) Assert.Fail($"{what}: insert options not a narrowing at {narrowing}");
        Strip(e);
        Strip(a);
        if (JsonNode.DeepEquals(e, a)) return;
        Assert.Fail($"{what}: JSON differs at {FirstDifference(e, a, "$")}");
    }

    private static readonly string[] InsertKeys = ["insertSiblings", "insertChildren"];

    private static string? CheckNarrowed(JsonNode? e, JsonNode? a, string path)
    {
        if (e is JsonObject eo && a is JsonObject ao)
        {
            foreach (string key in InsertKeys)
            {
                if (eo[key] is not JsonArray el || ao[key] is not JsonArray al) continue;
                int j = 0;
                foreach (var option in al)
                {
                    while (j < el.Count && !JsonNode.DeepEquals(el[j], option)) j++;
                    if (j == el.Count) return $"{path}.{key}: {option?.ToJsonString()}";
                    j++;
                }
            }
            foreach (var kv in eo)
                if (!InsertKeys.Contains(kv.Key) && ao[kv.Key] is { } av && CheckNarrowed(kv.Value, av, $"{path}.{kv.Key}") is { } d)
                    return d;
        }
        else if (e is JsonArray ea && a is JsonArray aa)
        {
            for (int i = 0; i < Math.Min(ea.Count, aa.Count); i++)
                if (CheckNarrowed(ea[i], aa[i], $"{path}[{i}]") is { } d) return d;
        }
        return null;
    }

    private static void Strip(JsonNode? node)
    {
        if (node is JsonObject o)
        {
            foreach (string key in InsertKeys) o.Remove(key);
            foreach (var kv in o) Strip(kv.Value);
        }
        else if (node is JsonArray arr)
        {
            foreach (var item in arr) Strip(item);
        }
    }

    /// <summary>
    /// A palette (a JSON array of entries) deliberately narrowed: the actual entries are an ordered
    /// sub-list of the captured ones (by element), each equal to its captured entry up to the insert
    /// options of its preview (<see cref="AssertModelNarrowed"/>).
    /// </summary>
    public static void AssertPaletteNarrowed(string expected, string actual, string what, params string[] mustDrop)
    {
        var e = (JsonArray)JsonNode.Parse(expected)!;
        // The figure card's graphic now carries the placeholder ICN (F14); the capture has none.
        var a = (JsonArray)JsonNode.Parse(actual.Replace($"\"{EditTemplateCatalogue.PlaceholderIcn}\"", "\"\"", StringComparison.Ordinal))!;
        int j = 0;
        foreach (var entry in a)
        {
            string element = entry!["element"]!.GetValue<string>();
            Assert.DoesNotContain(element, mustDrop);
            while (j < e.Count && e[j]!["element"]!.GetValue<string>() != element) j++;
            Assert.True(j < e.Count, $"{what}: entry {element} is not in the captured palette (or out of order)");
            AssertModelNarrowed(e[j]!.ToJsonString(), entry.ToJsonString(), $"{what} {element}");
            j++;
        }
    }

    private static string FirstDifference(JsonNode? e, JsonNode? a, string path)
    {
        if (e is JsonObject eo && a is JsonObject ao)
        {
            foreach (var kv in eo)
            {
                if (!ao.ContainsKey(kv.Key)) return $"{path}.{kv.Key} (missing)";
                if (!JsonNode.DeepEquals(kv.Value, ao[kv.Key])) return FirstDifference(kv.Value, ao[kv.Key], $"{path}.{kv.Key}");
            }
            foreach (var kv in ao)
                if (!eo.ContainsKey(kv.Key)) return $"{path}.{kv.Key} (unexpected)";
        }
        else if (e is JsonArray ea && a is JsonArray aa)
        {
            for (int i = 0; i < Math.Min(ea.Count, aa.Count); i++)
                if (!JsonNode.DeepEquals(ea[i], aa[i])) return FirstDifference(ea[i], aa[i], $"{path}[{i}]");
            return $"{path} (length {ea.Count} vs {aa.Count})";
        }
        return $"{path}: expected {e?.ToJsonString()} got {a?.ToJsonString()}";
    }

    /// <summary>
    /// Asserts two XML documents are equal up to attribute order: same elements, same attributes,
    /// same text, in the same order.
    /// </summary>
    public static void AssertXmlEquivalent(string expected, string actual, string what)
    {
        var e = new XmlDocument { PreserveWhitespace = true };
        e.LoadXml(expected);
        var a = new XmlDocument { PreserveWhitespace = true };
        a.LoadXml(actual);
        string? diff = Compare(e.DocumentElement!, a.DocumentElement!);
        if (diff is not null) Assert.Fail($"{what}: {diff}");
    }

    private static string? Compare(XmlElement e, XmlElement a)
    {
        string path = XmlUtils.XPathOf(e);
        if (e.Name != a.Name) return $"{path}: element {e.Name} vs {a.Name}";
        var ea = e.Attributes.Cast<XmlAttribute>().ToDictionary(x => x.Name, x => x.Value);
        var aa = a.Attributes.Cast<XmlAttribute>().ToDictionary(x => x.Name, x => x.Value);
        foreach (var kv in ea)
        {
            if (!aa.TryGetValue(kv.Key, out var v)) return $"{path}: missing @{kv.Key}=\"{kv.Value}\"";
            if (v != kv.Value) return $"{path}: @{kv.Key} \"{kv.Value}\" vs \"{v}\"";
        }
        foreach (var kv in aa)
            if (!ea.ContainsKey(kv.Key)) return $"{path}: unexpected @{kv.Key}=\"{kv.Value}\"";

        var ec = e.ChildNodes.Cast<XmlNode>().ToList();
        var ac = a.ChildNodes.Cast<XmlNode>().ToList();
        for (int i = 0; i < Math.Min(ec.Count, ac.Count); i++)
        {
            if (ec[i] is XmlElement ee && ac[i] is XmlElement ae)
            {
                var d = Compare(ee, ae);
                if (d is not null) return d;
            }
            else if (ec[i].NodeType != ac[i].NodeType || ec[i].Value != ac[i].Value)
                return $"{path}: child {i + 1} {ec[i].NodeType} '{ec[i].Value}' vs {ac[i].NodeType} '{ac[i].Value}'";
        }
        if (ec.Count != ac.Count) return $"{path}: {ec.Count} children vs {ac.Count}";
        return null;
    }

    /// <summary>"FullTypeName: message", as the captured .error files hold it.</summary>
    public static string Describe(Exception e) => $"{e.GetType().FullName}: {e.Message}";
}
