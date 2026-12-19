<?xml version="1.0" encoding="UTF-8"?>
<!-- SPDX-License-Identifier: MIT -->
<!-- Resolves catalogue sequence number references against an illustrated parts data module. -->
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">

  <xsl:key name="csn" match="catalogSeqNumber" use="@item"/>

  <!-- The identification of the CIR (the second half of the mux). -->
  <xsl:variable name="dmCode" select="(/mux/*[2]//dmCode)[1]"/>

  <xsl:template match="@*|node()">
    <xsl:copy>
      <xsl:apply-templates select="@*|node()"/>
    </xsl:copy>
  </xsl:template>

  <xsl:template match="supportEquipDescr[catalogSeqNumberRef]|supplyDescr[catalogSeqNumberRef]|spareDescr[catalogSeqNumberRef]">
    <xsl:variable name="r" select="catalogSeqNumberRef"/>
    <xsl:variable name="mic" select="$r[@modelIdentCode][1]/@modelIdentCode"/>
    <xsl:variable name="sdc" select="$r[@systemDiffCode][1]/@systemDiffCode"/>
    <xsl:variable name="sc" select="$r[@systemCode][1]/@systemCode"/>
    <xsl:variable name="ssc" select="$r[@subSystemCode][1]/@subSystemCode"/>
    <xsl:variable name="sssc" select="$r[@subSubSystemCode][1]/@subSubSystemCode"/>
    <xsl:variable name="ac" select="$r[@assyCode][1]/@assyCode"/>
    <xsl:variable name="fig" select="$r[@figureNumber][1]/@figureNumber"/>
    <xsl:variable name="figv" select="$r[@figureNumberVariant][1]/@figureNumberVariant"/>
    <xsl:variable name="item" select="$r[@item][1]/@item"/>
    <xsl:variable name="itemv" select="$r[@itemVariant][1]/@itemVariant"/>
    <xsl:variable name="csn" select="key('csn', $item)
      [not($mic) or $mic = @modelIdentCode or $mic = $dmCode/@modelIdentCode]
      [not($sdc) or $sdc = @systemDiffCode or $sdc = $dmCode/@systemDiffCode]
      [not($sc) or $sc = @systemCode or $sc = $dmCode/@systemCode]
      [not($ssc) or $ssc = @subSystemCode or $ssc = $dmCode/@subSystemCode]
      [not($sssc) or $sssc = @subSubSystemCode or $sssc = $dmCode/@subSubSystemCode]
      [not($ac) or $ac = @assyCode or $ac = $dmCode/@assyCode]
      [$fig and $fig = @figureNumber]
      [not($figv) or $figv = @figureNumberVariant or $figv = $dmCode/@disassyCodeVariant]
      [not($itemv) or $itemv = @itemVariant][1]"/>
    <xsl:choose>
      <xsl:when test="$csn">
        <xsl:copy>
          <xsl:apply-templates select="@*"/>
          <xsl:for-each select="$csn/itemSeqNumber/partSegment/itemIdentData/descrForPart">
            <name>
              <xsl:apply-templates select="node()"/>
            </name>
          </xsl:for-each>
          <xsl:apply-templates select="$csn/itemSeqNumber/partSegment/itemIdentData/shortName"/>
          <xsl:apply-templates select="catalogSeqNumberRef|natoStockNumber|identNumber|partRef|functionalItemRef|materialSetRef"/>
          <xsl:apply-templates select="reqQuantity"/>
        </xsl:copy>
      </xsl:when>
      <xsl:otherwise>
        <xsl:copy-of select="."/>
      </xsl:otherwise>
    </xsl:choose>
  </xsl:template>

</xsl:stylesheet>
