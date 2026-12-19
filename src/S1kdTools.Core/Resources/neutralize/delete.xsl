<?xml version="1.0" encoding="utf-8"?>
<!-- SPDX-License-Identifier: MIT -->
<!-- Remove neutral metadata (-D): RDF descriptions, XLink attributes, dm/pm namespaces (neutralize.md 4.4). -->
<xsl:stylesheet version="1.0"
  xmlns:xsl="http://www.w3.org/1999/XSL/Transform"
  xmlns:rdf="http://www.w3.org/1999/02/22-rdf-syntax-ns#"
  xmlns:xlink="http://www.w3.org/1999/xlink"
  xmlns:dm="http://www.s1000d.org/dm"
  xmlns:pm="http://www.s1000d.org/pm"
  exclude-result-prefixes="rdf xlink dm pm">

  <xsl:template match="@*|node()">
    <xsl:copy>
      <xsl:apply-templates select="@*|node()"/>
    </xsl:copy>
  </xsl:template>

  <xsl:template match="rdf:Description"/>

  <xsl:template match="@xlink:*"/>

  <xsl:template match="dm:*|pm:*">
    <xsl:element name="{local-name()}">
      <xsl:apply-templates select="@*|node()"/>
    </xsl:element>
  </xsl:template>

  <!-- As in the original, the value is lost (neutralize.md 7). -->
  <xsl:template match="@dm:*|@pm:*">
    <xsl:attribute name="{local-name()}">
      <xsl:apply-templates/>
    </xsl:attribute>
  </xsl:template>

</xsl:stylesheet>
