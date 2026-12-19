<?xml version="1.0" encoding="UTF-8"?>
<!-- SPDX-License-Identifier: MIT -->
<!-- Resolves supplyDescr/supplyRef against a supplies repository. -->
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">

  <xsl:key name="spec" match="supplySpec" use="supplyIdent/@supplyNumber"/>

  <xsl:template match="@*|node()">
    <xsl:copy>
      <xsl:apply-templates select="@*|node()"/>
    </xsl:copy>
  </xsl:template>

  <xsl:template match="supplyDescr[supplyRef]">
    <xsl:variable name="ref" select="supplyRef[1]"/>
    <xsl:variable name="spec" select="key('spec', $ref/@supplyNumber)[supplyIdent[@supplyNumber = $ref/@supplyNumber and @supplyNumberType = $ref/@supplyNumberType]][1]"/>
    <xsl:choose>
      <xsl:when test="$spec">
        <xsl:copy>
          <xsl:apply-templates select="@*"/>
          <xsl:apply-templates select="$spec/name"/>
          <xsl:apply-templates select="$spec/shortName"/>
          <xsl:apply-templates select="catalogSeqNumberRef|identNumber|supplyRef|supplyRqmtRef|materialSetRef"/>
          <xsl:apply-templates select="$spec/natoStockNumber"/>
          <xsl:apply-templates select="reqQuantity"/>
          <xsl:apply-templates select="remarks|footnoteRemarks"/>
          <xsl:apply-templates select="embeddedSupplyDescr"/>
        </xsl:copy>
      </xsl:when>
      <xsl:otherwise>
        <xsl:copy-of select="."/>
      </xsl:otherwise>
    </xsl:choose>
  </xsl:template>

</xsl:stylesheet>
