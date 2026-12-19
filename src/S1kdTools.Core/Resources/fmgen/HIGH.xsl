<?xml version="1.0" encoding="UTF-8"?>
<!-- SPDX-License-Identifier: MIT -->
<!-- Highlights: the reasons for update flagged as highlights, of the publication and of its data modules. -->
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">

  <xsl:include href="common.xsl"/>

  <xsl:template match="/">
    <content>
      <xsl:call-template name="applic-block"/>
      <frontMatter>
        <frontMatterList frontMatterType="fm03">
          <xsl:copy-of select="$pmIdent/issueInfo"/>
          <xsl:copy-of select="$pmAddressItems/issueDate"/>
          <reducedPara>
            <xsl:text>The listed changes are introduced in issue </xsl:text>
            <xsl:value-of select="$issue-text"/>
            <xsl:text>, dated </xsl:text>
            <xsl:value-of select="$date-text"/>
            <xsl:text>, of this publication.</xsl:text>
          </reducedPara>
          <frontMatterSubList>
            <xsl:for-each select="$pmStatus/reasonForUpdate[@updateHighlight = 1]">
              <frontMatterPmEntry>
                <xsl:copy-of select="$pmStatus/@issueType"/>
                <pmRef applicRefId="{generate-id(/*)}">
                  <pmRefIdent>
                    <xsl:copy-of select="$pmIdent/pmCode"/>
                    <xsl:copy-of select="$pmIdent/issueInfo"/>
                    <xsl:copy-of select="$pmIdent/language"/>
                  </pmRefIdent>
                  <pmRefAddressItems>
                    <xsl:copy-of select="$pmAddressItems/pmTitle"/>
                    <xsl:copy-of select="$pmAddressItems/issueDate"/>
                  </pmRefAddressItems>
                </pmRef>
                <xsl:call-template name="rfu"/>
              </frontMatterPmEntry>
            </xsl:for-each>
            <xsl:for-each select="//pmEntry/dmodule">
              <xsl:variable name="dm" select="."/>
              <xsl:for-each select=".//reasonForUpdate[@updateHighlight = 1]">
                <frontMatterDmEntry>
                  <xsl:copy-of select="$dm/identAndStatusSection/dmStatus/@issueType"/>
                  <xsl:for-each select="$dm">
                    <xsl:call-template name="built-dm-ref"/>
                  </xsl:for-each>
                  <xsl:call-template name="rfu"/>
                </frontMatterDmEntry>
              </xsl:for-each>
            </xsl:for-each>
          </frontMatterSubList>
        </frontMatterList>
      </frontMatter>
    </content>
  </xsl:template>

  <xsl:template name="rfu">
    <xsl:copy>
      <xsl:copy-of select="@updateReasonType"/>
      <xsl:copy-of select="*"/>
    </xsl:copy>
  </xsl:template>

</xsl:stylesheet>
