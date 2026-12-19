<?xml version="1.0" encoding="UTF-8"?>
<!-- SPDX-License-Identifier: MIT
     The pre-4.1 catalogue sequence number value, built from the 4.1+ attributes (new-common.md §10.4). -->
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">

  <xsl:template name="csn-value">
    <xsl:choose>
      <xsl:when test="@systemCode and @subSystemCode and @subSubSystemCode and @assyCode">
        <xsl:value-of select="concat(@systemCode, @subSystemCode, @subSubSystemCode, @assyCode)"/>
      </xsl:when>
      <xsl:otherwise>
        <xsl:text>      </xsl:text>
      </xsl:otherwise>
    </xsl:choose>
    <xsl:value-of select="@figureNumber"/>
    <xsl:choose>
      <xsl:when test="@figureNumberVariant">
        <xsl:value-of select="@figureNumberVariant"/>
      </xsl:when>
      <xsl:otherwise>
        <xsl:text> </xsl:text>
      </xsl:otherwise>
    </xsl:choose>
    <xsl:value-of select="@item"/>
    <xsl:choose>
      <xsl:when test="@itemVariant">
        <xsl:value-of select="@itemVariant"/>
      </xsl:when>
      <xsl:otherwise>
        <xsl:text> </xsl:text>
      </xsl:otherwise>
    </xsl:choose>
  </xsl:template>

</xsl:stylesheet>
