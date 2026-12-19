<?xml version="1.0" encoding="UTF-8"?>
<!-- SPDX-License-Identifier: MIT -->
<!-- Resolves supportEquipDescr/toolRef against a tools repository. -->
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">

  <xsl:key name="spec" match="toolSpec" use="toolIdent/@toolNumber"/>

  <xsl:template match="@*|node()">
    <xsl:copy>
      <xsl:apply-templates select="@*|node()"/>
    </xsl:copy>
  </xsl:template>

  <xsl:template match="supportEquipDescr[toolRef]">
    <xsl:variable name="ref" select="toolRef[1]"/>
    <xsl:variable name="spec" select="key('spec', $ref/@toolNumber)[toolIdent[@toolNumber = $ref/@toolNumber and (not($ref/@manufacturerCodeValue) or @manufacturerCodeValue = $ref/@manufacturerCodeValue)]][1]"/>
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
          <xsl:apply-templates select="catalogSeqNumberRef|identNumber|toolRef|materialSetRef"/>
          <xsl:apply-templates select="$spec/itemIdentData/natoStockNumber"/>
          <xsl:apply-templates select="reqQuantity"/>
          <xsl:apply-templates select="remarks|footnoteRemarks"/>
          <xsl:apply-templates select="embeddedSupportEquipDescr"/>
        </xsl:copy>
      </xsl:when>
      <xsl:otherwise>
        <xsl:copy-of select="."/>
      </xsl:otherwise>
    </xsl:choose>
  </xsl:template>

</xsl:stylesheet>
