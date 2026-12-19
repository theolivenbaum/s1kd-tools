// SPDX-License-Identifier: MIT

using System.Text;
using System.Xml;
using S1kdTools.Xslt;

namespace S1kdTools.Tests;

public class ExsltTests
{
    private static string Run(string body, params (string, object)[] parameters)
    {
        string sheet = $"""
            <xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform"
                xmlns:str="http://exslt.org/strings" xmlns:math="http://exslt.org/math"
                xmlns:date="http://exslt.org/dates-and-times" xmlns:set="http://exslt.org/sets"
                xmlns:exsl="http://exslt.org/common" exclude-result-prefixes="str math date set exsl">
              <xsl:param name="sep" select="'-'"/>
              <xsl:template match="/"><out>{body}</out></xsl:template>
            </xsl:stylesheet>
            """;
        var xslt = Exslt.Load(new MemoryStream(Encoding.UTF8.GetBytes(sheet)));
        var input = XmlUtils.ReadMem("<r><n>3</n><n>17</n><n>9</n><v>a</v><v>b</v><v>a</v><v>c</v><v>b</v><x>x</x><x>y</x><x>z</x><y>y</y></r>");
        return Exslt.Transform(xslt, input, parameters).DocumentElement!.InnerText;
    }

    [Fact]
    public void Strings()
    {
        Assert.Equal("a/b/c", Run("<xsl:value-of select=\"str:replace('a-b-c','-','/')\"/>"));
        Assert.Equal("3", Run("<xsl:value-of select=\"count(str:split('a|b|c','|'))\"/>"));
        Assert.Equal("3", Run("<xsl:value-of select=\"count(str:split('a||b','|'))\"/>"));
        Assert.Equal("one/two/three/", Run("<xsl:for-each select=\"str:tokenize('one, two,,three',' ,')\"><xsl:value-of select=\".\"/>/</xsl:for-each>"));
        Assert.Equal("[****]", Run("<xsl:value-of select=\"concat('[',str:padding(4,'*'),']')\"/>"));
        Assert.Equal("ab---", Run("<xsl:value-of select=\"str:align('ab','-----')\"/>"));
        Assert.Equal("---ab", Run("<xsl:value-of select=\"str:align('ab','-----','right')\"/>"));
        Assert.Equal("-ab--", Run("<xsl:value-of select=\"str:align('ab','-----','center')\"/>"));
        Assert.Equal("317", Run("<xsl:value-of select=\"str:concat(//n[position() &lt; 3])\"/>"));
    }

    [Fact]
    public void MathAndSets()
    {
        Assert.Equal("17", Run("<xsl:value-of select=\"math:max(//n)\"/>"));
        Assert.Equal("3", Run("<xsl:value-of select=\"math:min(//n)\"/>"));
        Assert.Equal("NaN", Run("<xsl:value-of select=\"math:max(//v)\"/>"));
        Assert.Equal("3.14", Run("<xsl:value-of select=\"math:constant('PI', 2)\"/>"));
        Assert.Equal("abc", Run("<xsl:for-each select=\"set:distinct(//v)\"><xsl:value-of select=\".\"/></xsl:for-each>"));
        Assert.Equal("xz", Run("<xsl:for-each select=\"set:difference(//x, //y)\"><xsl:value-of select=\".\"/></xsl:for-each>"));
        Assert.Equal("y", Run("<xsl:for-each select=\"set:intersection(//x, //y)\"><xsl:value-of select=\".\"/></xsl:for-each>"));
    }

    [Fact]
    public void CommonDatesAndParameters()
    {
        Assert.Equal("2", Run("<xsl:variable name=\"frag\"><a/><a/></xsl:variable><xsl:value-of select=\"count(exsl:node-set($frag)/a)\"/>"));
        Assert.Equal("2017", Run("<xsl:value-of select=\"date:year('2017-08-16')\"/>"));
        Assert.Equal("2017-08-16", Run("<xsl:value-of select=\"date:date('2017-08-16')\"/>"));
        Assert.Equal("+", Run("<xsl:value-of select=\"$sep\"/>", ("sep", "+")));
        Assert.Throws<ArgumentNullException>(() => Exslt.Register(null!));
    }
}
