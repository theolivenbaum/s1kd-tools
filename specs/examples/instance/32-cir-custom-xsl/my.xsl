<xsl:stylesheet xmlns:xsl="http://www.w3.org/1999/XSL/Transform" version="1.0">
  <xsl:template match="@*|node()"><xsl:copy><xsl:apply-templates select="@*|node()"/></xsl:copy></xsl:template>
  <xsl:template match="functionalItemRef"><CUSTOM n="{count(/mux/*)}" root2="{name(/mux/*[2]/content/*[1])}"/></xsl:template>
</xsl:stylesheet>
