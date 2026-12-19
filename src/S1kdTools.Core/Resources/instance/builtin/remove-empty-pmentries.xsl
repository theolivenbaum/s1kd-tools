<?xml version="1.0" encoding="UTF-8"?>
<!-- SPDX-License-Identifier: MIT -->
<!-- Removes publication module entries that no longer reference anything. -->
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform" xmlns:xi="http://www.w3.org/2001/XInclude">

  <xsl:template match="@*|node()">
    <xsl:copy>
      <xsl:apply-templates select="@*|node()"/>
    </xsl:copy>
  </xsl:template>

  <xsl:template match="pmEntry[not(.//dmRef or .//pmRef or .//externalPubRef or .//xi:include)]"/>

  <xsl:template match="pmentry[not(.//refdm or .//refpm or .//refextp or .//xi:include)]"/>

</xsl:stylesheet>
