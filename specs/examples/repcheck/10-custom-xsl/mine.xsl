<?xml version="1.0"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform" xmlns:r="urn:s1kd-tools:s1kd-repcheck">
  <!-- Example user extraction stylesheet: only warning references are CIR refs. -->
  <xsl:template match="@*|node()"><xsl:copy><xsl:apply-templates select="@*|node()"/></xsl:copy></xsl:template>
  <xsl:template match="warningRef">
    <xsl:copy>
      <xsl:attribute name="r:type">warn</xsl:attribute>
      <xsl:attribute name="r:name">W <xsl:value-of select="@warningIdentNumber"/></xsl:attribute>
      <xsl:attribute name="r:test">//warningIdent[@warningIdentNumber='<xsl:value-of select="@warningIdentNumber"/>']</xsl:attribute>
      <xsl:apply-templates select="@*|node()"/>
    </xsl:copy>
  </xsl:template>
</xsl:stylesheet>
