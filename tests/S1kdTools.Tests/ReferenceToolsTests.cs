// SPDX-License-Identifier: MIT

using System.Text;
using System.Xml;
using S1kdTools.Tools;

namespace S1kdTools.Tests;

/// <summary>
/// The wave-3 reference tools (refs, mvref, syncrefs, sns, index, icncatalog, acronyms, uom), in-process,
/// against the oracle transcripts in specs/examples. Every case whose <c>cmd</c> is a single
/// <c>s1kd &lt;tool&gt; …</c> command (no shell syntax) is replayed in a scratch copy of its directory.
/// </summary>
public class ReferenceToolsTests
{
    private static readonly string[] Tools = ["refs", "mvref", "syncrefs", "sns", "index", "icncatalog", "acronyms", "uom"];

    public static IEnumerable<object[]> SimpleCases()
    {
        foreach (var tool in Tools)
        {
            string dir = TestUtil.Sample("specs", "examples", tool);
            if (!Directory.Exists(dir)) continue;
            foreach (var caseDir in Directory.GetDirectories(dir).OrderBy(d => d, StringComparer.Ordinal))
            {
                string cmdFile = Path.Combine(caseDir, "cmd");
                if (!File.Exists(cmdFile)) continue;
                if (SplitSimple(File.ReadAllText(cmdFile).Trim()) is { } argv && argv.Count >= 2 && argv[0] == "s1kd" && argv[1] == tool)
                    yield return [tool, Path.GetFileName(caseDir)];
            }
        }
    }

    /// <summary>Splits a command line with single/double quotes only; null if it uses any other shell syntax.</summary>
    private static List<string>? SplitSimple(string cmd)
    {
        var args = new List<string>();
        var cur = new StringBuilder();
        bool inArg = false;
        for (int i = 0; i < cmd.Length; i++)
        {
            char c = cmd[i];
            if (c is ' ' or '\t')
            {
                if (inArg) { args.Add(cur.ToString()); cur.Clear(); inArg = false; }
                continue;
            }
            if (c is ';' or '|' or '>' or '<' or '&' or '$' or '`' or '\n' or '*' or '(' or ')') return null;
            inArg = true;
            if (c is '\'' or '"')
            {
                int end = cmd.IndexOf(c, i + 1);
                if (end < 0) return null;
                string quoted = cmd.Substring(i + 1, end - i - 1);
                if (c == '"' && (quoted.Contains('\\') || quoted.Contains('$'))) return null;
                cur.Append(quoted);
                i = end;
                continue;
            }
            if (c == '\\') return null;
            cur.Append(c);
        }
        if (inArg) args.Add(cur.ToString());
        return args;
    }

