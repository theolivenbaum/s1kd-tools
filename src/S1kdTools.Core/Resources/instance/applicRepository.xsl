<?xml version="1.0" encoding="UTF-8"?>
<!-- SPDX-License-Identifier: MIT -->
<!-- Resolves applicRef / referencedApplicGroupRef against an applicability repository. -->
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">

  <xsl:key name="spec" match="applicSpec" use="applicSpecIdent/@applicIdentValue"/>

  <xsl:template match="@*|node()">
    <xsl:copy>
      <xsl:apply-templates select="@*|node()"/>
    </xsl:copy>
  </xsl:template>

  <xsl:template match="referencedApplicGroupRef">
    <referencedApplicGroup>
      <xsl:apply-templates select="@*|node()"/>
    </referencedApplicGroup>
  </xsl:template>

  <xsl:template match="applicRef">
    <xsl:variable name="spec" select="key('spec', @applicIdentValue)[1]"/>
    <xsl:variable name="map" select="$spec/@applicMapRefId"/>
    <applic>
      <xsl:apply-templates select="@id"/>
      <xsl:if test="$spec">
        <xsl:apply-templates select="$spec/ancestor::content[1]//applic[@id = $map]/node()"/>
      </xsl:if>
    </applic>
  </xsl:template>

</xsl:stylesheet>
