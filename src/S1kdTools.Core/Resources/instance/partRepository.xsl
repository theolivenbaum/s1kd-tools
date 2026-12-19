<?xml version="1.0" encoding="UTF-8"?>
<!-- SPDX-License-Identifier: MIT -->
<!-- Resolves part references (spares and IPD items) against a parts repository. -->
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">

  <xsl:key name="spec" match="partSpec" use="partIdent/@partNumberValue"/>

  <xsl:template match="@*|node()">
    <xsl:copy>
      <xsl:apply-templates select="@*|node()"/>
    </xsl:copy>
  </xsl:template>

  <xsl:template match="spareDescr[partRef]">
    <xsl:variable name="ref" select="partRef[1]"/>
    <xsl:variable name="spec" select="key('spec', $ref/@partNumberValue)[partIdent[@partNumberValue = $ref/@partNumberValue and @manufacturerCodeValue = $ref/@manufacturerCodeValue]][1]"/>
    <xsl:choose>
      <xsl:when test="$spec">
        <xsl:copy>
          <xsl:apply-templates select="@*"/>
          <xsl:for-each select="$spec/itemIdentData/descrForPart">
            <name>
              <xsl:apply-templates select="node()"/>
            </name>
          </xsl:for-each>
          <xsl:apply-templates select="$spec/itemIdentData/shortName"/>
          <xsl:apply-templates select="catalogSeqNumberRef|identNumber|partRef|functionalItemRef|materialSetRef"/>
          <xsl:apply-templates select="$spec/itemIdentData/natoStockNumber"/>
          <xsl:apply-templates select="reqQuantity"/>
          <xsl:apply-templates select="remarks|footnoteRemarks"/>
          <xsl:apply-templates select="embeddedSpareDescr"/>
        </xsl:copy>
      </xsl:when>
      <xsl:otherwise>
        <xsl:copy-of select="."/>
      </xsl:otherwise>
    </xsl:choose>
  </xsl:template>

  <xsl:template match="itemSeqNumber[partRef]">
    <xsl:variable name="ref" select="partRef[1]"/>
    <xsl:variable name="spec" select="key('spec', $ref/@partNumberValue)[partIdent[@partNumberValue = $ref/@partNumberValue and @manufacturerCodeValue = $ref/@manufacturerCodeValue]][1]"/>
    <xsl:choose>
      <xsl:when test="$spec">
        <xsl:copy>
          <xsl:apply-templates select="@*"/>
          <xsl:apply-templates select="quantityPerNextHigherAssy|totalQuantity|removalOrInstallationQuantity|partRef"/>
          <partSegment>
            <xsl:copy-of select="$spec/itemIdentData"/>
            <xsl:copy-of select="$spec/procurementData"/>
            <xsl:copy-of select="$spec/techData"/>
            <xsl:copy-of select="$spec/partRefGroup"/>
          </partSegment>
          <xsl:apply-templates select="partLocationSegment|applicabilitySegment|categoryOneContainerLocation|locationRcmdSegment|functionalItemRef|ilsNumber|changeAuthorityData|genericPartDataGroup"/>
        </xsl:copy>
      </xsl:when>
      <xsl:otherwise>
        <xsl:copy-of select="."/>
      </xsl:otherwise>
    </xsl:choose>
  </xsl:template>

</xsl:stylesheet>
