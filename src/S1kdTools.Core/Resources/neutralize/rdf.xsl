<?xml version="1.0" encoding="utf-8"?>
<!-- SPDX-License-Identifier: MIT -->
<!-- Neutral metadata, step 2: an RDF / Dublin Core description of each module (neutralize.md 4.2). -->
<xsl:stylesheet version="1.0"
  xmlns:xsl="http://www.w3.org/1999/XSL/Transform"
  xmlns:rdf="http://www.w3.org/1999/02/22-rdf-syntax-ns#"
  xmlns:dc="http://www.purl.org/dc/elements/1.1/"
  xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">

  <xsl:variable name="schema" select="string(/*/@xsi:noNamespaceSchemaLocation)"/>
  <xsl:variable name="caps" select="contains($schema, 'S1000D_2-0') or contains($schema, 'S1000D_2-1') or contains($schema, 'S1000D_2-2')"/>

  <xsl:template match="@*|node()">
    <xsl:copy>
      <xsl:apply-templates select="@*|node()"/>
    </xsl:copy>
  </xsl:template>

  <!-- A dc: element, lower-case or capitalised by issue. -->
  <xsl:template name="dc">
    <xsl:param name="name"/>
    <xsl:param name="value"/>
    <xsl:variable name="n">
      <xsl:choose>
        <xsl:when test="$caps">
          <xsl:value-of select="concat(translate(substring($name, 1, 1), 'abcdefghijklmnopqrstuvwxyz', 'ABCDEFGHIJKLMNOPQRSTUVWXYZ'), substring($name, 2))"/>
        </xsl:when>
        <xsl:otherwise>
          <xsl:value-of select="$name"/>
        </xsl:otherwise>
      </xsl:choose>
    </xsl:variable>
    <xsl:element name="dc:{$n}" namespace="http://www.purl.org/dc/elements/1.1/">
      <xsl:copy-of select="$value"/>
    </xsl:element>
  </xsl:template>

  <!-- An enterprise's name: enterpriseName, else enterpriseCode; 3.0: the name attribute, else the text. -->
  <xsl:template name="enterprise">
    <xsl:param name="e"/>
    <xsl:for-each select="$e">
      <xsl:choose>
        <xsl:when test="self::originator or self::responsiblePartnerCompany">
          <xsl:choose>
            <xsl:when test="enterpriseName">
              <xsl:value-of select="enterpriseName"/>
            </xsl:when>
            <xsl:otherwise>
              <xsl:value-of select="@enterpriseCode"/>
            </xsl:otherwise>
          </xsl:choose>
        </xsl:when>
        <xsl:when test="@origname">
          <xsl:value-of select="@origname"/>
        </xsl:when>
        <xsl:when test="@rpcname">
          <xsl:value-of select="@rpcname"/>
        </xsl:when>
        <xsl:otherwise>
          <xsl:value-of select="."/>
        </xsl:otherwise>
      </xsl:choose>
    </xsl:for-each>
  </xsl:template>

  <!-- The _ separator is written even when there is no issue element. -->
  <xsl:template name="issue">
    <xsl:param name="i"/>
    <xsl:text>_</xsl:text>
    <xsl:for-each select="$i">
      <xsl:choose>
        <xsl:when test="self::issueInfo">
          <xsl:value-of select="@issueNumber"/>
          <xsl:text>-</xsl:text>
          <xsl:choose>
            <xsl:when test="@inWork">
              <xsl:value-of select="@inWork"/>
            </xsl:when>
            <xsl:otherwise>00</xsl:otherwise>
          </xsl:choose>
        </xsl:when>
        <xsl:otherwise>
          <xsl:value-of select="@issno"/>
          <xsl:text>-</xsl:text>
          <xsl:choose>
            <xsl:when test="@inwork">
              <xsl:value-of select="@inwork"/>
            </xsl:when>
            <xsl:otherwise>00</xsl:otherwise>
          </xsl:choose>
        </xsl:otherwise>
      </xsl:choose>
    </xsl:for-each>
  </xsl:template>

  <xsl:template name="extension">
    <xsl:param name="x"/>
    <xsl:for-each select="$x">
      <xsl:choose>
        <xsl:when test="self::identExtension">
          <xsl:value-of select="concat(@extensionProducer, '-', @extensionCode, '_')"/>
        </xsl:when>
        <xsl:otherwise>
          <xsl:value-of select="concat(dmeproducer, '-', dmecode, '_')"/>
        </xsl:otherwise>
      </xsl:choose>
    </xsl:for-each>
  </xsl:template>

  <xsl:template name="common">
    <xsl:param name="title"/>
    <xsl:param name="creator"/>
    <xsl:param name="publisher"/>
    <xsl:param name="identifier"/>
    <xsl:variable name="orig">
      <xsl:call-template name="enterprise">
        <xsl:with-param name="e" select="(//originator|//orig)[1]"/>
      </xsl:call-template>
    </xsl:variable>
    <xsl:call-template name="dc">
      <xsl:with-param name="name" select="'title'"/>
      <xsl:with-param name="value" select="$title"/>
    </xsl:call-template>
    <xsl:call-template name="dc">
      <xsl:with-param name="name" select="'creator'"/>
      <xsl:with-param name="value" select="$creator"/>
    </xsl:call-template>
    <xsl:call-template name="dc">
      <xsl:with-param name="name" select="'subject'"/>
      <xsl:with-param name="value" select="$title"/>
    </xsl:call-template>
    <xsl:call-template name="dc">
      <xsl:with-param name="name" select="'publisher'"/>
      <xsl:with-param name="value" select="$publisher"/>
    </xsl:call-template>
    <xsl:call-template name="dc">
      <xsl:with-param name="name" select="'contributor'"/>
      <xsl:with-param name="value" select="$orig"/>
    </xsl:call-template>
    <xsl:call-template name="dc">
      <xsl:with-param name="name" select="'date'"/>
      <xsl:with-param name="value">
        <xsl:for-each select="(//issueDate|//issdate)[1]">
          <xsl:value-of select="concat(@year, '-', @month, '-', @day)"/>
        </xsl:for-each>
      </xsl:with-param>
    </xsl:call-template>
    <xsl:call-template name="dc">
      <xsl:with-param name="name" select="'type'"/>
      <xsl:with-param name="value" select="'text'"/>
    </xsl:call-template>
    <xsl:call-template name="dc">
      <xsl:with-param name="name" select="'format'"/>
      <xsl:with-param name="value" select="'text/xml'"/>
    </xsl:call-template>
    <xsl:call-template name="dc">
      <xsl:with-param name="name" select="'identifier'"/>
      <xsl:with-param name="value" select="$identifier"/>
    </xsl:call-template>
    <xsl:call-template name="dc">
      <xsl:with-param name="name" select="'language'"/>
      <xsl:with-param name="value">
        <xsl:for-each select="(//language)[1]">
          <xsl:choose>
            <xsl:when test="@languageIsoCode">
              <xsl:value-of select="concat(@languageIsoCode, '-', @countryIsoCode)"/>
            </xsl:when>
            <xsl:otherwise>
              <xsl:value-of select="concat(@language, '-', @country)"/>
            </xsl:otherwise>
          </xsl:choose>
        </xsl:for-each>
      </xsl:with-param>
    </xsl:call-template>
    <xsl:for-each select="//derivativeSource">
      <xsl:call-template name="dc">
        <xsl:with-param name="name" select="'source'"/>
        <xsl:with-param name="value">
          <xsl:apply-templates select="node()"/>
        </xsl:with-param>
      </xsl:call-template>
    </xsl:for-each>
    <!-- rights always holds a text node, even an empty one. -->
    <xsl:element name="dc:{substring('rightsRights', 1 + 6 * $caps, 6)}" namespace="http://www.purl.org/dc/elements/1.1/">
      <xsl:value-of select="string((//@securityClassification|//@class)[1])"/>
    </xsl:element>
  </xsl:template>

  <xsl:template match="dmodule">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <rdf:Description>
        <xsl:call-template name="common">
          <xsl:with-param name="title">
            <xsl:for-each select="(//dmTitle|//dmtitle)[1]">
              <xsl:choose>
                <xsl:when test="self::dmTitle">
                  <xsl:value-of select="techName"/>
                  <xsl:if test="infoName">
                    <xsl:value-of select="concat(' - ', infoName)"/>
                  </xsl:if>
                  <xsl:if test="infoNameVariant">
                    <xsl:value-of select="concat(', ', infoNameVariant)"/>
                  </xsl:if>
                </xsl:when>
                <xsl:otherwise>
                  <xsl:value-of select="techname"/>
                  <xsl:if test="infoname">
                    <xsl:value-of select="concat(' - ', infoname)"/>
                  </xsl:if>
                </xsl:otherwise>
              </xsl:choose>
            </xsl:for-each>
          </xsl:with-param>
          <xsl:with-param name="creator">
            <xsl:call-template name="enterprise">
              <xsl:with-param name="e" select="(//originator|//orig)[1]"/>
            </xsl:call-template>
          </xsl:with-param>
          <xsl:with-param name="publisher">
            <xsl:call-template name="enterprise">
              <xsl:with-param name="e" select="(//responsiblePartnerCompany|//rpc)[1]"/>
            </xsl:call-template>
          </xsl:with-param>
          <xsl:with-param name="identifier">
            <xsl:for-each select="(//dmIdent|//dmaddres)[1]">
              <xsl:call-template name="extension">
                <xsl:with-param name="x" select="identExtension|dmcextension"/>
              </xsl:call-template>
              <xsl:for-each select="dmCode">
                <xsl:value-of select="concat(@modelIdentCode, '-', @systemDiffCode, '-', @systemCode, '-',
                  @subSystemCode, @subSubSystemCode, '-', @assyCode, '-', @disassyCode, @disassyCodeVariant, '-',
                  @infoCode, @infoCodeVariant, '-', @itemLocationCode)"/>
                <xsl:if test="@learnCode and @learnEventCode">
                  <xsl:value-of select="concat('-', @learnCode, @learnEventCode)"/>
                </xsl:if>
              </xsl:for-each>
              <xsl:for-each select="dmc/avee">
                <xsl:value-of select="concat(modelic, '-', sdc, '-', chapnum, '-', section, subsect, '-', subject, '-',
                  discode, discodev, '-', incode, incodev, '-', itemloc)"/>
              </xsl:for-each>
              <xsl:call-template name="issue">
                <xsl:with-param name="i" select="(issueInfo|issno)[1]"/>
              </xsl:call-template>
            </xsl:for-each>
          </xsl:with-param>
        </xsl:call-template>
      </rdf:Description>
      <xsl:apply-templates select="node()[not(self::rdf:Description)]"/>
    </xsl:copy>
  </xsl:template>

  <xsl:template match="pm">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <rdf:Description>
        <xsl:call-template name="common">
          <xsl:with-param name="title">
            <!-- No title: no text node, so the element is written empty (<dc:title />). -->
            <xsl:for-each select="(//pmTitle|//pmtitle)[1]">
              <xsl:value-of select="."/>
            </xsl:for-each>
          </xsl:with-param>
          <xsl:with-param name="creator">
            <xsl:call-template name="enterprise">
              <xsl:with-param name="e" select="(//responsiblePartnerCompany|//rpc)[1]"/>
            </xsl:call-template>
          </xsl:with-param>
          <xsl:with-param name="publisher">
            <xsl:value-of select="(//@pmIssuer|//pmissuer)[1]"/>
          </xsl:with-param>
          <xsl:with-param name="identifier">
            <xsl:for-each select="(//pmIdent|//pmaddres)[1]">
              <xsl:call-template name="extension">
                <xsl:with-param name="x" select="identExtension|pmcextension"/>
              </xsl:call-template>
              <xsl:for-each select="pmCode">
                <xsl:value-of select="concat(@modelIdentCode, '-', @pmIssuer, '-', @pmNumber, '-', @pmVolume)"/>
              </xsl:for-each>
              <xsl:for-each select="pmc">
                <xsl:value-of select="concat(modelic, '-', pmissuer, '-', pmnumber, '-', pmvolume)"/>
              </xsl:for-each>
              <xsl:call-template name="issue">
                <xsl:with-param name="i" select="(issueInfo|issno)[1]"/>
              </xsl:call-template>
            </xsl:for-each>
          </xsl:with-param>
        </xsl:call-template>
      </rdf:Description>
      <xsl:apply-templates select="node()[not(self::rdf:Description)]"/>
    </xsl:copy>
  </xsl:template>

</xsl:stylesheet>
