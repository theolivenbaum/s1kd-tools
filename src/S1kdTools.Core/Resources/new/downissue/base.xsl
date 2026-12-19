<?xml version="1.0" encoding="UTF-8"?>
<!-- SPDX-License-Identifier: MIT
     Down-issue, common part (new-common.md §10.1): an identity copy, and the schema location
     moved from the Issue 7 prefix to the target's. Issues 6 and 5.0 use this alone. -->
<xsl:stylesheet version="1.0"
  xmlns:xsl="http://www.w3.org/1999/XSL/Transform"
  xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
  exclude-result-prefixes="xsi">

  <xsl:param name="prefix"/>

  <xsl:variable name="issue7">http://www.s1000d.org/S1000D_7/xml_schema_flat/</xsl:variable>

  <xsl:template match="@*|node()">
    <xsl:copy>
      <xsl:apply-templates select="@*|node()"/>
    </xsl:copy>
  </xsl:template>

  <!-- The Issue 7 schema file name: what follows the Issue 7 prefix, or nothing. -->
  <xsl:template name="schema-name">
    <xsl:param name="value"/>
    <xsl:if test="starts-with($value, $issue7)">
      <xsl:value-of select="substring-after($value, $issue7)"/>
    </xsl:if>
  </xsl:template>

  <xsl:template name="schema-location">
    <xsl:param name="name"/>
    <xsl:value-of select="concat($prefix, $name)"/>
  </xsl:template>

  <xsl:template match="/*/@xsi:noNamespaceSchemaLocation">
    <xsl:attribute name="xsi:noNamespaceSchemaLocation">
      <xsl:call-template name="schema-location">
        <xsl:with-param name="name">
          <xsl:call-template name="schema-name">
            <xsl:with-param name="value" select="."/>
          </xsl:call-template>
        </xsl:with-param>
      </xsl:call-template>
    </xsl:attribute>
  </xsl:template>

</xsl:stylesheet>
