// SPDX-License-Identifier: MIT

using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using S1kdTools.Editing;
using S1kdTools.Glue;
using S1kdTools.IO;
using S1kdTools.Schemas;
using S1kdTools.Tools;

namespace S1kdTools.Tests;

/// <summary>
/// The library on a file system that is not the disk: the file-system implementations themselves,
/// every example transcript replayed entirely in memory, and the operations a host such as an
/// authoring system runs in-process (create, validate, BREX-check, list references, upissue,
/// filter, flatten, front matter, render with illustrations), with documents in and out of an
/// <see cref="InMemoryFileSystem"/> and no environment.
/// </summary>
public class InMemoryTests
{
    // ------------------------------------------------------------------ the file systems

    [Fact]
    public void InMemoryFileSystemBasics()
    {
        var fs = new InMemoryFileSystem();
        fs.AddFile("/csdb/a.xml", "<a/>").AddFile("csdb/sub/b.xml", "<b/>");
        Assert.True(fs.FileExists("/csdb/a.xml"));
        Assert.True(fs.DirectoryExists("/csdb/sub"));
        Assert.True(fs.FileExists("\\csdb\\sub\\b.xml"));
        Assert.Equal(["/csdb/a.xml"], fs.EnumerateFiles("/csdb").ToList());
        Assert.Equal(["/csdb/a.xml", "/csdb/sub/b.xml"], fs.EnumerateFiles("/csdb", recursive: true).ToList());
        Assert.Equal(["/csdb/a.xml", "/csdb/sub"], fs.EnumerateEntries("/csdb").ToList());

        fs.CurrentDirectory = "/csdb";
        Assert.Equal(["sub/b.xml"], fs.EnumerateFiles("sub").ToList());
        Assert.Equal("/csdb/sub/b.xml", fs.GetFullPath("sub/./x/../b.xml"));
        Assert.Equal("/", fs.GetFullPath("../../.."));
        Assert.Equal("<a/>", fs.ReadAllText("a.xml"));

        fs.WriteAllText("c.xml", "<c/>");
        Assert.Equal("<c/>", fs.GetText("/csdb/c.xml"));
        fs.MoveFile("c.xml", "sub/c.xml");
        Assert.False(fs.FileExists("c.xml"));
        Assert.Throws<IOException>(() => fs.MoveFile("a.xml", "sub/c.xml"));
        fs.MoveFile("a.xml", "sub/c.xml", overwrite: true);
        Assert.Equal("<a/>", fs.GetText("sub/c.xml"));

        fs.SetReadOnly("sub/c.xml", true);
        Assert.True(fs.IsReadOnly("sub/c.xml"));
        Assert.Throws<UnauthorizedAccessException>(() => fs.Create("sub/c.xml"));
        fs.MoveDirectory("sub", "moved");
        Assert.True(fs.IsReadOnly("moved/c.xml"));
        Assert.Equal(["/csdb/moved/b.xml", "/csdb/moved/c.xml"], fs.EnumerateFiles("/csdb", true).ToList());

        Assert.Throws<FileNotFoundException>(() => fs.OpenRead("nope.xml"));
        Assert.Throws<DirectoryNotFoundException>(() => fs.Create("/no/dir/x.xml"));
        Assert.Throws<NotSupportedException>(() => ((IS1kdFileSystem)fs).CreateSymbolicLink("l", "moved/b.xml"));
        Assert.Null(((IS1kdFileSystem)fs).GetPhysicalPath("moved/b.xml"));

        var clock = new FixedClock(new DateTimeOffset(2030, 5, 6, 7, 8, 9, TimeSpan.Zero));
        var timed = new InMemoryFileSystem(clock).AddFile("/x", "1");
        Assert.Equal(clock.GetUtcNow(), timed.GetLastWriteTime("/x"));
    }

