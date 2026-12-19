<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
  <xsl:import href="edit.xsl"/>
  <xsl:import href="house-rules.xsl"/>
  <xsl:template match="note">
    <xsl:param name="level" select="0"/>
    <xsl:call-template name="container-block">
      <xsl:with-param name="kind" select="'caution'"/>
      <xsl:with-param name="level" select="$level"/>
      <xsl:with-param name="heading" select="'REMARK'"/>
    </xsl:call-template>
  </xsl:template>
</xsl:stylesheet>
