<?xml version="1.0" encoding="UTF-8"?>
<!-- SPDX-License-Identifier: MIT -->
<!-- The definition list shared by the lists of abbreviations, terms, symbols and specifications.
     The including stylesheet passes the selected acronyms, first occurrence of each only. -->
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">

  <xsl:template name="acronym-list">
    <xsl:param name="acronyms"/>
    <content>
      <description>
        <para>
          <xsl:choose>
            <xsl:when test="$acronyms">
              <definitionList>
                <xsl:for-each select="$acronyms">
                  <xsl:sort select="acronymTerm"/>
                  <definitionListItem>
                    <listItemTerm>
                      <xsl:value-of select="acronymTerm"/>
                    </listItemTerm>
                    <listItemDefinition>
                      <para>
                        <xsl:value-of select="acronymDefinition"/>
                      </para>
                    </listItemDefinition>
                  </definitionListItem>
                </xsl:for-each>
              </definitionList>
            </xsl:when>
            <xsl:otherwise>
              <xsl:text>None</xsl:text>
            </xsl:otherwise>
          </xsl:choose>
        </para>
      </description>
    </content>
  </xsl:template>

</xsl:stylesheet>
