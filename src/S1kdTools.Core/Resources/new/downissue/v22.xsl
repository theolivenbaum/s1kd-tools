<?xml version="1.0" encoding="UTF-8"?>
<!-- SPDX-License-Identifier: MIT
     Down-issue to 2.2 (new-common.md §10.6): 2.3 with the 2.2 differences, including the
     per-schema file names of the non-flat 2.x schemas. -->
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">

  <xsl:import href="v23.xsl"/>

  <xsl:template name="schema-location">
    <xsl:param name="name"/>
    <xsl:value-of select="$prefix"/>
    <xsl:call-template name="mapped-schema">
      <xsl:with-param name="name" select="$name"/>
    </xsl:call-template>
  </xsl:template>

  <xsl:template name="mapped-schema">
    <xsl:param name="name"/>
    <xsl:choose>
      <xsl:when test="$name = 'brex.xsd'">dm/brexSchema.xsd</xsl:when>
      <xsl:otherwise>
        <xsl:call-template name="mapped-schema-common">
          <xsl:with-param name="name" select="$name"/>
        </xsl:call-template>
      </xsl:otherwise>
    </xsl:choose>
  </xsl:template>

  <xsl:template name="mapped-schema-common">
    <xsl:param name="name"/>
    <xsl:choose>
      <xsl:when test="$name = 'crew.xsd'">dm/crewSchema.xsd</xsl:when>
      <xsl:when test="$name = 'descript.xsd'">dm/descriptSchema.xsd</xsl:when>
      <xsl:when test="$name = 'fault.xsd'">dm/faultSchema.xsd</xsl:when>
      <xsl:when test="$name = 'ipd.xsd'">dm/ipdSchema.xsd</xsl:when>
      <xsl:when test="$name = 'proced.xsd'">dm/procedSchema.xsd</xsl:when>
      <xsl:when test="$name = 'process.xsd'">dm/processSchema.xsd</xsl:when>
      <xsl:when test="$name = 'schedul.xsd'">dm/schedulSchema.xsd</xsl:when>
      <xsl:when test="$name = 'wrngdata.xsd'">dm/wrngdataSchema.xsd</xsl:when>
      <xsl:when test="$name = 'wrngflds.xsd'">dm/wrngfldsSchema.xsd</xsl:when>
      <xsl:when test="$name = 'comment.xsd'">comment/commentSchema.xsd</xsl:when>
      <xsl:when test="$name = 'ddn.xsd'">ddn/ddnSchema.xsd</xsl:when>
      <xsl:when test="$name = 'dml.xsd'">dml/dmlSchema.xsd</xsl:when>
      <xsl:when test="$name = 'pm.xsd'">pm/pmSchema.xsd</xsl:when>
    </xsl:choose>
  </xsl:template>

  <xsl:template match="dmRefIdent[not(parent::dmRef/parent::pmEntry)]">
    <xsl:apply-templates select="dmCode"/>
    <xsl:apply-templates select="issueInfo"/>
    <xsl:apply-templates select="../dmRefAddressItems/dmTitle"/>
  </xsl:template>

  <xsl:template match="faultIsolation">
    <afi><fault fcode="000"/><describe><fdesc/></describe><xsl:apply-templates select="@*|node()"/></afi>
  </xsl:template>

  <xsl:template match="faultIsolationProcedure">
    <xsl:apply-templates select="node()"/>
  </xsl:template>

  <xsl:template name="isn-extra"/>

  <xsl:template name="partref-extra">
    <pas><dfp/></pas><ces><srv/><smr/></ces>
  </xsl:template>

</xsl:stylesheet>
