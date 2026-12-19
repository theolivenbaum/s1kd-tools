<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
  <xsl:template match="houseHazard">
    <xsl:param name="level" select="0"/>
    <xsl:call-template name="container-block">
      <xsl:with-param name="kind" select="'warning'"/>
      <xsl:with-param name="level" select="$level"/>
      <xsl:with-param name="heading" select="'HAZARD'"/>
    </xsl:call-template>
  </xsl:template>
  <xsl:template match="houseRemark">
    <xsl:param name="level" select="0"/>
    <xsl:call-template name="text-block">
      <xsl:with-param name="kind" select="'para'"/>
      <xsl:with-param name="level" select="$level"/>
      <xsl:with-param name="label" select="'R'"/>
      <xsl:with-param name="placeholder" select="'Remark'"/>
    </xsl:call-template>
  </xsl:template>
</xsl:stylesheet>