    [Fact]
    public void RootedPhysicalFileSystemStaysInsideItsRoot()
    {
        string root = TestUtil.TempDir();
        string outside = TestUtil.TempDir();
        File.WriteAllText(Path.Combine(outside, "secret.txt"), "secret");
        Directory.CreateDirectory(Path.Combine(root, "csdb"));
        File.WriteAllText(Path.Combine(root, "csdb", "a.xml"), "<a/>");

        var fs = PhysicalFileSystem.Rooted(root, "/csdb");
        Assert.Equal("/csdb", fs.CurrentDirectory);
        Assert.True(fs.FileExists("a.xml"));
        Assert.True(fs.FileExists("/csdb/a.xml"));
        Assert.Equal(["/csdb/a.xml"], fs.EnumerateFiles("/csdb").ToList());
        Assert.Equal(["a.xml"], fs.EnumerateFiles("").ToList());
        Assert.Equal(["/csdb"], fs.EnumerateDirectories("/").ToList());
        Assert.Equal("/", fs.GetFullPath("../../../.."));
        Assert.False(fs.FileExists("../../" + Path.GetFileName(outside) + "/secret.txt"));
        Assert.False(fs.FileExists(Path.Combine(outside, "secret.txt"))); // an absolute host path is a path inside the root
        fs.WriteAllText("b.xml", "<b/>");
        Assert.True(File.Exists(Path.Combine(root, "csdb", "b.xml")));
        Assert.Equal(Path.Combine(root, "csdb", "b.xml"), fs.GetPhysicalPath("b.xml"));

        var at = PhysicalFileSystem.At(Path.Combine(root, "csdb"));
        Assert.True(at.FileExists("a.xml"));
        Assert.Equal([Path.Combine("csdb", "a.xml"), Path.Combine("csdb", "b.xml")], at.WithCurrentDirectory(root).EnumerateFiles("csdb").Order(StringComparer.Ordinal).ToList());
    }

    [Fact]
    public void XmlIsReadFromTheFileSystemWithItsUri()
    {
        var fs = new InMemoryFileSystem().AddFile("/d/t.xml", "<?xml version=\"1.0\"?>\n<!DOCTYPE a [<!ENTITY e \"E\">]>\n<a>&e;</a>");
        var doc = XmlUtils.ReadDoc(fs, "/d/t.xml");
        Assert.Equal("file:///d/t.xml", doc.BaseURI);
        Assert.Equal("E", doc.DocumentElement!.InnerText);
        Assert.Equal("/d/t.xml", fs.PathOf(new Uri(doc.BaseURI)));
        Assert.Throws<FileNotFoundException>(() => XmlUtils.ReadDoc(fs, "/d/none.xml"));
    }

    // ------------------------------------------------------------------ the schemas

    [Fact]
    public void EmbeddedSchemasOfEveryIssue()
    {
        Assert.Equal(["2-3", "3-0", "4-0", "4-0-1", "4-1", "4-2", "5-0", "6", "7"], S1000DSchemas.Issues);
        foreach (string issue in S1000DSchemas.Issues)
        {
            var files = S1000DSchemas.Default.Files(issue);
            Assert.Contains("descript.xsd", files);
            Assert.Contains("xlink.xsd", files);
            var set = new SchemaCompiler().Load(S1000DSchemas.LocationOf(issue, "descript.xsd").AbsoluteUri);
            Assert.True(set.Set is not null, issue + ": " + set.Reason);
        }
        Assert.NotNull(S1000DSchemas.Default.Open(new Uri("https://s1000d.org/s1000d_4-2/XML_SCHEMA_FLAT/Proced.xsd")));
        Assert.Null(S1000DSchemas.Default.Open(new Uri("http://www.s1000d.org/S1000D_8/xml_schema_flat/proced.xsd")));
        Assert.Null(S1000DSchemas.Default.Open(new Uri("http://example.com/S1000D_7/xml_schema_flat/proced.xsd")));
        Assert.NotNull(S1000DSchemas.Default.Open(new Uri(S1000DSchemas.XmlNamespaceSchemaLocation)));
        Assert.Contains("Limitations of Liability", S1000DSchemas.Notice);
        Assert.Contains("ASD", S1000DSchemas.Notice);

        // Byte for byte the official files, where the workspace has them.
        string official = TestUtil.Sample("specs", "s1000d", "schemas", "S1000D_7", "xml_schema_flat", "proced.xsd");
        if (File.Exists(official)) Assert.Equal(File.ReadAllBytes(official), S1000DSchemas.Default.GetBytes("7", "proced.xsd"));
    }

