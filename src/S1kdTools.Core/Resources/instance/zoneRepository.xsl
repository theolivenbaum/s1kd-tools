<?xml version="1.0" encoding="UTF-8"?>
<!-- SPDX-License-Identifier: MIT -->
<!-- Resolves zoneRef against a zones repository. -->
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">

  <xsl:key name="spec" match="zoneSpec" use="zoneIdent/@zoneNumber"/>

  <xsl:template match="@*|node()">
    <xsl:copy>
      <xsl:apply-templates select="@*|node()"/>
    </xsl:copy>
  </xsl:template>

  <xsl:template match="zoneRef">
    <xsl:variable name="zone" select="key('spec', @zoneNumber)[1]/zoneAlts/zone[1]"/>
    <zoneRef>
      <xsl:apply-templates select="@*"/>
      <xsl:choose>
        <xsl:when test="$zone">
          <xsl:for-each select="$zone/itemDescr">
            <name>
              <xsl:apply-templates select="node()"/>
            </name>
          </xsl:for-each>
          <xsl:apply-templates select="$zone/shortName"/>
        </xsl:when>
        <xsl:otherwise>
          <xsl:apply-templates select="name|shortName"/>
        </xsl:otherwise>
      </xsl:choose>
      <xsl:apply-templates select="refs"/>
    </zoneRef>
  </xsl:template>

</xsl:stylesheet>
