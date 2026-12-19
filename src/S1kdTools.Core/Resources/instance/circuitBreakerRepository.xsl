<?xml version="1.0" encoding="UTF-8"?>
<!-- SPDX-License-Identifier: MIT -->
<!-- Resolves circuitBreakerRef against a circuit breaker repository. -->
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">

  <xsl:key name="spec" match="circuitBreakerSpec" use="circuitBreakerIdent/@circuitBreakerNumber"/>

  <xsl:template match="@*|node()">
    <xsl:copy>
      <xsl:apply-templates select="@*|node()"/>
    </xsl:copy>
  </xsl:template>

  <xsl:template match="circuitBreakerRef">
    <xsl:variable name="spec" select="key('spec', @circuitBreakerNumber)[1]"/>
    <circuitBreakerRef>
      <xsl:apply-templates select="@*"/>
      <xsl:choose>
        <xsl:when test="$spec">
          <xsl:apply-templates select="$spec/name"/>
          <xsl:apply-templates select="$spec/shortName"/>
          <xsl:apply-templates select="$spec/refs"/>
        </xsl:when>
        <xsl:otherwise>
          <xsl:apply-templates select="name|shortName|refs"/>
        </xsl:otherwise>
      </xsl:choose>
    </circuitBreakerRef>
  </xsl:template>

</xsl:stylesheet>
