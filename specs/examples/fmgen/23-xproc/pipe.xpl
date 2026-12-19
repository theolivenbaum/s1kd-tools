<p:pipeline xmlns:p="http://www.w3.org/ns/xproc" version="1.0">
  <p:xslt>
    <p:input port="stylesheet"><p:document href="cust.xsl"/></p:input>
    <p:with-param name="who" select="'pipeline'"/>
    <p:with-param name="n" select="1 + 2"/>
  </p:xslt>
  <p:xslt>
    <p:input port="stylesheet"><p:inline>
      <xsl:stylesheet xmlns:xsl="http://www.w3.org/1999/XSL/Transform" version="1.0">
        <xsl:param name="n"/><xsl:param name="type"/>
        <xsl:template match="@*|node()"><xsl:copy><xsl:apply-templates select="@*|node()"/></xsl:copy></xsl:template>
        <xsl:template match="para"><para>[<xsl:value-of select="."/>] n=<xsl:value-of select="$n"/> t=<xsl:value-of select="$type"/></para></xsl:template>
      </xsl:stylesheet>
    </p:inline></p:input>
  </p:xslt>
</p:pipeline>
