<?xml version="1.0" encoding="UTF-8"?>
<!-- SPDX-License-Identifier: MIT -->
<!-- List of applicable specifications and documentation: at04 acronyms, one per term. -->
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">

  <xsl:include href="acronyms.xsl"/>

  <xsl:key name="acronym" match="acronym[@acronymType = 'at04']" use="string(acronymTerm)"/>

  <xsl:template match="/">
    <xsl:call-template name="acronym-list">
      <xsl:with-param name="acronyms" select="//acronym[@acronymType = 'at04'][generate-id() = generate-id(key('acronym', string(acronymTerm))[1])]"/>
    </xsl:call-template>
  </xsl:template>

</xsl:stylesheet>
