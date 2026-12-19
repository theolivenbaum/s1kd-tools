<?xml version="1.0" encoding="utf-8"?>
<!-- SPDX-License-Identifier: MIT -->
<!-- Neutral metadata, step 3 (-n): the S1000D dm/pm namespaces on elements and attributes (neutralize.md 4.3). -->
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">

  <xsl:template match="@*|node()">
    <xsl:copy>
      <xsl:apply-templates select="@*|node()"/>
    </xsl:copy>
  </xsl:template>

  <xsl:template match="/dmodule">
    <dm:dmodule xmlns:dm="http://www.s1000d.org/dm"
      xmlns:rdf="http://www.w3.org/1999/02/22-rdf-syntax-ns#"
      xmlns:dc="http://www.purl.org/dc/elements/1.1/"
      xmlns:xlink="http://www.w3.org/1999/xlink">
      <xsl:apply-templates select="@*|node()"/>
    </dm:dmodule>
  </xsl:template>

  <xsl:template match="/pm">
    <pm:pm xmlns:pm="http://www.s1000d.org/pm"
      xmlns:rdf="http://www.w3.org/1999/02/22-rdf-syntax-ns#"
      xmlns:dc="http://www.purl.org/dc/elements/1.1/"
      xmlns:xlink="http://www.w3.org/1999/xlink">
      <xsl:apply-templates select="@*|node()"/>
    </pm:pm>
  </xsl:template>

  <xsl:template match="dmodule//*[namespace-uri() = '']">
    <xsl:element name="dm:{local-name()}" namespace="http://www.s1000d.org/dm">
      <xsl:apply-templates select="@*|node()"/>
    </xsl:element>
  </xsl:template>

  <xsl:template match="pm//*[namespace-uri() = '']">
    <xsl:element name="pm:{local-name()}" namespace="http://www.s1000d.org/pm">
      <xsl:apply-templates select="@*|node()"/>
    </xsl:element>
  </xsl:template>

  <!-- The attribute is rebuilt from its children, which an attribute has none of: the value is
       lost. This is what the original does (neutralize.md 7); kept for parity. -->
  <xsl:template match="/dmodule/@*[namespace-uri() = ''] | dmodule//*[namespace-uri() = '']/@*[namespace-uri() = '']">
    <xsl:attribute name="dm:{local-name()}" namespace="http://www.s1000d.org/dm">
      <xsl:apply-templates/>
    </xsl:attribute>
  </xsl:template>

  <xsl:template match="/pm/@*[namespace-uri() = ''] | pm//*[namespace-uri() = '']/@*[namespace-uri() = '']">
    <xsl:attribute name="pm:{local-name()}" namespace="http://www.s1000d.org/pm">
      <xsl:apply-templates/>
    </xsl:attribute>
  </xsl:template>

</xsl:stylesheet>