    private static void CopyDir(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var f in Directory.GetFiles(from))
        {
            string name = Path.GetFileName(f);
            if (name.StartsWith("expected", StringComparison.Ordinal) || name == "cmd") continue;
            File.Copy(f, Path.Combine(to, name));
        }
        foreach (var d in Directory.GetDirectories(from))
        {
            string name = Path.GetFileName(d);
            if (name == "expected-files") continue;
            CopyDir(d, Path.Combine(to, name));
        }
    }

    [Theory]
    [MemberData(nameof(SimpleCases))]
    public void ReplaysExample(string tool, string caseName)
    {
        string src = TestUtil.Sample("specs", "examples", tool, caseName);
        if (TestUtil.IsDeliberateDeviation(tool, caseName)) return; // differs on purpose; covered by its own test
        string work = TestUtil.TempDir();
        CopyDir(src, work);

        var argv = SplitSimple(File.ReadAllText(Path.Combine(src, "cmd")).Trim())!;
        string? stdin = File.Exists(Path.Combine(src, "stdin")) ? File.ReadAllText(Path.Combine(src, "stdin")) : null;
        var t = ToolRegistry.Find(tool)!;
        Assert.True(ToolRegistry.Find(tool) is not null);

        var r = TestUtil.InDirectory(work, () => TestUtil.RunTool(t, stdin, argv.Skip(2).ToArray()));

        string Expected(string name)
        {
            string p = Path.Combine(src, name);
            return File.Exists(p) ? File.ReadAllText(p).Replace("s1kd-original", "s1kd").Replace("<DIR>", work).Replace("<cwd>", work) : "";
        }

        Assert.Equal(int.Parse(Expected("expected.exit").Trim()), r.Exit);
        Assert.Equal(Expected("expected.stdout"), r.Out);
        Assert.Equal(Expected("expected.stderr"), r.Err);

        string files = Path.Combine(src, "expected-files");
        if (Directory.Exists(files))
        {
            foreach (var f in Directory.GetFiles(files, "*", SearchOption.AllDirectories))
            {
                string rel = Path.GetRelativePath(files, f);
                Assert.Equal(File.ReadAllText(f), File.ReadAllText(Path.Combine(work, rel)));
            }
        }
    }

    [Fact]
    public void RefsListsEveryKindInDocumentOrder()
    {
        string src = TestUtil.Sample("specs", "examples", "refs", "01-list-all-no-match", "DMC-EX-A-00-00-00-00A-040A-D_001-00_EN-CA.XML");
        var r = TestUtil.RunTool(new RefsTool(), null, "-M", src);
        Assert.Equal(1, r.Exit);
        var lines = r.Out.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal("DMC-EX-A-00-00-00-00A-040A-D_000-01_EN-CA", lines[0]);
        Assert.Contains("DME-12345-XYZ-EX-A-00-00-03-00A-040A-D-H10A_???-??_EN-CA", lines);
        Assert.Contains("ICN-EX-A-000000-A-00001-A-001-01#hs1", lines);
        Assert.Equal("ICN-EX-A-000000-A-00002-A-001-01", lines[^1]);
    }

    [Fact]
    public void RefsOptionErrors()
    {
        var refs = new RefsTool();
        Assert.Equal((2, "refs: ERROR: Unknown option: -Mc\n"), Pair(TestUtil.RunTool(refs, null, "-Mc", "X.XML")));
        Assert.Equal((2, "refs: ERROR: -d requires an argument\n"), Pair(TestUtil.RunTool(refs, null, "--dir")));
        Assert.Equal((4, "refs: ERROR: Invalid non-chapterized IPD SNS: ZD-0-35\n"), Pair(TestUtil.RunTool(refs, null, "-b", "ZD-0-35")));
        Assert.Equal(0, TestUtil.RunTool(refs, null, "-b", "ZD-00-35", "-M", "missing.XML").Exit);
        Assert.Equal((3, "refs: ERROR: stdin does not contain valid XML.\n"), Pair(TestUtil.RunTool(refs, "junk")));
    }

    private static (int, string) Pair(TestUtil.Result r) => (r.Exit, r.Err);

    [Fact]
    public void RefsHotspotWithCustomXPath()
    {
        string dir = TestUtil.TempDir();
        File.WriteAllText(Path.Combine(dir, "SRC.XML"),
            "<dmodule><content><figure><graphic infoEntityIdent=\"ICN-EX-A-000000-A-00001-A\"><hotspot apsid=\"hs1\"/></graphic></figure></content></dmodule>");
        File.WriteAllText(Path.Combine(dir, "ICN-EX-A-000000-A-00001-A-001-01.XML"), "<icn><part ref=\"hs1\"/></icn>");
        var refs = new RefsTool();
        var r = TestUtil.RunTool(refs, null, "-H", "-j", "//*[@ref = $id]", "-d", dir, Path.Combine(dir, "SRC.XML"));
        Assert.Equal(0, r.Exit);
        Assert.Equal(1, TestUtil.RunTool(refs, null, "-H", "-d", dir, Path.Combine(dir, "SRC.XML")).Exit);
    }

    [Fact]
    public void MvrefTargetWithoutSource()
    {
        var r = TestUtil.RunTool(new MvrefTool(), null, "-t", "T.XML", "O.XML");
        Assert.Equal(2, r.Exit);
        Assert.Equal("mvref: ERROR: Source object must be specified with -s to be moved with -m.\n", r.Err);
        Assert.Equal("", TestUtil.RunTool(new MvrefTool(), null, "-q", "-t", "T.XML", "O.XML").Err);
    }

    [Fact]
    public void SyncrefsSortsAndDeduplicates()
    {
        const string dm = "<dmodule><content><refs/><description><para>" +
            "<externalPubRef><externalPubRefIdent><externalPubCode>B</externalPubCode></externalPubRefIdent></externalPubRef>" +
            "<pmRef><pmRefIdent><pmCode modelIdentCode=\"EX\" pmIssuer=\"1\" pmNumber=\"2\" pmVolume=\"3\"/></pmRefIdent></pmRef>" +
            "<dmRef id=\"r1\"><dmRefIdent><dmCode modelIdentCode=\"EX\" systemDiffCode=\"A\" systemCode=\"00\" subSystemCode=\"0\" subSubSystemCode=\"0\" assyCode=\"00\" disassyCode=\"00\" disassyCodeVariant=\"A\" infoCode=\"040\" infoCodeVariant=\"A\" itemLocationCode=\"D\"/></dmRefIdent></dmRef>" +
            "<dmRef><dmRefIdent><dmCode modelIdentCode=\"EX\" systemDiffCode=\"A\" systemCode=\"00\" subSystemCode=\"0\" subSubSystemCode=\"0\" assyCode=\"00\" disassyCode=\"00\" disassyCodeVariant=\"A\" infoCode=\"040\" infoCodeVariant=\"A\" itemLocationCode=\"D\"/></dmRefIdent></dmRef>" +
            "</para></description></content></dmodule>";
        var r = TestUtil.RunTool(new SyncrefsTool(), dm);
        Assert.Equal(0, r.Exit);
        var doc = XmlUtils.ReadMem(r.Out.TrimEnd('\n'));
        var refs = doc.SelectSingleNode("/dmodule/content/refs")!;
        Assert.Equal(["dmRef", "pmRef", "externalPubRef"], refs.ChildNodes.Cast<XmlNode>().Select(n => n.Name).ToArray());
        Assert.Null(((XmlElement)refs.FirstChild!).GetAttributeNode("id"));

        var bad = TestUtil.RunTool(new SyncrefsTool(), "<dmodule/>");
        Assert.Equal((1, "syncrefs: ERROR: Invalid data module.\n"), (bad.Exit, bad.Err));
    }

    [Fact]
    public void SnsPrintsOutline()
    {
        const string brex = "<dmodule><content><brex><snsRules><snsDescr>" +
            "<snsSystem><snsCode>00</snsCode><snsTitle>General</snsTitle>" +
            "<snsSubSystem><snsCode>1</snsCode><snsTitle>Sub</snsTitle></snsSubSystem></snsSystem>" +
            "</snsDescr></snsRules></brex></content></dmodule>";
        var r = TestUtil.RunTool(new SnsTool(), brex, "-p");
        Assert.Equal("00 - General\n    1 - Sub\n", r.Out);
        Assert.Equal(3, TestUtil.RunTool(new SnsTool(), "junk", "-p").Exit);
    }

    [Fact]
    public void IndexBoundaries()
    {
        string dir = TestUtil.TempDir();
        string flags = Path.Combine(dir, "flags.xml");
        File.WriteAllText(flags, "<indexFlags><indexFlag indexLevelOne=\"valve\"/></indexFlags>");
        var r = TestUtil.RunTool(new IndexTool(), "<dmodule><para>the valvex</para><para>the valvexy</para><para>(valve)</para></dmodule>", "-I", flags);
        Assert.Equal(
            "<?xml version=\"1.0\" encoding=\"utf-8\"?><dmodule><para>the valve<indexFlag indexLevelOne=\"valve\" />x</para><para>the valvexy</para><para>(valve)</para></dmodule>\n",
            r.Out);
        Assert.Equal(1, TestUtil.RunTool(new IndexTool(), "<a/>", "-I", Path.Combine(dir, "none.xml")).Exit);
    }

    [Fact]
    public void IcncatalogCreatesAndAdds()
    {
        var r = TestUtil.RunTool(new IcnCatalogTool(), null, "-C", "-a", "ICN-1", "-u", "ICN-1.PNG", "-n", "png", "-a", "X", "-t", "pattern");
        Assert.Equal(
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<icnCatalog><icn infoEntityIdent=\"ICN-1\" uri=\"ICN-1.PNG\" notation=\"png\" /><icn infoEntityIdent=\"X\" type=\"pattern\" /></icnCatalog>\n\n",
            r.Out);
    }

    [Fact]
    public void IcncatalogUndeclaredNotationIsACleanError()
    {
        string dir = TestUtil.TempDir();
        string catalog = Path.Combine(dir, "cat.xml");
        File.WriteAllText(catalog, "<icnCatalog><icn infoEntityIdent=\"ICN-1\" uri=\"ICN-1.TIF\" notation=\"tif\"/></icnCatalog>");
        var r = TestUtil.RunTool(new IcnCatalogTool(), "<dmodule><graphic infoEntityIdent=\"ICN-1\"/></dmodule>", "-c", catalog);
        Assert.Equal(3, r.Exit);
        Assert.Equal("", r.Out);
        Assert.StartsWith("s1kd-icncatalog: ERROR: Could not resolve ICN references in -: notation 'tif'", r.Err);
    }

    [Fact]
    public void UomConvertsWithFormulaAndFormat()
    {
        const string q = "<dmodule><para><quantity><quantityGroup><quantityValue quantityUnitOfMeasure=\"in\">12</quantityValue></quantityGroup></quantity></para></dmodule>";
        var r = TestUtil.RunTool(new UomTool(), q, "-u", "in", "-t", "cm", "-F", "0.0000");
        Assert.Contains("<quantityValue quantityUnitOfMeasure=\"cm\">30.4800</quantityValue>", r.Out);
        var custom = TestUtil.RunTool(new UomTool(), q, "-u", "in", "-t", "cm", "-e", "$value * $pi + $nope - -1 mod 3");
        Assert.Contains(">38.7<", custom.Out);
        var pre = TestUtil.RunTool(new UomTool(), q, "-p", "SI");
        Assert.Contains("<para>12 in</para>", pre.Out);
    }

    [Theory]
    // Review F07: temperature differences and per-degree units are linear (no offset); 1 in = 2.54 cm;
    // 1 ft = 12 in; 1 US ton = 2000 lb = 907.18474 kg.
    [InlineData("ddegC", "ddegF", "10", "18")]
    [InlineData("ddegF", "ddegC", "18", "10")]
    [InlineData("ddegF", "ddegK", "9", "5")]
    [InlineData("ddegK", "ddegC", "7", "7")]
    [InlineData("ddegR", "ddegF", "7", "7")]
    [InlineData("1/degC", "1/degF", "9", "5")]
    [InlineData("1/degF", "1/K", "5", "9")]
    [InlineData("1/K", "1/degR", "9", "5")]
    [InlineData("1/degR", "1/K", "5", "9")]
    [InlineData("1/K", "1/degC", "3", "3")]
    [InlineData("cm4", "in4", "41.62314256", "1")]
    [InlineData("in4", "cm4", "1", "41.62")]
    [InlineData("lbf/ft", "lbf/in", "12", "1")]
    [InlineData("lbf/in", "lbf/ft", "1", "12")]
    public void UomBuiltInFormulasAreCorrect(string from, string to, string value, string result)
    {
        string q = "<dmodule><para><quantity><quantityGroup><quantityValue quantityUnitOfMeasure=\"" + from + "\">" + value +
            "</quantityValue></quantityGroup></quantity></para></dmodule>";
        var r = TestUtil.RunTool(new UomTool(), q, "-u", from, "-t", to);
        Assert.Equal(0, r.Exit);
        Assert.Contains("<quantityValue quantityUnitOfMeasure=\"" + to + "\">" + result + "</quantityValue>", r.Out);
    }

    [Fact]
    public void UomMilligramToUsTon()
    {
        const string q = "<dmodule><para><quantity><quantityGroup><quantityValue quantityUnitOfMeasure=\"mg\">907184740</quantityValue></quantityGroup></quantity></para></dmodule>";
        var r = TestUtil.RunTool(new UomTool(), q, "-u", "mg", "-t", "tonUS", "-F", "0.0000");
        Assert.Contains(">1.0000</quantityValue>", r.Out);
    }

    [Theory]
    [InlineData("SI", "ddegF", "18", "ddegC", "10")]
    [InlineData("SI", "1/degF", "5", "1/degC", "9")]
    [InlineData("US", "ddegC", "10", "ddegF", "18")]
    [InlineData("imperial", "1/degC", "9", "1/degF", "5")]
    public void UomPresetsConvertTemperatureDifferences(string preset, string from, string value, string to, string result)
    {
        string q = "<dmodule><para><quantity><quantityGroup><quantityValue quantityUnitOfMeasure=\"" + from + "\">" + value +
            "</quantityValue></quantityGroup></quantity></para></dmodule>";
        var r = TestUtil.RunTool(new UomTool(), q, "-s", preset);
        Assert.Contains("<quantityValue quantityUnitOfMeasure=\"" + to + "\">" + result + "</quantityValue>", r.Out);
    }

    [Fact]
    public void UomFormula()
    {
        Assert.Equal(30.48, UomTool.Formula.Evaluate("$value * 2.54", 12), 9);
        Assert.Equal(100, UomTool.Formula.Evaluate("($value - 32) * (5 div 9)", 212), 9);
        Assert.Equal(7.646e+8, UomTool.Formula.Evaluate("$value * 7.646e+8", 1), 3);
        Assert.Equal(-1, UomTool.Formula.Evaluate("-1 mod 3", 0));
        Assert.True(double.IsNaN(UomTool.Formula.Evaluate("", 1)));
    }

    [Fact]
    public void UomDumpsBuiltInTables()
    {
        var r = TestUtil.RunTool(new UomTool(), null, "-,");
        // The captured dump differs only in the formulas corrected on purpose (review F07).
        string[] expected = File.ReadAllText(TestUtil.Sample("specs", "examples", "uom", "01-dump-uom", "expected.stdout")).Split('\n');
        string[] actual = r.Out.Split('\n');
        Assert.Equal(expected.Length, actual.Length);
        var changed = Enumerable.Range(0, actual.Length).Where(i => expected[i] != actual[i])
            .Select(i => System.Text.RegularExpressions.Regex.Match(actual[i], "from=\"([^\"]+)\" to=\"([^\"]+)\"")).Select(m => m.Groups[1].Value + ">" + m.Groups[2].Value)
            .ToList();
        Assert.Equal(27, changed.Count);
        Assert.All(changed, c => Assert.Matches("^(1/(degC|degF|degR|K)>1/|ddeg.>ddeg|cm4>in4|in4>cm4|lbf/(ft|in)>lbf/|mg>tonUS)", c));
        var narrowed = TestUtil.RunTool(new UomTool(), null, "-u", "kg", "-t", "lbm", "-,");
        Assert.Equal("<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<uom><convert from=\"kg\" to=\"lbm\" formula=\"$value * 2.205\" /></uom>\n\n", narrowed.Out);
    }

    [Fact]
    public void AcronymsListUniqueSorted()
    {
        const string dm = "<dmodule><para><acronym acronymType=\"at01\"><acronymTerm>B</acronymTerm><acronymDefinition>Bee</acronymDefinition></acronym>" +
            "<acronym><acronymTerm>a</acronymTerm><acronymDefinition>lower</acronymDefinition></acronym>" +
            "<acronym acronymType=\"at01\"><acronymTerm>B</acronymTerm><acronymDefinition>Bee</acronymDefinition></acronym></para></dmodule>";
        var r = TestUtil.RunTool(new AcronymsTool(), dm);
        Assert.Equal("B\tat01\tBee\na\t    \tlower\n", r.Out);
    }

    [Fact]
    public void AcronymsMarkupNumbersDefinitions()
    {
        string dir = TestUtil.TempDir();
        string list = Path.Combine(dir, "list.xml");
        File.WriteAllText(list, "<acronyms><acronym><acronymTerm>DM</acronymTerm><acronymDefinition>Data Module</acronymDefinition></acronym></acronyms>");
        var r = TestUtil.RunTool(new AcronymsTool(), "<dmodule><para>A DM and DM.</para></dmodule>", "-M", list);
        Assert.Equal(
            "<?xml version=\"1.0\" encoding=\"utf-8\"?><dmodule><para>A <acronym><acronymTerm>DM</acronymTerm><acronymDefinition id=\"acr-0001\">Data Module</acronymDefinition></acronym> and <acronymTerm internalRefId=\"acr-0001\">DM</acronymTerm>.</para></dmodule>\n",
            r.Out);
        var deleted = TestUtil.RunTool(new AcronymsTool(), r.Out, "-P");
        Assert.Contains("<para>A Data Module (DM) and DM.</para>", deleted.Out);
    }

    [Theory]
    // Q-502 item 6: CDATA is scanned; only the first physical node of a run of character data is.
    [InlineData("<para><![CDATA[DM]]> tail DM</para>", "<para><acronym><acronymTerm>DM</acronymTerm><acronymDefinition id=\"acr-0001\">Data Module</acronymDefinition></acronym> tail DM</para>")]
    [InlineData("<para>DM <![CDATA[DM two]]></para>", "<para><acronym><acronymTerm>DM</acronymTerm><acronymDefinition id=\"acr-0001\">Data Module</acronymDefinition></acronym> DM two</para>")]
    [InlineData("<para>x &e; y DM</para>", "<para>x see it y DM</para>")]
    // Where the original crashes (a match in entity text that starts the run), this build marks it up.
    [InlineData("<para>&d; DM three</para>", "<para>see <acronym><acronymTerm>DM</acronymTerm><acronymDefinition id=\"acr-0001\">Data Module</acronymDefinition></acronym> here DM three</para>")]
    public void AcronymsMarkupCharacterDataRuns(string body, string expected)
    {
        string dir = TestUtil.TempDir();
        string list = Path.Combine(dir, "list.xml");
        File.WriteAllText(list, "<acronyms><acronym><acronymTerm>DM</acronymTerm><acronymDefinition>Data Module</acronymDefinition></acronym></acronyms>");
        string dm = "<!DOCTYPE dmodule [<!ENTITY e \"see it\"><!ENTITY d \"see DM here\">]><dmodule>" + body + "</dmodule>";
        var r = TestUtil.RunTool(new AcronymsTool(), dm, "-M", list);
        Assert.Equal(0, r.Exit);
        Assert.Contains("<dmodule>" + expected + "</dmodule>", r.Out);
    }
}
