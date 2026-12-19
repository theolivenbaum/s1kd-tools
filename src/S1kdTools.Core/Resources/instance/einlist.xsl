<?xml version="1.0" encoding="UTF-8"?>
<!-- SPDX-License-Identifier: MIT -->
<!-- Resolves ein references against an issue 3.0 EIN list. -->
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">

  <xsl:key name="ident" match="einid" use="@einnbr"/>

  <xsl:template match="@*|node()">
    <xsl:copy>
      <xsl:apply-templates select="@*|node()"/>
    </xsl:copy>
  </xsl:template>

  <xsl:template match="ein">
    <xsl:variable name="ref" select="."/>
    <xsl:variable name="ident" select="key('ident', @einnbr)[not($ref/@eintype) or @eintype = $ref/@eintype][not($ref/@mfc) or @mfc = $ref/@mfc][1]"/>
    <xsl:variable name="info" select="$ident/parent::eininfo"/>
    <ein>
      <xsl:choose>
        <xsl:when test="$info">
          <xsl:apply-templates select="@id"/>
          <xsl:apply-templates select="$ident/@einnbr"/>
          <xsl:apply-templates select="$ident/@eintype"/>
          <xsl:apply-templates select="$ident/@mfc"/>
          <xsl:choose>
            <xsl:when test="$info/einalt[1]/nomen">
              <xsl:apply-templates select="$info/einalt[1]/nomen"/>
            </xsl:when>
            <xsl:otherwise>
              <xsl:apply-templates select="$info/nomen"/>
            </xsl:otherwise>
          </xsl:choose>
          <xsl:apply-templates select="$info/refs"/>
        </xsl:when>
        <xsl:otherwise>
          <xsl:apply-templates select="@*|node()"/>
        </xsl:otherwise>
      </xsl:choose>
    </ein>
  </xsl:template>

</xsl:stylesheet>
