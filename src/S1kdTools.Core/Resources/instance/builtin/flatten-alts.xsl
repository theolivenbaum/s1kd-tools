<?xml version="1.0" encoding="UTF-8"?>
<!-- SPDX-License-Identifier: MIT -->
<!-- Replaces each *Alts element holding a single element by that element (taking the alts id).
     With fix-alts-refs, rewrites internalRefTargetType from the unflattened target. -->
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">

  <xsl:param name="fix-alts-refs" select="false()"/>

  <xsl:key name="id" match="*[@id]" use="@id"/>

  <xsl:template match="@*|node()">
    <xsl:copy>
      <xsl:apply-templates select="@*|node()"/>
    </xsl:copy>
  </xsl:template>

  <xsl:template match="assocWarningMalfunctionAlts|bitMessageAlts|commonInfoDescrParaAlts|correlatedFaultAlts|detectedFaultAlts|dialogAlts|dmNodeAlts|dmSeqAlts|electricalEquipAlts|figureAlts|harnessAlts|isolatedFaultAlts|isolationProcedureEndAlts|isolationStepAlts|levelledParaAlts|messageAlts|multimediaAlts|observedFaultAlts|proceduralStepAlts|taskDefinitionAlts|warningMalfunctionAlts|wireAlts">
    <xsl:choose>
      <xsl:when test="count(*) = 1">
        <xsl:for-each select="*">
          <xsl:copy>
            <xsl:apply-templates select="../@id"/>
            <xsl:apply-templates select="@*[not(name() = 'id' and ../../@id)]"/>
            <xsl:apply-templates select="node()"/>
          </xsl:copy>
        </xsl:for-each>
      </xsl:when>
      <xsl:otherwise>
        <xsl:copy>
          <xsl:apply-templates select="@*|node()"/>
        </xsl:copy>
      </xsl:otherwise>
    </xsl:choose>
  </xsl:template>

  <xsl:template match="internalRef/@internalRefTargetType">
    <xsl:choose>
      <xsl:when test="$fix-alts-refs">
        <xsl:variable name="target" select="name(key('id', ../@internalRefId))"/>
        <xsl:attribute name="internalRefTargetType">
          <xsl:choose>
            <xsl:when test="$target = 'figureAlts'">irtt01</xsl:when>
            <xsl:when test="$target = 'multimediaAlts'">irtt03</xsl:when>
            <xsl:when test="$target = 'levelledParaAlts'">irtt07</xsl:when>
            <xsl:when test="$target = 'proceduralStepAlts' or $target = 'isolationStepAlts' or $target = 'isolationProcedureEndAlts'">irtt08</xsl:when>
          </xsl:choose>
        </xsl:attribute>
      </xsl:when>
      <xsl:otherwise>
        <xsl:copy/>
      </xsl:otherwise>
    </xsl:choose>
  </xsl:template>

</xsl:stylesheet>
