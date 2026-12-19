<?xml version="1.0" encoding="UTF-8"?>
<!-- SPDX-License-Identifier: MIT -->
<!-- Resolves controlIndicatorRef against a control/indicator repository. -->
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">

  <xsl:key name="spec" match="controlIndicatorSpec" use="@controlIndicatorNumber"/>

  <xsl:template match="@*|node()">
    <xsl:copy>
      <xsl:apply-templates select="@*|node()"/>
    </xsl:copy>
  </xsl:template>

  <xsl:template match="controlIndicatorRef">
    <xsl:variable name="spec" select="key('spec', @controlIndicatorNumber)[1]"/>
    <controlIndicatorRef>
      <xsl:apply-templates select="@*"/>
      <xsl:choose>
        <xsl:when test="$spec">
          <xsl:for-each select="$spec/controlIndicatorName">
            <name>
              <xsl:apply-templates select="@*|node()"/>
            </name>
          </xsl:for-each>
          <xsl:apply-templates select="$spec/shortName"/>
        </xsl:when>
        <xsl:otherwise>
          <xsl:apply-templates select="name|shortName"/>
        </xsl:otherwise>
      </xsl:choose>
      <xsl:apply-templates select="refs"/>
    </controlIndicatorRef>
  </xsl:template>

</xsl:stylesheet>
