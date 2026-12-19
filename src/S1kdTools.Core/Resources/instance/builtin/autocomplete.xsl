<?xml version="1.0" encoding="UTF-8"?>
<!-- SPDX-License-Identifier: MIT -->
<!-- Puts the required "no ..." elements into requirement groups emptied by filtering. -->
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">

  <xsl:template match="@*|node()">
    <xsl:copy>
      <xsl:apply-templates select="@*|node()"/>
    </xsl:copy>
  </xsl:template>

  <xsl:template match="reqCondGroup[not(*)]">
    <reqCondGroup>
      <noConds/>
    </reqCondGroup>
  </xsl:template>

  <xsl:template match="supportEquipDescrGroup[not(*)]">
    <noSupportEquips/>
  </xsl:template>

  <xsl:template match="supplyDescrGroup[not(*)]">
    <noSupplies/>
  </xsl:template>

  <xsl:template match="spareDescrGroup[not(*)]">
    <noSpares/>
  </xsl:template>

  <xsl:template match="safetyRqmts[not(*)]">
    <noSafety/>
  </xsl:template>

</xsl:stylesheet>