    [Fact]
    public void ComposedSchemaProviders()
    {
        var mine = new InMemoryFileSystem().AddFile("/schemas/S1000D_7/xml_schema_flat/proced.xsd",
            "<xs:schema xmlns:xs=\"http://www.w3.org/2001/XMLSchema\"><xs:element name=\"dmodule\"/></xs:schema>");
        var project = SchemaProviders.FromFileSystem(mine, ["/schemas"]);
        var both = new SchemaCompiler(new S1kdToolsOptions { Schemas = SchemaProviders.Compose(project, SchemaProviders.Official) });
        var proced = both.Load("http://www.s1000d.org/S1000D_7/xml_schema_flat/proced.xsd");
        Assert.Single(proced.Set!.GlobalElements.Values.Cast<object>());             // the project's own, first
        Assert.NotNull(both.Load("http://www.s1000d.org/S1000D_7/xml_schema_flat/descript.xsd").Set); // the official one behind it
        var resolverBacked = SchemaProviders.FromResolver(ResourceResolvers.FromDelegate(n => n == "proced.xsd" ? mine.OpenRead("/schemas/S1000D_7/xml_schema_flat/proced.xsd") : null));
        Assert.NotNull(new SchemaCompiler(new S1kdToolsOptions { Schemas = resolverBacked }).Load("http://x/y/proced.xsd").Set);
    }

    // ------------------------------------------------------------------ host operations, in memory

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    private static readonly FixedClock Clock = new(new DateTimeOffset(2031, 2, 3, 12, 0, 0, TimeSpan.Zero));

    private static (InMemoryFileSystem Fs, S1kdToolsOptions Options) Project()
    {
        var fs = new InMemoryFileSystem(Clock);
        fs.AddFile("/csdb/.defaults", "languageIsoCode fr\ncountryIsoCode CA\nresponsiblePartnerCompany Example\noriginator Example\n");
        fs.CurrentDirectory = "/csdb";
        return (fs, new S1kdToolsOptions { FileSystem = fs, Clock = Clock });
    }

    private static ToolResult Run(S1kdToolsOptions options, string tool, params string[] args) =>
        ToolRegistry.Find(tool)!.Run(args, options);

