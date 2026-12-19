<xsl:stylesheet xmlns:xsl="http://www.w3.org/1999/XSL/Transform" version="1.0">
  <xsl:param name="overwrite-display-text"/>
  <xsl:template match="@*|node()"><xsl:copy><xsl:apply-templates select="@*|node()"/></xsl:copy></xsl:template>
  <xsl:template match="applic[@id]"><xsl:copy><xsl:apply-templates select="@*"/><xsl:attribute name="ow"><xsl:value-of select="$overwrite-display-text"/></xsl:attribute><xsl:attribute name="n"><xsl:value-of select="count(/mux/*)"/>-<xsl:value-of select="name(/mux/*[2])"/>-<xsl:value-of select="count(/mux/acts/*)"/>-<xsl:value-of select="count(/mux/ccts/*)"/></xsl:attribute></xsl:copy></xsl:template>
</xsl:stylesheet>
