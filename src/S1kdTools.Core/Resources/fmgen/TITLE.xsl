<?xml version="1.0" encoding="UTF-8"?>
<!-- SPDX-License-Identifier: MIT -->
<!-- Title page: the publication's identification and status, copied. -->
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">

  <xsl:template match="/">
    <xsl:variable name="ias" select="/*/identAndStatusSection"/>
    <content>
      <frontMatter>
        <frontMatterTitlePage>
          <!-- The publication's own elements only: a reference inside its status section (e.g. a
               copyright dmRef in dataRestrictions) has an issueInfo of its own, and a second
               issueInfo makes the title page schema-invalid (deliberate deviation). -->
          <xsl:copy-of select="$ias/pmAddress/pmAddressItems/pmTitle"/>
          <xsl:copy-of select="$ias/pmAddress/pmAddressItems/shortPmTitle"/>
          <xsl:copy-of select="$ias/pmAddress/pmIdent/pmCode"/>
          <xsl:copy-of select="$ias/pmAddress/pmIdent/issueInfo"/>
          <xsl:copy-of select="$ias/pmAddress/pmAddressItems/issueDate"/>
          <xsl:copy-of select="$ias/pmStatus/security"/>
          <xsl:copy-of select="$ias/pmStatus/derivativeClassification"/>
          <xsl:copy-of select="$ias/pmStatus/dataRestrictions"/>
          <xsl:copy-of select="$ias/pmStatus/responsiblePartnerCompany"/>
        </frontMatterTitlePage>
      </frontMatter>
    </content>
  </xsl:template>

</xsl:stylesheet>
