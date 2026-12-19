<?xml version="1.0" encoding="UTF-8"?>
<!-- SPDX-License-Identifier: MIT -->
<!-- Before filtering: wraps every acronym, and turns every acronymTerm reference into a wrapped
     copy of the acronym it refers to, keyed by the id that references use. -->
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">

  <xsl:key name="ref" match="*[@internalRefId]" use="@internalRefId"/>
  <xsl:key name="acronym" match="acronym[@id]" use="@id"/>
  <xsl:key name="acronym" match="acronym[acronymDefinition/@id]" use="acronymDefinition/@id"/>

  <xsl:template match="@*|node()">
    <xsl:copy>
      <xsl:apply-templates select="@*|node()"/>
    </xsl:copy>
  </xsl:template>

  <xsl:template match="acronym">
    <xsl:variable name="def" select="acronymDefinition/@id"/>
    <s1kd_instance_acronym>
      <xsl:attribute name="internalRefId">
        <xsl:choose>
          <xsl:when test="$def and key('ref', $def)">
            <xsl:value-of select="$def"/>
          </xsl:when>
          <xsl:when test="@id and key('ref', @id)">
            <xsl:value-of select="@id"/>
          </xsl:when>
          <xsl:when test="$def">
            <xsl:value-of select="$def"/>
          </xsl:when>
          <xsl:otherwise>
            <xsl:value-of select="@id"/>
          </xsl:otherwise>
        </xsl:choose>
      </xsl:attribute>
      <xsl:copy>
        <xsl:apply-templates select="@*|node()"/>
      </xsl:copy>
    </s1kd_instance_acronym>
  </xsl:template>

  <xsl:template match="acronymTerm[not(ancestor::acronym)]">
    <s1kd_instance_acronym>
      <xsl:copy-of select="@internalRefId"/>
      <xsl:copy-of select="key('acronym', @internalRefId)[1]"/>
    </s1kd_instance_acronym>
  </xsl:template>

</xsl:stylesheet>
