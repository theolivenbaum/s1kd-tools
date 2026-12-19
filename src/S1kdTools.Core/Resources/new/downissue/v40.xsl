<?xml version="1.0" encoding="UTF-8"?>
<!-- SPDX-License-Identifier: MIT
     Down-issue to 4.0 (new-common.md §10.4): 4.2/4.1 rules plus the status sections, DML entries and
     the illustrated parts catalogue in their 4.0 shape. -->
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">

  <xsl:import href="v4x.xsl"/>
  <xsl:include href="csn.xsl"/>

  <xsl:template match="commentStatus">
    <xsl:copy>
      <xsl:apply-templates select="security"/>
      <xsl:apply-templates select="commentPriority"/>
      <xsl:apply-templates select="commentResponse"/>
      <xsl:apply-templates select="commentRefs"/>
    </xsl:copy>
  </xsl:template>

  <xsl:template match="ddnStatus">
    <xsl:copy>
      <xsl:apply-templates select="security"/>
      <xsl:apply-templates select="authorization"/>
    </xsl:copy>
  </xsl:template>

  <xsl:template match="dmlStatus">
    <xsl:copy>
      <xsl:apply-templates select="security"/>
    </xsl:copy>
  </xsl:template>

  <xsl:template match="pmStatus">
    <xsl:copy>
      <xsl:apply-templates select="security"/>
      <xsl:apply-templates select="responsiblePartnerCompany"/>
      <xsl:apply-templates select="applic"/>
      <xsl:apply-templates select="qualityAssurance"/>
    </xsl:copy>
  </xsl:template>

  <!-- An empty learning plan (learn event code A) needs its required lcTechnical at 4.0. -->
  <xsl:template match="learningPlan[not(*)]">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <lcTechnical/>
    </xsl:copy>
  </xsl:template>

  <xsl:template match="dmlEntry">
    <dmEntry>
      <xsl:apply-templates select="@*|node()"/>
    </dmEntry>
  </xsl:template>

  <xsl:template match="catalogSeqNumber">
    <xsl:copy>
      <xsl:apply-templates select="@id|@changeMark|@changeType|@reasonForUpdateRefIds"/>
      <xsl:attribute name="catalogSeqNumberValue">
        <xsl:call-template name="csn-value"/>
      </xsl:attribute>
      <xsl:apply-templates select="@indenture|@securityClassification|@commercialClassification|@caveat"/>
      <xsl:apply-templates select="node()"/>
    </xsl:copy>
  </xsl:template>

  <xsl:template match="catalogSeqNumberRef">
    <xsl:copy>
      <xsl:apply-templates select="@id|@changeMark|@changeType|@reasonForUpdateRefIds|@initialProvisioningProjectValue|@responsiblePartnerCompanyCode|@authorityName|@authorityDocument|@securityClassification|@commercialClassification|@caveat"/>
      <xsl:attribute name="catalogSeqNumberValue">
        <xsl:call-template name="csn-value"/>
      </xsl:attribute>
      <xsl:apply-templates select="@itemSeqNumberValue"/>
      <xsl:apply-templates select="node()"/>
    </xsl:copy>
  </xsl:template>

  <xsl:template match="itemSeqNumber">
    <itemSequenceNumber>
      <xsl:apply-templates select="@*"/>
      <xsl:apply-templates select="quantityPerNextHigherAssy"/>
      <xsl:apply-templates select="partRef"/>
      <partIdentSegment><descrForPart/></partIdentSegment>
      <locationRcmdSegment><locationRcmd><service/><sourceMaintRecoverability/></locationRcmd></locationRcmdSegment>
    </itemSequenceNumber>
  </xsl:template>

  <xsl:template match="partRef">
    <xsl:apply-templates select="@manufacturerCodeValue|@partNumberValue"/>
  </xsl:template>

  <!-- The attribute values are carried (new-common.md §10.7; the reference program loses them). -->
  <xsl:template match="partRef/@manufacturerCodeValue">
    <manufacturerCode><xsl:if test="string(.)"><xsl:value-of select="."/></xsl:if></manufacturerCode>
  </xsl:template>

  <xsl:template match="partRef/@partNumberValue">
    <partNumber><xsl:if test="string(.)"><xsl:value-of select="."/></xsl:if></partNumber>
  </xsl:template>

</xsl:stylesheet>
