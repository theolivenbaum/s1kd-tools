<?xml version="1.0" encoding="UTF-8"?>
<!-- SPDX-License-Identifier: MIT -->
<!-- Resolves cautionRef against a caution repository. -->
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">

  <xsl:key name="spec" match="cautionSpec" use="cautionIdent/@cautionIdentNumber"/>

  <xsl:template match="@*|node()">
    <xsl:copy>
      <xsl:apply-templates select="@*|node()"/>
    </xsl:copy>
  </xsl:template>

  <xsl:template match="warningsAndCautionsRef">
    <warningsAndCautions>
      <xsl:apply-templates select="@*|node()"/>
    </warningsAndCautions>
  </xsl:template>

  <xsl:template match="cautionRef">
    <xsl:variable name="spec" select="key('spec', @cautionIdentNumber)[1]"/>
    <xsl:choose>
      <xsl:when test="$spec">
        <caution>
          <xsl:apply-templates select="@id"/>
          <xsl:apply-templates select="$spec/warningAndCautionPara"/>
        </caution>
      </xsl:when>
      <xsl:otherwise>
        <xsl:copy-of select="."/>
      </xsl:otherwise>
    </xsl:choose>
  </xsl:template>

</xsl:stylesheet>
