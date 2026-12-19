<?xml version="1.0" encoding="UTF-8"?>
<!-- SPDX-License-Identifier: MIT -->
<!-- Resolves enterprise names of originators and responsible partner companies. -->
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">

  <xsl:key name="spec" match="enterpriseSpec" use="enterpriseIdent/@manufacturerCodeValue"/>

  <xsl:template match="@*|node()">
    <xsl:copy>
      <xsl:apply-templates select="@*|node()"/>
    </xsl:copy>
  </xsl:template>

  <xsl:template match="responsiblePartnerCompany|originator">
    <xsl:variable name="spec" select="key('spec', @enterpriseCode)[1]"/>
    <xsl:choose>
      <xsl:when test="$spec">
        <xsl:copy>
          <xsl:apply-templates select="@*"/>
          <xsl:apply-templates select="$spec/enterpriseName"/>
        </xsl:copy>
      </xsl:when>
      <xsl:otherwise>
        <xsl:copy-of select="."/>
      </xsl:otherwise>
    </xsl:choose>
  </xsl:template>

</xsl:stylesheet>
