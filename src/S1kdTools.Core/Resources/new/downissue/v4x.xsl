<?xml version="1.0" encoding="UTF-8"?>
<!-- SPDX-License-Identifier: MIT
     Down-issue to 4.2 and 4.1 (new-common.md §10.3): the info name variant folded into the info name. -->
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">

  <xsl:import href="base.xsl"/>

  <xsl:template match="dmTitle">
    <xsl:copy>
      <xsl:apply-templates select="@*|techName|infoName"/>
    </xsl:copy>
  </xsl:template>

  <xsl:template match="infoName">
    <xsl:copy>
      <xsl:apply-templates select="@*|node()"/>
      <xsl:call-template name="variant"/>
    </xsl:copy>
  </xsl:template>

  <xsl:template name="variant">
    <xsl:if test="parent::dmTitle/infoNameVariant">
      <xsl:text>, </xsl:text>
      <xsl:apply-templates select="parent::dmTitle/infoNameVariant[1]/node()"/>
    </xsl:if>
  </xsl:template>

</xsl:stylesheet>
