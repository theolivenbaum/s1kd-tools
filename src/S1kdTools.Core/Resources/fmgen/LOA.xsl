<?xml version="1.0" encoding="UTF-8"?>
<!-- SPDX-License-Identifier: MIT -->
<!-- List of abbreviations: untyped or at01 acronyms, one per definition. -->
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">

  <xsl:include href="acronyms.xsl"/>

  <xsl:key name="acronym" match="acronym[not(@acronymType) or @acronymType = 'at01']" use="string(acronymDefinition)"/>

  <xsl:template match="/">
    <xsl:call-template name="acronym-list">
      <xsl:with-param name="acronyms" select="//acronym[not(@acronymType) or @acronymType = 'at01'][generate-id() = generate-id(key('acronym', string(acronymDefinition))[1])]"/>
    </xsl:call-template>
  </xsl:template>

</xsl:stylesheet>
