<?xml version="1.0" encoding="utf-8"?>
<!--
  s1kd repcheck -A: the templates for indirect CIR references (identification numbers), spliced
  into cirrefs.xsl in place of its INDIRECT comment.
-->
<xsl:stylesheet version="1.0"
  xmlns:xsl="http://www.w3.org/1999/XSL/Transform"
  xmlns:r="urn:s1kd-tools:s1kd-repcheck">

  <!--BEGIN-->
  <!-- Indirect references: identification numbers of spares, supplies and support equipment -->
  <xsl:template match="*[(local-name()='identNumber' or local-name()='identno') and (*[local-name()='partAndSerialNumber'] or *[local-name()='pnr'])]">
    <xsl:variable name="m">
      <xsl:choose>
        <xsl:when test="*[local-name()='manufacturerCode']"><xsl:value-of select="*[local-name()='manufacturerCode']"/></xsl:when>
        <xsl:otherwise><xsl:value-of select="*[local-name()='mfc']"/></xsl:otherwise>
      </xsl:choose>
    </xsl:variable>
    <xsl:variable name="p">
      <xsl:choose>
        <xsl:when test="*[local-name()='partAndSerialNumber']"><xsl:value-of select="*[local-name()='partAndSerialNumber']/*[local-name()='partNumber']"/></xsl:when>
        <xsl:otherwise><xsl:value-of select="*[local-name()='pnr']"/></xsl:otherwise>
      </xsl:choose>
    </xsl:variable>
    <xsl:variable name="parent" select="local-name(..)"/>
    <xsl:variable name="part" select="concat(&quot;//partIdent[@manufacturerCodeValue='&quot;, $m, &quot;' and @partNumberValue='&quot;, $p, &quot;']|//partid[@mfc='&quot;, $m, &quot;' and @pnr='&quot;, $p, &quot;']&quot;)"/>
    <xsl:variable name="supply" select="concat(&quot;//supplyIdent[@supplyNumber='&quot;, $p, &quot;']|//conitemid[@itemnbr='&quot;, $p, &quot;']&quot;)"/>
    <xsl:variable name="tool" select="concat(&quot;//toolIdent[@manufacturerCodeValue='&quot;, $m, &quot;' and @toolNumber='&quot;, $p, &quot;']|//toolid[@mfc='&quot;, $m, &quot;' and @toolnbr='&quot;, $p, &quot;']&quot;)"/>
    <xsl:choose>
      <xsl:when test="$parent = 'spareDescr' or $parent = 'spare'">
        <xsl:call-template name="mark">
          <xsl:with-param name="type">part</xsl:with-param>
          <xsl:with-param name="name" select="concat('Part ', $m, '/', $p)"/>
          <xsl:with-param name="test" select="$part"/>
        </xsl:call-template>
      </xsl:when>
      <xsl:when test="$parent = 'supplyDescr' or $parent = 'supply'">
        <xsl:call-template name="mark">
          <xsl:with-param name="type">supply</xsl:with-param>
          <xsl:with-param name="name" select="concat('Supply ', $p)"/>
          <xsl:with-param name="test" select="$supply"/>
        </xsl:call-template>
      </xsl:when>
      <xsl:when test="$parent = 'supportEquipDescr' or $parent = 'supequi'">
        <xsl:call-template name="mark">
          <xsl:with-param name="type">tool</xsl:with-param>
          <xsl:with-param name="name" select="concat('Tool ', $m, '/', $p)"/>
          <xsl:with-param name="test" select="$tool"/>
        </xsl:call-template>
      </xsl:when>
      <xsl:otherwise>
        <xsl:call-template name="mark">
          <xsl:with-param name="type">identno</xsl:with-param>
          <xsl:with-param name="name" select="concat('Ident No. ', $m, '/', $p)"/>
          <xsl:with-param name="test" select="concat($part, '|', $supply, '|', $tool)"/>
        </xsl:call-template>
      </xsl:otherwise>
    </xsl:choose>
  </xsl:template>
  <!--END-->

</xsl:stylesheet>
