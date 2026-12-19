<?xml version="1.0" encoding="UTF-8"?>
<!-- SPDX-License-Identifier: MIT -->
<!-- Resolves terminologyRef into acronyms from a terminology repository. -->
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">

  <xsl:key name="spec" match="terminologySpec" use="terminologyIdent/@terminologyIdentNumber"/>

  <xsl:template match="@*|node()">
    <xsl:copy>
      <xsl:apply-templates select="@*|node()"/>
    </xsl:copy>
  </xsl:template>

  <xsl:template match="terminologyRef">
    <xsl:variable name="spec" select="key('spec', @terminologyIdentNumber)[1]"/>
    <xsl:choose>
      <xsl:when test="$spec">
        <acronym>
          <xsl:for-each select="$spec/terminologyTerm">
            <acronymTerm>
              <xsl:apply-templates select="node()"/>
            </acronymTerm>
          </xsl:for-each>
          <xsl:for-each select="$spec/terminologyDefinition">
            <acronymDefinition>
              <xsl:apply-templates select="terminologyPara[1]/node()"/>
            </acronymDefinition>
          </xsl:for-each>
        </acronym>
      </xsl:when>
      <xsl:otherwise>
        <xsl:copy-of select="."/>
      </xsl:otherwise>
    </xsl:choose>
  </xsl:template>

</xsl:stylesheet>
