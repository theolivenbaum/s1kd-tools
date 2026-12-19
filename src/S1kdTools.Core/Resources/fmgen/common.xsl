<?xml version="1.0" encoding="UTF-8"?>
<!-- SPDX-License-Identifier: MIT -->
<!-- Pieces shared by the front-matter stylesheets. -->
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">

  <xsl:key name="id" match="*[@id]" use="@id"/>

  <xsl:variable name="pmIdent" select="/*/identAndStatusSection/pmAddress/pmIdent"/>
  <xsl:variable name="pmAddressItems" select="/*/identAndStatusSection/pmAddress/pmAddressItems"/>
  <xsl:variable name="pmStatus" select="/*/identAndStatusSection/pmStatus"/>

  <!-- Issue of the publication: 003-01, or 003 for an official issue. -->
  <xsl:variable name="issue-text">
    <xsl:value-of select="$pmIdent/issueInfo/@issueNumber"/>
    <xsl:if test="$pmIdent/issueInfo/@inWork != '00'">
      <xsl:text>-</xsl:text>
      <xsl:value-of select="$pmIdent/issueInfo/@inWork"/>
    </xsl:if>
  </xsl:variable>

  <xsl:variable name="date-text">
    <xsl:value-of select="$pmAddressItems/issueDate/@year"/>
    <xsl:text>-</xsl:text>
    <xsl:value-of select="$pmAddressItems/issueDate/@month"/>
    <xsl:text>-</xsl:text>
    <xsl:value-of select="$pmAddressItems/issueDate/@day"/>
  </xsl:variable>

  <!-- The annotations of the publication, renamed after their source nodes. -->
  <xsl:template name="applic-block">
    <xsl:param name="pm" select="/*"/>
    <!-- Publication modules inlined in the publication (TOC): their annotations are listed too. -->
    <xsl:param name="inlined" select="/.."/>
    <referencedApplicGroup>
      <applic id="{generate-id($pm)}">
        <xsl:copy-of select="$pm/identAndStatusSection/pmStatus/applic/*"/>
      </applic>
      <xsl:for-each select="$inlined[identAndStatusSection/pmStatus/applic/*]">
        <applic id="{generate-id()}">
          <xsl:copy-of select="identAndStatusSection/pmStatus/applic/*"/>
        </applic>
      </xsl:for-each>
      <xsl:for-each select="$pm/content/referencedApplicGroup/applic | $inlined/content/referencedApplicGroup/applic">
        <xsl:copy>
          <xsl:copy-of select="@*"/>
          <xsl:attribute name="id">
            <xsl:value-of select="generate-id()"/>
          </xsl:attribute>
          <xsl:copy-of select="node()"/>
        </xsl:copy>
      </xsl:for-each>
    </referencedApplicGroup>
  </xsl:template>

  <!-- The renamed annotation that applies to the context node. -->
  <xsl:template name="ref-applic">
    <xsl:variable name="annotated" select="ancestor-or-self::*[@applicRefId][last()]"/>
    <xsl:attribute name="applicRefId">
      <xsl:choose>
        <xsl:when test="$annotated">
          <xsl:value-of select="generate-id(key('id', $annotated/@applicRefId))"/>
        </xsl:when>
        <xsl:otherwise>
          <xsl:value-of select="generate-id(ancestor::pm[last()])"/>
        </xsl:otherwise>
      </xsl:choose>
    </xsl:attribute>
  </xsl:template>

  <!-- A reference to an inlined data module (the context node). -->
  <xsl:template name="built-dm-ref">
    <xsl:param name="applic" select="true()"/>
    <xsl:param name="convert-title" select="false()"/>
    <xsl:variable name="ident" select="identAndStatusSection/dmAddress/dmIdent"/>
    <xsl:variable name="items" select="identAndStatusSection/dmAddress/dmAddressItems"/>
    <dmRef>
      <xsl:if test="$applic">
        <xsl:call-template name="ref-applic"/>
      </xsl:if>
      <dmRefIdent>
        <xsl:copy-of select="$ident/dmCode"/>
        <xsl:copy-of select="$ident/issueInfo"/>
        <xsl:copy-of select="$ident/language"/>
      </dmRefIdent>
      <dmRefAddressItems>
        <xsl:choose>
          <xsl:when test="$convert-title">
            <xsl:apply-templates select="$items/dmTitle" mode="toc"/>
          </xsl:when>
          <xsl:otherwise>
            <xsl:copy-of select="$items/dmTitle"/>
          </xsl:otherwise>
        </xsl:choose>
        <xsl:copy-of select="$items/issueDate"/>
      </dmRefAddressItems>
    </dmRef>
  </xsl:template>

  <xsl:template match="dmTitle" mode="toc">
    <xsl:copy>
      <xsl:apply-templates select="techName" mode="toc"/>
      <xsl:choose>
        <xsl:when test="infoName">
          <xsl:apply-templates select="infoName" mode="toc"/>
        </xsl:when>
        <xsl:otherwise>
          <infoName/>
        </xsl:otherwise>
      </xsl:choose>
    </xsl:copy>
  </xsl:template>

  <xsl:template match="@*|node()" mode="toc">
    <xsl:copy>
      <xsl:apply-templates select="@*|node()" mode="toc"/>
    </xsl:copy>
  </xsl:template>

</xsl:stylesheet>
