<?xml version="1.0" encoding="UTF-8"?>
<!-- SPDX-License-Identifier: MIT -->
<!-- Resolves functionalItemRef against a functional item repository. -->
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">

  <xsl:key name="ident" match="functionalItemIdent" use="@functionalItemNumber"/>

  <xsl:template match="@*|node()">
    <xsl:copy>
      <xsl:apply-templates select="@*|node()"/>
    </xsl:copy>
  </xsl:template>

  <xsl:template match="functionalItemRef">
    <xsl:variable name="ref" select="."/>
    <xsl:variable name="ident" select="key('ident', @functionalItemNumber)[parent::functionalItemSpec]
      [not($ref/@functionalItemType) or @functionalItemType = $ref/@functionalItemType]
      [not($ref/@installationIdent) or @installationIdent = $ref/@installationIdent]
      [not($ref/@contextIdent) or @contextIdent = $ref/@contextIdent]
      [not($ref/@manufacturerCodeValue) or @manufacturerCodeValue = $ref/@manufacturerCodeValue]
      [not($ref/@itemOriginator) or @itemOriginator = $ref/@itemOriginator][1]"/>
    <xsl:variable name="spec" select="$ident/parent::functionalItemSpec"/>
    <xsl:variable name="item" select="$spec/functionalItemAlts/functionalItem[1]"/>
    <functionalItemRef>
      <xsl:choose>
        <xsl:when test="$spec">
          <xsl:apply-templates select="@id"/>
          <xsl:apply-templates select="$ident/@functionalItemNumber"/>
          <xsl:apply-templates select="$ident/@functionalItemType"/>
          <xsl:apply-templates select="$ident/@installationIdent"/>
          <xsl:apply-templates select="$ident/@contextIdent"/>
          <xsl:apply-templates select="$ident/@manufacturerCodeValue"/>
          <xsl:apply-templates select="$ident/@itemOriginator"/>
          <xsl:choose>
            <xsl:when test="$item/name">
              <xsl:apply-templates select="$item/name"/>
            </xsl:when>
            <xsl:otherwise>
              <xsl:apply-templates select="$spec/name"/>
            </xsl:otherwise>
          </xsl:choose>
          <xsl:choose>
            <xsl:when test="$item/shortName">
              <xsl:apply-templates select="$item/shortName"/>
            </xsl:when>
            <xsl:otherwise>
              <xsl:apply-templates select="$spec/shortName"/>
            </xsl:otherwise>
          </xsl:choose>
          <xsl:apply-templates select="$spec/refs"/>
        </xsl:when>
        <xsl:otherwise>
          <xsl:apply-templates select="@*|node()"/>
        </xsl:otherwise>
      </xsl:choose>
    </functionalItemRef>
  </xsl:template>

</xsl:stylesheet>
