<?xml version="1.0" encoding="UTF-8"?>
<!-- SPDX-License-Identifier: MIT
     Down-issue to 2.1 (new-common.md §10.6): 2.2 with the 2.1 differences. -->
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">

  <xsl:import href="v22.xsl"/>

  <xsl:template name="mapped-schema">
    <xsl:param name="name"/>
    <xsl:call-template name="mapped-schema-common">
      <xsl:with-param name="name" select="$name"/>
    </xsl:call-template>
  </xsl:template>

  <xsl:template match="brexDmRef"/>

  <xsl:template match="closeRqmts[not(parent::isolationProcedure)]"><closeup/></xsl:template>

  <xsl:template match="dmNode"><dm-node/></xsl:template>

  <xsl:template name="comment-language"/>

  <xsl:template match="dmodule/content">
    <content><refs><norefs/></refs><xsl:apply-templates select="@*|node()"/></content>
  </xsl:template>

</xsl:stylesheet>
