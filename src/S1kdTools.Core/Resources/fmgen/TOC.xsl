<?xml version="1.0" encoding="UTF-8"?>
<!-- SPDX-License-Identifier: MIT -->
<!-- Table of contents: the publication's entries as tocEntry elements. -->
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">

  <xsl:include href="common.xsl"/>

  <xsl:template match="/">
    <content>
      <xsl:call-template name="applic-block"/>
      <frontMatter>
        <frontMatterTableOfContent>
          <xsl:copy-of select="$pmIdent/issueInfo"/>
          <xsl:copy-of select="$pmAddressItems/issueDate"/>
          <reducedPara>
            <xsl:text>The listed documents are included in issue </xsl:text>
            <xsl:value-of select="$issue-text"/>
            <xsl:text>, dated </xsl:text>
            <xsl:value-of select="$date-text"/>
            <xsl:text>, of this publication.</xsl:text>
          </reducedPara>
          <xsl:for-each select="/*/content">
            <tocList>
              <xsl:apply-templates select="pmEntry" mode="toc"/>
            </tocList>
          </xsl:for-each>
        </frontMatterTableOfContent>
      </frontMatter>
    </content>
  </xsl:template>

  <xsl:template match="pmEntry" mode="toc">
    <tocEntry>
      <xsl:copy-of select="@*"/>
      <xsl:apply-templates select="node()" mode="toc"/>
    </tocEntry>
  </xsl:template>

  <xsl:template match="pmEntryTitle|pmTitle" mode="toc">
    <title>
      <xsl:apply-templates select="@*|node()" mode="toc"/>
    </title>
  </xsl:template>

  <xsl:template match="dmRef" mode="toc">
    <xsl:copy>
      <xsl:call-template name="ref-applic"/>
      <xsl:apply-templates select="node()" mode="toc"/>
    </xsl:copy>
  </xsl:template>

  <xsl:template match="dmodule" mode="toc">
    <xsl:call-template name="built-dm-ref">
      <xsl:with-param name="convert-title" select="true()"/>
    </xsl:call-template>
  </xsl:template>

</xsl:stylesheet>
