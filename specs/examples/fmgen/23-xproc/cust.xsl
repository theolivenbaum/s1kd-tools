<xsl:stylesheet xmlns:xsl="http://www.w3.org/1999/XSL/Transform" version="1.0">
  <xsl:param name="type"/><xsl:param name="who">nobody</xsl:param>
  <xsl:template match="/"><content><description><para>type=<xsl:value-of select="$type"/> who=<xsl:value-of select="$who"/> dms=<xsl:value-of select="count(//dmodule)"/></para></description></content></xsl:template>
</xsl:stylesheet>
