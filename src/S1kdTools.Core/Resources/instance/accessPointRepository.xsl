<?xml version="1.0" encoding="UTF-8"?>
<!-- SPDX-License-Identifier: MIT -->
<!-- Resolves accessPointRef against an access point repository. -->
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">

  <xsl:key name="spec" match="accessPointSpec" use="accessPointIdent/@accessPointNumber"/>

  <xsl:template match="@*|node()">
    <xsl:copy>
      <xsl:apply-templates select="@*|node()"/>
    </xsl:copy>
  </xsl:template>

  <xsl:template match="accessPointRef">
    <xsl:variable name="item" select="key('spec', @accessPointNumber)[1]/accessPointAlts/accessPoint[1]"/>
    <accessPointRef>
      <xsl:apply-templates select="@*"/>
      <xsl:choose>
        <xsl:when test="$item">
          <xsl:apply-templates select="$item/name"/>
          <xsl:apply-templates select="$item/shortName"/>
        </xsl:when>
        <xsl:otherwise>
          <xsl:apply-templates select="name|shortName"/>
        </xsl:otherwise>
      </xsl:choose>
      <xsl:apply-templates select="refs"/>
    </accessPointRef>
  </xsl:template>

</xsl:stylesheet>
