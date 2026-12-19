// SPDX-License-Identifier: MIT

using S1kdTools.Tools;

namespace S1kdTools.Tests.Official;

/// <summary>
/// Found by the official-material tests: several tools (flatten, fmgen, instance, refs, aspp, uom,
/// appcheck, …) keep their parsed options in instance fields, and <see cref="ToolRegistry.Find"/> hands out
/// one shared instance per tool — so a second in-process run (from a library consumer, dmrl or appcheck
/// running tools in-process, or a test) inherited the options of the first. Fixed structurally:
/// <see cref="Tool.Run(IReadOnlyList{string}, ToolIO)"/> executes every run on a fresh instance. Needs no
/// official material.
/// </summary>
public class ToolInstanceStateTests
{
    private const string Pm = """
        <?xml version="1.0" encoding="UTF-8"?>
        <pm><identAndStatusSection><pmAddress><pmIdent><pmCode modelIdentCode="EX" pmIssuer="12345" pmNumber="00001" pmVolume="00"/>
        <language languageIsoCode="en" countryIsoCode="CA"/><issueInfo issueNumber="001" inWork="00"/></pmIdent>
        <pmAddressItems><issueDate year="2026" month="01" day="01"/><pmTitle>T</pmTitle></pmAddressItems></pmAddress>
        <pmStatus issueType="new"><security securityClassification="01"/></pmStatus></identAndStatusSection>
        <content><pmEntry><dmRef><dmRefIdent><dmCode modelIdentCode="EX" systemDiffCode="A" systemCode="00" subSystemCode="0" subSubSystemCode="0"
        assyCode="00" disassyCode="00" disassyCodeVariant="A" infoCode="040" infoCodeVariant="A" itemLocationCode="D"/></dmRefIdent></dmRef></pmEntry></content></pm>
        """;

    private const string Dm = """
        <?xml version="1.0" encoding="UTF-8"?>
        <dmodule><identAndStatusSection><dmAddress><dmIdent><dmCode modelIdentCode="EX" systemDiffCode="A" systemCode="00" subSystemCode="0" subSubSystemCode="0"
        assyCode="00" disassyCode="00" disassyCodeVariant="A" infoCode="040" infoCodeVariant="A" itemLocationCode="D"/>
        <language languageIsoCode="en" countryIsoCode="CA"/><issueInfo issueNumber="001" inWork="00"/></dmIdent>
        <dmAddressItems><issueDate year="2026" month="01" day="01"/><dmTitle><techName>X</techName></dmTitle></dmAddressItems></dmAddress>
        <dmStatus issueType="new"><security securityClassification="01"/></dmStatus></identAndStatusSection><content><description><para>x</para></description></content></dmodule>
        """;

    private static string Csdb()
    {
        string dir = TestUtil.TempDir();
        File.WriteAllText(Path.Combine(dir, "PMC-EX-12345-00001-00_001-00_EN-CA.XML"), Pm);
        File.WriteAllText(Path.Combine(dir, "DMC-EX-A-00-00-00-00A-040A-D_001-00_EN-CA.XML"), Dm);
        return dir;
    }

    [Fact]
    public void FreshInstances_FlattenInlinesTheModule()
    {
        string dir = Csdb();
        var r = TestUtil.InDirectory(dir, () => TestUtil.RunTool(new FlattenTool(), null, "PMC-EX-12345-00001-00_001-00_EN-CA.XML"));
        Assert.Equal(0, r.Exit);
        Assert.Contains("<dmodule", r.Out);
    }

    [Fact]
    public void SharedInstance_SecondRunDoesNotInheritOptions()
    {
        string dir = Csdb();
        var flatten = ToolRegistry.Find("flatten")!;
        TestUtil.InDirectory(dir, () => TestUtil.RunTool(flatten, null, "-p", "PMC-EX-12345-00001-00_001-00_EN-CA.XML"));
        var r = TestUtil.InDirectory(dir, () => TestUtil.RunTool(flatten, null, "PMC-EX-12345-00001-00_001-00_EN-CA.XML"));
        Assert.StartsWith("<?xml", r.Out);
        Assert.Contains("<pm>", r.Out.Replace("<pm ", "<pm>"));   // a PM, not the -p "publication" document
        Assert.Contains("<dmodule", r.Out);
    }

    /// <summary>Every field of a tool instance (declared on the tool and its bases), by name.</summary>
    private static Dictionary<string, object?> Fields(Tool tool)
    {
        var result = new Dictionary<string, object?>();
        for (var t = tool.GetType(); t is not null && t != typeof(object); t = t.BaseType)
            foreach (var f in t.GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public
                                          | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly))
                result[t.Name + "." + f.Name] = f.GetValue(tool);
        return result;
    }

    [Fact]
    public void EveryTool_RunLeavesTheSharedInstanceUntouched()
    {
        // Each registered tool is run with options (and with an unknown one, which fails mid-parse); the shared
        // instance's fields must still hold exactly what they held before, i.e. no run keeps state on it.
        string dir = Csdb();
        foreach (var tool in ToolRegistry.All)
        {
            var before = Fields(tool);
            TestUtil.InDirectory(dir, () => TestUtil.RunTool(tool, "", "-v", "-q", "-f", "PMC-EX-12345-00001-00_001-00_EN-CA.XML"));
            TestUtil.InDirectory(dir, () => TestUtil.RunTool(tool, "", "-v", "--no-such-option"));
            var after = Fields(tool);
            Assert.Equal(before.Keys.Order(), after.Keys.Order());
            foreach (var (name, value) in before)
                Assert.True(ReferenceEquals(value, after[name]) || Equals(value, after[name]), $"{tool.Name}: field {name} changed by Run");
        }
    }
}
