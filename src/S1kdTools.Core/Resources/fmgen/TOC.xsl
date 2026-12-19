<?xml version="1.0" encoding="UTF-8"?>
<!-- SPDX-License-Identifier: MIT -->
<!-- Table of contents: the publication's entries as tocEntry elements. -->
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">

  <xsl:include href="common.xsl"/>

  <xsl:template match="/">
    <xsl:variable name="pm" select="/*"/>
    <xsl:variable name="ident" select="$pm/identAndStatusSection/pmAddress/pmIdent"/>
    <xsl:variable name="date" select="$pm/identAndStatusSection/pmAddress/pmAddressItems/issueDate"/>
    <content>
      <xsl:call-template name="applic-block">
        <xsl:with-param name="pm" select="$pm"/>
        <xsl:with-param name="inlined" select="$pm/content//pm"/>
      </xsl:call-template>
      <frontMatter>
        <frontMatterTableOfContent>
          <xsl:copy-of select="$ident/issueInfo"/>
          <xsl:copy-of select="$date"/>
          <reducedPara>
            <xsl:text>The listed documents are included in issue </xsl:text>
            <xsl:value-of select="$ident/issueInfo/@issueNumber"/>
            <xsl:if test="$ident/issueInfo/@inWork != '00'">
              <xsl:text>-</xsl:text>
              <xsl:value-of select="$ident/issueInfo/@inWork"/>
            </xsl:if>
            <xsl:text>, dated </xsl:text>
            <xsl:value-of select="concat($date/@year, '-', $date/@month, '-', $date/@day)"/>
            <xsl:text>, of this publication.</xsl:text>
          </reducedPara>
          <xsl:for-each select="$pm/content">
            <tocList>
              <xsl:apply-templates select="pmEntry" mode="toc"/>
            </tocList>
          </xsl:for-each>
        </frontMatterTableOfContent>
      </frontMatter>
    </content>
  </xsl:template>

  <!-- A publication module inlined in an entry (flatten). Deliberate deviation: the reference program
       writes a whole TOC (content/frontMatter/...) inside the tocEntry, which the front matter schema
       (4.2-7) does not allow. Here the inlined publication is one tocEntry titled with its pmTitle,
       holding its entries in order; its own applicability (pmStatus/applic) and annotations go into
       the referencedApplicGroup of the TOC. -->
  <xsl:template match="pm" mode="toc">
    <xsl:if test="content//dmRef | content//pmRef | content//externalPubRef | content//dmodule">
      <tocEntry>
        <xsl:if test="identAndStatusSection/pmStatus/applic/*">
          <xsl:attribute name="applicRefId">
            <xsl:value-of select="generate-id()"/>
          </xsl:attribute>
        </xsl:if>
        <xsl:apply-templates select="identAndStatusSection/pmAddress/pmAddressItems/pmTitle" mode="toc"/>
        <xsl:apply-templates select="content/pmEntry" mode="toc"/>
      </tocEntry>
    </xsl:if>
  </xsl:template>

  <xsl:template match="pmEntry" mode="toc">
    <tocEntry>
      <xsl:copy-of select="@*[local-name() != 'applicRefId']"/>
      <!-- Deliberate deviation: the annotation is renamed like the referencedApplicGroup entries
           (the reference program copies the old id, which no longer exists in the output). -->
      <xsl:if test="@applicRefId and key('id', @applicRefId)">
        <xsl:attribute name="applicRefId">
          <xsl:value-of select="generate-id(key('id', @applicRefId))"/>
        </xsl:attribute>
      </xsl:if>
      <xsl:apply-templates select="node()" mode="toc"/>
    </tocEntry>
  </xsl:template>

  <!-- Deliberate deviation: an entry left with nothing to list (all its data modules deleted and
       dropped) gives no tocEntry; an empty one is invalid (a tocEntry needs a reference or an entry). -->
  <xsl:template match="pmEntry[not(.//dmRef | .//pmRef | .//externalPubRef | .//dmodule)]" mode="toc"/>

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