    [Fact]
    public void HostOperationsRunInMemoryAndIgnoreTheDisk()
    {
        // The process's current directory has project files of its own; none of them may be used.
        string decoy = TestUtil.TempDir();
        File.WriteAllText(Path.Combine(decoy, ".defaults"), "languageIsoCode de\ncountryIsoCode DE\n");
        TestUtil.InDirectory(decoy, () =>
        {
            var (fs, options) = Project();

            // create
            var r = Run(options, "newdm", "-#", "EX-A-00-00-00-00A-040A-D", "-t", "Bicycle", "-v");
            Assert.True(r.ExitCode == 0, r.Stderr);
            const string Dm = "DMC-EX-A-00-00-00-00A-040A-D_000-01_FR-CA.XML";
            Assert.Equal(Dm + "\n", r.Stdout);
            string xml = fs.GetText("/csdb/" + Dm);
            Assert.Contains("year=\"2031\" month=\"02\" day=\"03\"", xml);           // the options' clock
            Assert.Empty(Directory.GetFiles(decoy, "DMC-*"));

            // validate: the embedded official schema, no file beside the object
            r = Run(options, "validate", "-v", Dm);
            Assert.True(r.ExitCode == 0, r.Stderr);
            Assert.Contains("validates against schema http://www.s1000d.org/S1000D_7/xml_schema_flat/descript.xsd", r.Stderr);

            // BREX: the default BREX, and a project BREX layered over it found in the CSDB by brexDmRef
            r = Run(options, "brexcheck", "-x", Dm);
            Assert.Equal("brexCheck", XmlUtils.ReadMem(r.Stdout).DocumentElement!.Name);
            r = Run(options, "newdm", "-#", "EX-A-00-00-00-00A-022A-D", "-T", "brex", "-t", "Project rules", "-v");
            Assert.True(r.ExitCode == 0, r.Stderr);
            string brex = r.Stdout.Trim();
            var brexDoc = XmlUtils.ReadDoc(fs, brex);
            var rules = (XmlElement)brexDoc.SelectSingleNode("//contextRules")!;
            rules.InnerXml = "<structureObjectRuleGroup><structureObjectRule><objectPath allowedObjectFlag=\"0\">//para[contains(., 'forbidden')]</objectPath><objectUse>No forbidden words.</objectUse></structureObjectRule></structureObjectRuleGroup>";
            XmlUtils.SaveDoc(brexDoc, fs, brex);
            r = Run(options, "newdm", "-#", "EX-A-00-00-00-00A-041A-D", "-t", "Rules", "-b", "EX-A-00-00-00-00A-022A-D", "-v");
            Assert.True(r.ExitCode == 0, r.Stderr);
            string ruled = r.Stdout.Trim();
            var ruledDoc = XmlUtils.ReadDoc(fs, ruled);
            var para = ruledDoc.CreateElement("para");
            para.InnerText = "A forbidden word.";
            ruledDoc.SelectSingleNode("//content")!.AppendChild(para);
            XmlUtils.SaveDoc(ruledDoc, fs, ruled);
            r = Run(options, "brexcheck", "-l", "-x", ruled);                       // the project BREX (from the CSDB by brexDmRef), layered on the default
            Assert.Contains("No forbidden words.", r.Stdout);

            // upissue
            r = Run(options, "upissue", "-I", "2031-02-04", Dm);
            Assert.True(r.ExitCode == 0, r.Stderr);
            Assert.True(fs.FileExists("/csdb/DMC-EX-A-00-00-00-00A-040A-D_000-02_FR-CA.XML"));

            // a publication module referring to the data module; references, flatten, front matter
            r = Run(options, "newpm", "-#", "EX-12345-00001-00", "-t", "Bicycle manual", "-v");
            Assert.True(r.ExitCode == 0, r.Stderr);
            string pm = r.Stdout.Trim();
            var pmDoc = XmlUtils.ReadDoc(fs, pm);
            var content = pmDoc.SelectSingleNode("//content")!;
            var entry = pmDoc.CreateElement("pmEntry");
            entry.InnerXml = "<dmRef><dmRefIdent><dmCode modelIdentCode=\"EX\" systemDiffCode=\"A\" systemCode=\"00\" subSystemCode=\"0\" subSubSystemCode=\"0\" assyCode=\"00\" disassyCode=\"00\" disassyCodeVariant=\"A\" infoCode=\"040\" infoCodeVariant=\"A\" itemLocationCode=\"D\"/></dmRefIdent></dmRef>";
            content.AppendChild(entry);
            XmlUtils.SaveDoc(pmDoc, fs, pm);

            r = Run(options, "refs", pm);                                         // (the default BREX module is not in this CSDB: exit 1)
            Assert.Contains("DMC-EX-A-00-00-00-00A-040A-D_000-02_FR-CA.XML", r.Stdout);

            r = Run(options, "flatten", pm);
            Assert.True(r.ExitCode == 0, r.Stderr);
            Assert.Contains("<dmodule", r.Stdout);
            fs.WriteAllText("/csdb/flat.xml", r.Stdout);
            r = Run(options, "fmgen", "-P", "flat.xml", "-t", "TOC");
            Assert.True(r.ExitCode == 0, r.Stderr);
            Assert.Contains("Bicycle", r.Stdout);

            // applicability filtering
            r = Run(options, "instance", "-s", "version:prodattr=A", Dm.Replace("000-01", "000-02"));
            Assert.True(r.ExitCode == 0, r.Stderr);
            Assert.Contains("<dmodule", r.Stdout);

            // nothing went to the disk
            Assert.Equal([".defaults"], Directory.GetFileSystemEntries(decoy).Select(Path.GetFileName).ToList());
            return 0;
        });
    }

