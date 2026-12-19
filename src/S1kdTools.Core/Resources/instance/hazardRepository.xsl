<?xml version="1.0" encoding="UTF-8"?>
<!-- SPDX-License-Identifier: MIT -->
<!-- Resolves hazardRef against a hazard repository. -->
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">

  <xsl:key name="spec" match="hazardSpec" use="hazardIdent/@hazardIdentNumber"/>

  <xsl:template match="@*|node()">
    <xsl:copy>
      <xsl:apply-templates select="@*|node()"/>
    </xsl:copy>
  </xsl:template>

  <xsl:template match="hazardRef">
    <xsl:variable name="spec" select="key('spec', @hazardIdentNumber)[1]"/>
    <xsl:choose>
      <xsl:when test="$spec">
        <hazard>
          <xsl:apply-templates select="@id"/>
          <xsl:apply-templates select="$spec/symbol"/>
          <xsl:apply-templates select="$spec/hazardousClass"/>
          <xsl:apply-templates select="$spec/safetyInformation"/>
        </hazard>
      </xsl:when>
      <xsl:otherwise>
        <xsl:copy-of select="."/>
      </xsl:otherwise>
    </xsl:choose>
  </xsl:template>

</xsl:stylesheet>
