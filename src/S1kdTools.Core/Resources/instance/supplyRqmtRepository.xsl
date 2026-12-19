<?xml version="1.0" encoding="UTF-8"?>
<!-- SPDX-License-Identifier: MIT -->
<!--
  Resolves supplyDescr/supplyRqmtRef against a supply requirements repository (info code 00M).
  A supplyDescr that also refers to a supply (supplyRef) is left to the supplies repository,
  which names the actual supply. The name and shortName come from the first alternative
  (supplyRqmtAlts/supplyRqmt) of the matching supplyRqmtSpec.
-->
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">

  <xsl:key name="spec" match="supplyRqmtSpec" use="supplyRqmtIdent/@supplyRqmtNumber"/>

  <xsl:template match="@*|node()">
    <xsl:copy>
      <xsl:apply-templates select="@*|node()"/>
    </xsl:copy>
  </xsl:template>

  <xsl:template match="supplyDescr[supplyRqmtRef and not(supplyRef)]">
    <xsl:variable name="ref" select="supplyRqmtRef[1]"/>
    <xsl:variable name="spec" select="key('spec', $ref/@supplyRqmtNumber)[not($ref/@materialCategory) or supplyRqmtIdent/@materialCategory = $ref/@materialCategory][1]"/>
    <xsl:variable name="rqmt" select="$spec/supplyRqmtAlts/supplyRqmt[1]"/>
    <xsl:choose>
      <xsl:when test="$rqmt">
        <xsl:copy>
          <xsl:apply-templates select="@*"/>
          <xsl:apply-templates select="$rqmt/name"/>
          <xsl:apply-templates select="$rqmt/shortName"/>
          <xsl:apply-templates select="*[not(self::name or self::shortName)]"/>
        </xsl:copy>
      </xsl:when>
      <xsl:otherwise>
        <xsl:copy-of select="."/>
      </xsl:otherwise>
    </xsl:choose>
  </xsl:template>

</xsl:stylesheet>
