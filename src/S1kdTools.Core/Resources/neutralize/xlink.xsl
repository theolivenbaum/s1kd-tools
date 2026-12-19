<?xml version="1.0" encoding="utf-8"?>
<!-- SPDX-License-Identifier: MIT -->
<!-- Neutral metadata, step 1: XLink attributes on linking elements (neutralize.md 4.1). -->
<xsl:stylesheet version="1.0"
  xmlns:xsl="http://www.w3.org/1999/XSL/Transform"
  xmlns:xlink="http://www.w3.org/1999/xlink"
  exclude-result-prefixes="xlink">

  <xsl:template match="@*|node()">
    <xsl:copy>
      <xsl:apply-templates select="@*|node()"/>
    </xsl:copy>
  </xsl:template>

  <!-- behavior/@linkShow as an xlink:show value; no behavior: replace. -->
  <xsl:template name="show">
    <xsl:choose>
      <xsl:when test="behavior">
        <xsl:variable name="s" select="behavior/@linkShow"/>
        <xsl:choose>
          <xsl:when test="$s = 'newPane'">new</xsl:when>
          <xsl:when test="$s = 'embedInContext'">embed</xsl:when>
          <xsl:when test="$s = 'replaceAndReturnToSource' or $s = 'replaceAndNoReturn'">replace</xsl:when>
          <xsl:otherwise>none</xsl:otherwise>
        </xsl:choose>
      </xsl:when>
      <xsl:otherwise>replace</xsl:otherwise>
    </xsl:choose>
  </xsl:template>

  <xsl:template name="dm-code">
    <xsl:param name="c"/>
    <xsl:value-of select="concat($c/@modelIdentCode, '-', $c/@systemDiffCode, '-', $c/@systemCode, '-',
      $c/@subSystemCode, $c/@subSubSystemCode, '-', $c/@assyCode, '-', $c/@disassyCode, $c/@disassyCodeVariant, '-',
      $c/@infoCode, $c/@infoCodeVariant, '-', $c/@itemLocationCode)"/>
    <xsl:if test="$c/@learnCode and $c/@learnEventCode">
      <xsl:value-of select="concat('-', $c/@learnCode, $c/@learnEventCode)"/>
    </xsl:if>
  </xsl:template>

  <xsl:template match="dmRef">
    <xsl:copy>
      <xsl:attribute name="xlink:actuate">onRequest</xsl:attribute>
      <xsl:attribute name="xlink:href">
        <xsl:for-each select="dmRefIdent">
          <xsl:text>URN:S1000D:</xsl:text>
          <xsl:choose>
            <xsl:when test="identExtension">
              <xsl:value-of select="concat('DME-', identExtension/@extensionProducer, '-', identExtension/@extensionCode, '-')"/>
            </xsl:when>
            <xsl:otherwise>DMC-</xsl:otherwise>
          </xsl:choose>
          <xsl:for-each select="dmCode">
            <xsl:call-template name="dm-code">
              <xsl:with-param name="c" select="."/>
            </xsl:call-template>
          </xsl:for-each>
          <xsl:if test="../@referredFragment">
            <xsl:value-of select="concat('#', ../@referredFragment)"/>
          </xsl:if>
        </xsl:for-each>
      </xsl:attribute>
      <xsl:attribute name="xlink:show">
        <xsl:call-template name="show"/>
      </xsl:attribute>
      <xsl:for-each select="dmRefAddressItems/dmTitle">
        <xsl:attribute name="xlink:title">
          <xsl:value-of select="techName"/>
          <xsl:if test="infoName">
            <xsl:value-of select="concat(' - ', infoName)"/>
          </xsl:if>
          <xsl:if test="infoNameVariant">
            <xsl:value-of select="concat(', ', infoNameVariant)"/>
          </xsl:if>
        </xsl:attribute>
      </xsl:for-each>
      <xsl:attribute name="xlink:type">simple</xsl:attribute>
      <xsl:apply-templates select="@*|node()"/>
    </xsl:copy>
  </xsl:template>

  <xsl:template match="refdm">
    <xsl:copy>
      <xsl:attribute name="xlink:actuate">onRequest</xsl:attribute>
      <xsl:attribute name="xlink:href">
        <xsl:choose>
          <xsl:when test="dmcextension">
            <xsl:value-of select="concat('DME-', dmcextension, '-')"/>
          </xsl:when>
          <xsl:otherwise>DMC-</xsl:otherwise>
        </xsl:choose>
        <xsl:for-each select="avee">
          <xsl:value-of select="concat(modelic, '-', sdc, '-', chapnum, '-', section, subsect, '-', subject, '-',
            discode, discodev, '-', incode, incodev, '-', itemloc)"/>
        </xsl:for-each>
      </xsl:attribute>
      <xsl:attribute name="xlink:show">replace</xsl:attribute>
      <xsl:for-each select="dmtitle">
        <xsl:attribute name="xlink:title">
          <xsl:value-of select="techname"/>
          <xsl:if test="infoname">
            <xsl:value-of select="concat(' - ', infoname)"/>
          </xsl:if>
        </xsl:attribute>
      </xsl:for-each>
      <xsl:attribute name="xlink:type">simple</xsl:attribute>
      <xsl:apply-templates select="@*|node()"/>
    </xsl:copy>
  </xsl:template>

  <xsl:template match="pmRef">
    <xsl:copy>
      <xsl:attribute name="xlink:actuate">onRequest</xsl:attribute>
      <xsl:attribute name="xlink:href">
        <xsl:for-each select="pmRefIdent">
          <xsl:text>URN:S1000D:</xsl:text>
          <xsl:choose>
            <xsl:when test="identExtension">
              <xsl:value-of select="concat('PME-', identExtension/@extensionProducer, '-', identExtension/@extensionCode, '-')"/>
            </xsl:when>
            <xsl:otherwise>PMC-</xsl:otherwise>
          </xsl:choose>
          <xsl:for-each select="pmCode">
            <xsl:value-of select="concat(@modelIdentCode, '-', @pmIssuer, '-', @pmNumber, '-', @pmVolume)"/>
          </xsl:for-each>
        </xsl:for-each>
      </xsl:attribute>
      <xsl:attribute name="xlink:show">
        <xsl:call-template name="show"/>
      </xsl:attribute>
      <xsl:for-each select="pmRefAddressItems/pmTitle">
        <xsl:attribute name="xlink:title">
          <xsl:value-of select="."/>
        </xsl:attribute>
      </xsl:for-each>
      <xsl:attribute name="xlink:type">simple</xsl:attribute>
      <xsl:apply-templates select="@*|node()"/>
    </xsl:copy>
  </xsl:template>

  <!-- 3.0 refpm: only the XLink attributes survive (neutralize.md 7). -->
  <xsl:template match="refpm">
    <xsl:copy>
      <xsl:attribute name="xlink:actuate">onRequest</xsl:attribute>
      <xsl:attribute name="xlink:href">
        <xsl:text>URN:S1000D:PMC-</xsl:text>
        <xsl:for-each select="pmc">
          <xsl:value-of select="concat(modelic, '-', pmissuer, '-', pmnumber, '-', pmvolume)"/>
        </xsl:for-each>
      </xsl:attribute>
      <xsl:attribute name="xlink:show">replace</xsl:attribute>
      <xsl:for-each select="pmtitle">
        <xsl:attribute name="xlink:title">
          <xsl:value-of select="."/>
        </xsl:attribute>
      </xsl:for-each>
      <xsl:attribute name="xlink:type">simple</xsl:attribute>
    </xsl:copy>
  </xsl:template>

  <xsl:template match="graphic">
    <xsl:copy>
      <xsl:attribute name="xlink:actuate">onRequest</xsl:attribute>
      <xsl:attribute name="xlink:href">
        <xsl:text>URN:S1000D:</xsl:text>
        <xsl:choose>
          <xsl:when test="@infoEntityIdent">
            <xsl:value-of select="@infoEntityIdent"/>
          </xsl:when>
          <xsl:otherwise>
            <xsl:value-of select="@boardno"/>
          </xsl:otherwise>
        </xsl:choose>
      </xsl:attribute>
      <xsl:for-each select="parent::figure/title">
        <xsl:attribute name="xlink:title">
          <xsl:value-of select="."/>
        </xsl:attribute>
      </xsl:for-each>
      <xsl:attribute name="xlink:type">simple</xsl:attribute>
      <xsl:attribute name="xlink:show">new</xsl:attribute>
      <xsl:apply-templates select="@*|node()"/>
    </xsl:copy>
  </xsl:template>

  <xsl:template match="symbol">
    <xsl:copy>
      <xsl:attribute name="xlink:actuate">onLoad</xsl:attribute>
      <xsl:attribute name="xlink:href">
        <xsl:text>URN:S1000D:</xsl:text>
        <xsl:choose>
          <xsl:when test="@infoEntityIdent">
            <xsl:value-of select="@infoEntityIdent"/>
          </xsl:when>
          <xsl:otherwise>
            <xsl:value-of select="@boardno"/>
          </xsl:otherwise>
        </xsl:choose>
      </xsl:attribute>
      <xsl:attribute name="xlink:type">simple</xsl:attribute>
      <xsl:attribute name="xlink:show">embed</xsl:attribute>
      <xsl:apply-templates select="@*|node()"/>
    </xsl:copy>
  </xsl:template>

  <xsl:template match="internalRef">
    <xsl:copy>
      <xsl:attribute name="xlink:type">simple</xsl:attribute>
      <xsl:attribute name="xlink:href">
        <xsl:value-of select="concat('#', @internalRefId)"/>
      </xsl:attribute>
      <!-- targetTitle if there is one (even empty), else the text; no title when that is empty. -->
      <xsl:variable name="title">
        <xsl:choose>
          <xsl:when test="@targetTitle">
            <xsl:value-of select="@targetTitle"/>
          </xsl:when>
          <xsl:otherwise>
            <xsl:value-of select="."/>
          </xsl:otherwise>
        </xsl:choose>
      </xsl:variable>
      <xsl:if test="string($title) != ''">
        <xsl:attribute name="xlink:title">
          <xsl:value-of select="$title"/>
        </xsl:attribute>
      </xsl:if>
      <xsl:attribute name="xlink:show">replace</xsl:attribute>
      <xsl:apply-templates select="@*|node()"/>
    </xsl:copy>
  </xsl:template>

  <xsl:template match="catalogSeqNumberRef">
    <xsl:variable name="d" select="ancestor::dmodule[1]/identAndStatusSection/dmAddress/dmIdent/dmCode"/>
    <xsl:variable name="csn">
      <xsl:choose>
        <xsl:when test="@responsiblePartnerCompanyCode">
          <xsl:variable name="p" select="string(@initialProvisioningProjectNumber)"/>
          <xsl:variable name="n" select="string-length($p)"/>
          <xsl:value-of select="concat('Z', @responsiblePartnerCompanyCode, '-', substring($p, $n - 3, 2), '-', substring($p, $n - 1, 2))"/>
        </xsl:when>
        <xsl:otherwise>
          <xsl:call-template name="or">
            <xsl:with-param name="a" select="@systemCode"/>
            <xsl:with-param name="b" select="$d/@systemCode"/>
          </xsl:call-template>
          <xsl:text>-</xsl:text>
          <xsl:call-template name="or">
            <xsl:with-param name="a" select="@subSystemCode"/>
            <xsl:with-param name="b" select="$d/@subSystemCode"/>
          </xsl:call-template>
          <!-- A missing subSubSystemCode falls back to the module's subSystemCode (kept as observed). -->
          <xsl:call-template name="or">
            <xsl:with-param name="a" select="@subSubSystemCode"/>
            <xsl:with-param name="b" select="$d/@subSystemCode"/>
          </xsl:call-template>
          <xsl:text>-</xsl:text>
          <xsl:call-template name="or">
            <xsl:with-param name="a" select="@assyCode"/>
            <xsl:with-param name="b" select="$d/@assyCode"/>
          </xsl:call-template>
        </xsl:otherwise>
      </xsl:choose>
      <xsl:text>-</xsl:text>
      <xsl:value-of select="@figureNumber"/>
      <xsl:call-template name="or">
        <xsl:with-param name="a" select="@figureNumberVariant"/>
        <xsl:with-param name="b" select="'0'"/>
      </xsl:call-template>
    </xsl:variable>
    <xsl:copy>
      <xsl:attribute name="xlink:actuate">onRequest</xsl:attribute>
      <xsl:attribute name="xlink:href">
        <xsl:text>URN:S1000D:DMC-</xsl:text>
        <xsl:call-template name="or">
          <xsl:with-param name="a" select="@modelIdentCode"/>
          <xsl:with-param name="b" select="$d/@modelIdentCode"/>
        </xsl:call-template>
        <xsl:text>-</xsl:text>
        <xsl:call-template name="or">
          <xsl:with-param name="a" select="@systemDiffCode"/>
          <xsl:with-param name="b" select="$d/@systemDiffCode"/>
        </xsl:call-template>
        <xsl:value-of select="concat('-', $csn, '-941A-')"/>
        <xsl:call-template name="or">
          <xsl:with-param name="a" select="@itemLocationCode"/>
          <xsl:with-param name="b" select="'D'"/>
        </xsl:call-template>
        <xsl:value-of select="concat('#csn-', $csn, '-', @item)"/>
        <xsl:call-template name="or">
          <xsl:with-param name="a" select="@itemVariant"/>
          <xsl:with-param name="b" select="'A'"/>
        </xsl:call-template>
      </xsl:attribute>
      <xsl:attribute name="xlink:show">replace</xsl:attribute>
      <xsl:attribute name="xlink:type">simple</xsl:attribute>
      <xsl:apply-templates select="@*|node()"/>
    </xsl:copy>
  </xsl:template>

  <!-- $a if that attribute exists, else $b. -->
  <xsl:template name="or">
    <xsl:param name="a"/>
    <xsl:param name="b"/>
    <xsl:choose>
      <xsl:when test="$a">
        <xsl:value-of select="$a"/>
      </xsl:when>
      <xsl:otherwise>
        <xsl:value-of select="$b"/>
      </xsl:otherwise>
    </xsl:choose>
  </xsl:template>

</xsl:stylesheet>
