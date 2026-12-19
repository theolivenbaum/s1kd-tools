<?xml version="1.0" encoding="UTF-8"?>
<!-- SPDX-License-Identifier: MIT -->
<!-- After filtering: the first surviving occurrence of each acronym is the full acronym,
     later ones become acronymTerm references to it. -->
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">

  <xsl:template match="@*|node()">
    <xsl:copy>
      <xsl:apply-templates select="@*|node()"/>
    </xsl:copy>
  </xsl:template>

  <xsl:template match="s1kd_instance_acronym">
    <xsl:variable name="id" select="@internalRefId"/>
    <xsl:choose>
      <xsl:when test="preceding::s1kd_instance_acronym[@internalRefId = $id]">
        <acronymTerm internalRefId="{$id}">
          <xsl:value-of select="acronym/acronymTerm"/>
        </acronymTerm>
      </xsl:when>
      <xsl:otherwise>
        <xsl:apply-templates select="acronym"/>
      </xsl:otherwise>
    </xsl:choose>
  </xsl:template>

</xsl:stylesheet>