    [Fact]
    public void LibraryOperationsWithOptions()
    {
        var (fs, options) = Project();
        Run(options, "newdm", "-#", "EX-A-00-00-00-00A-520A-A", "-t", "Wheel", "-T", "proced");
        const string Dm = "/csdb/DMC-EX-A-00-00-00-00A-520A-A_000-01_FR-CA.XML";
        Assert.True(fs.FileExists(Dm));

        // validation as a library call
        var result = SchemaValidation.Validate(XmlUtils.ReadDoc(fs, Dm), options);
        Assert.True(result.IsValid, string.Join("\n", result.Findings));
        Assert.Equal("http://www.s1000d.org/S1000D_7/xml_schema_flat/proced.xsd", result.Schema);
        var broken = XmlUtils.ReadDoc(fs, Dm);
        broken.DocumentElement!.AppendChild(broken.CreateElement("notAnElement"));
        Assert.False(SchemaValidation.Validate(broken, options).IsValid);

        // editing: the default profile with these options checks inserts against the embedded schema
        var tools = new S1kdToolsGlue(options);
        Assert.Same(options, tools.Options);
        var session = EditSession.Open(Dm, EditProfile.Default.With(options));
        Assert.NotEmpty(session.Model.AllBlocks());
        var view = tools.Editing.Project(fs.GetText(Dm));
        Assert.NotNull(view.Model);

        // rendering with an illustration resolved from the in-memory CSDB
        fs.AddFile("/csdb/ICN-EX-00001-001-01.png", Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAAAAAA6fptVAAAACklEQVR4nGNgAAAAAgABSK+kcQAAAABJRU5ErkJggg=="));
        var icns = ResourceResolvers.Directory(fs, ["/csdb"], [".png"]);
        using (var s = icns.Open("ICN-EX-00001-001-01")) Assert.NotNull(s);
        Assert.Null(icns.LocalPath("ICN-EX-00001-001-01"));
        string fo = """
            <fo:root xmlns:fo="http://www.w3.org/1999/XSL/Format"><fo:layout-master-set><fo:simple-page-master master-name="p" page-width="210mm" page-height="297mm"><fo:region-body/></fo:simple-page-master></fo:layout-master-set>
            <fo:page-sequence master-reference="p"><fo:flow flow-name="xsl-region-body"><fo:block>Wheel</fo:block><fo:block><fo:external-graphic src="ICN-EX-00001-001-01"/></fo:block></fo:flow></fo:page-sequence></fo:root>
            """;
        using var input = new MemoryStream(Encoding.UTF8.GetBytes(fo));
        using var pdf = new MemoryStream();
        tools.Rendering.Render(input, pdf, S1kdRenderFormat.Pdf, icns);
        Assert.True(pdf.Length > 0);
        Assert.Contains("Wheel", string.Join(" ", Pdf.PdfExtractor.Load(pdf.ToArray()).Pages.Select(p => p.Text)));
    }

    // ------------------------------------------------------------------ every transcript, in memory

    /// <summary>Simple one-command examples of every tool.</summary>
    public static IEnumerable<object[]> InMemoryExamples()
    {
        foreach (var toolDir in Directory.GetDirectories(TestUtil.Sample("specs", "examples")).Order(StringComparer.Ordinal))
        {
            string tool = Path.GetFileName(toolDir);
            if (ToolRegistry.Find(tool) is null) continue;
            foreach (var dir in Directory.GetDirectories(toolDir).Order(StringComparer.Ordinal))
            {
                string cmd = Path.Combine(dir, "cmd");
                if (!File.Exists(cmd) || File.Exists(Path.Combine(dir, "DEVIATION"))) continue;
                if (SimpleCommand(File.ReadAllText(cmd)) is { } words && words[1] == tool && !words.Any(w => w.Contains("s1000d/")))
                    yield return [tool, Path.GetFileName(dir)];
            }
        }
    }

    /// <summary>
    /// Cases that cannot run in memory: they run other programs (which see only the disk), or their
    /// expected output names the scratch directory's physical path.
    /// </summary>
    private static readonly HashSet<string> NotInMemory = new(StringComparer.Ordinal)
    {
        "appcheck/21-custom-validator", "dmrl/07-execute", "dmrl/08-execute-all-kinds", "dmrl/14-existing-objects",
    };

    [Theory]
    [MemberData(nameof(InMemoryExamples))]
    public void ReplaysExampleInMemory(string tool, string name)
    {
        if (TestUtil.IsDeliberateDeviation(tool, name) || NotInMemory.Contains(tool + "/" + name)) return;
        string spec = TestUtil.Sample("specs", "examples", tool, name);
        var words = SimpleCommand(File.ReadAllText(Path.Combine(spec, "cmd")))!;

        var fs = new InMemoryFileSystem();
        string work = "/examples/" + tool + "/" + name;
        Load(fs, spec, work);
        fs.CreateDirectory("/tmp");
        fs.CurrentDirectory = work;
        var options = new S1kdToolsOptions { FileSystem = fs, TempDirectory = "/tmp" }; // LANG unset, as the transcripts were captured

        string? stdin = File.Exists(Path.Combine(spec, "stdin")) ? File.ReadAllText(Path.Combine(spec, "stdin")) : null;
        var r = ToolRegistry.Find(tool)!.Run(words.Skip(2).ToList(), options, stdin);

        Assert.Equal(Expected(spec, "expected.stdout", work), r.Stdout);
        if (!File.Exists(Path.Combine(spec, "NOTE")))
            Assert.Equal(Expected(spec, "expected.stderr", work), TestUtil.WithoutDeliberateWarnings(r.Stderr));
        Assert.Equal(int.Parse(Expected(spec, "expected.exit").Trim()), r.ExitCode);

        string files = Path.Combine(spec, "expected-files");
        if (Directory.Exists(files))
            foreach (var f in Directory.GetFiles(files, "*", SearchOption.AllDirectories))
            {
                string mine = work + "/" + Path.GetRelativePath(files, f).Replace('\\', '/');
                if (f.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                    Assert.Equal(PngPixels(File.ReadAllBytes(f)), PngPixels(fs.GetBytes(mine))); // the pixels, not the compressor's bytes
                else
                    Assert.Equal(File.ReadAllText(f), fs.GetText(mine));
            }
    }

    /// <summary>A PNG's header and decompressed image data.</summary>
    private static string PngPixels(byte[] png)
    {
        var header = new List<byte>();
        using var idat = new MemoryStream();
        for (int i = 8; i + 8 <= png.Length;)
        {
            int length = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(i));
            string type = Encoding.ASCII.GetString(png, i + 4, 4);
            if (type == "IHDR") header.AddRange(png.AsSpan(i + 8, length).ToArray());
            if (type == "IDAT") idat.Write(png, i + 8, length);
            i += 12 + length;
        }
        idat.Position = 0;
        using var z = new System.IO.Compression.ZLibStream(idat, System.IO.Compression.CompressionMode.Decompress);
        using var raw = new MemoryStream();
        z.CopyTo(raw);
        return Convert.ToHexString(header.ToArray()) + ":" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(raw.ToArray()));
    }

