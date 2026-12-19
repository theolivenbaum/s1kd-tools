<?xml version="1.0" encoding="UTF-8"?>
<!-- SPDX-License-Identifier: MIT -->
<!-- List of effective data modules: every data module (inlined or referenced) of the publication. -->
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">

  <xsl:include href="common.xsl"/>

  <xsl:template match="/">
    <content>
      <xsl:call-template name="applic-block"/>
      <frontMatter>
        <frontMatterList frontMatterType="fm02">
          <xsl:copy-of select="$pmIdent/issueInfo"/>
          <xsl:copy-of select="$pmAddressItems/issueDate"/>
          <reducedPara>
            <xsl:text>The listed documents are included in issue </xsl:text>
            <xsl:value-of select="$issue-text"/>
            <xsl:text>, dated </xsl:text>
            <xsl:value-of select="$date-text"/>
            <xsl:text>, of this publication.</xsl:text>
          </reducedPara>
          <reducedPara>C = Changed data module</reducedPara>
          <reducedPara>N = New data module</reducedPara>
          <frontMatterSubList>
            <xsl:for-each select="//pmEntry/*[self::dmRef or self::dmodule]">
              <xsl:choose>
                <xsl:when test="self::dmodule">
                  <frontMatterDmEntry>
                    <xsl:copy-of select="identAndStatusSection/dmStatus/@issueType"/>
                    <xsl:call-template name="built-dm-ref"/>
                  </frontMatterDmEntry>
                </xsl:when>
                <xsl:otherwise>
                  <frontMatterDmEntry>
                    <xsl:copy>
                      <xsl:call-template name="ref-applic"/>
                      <xsl:copy-of select="node()"/>
                    </xsl:copy>
                  </frontMatterDmEntry>
                </xsl:otherwise>
              </xsl:choose>
            </xsl:for-each>
          </frontMatterSubList>
        </frontMatterList>
      </frontMatter>
    </content>
  </xsl:template>

</xsl:stylesheet>
