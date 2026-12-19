<?xml version="1.0" encoding="UTF-8"?>
<!-- SPDX-License-Identifier: MIT -->
<!-- Title page: the publication's identification and status, copied. -->
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">

  <xsl:template match="/">
    <xsl:variable name="ias" select="/*/identAndStatusSection"/>
    <content>
      <frontMatter>
        <frontMatterTitlePage>
          <xsl:copy-of select="$ias//pmTitle"/>
          <xsl:copy-of select="$ias//shortPmTitle"/>
          <xsl:copy-of select="$ias//pmCode"/>
          <xsl:copy-of select="$ias//issueInfo"/>
          <xsl:copy-of select="$ias//issueDate"/>
          <xsl:copy-of select="$ias//security"/>
          <xsl:copy-of select="$ias//derivativeClassification"/>
          <xsl:copy-of select="$ias//dataRestrictions"/>
          <xsl:copy-of select="$ias//responsiblePartnerCompany"/>
        </frontMatterTitlePage>
      </frontMatter>
    </content>
  </xsl:template>

</xsl:stylesheet>