    private static void Load(InMemoryFileSystem fs, string from, string to)
    {
        fs.CreateDirectory(to);
        foreach (var f in Directory.GetFiles(from))
        {
            string name = Path.GetFileName(f);
            if (name == "cmd" || name.StartsWith("expected.", StringComparison.Ordinal)) continue;
            fs.AddFile(to + "/" + name, File.ReadAllBytes(f));
        }
        foreach (var d in Directory.GetDirectories(from))
            if (Path.GetFileName(d) != "expected-files") Load(fs, d, to + "/" + Path.GetFileName(d));
    }

    private static string Expected(string dir, string name, string work = "")
    {
        string p = Path.Combine(dir, name);
        return File.Exists(p) ? File.ReadAllText(p).Replace("s1kd-original", "s1kd").Replace("<DIR>", work).Replace("<cwd>", work) : "";
    }

    private static List<string>? SimpleCommand(string cmd)
    {
        cmd = cmd.Trim();
        if (cmd.Contains('\n') || Regex.IsMatch(cmd, @"[;|<>&$`(){}*]")) return null;
        var words = new List<string>();
        foreach (Match m in Regex.Matches(cmd, @"'([^']*)'|""([^""]*)""|(\S+)"))
            words.Add(m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Success ? m.Groups[2].Value : m.Groups[3].Value);
        return words.Count >= 2 && words[0] == "s1kd" ? words : null;
    }
}
