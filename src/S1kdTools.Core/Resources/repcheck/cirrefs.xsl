<?xml version="1.0" encoding="utf-8"?>
<!--
  s1kd repcheck: marks the CIR references of a CSDB object.

  An identity transform. Each element that refers to an item of a common information
  repository (CIR) gets three attributes in the namespace urn:s1kd-tools:s1kd-repcheck:

    r:type  the kind of reference (acp, app, caut, cbr, cin, ent, fin, part, supply, tool,
            warn, zone, sreq, fpa, haz, term, identno)
    r:name  how the item is named in messages
    r:test  an XPath 1.0 expression that selects the item in a CIR document

  Usable with "s1kd repcheck -X".
-->
<xsl:stylesheet version="1.0"
  xmlns:xsl="http://www.w3.org/1999/XSL/Transform"
  xmlns:r="urn:s1kd-tools:s1kd-repcheck">

  <xsl:template match="@*|node()">
    <xsl:copy>
      <xsl:apply-templates select="@*|node()"/>
    </xsl:copy>
  </xsl:template>

  <!-- Copies the context element, adding the three marks. -->
  <xsl:template name="mark">
    <xsl:param name="type"/>
    <xsl:param name="name"/>
    <xsl:param name="test"/>
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:attribute name="r:type"><xsl:value-of select="$type"/></xsl:attribute>
      <xsl:attribute name="r:name"><xsl:value-of select="$name"/></xsl:attribute>
      <xsl:attribute name="r:test"><xsl:value-of select="$test"/></xsl:attribute>
      <xsl:apply-templates select="node()"/>
    </xsl:copy>
  </xsl:template>

  <!-- The first non-empty of two attribute values. -->
  <xsl:template name="either">
    <xsl:param name="a"/>
    <xsl:param name="b"/>
    <xsl:choose>
      <xsl:when test="string($a) != ''"><xsl:value-of select="$a"/></xsl:when>
      <xsl:otherwise><xsl:value-of select="$b"/></xsl:otherwise>
    </xsl:choose>
  </xsl:template>

  <!-- Access points -->
  <xsl:template match="*[local-name()='accessPointRef' and @accessPointNumber] | *[local-name()='accpnl' and @accpnlnbr]">
    <xsl:variable name="n"><xsl:call-template name="either"><xsl:with-param name="a" select="@accessPointNumber"/><xsl:with-param name="b" select="@accpnlnbr"/></xsl:call-template></xsl:variable>
    <xsl:call-template name="mark">
      <xsl:with-param name="type">acp</xsl:with-param>
      <xsl:with-param name="name" select="concat('Access Point ', $n)"/>
      <xsl:with-param name="test" select="concat(&quot;//accessPointIdent[@accessPointNumber='&quot;, $n, &quot;']|//accpnlid[@accpnlnbr='&quot;, $n, &quot;']&quot;)"/>
    </xsl:call-template>
  </xsl:template>

  <!-- Applicability -->
  <xsl:template match="*[local-name()='applicRef']">
    <xsl:call-template name="mark">
      <xsl:with-param name="type">app</xsl:with-param>
      <xsl:with-param name="name" select="concat('Applic ', @applicIdentValue)"/>
      <xsl:with-param name="test" select="concat(&quot;//applicSpecIdent[@applicIdentValue='&quot;, @applicIdentValue, &quot;']&quot;)"/>
    </xsl:call-template>
  </xsl:template>

  <!-- Cautions -->
  <xsl:template match="*[local-name()='cautionRef']">
    <xsl:call-template name="mark">
      <xsl:with-param name="type">caut</xsl:with-param>
      <xsl:with-param name="name" select="concat('Caution ', @cautionIdentNumber)"/>
      <xsl:with-param name="test" select="concat(&quot;//cautionIdent[@cautionIdentNumber='&quot;, @cautionIdentNumber, &quot;']&quot;)"/>
    </xsl:call-template>
  </xsl:template>

  <!-- Circuit breakers -->
  <xsl:template match="*[local-name()='circuitBreakerRef' or local-name()='cb']">
    <xsl:variable name="n"><xsl:call-template name="either"><xsl:with-param name="a" select="@circuitBreakerNumber"/><xsl:with-param name="b" select="@cbnbr"/></xsl:call-template></xsl:variable>
    <xsl:call-template name="mark">
      <xsl:with-param name="type">cbr</xsl:with-param>
      <xsl:with-param name="name" select="concat('Circuit breaker ', $n)"/>
      <xsl:with-param name="test" select="concat(&quot;//circuitBreakerIdent[@circuitBreakerNumber='&quot;, $n, &quot;']|//cbid[@cbnbr='&quot;, $n, &quot;']&quot;)"/>
    </xsl:call-template>
  </xsl:template>

  <!-- Controls and indicators -->
  <xsl:template match="*[local-name()='controlIndicatorRef']">
    <xsl:call-template name="mark">
      <xsl:with-param name="type">cin</xsl:with-param>
      <xsl:with-param name="name" select="concat('Control/Indicator ', @controlIndicatorNumber)"/>
      <xsl:with-param name="test" select="concat(&quot;//controlIndicatorSpec[@controlIndicatorNumber='&quot;, @controlIndicatorNumber, &quot;']&quot;)"/>
    </xsl:call-template>
  </xsl:template>

  <!-- Enterprises, by code attribute -->
  <xsl:template match="*[(local-name()='responsiblePartnerCompany' or local-name()='originator') and @enterpriseCode]">
    <xsl:call-template name="enterprise">
      <xsl:with-param name="c" select="string(@enterpriseCode)"/>
    </xsl:call-template>
  </xsl:template>

  <!-- Enterprises, by text (Issue 3.0 and earlier) -->
  <xsl:template match="*[(local-name()='rpc' or local-name()='orig') and string(.) != '']">
    <xsl:call-template name="enterprise">
      <xsl:with-param name="c" select="string(.)"/>
    </xsl:call-template>
  </xsl:template>

  <xsl:template name="enterprise">
    <xsl:param name="c"/>
    <xsl:call-template name="mark">
      <xsl:with-param name="type">ent</xsl:with-param>
      <xsl:with-param name="name" select="concat('Enterprise ', $c)"/>
      <xsl:with-param name="test" select="concat(&quot;//enterpriseIdent[@manufacturerCodeValue='&quot;, $c, &quot;']|//organizationid[@mfc='&quot;, $c, &quot;']&quot;)"/>
    </xsl:call-template>
  </xsl:template>

  <!-- Functional items -->
  <xsl:template match="*[local-name()='functionalItemRef' or local-name()='ein']">
    <xsl:variable name="n"><xsl:call-template name="either"><xsl:with-param name="a" select="@functionalItemNumber"/><xsl:with-param name="b" select="@einnbr"/></xsl:call-template></xsl:variable>
    <xsl:call-template name="mark">
      <xsl:with-param name="type">fin</xsl:with-param>
      <xsl:with-param name="name" select="concat('Functional item ', $n)"/>
      <xsl:with-param name="test" select="concat(&quot;//functionalItemIdent[@functionalItemNumber='&quot;, $n, &quot;']|//einid[@einnbr='&quot;, $n, &quot;']&quot;)"/>
    </xsl:call-template>
  </xsl:template>

  <!-- Parts -->
  <xsl:template match="*[local-name()='partRef']">
    <xsl:call-template name="part">
      <xsl:with-param name="m" select="string(@manufacturerCodeValue)"/>
      <xsl:with-param name="p" select="string(@partNumberValue)"/>
    </xsl:call-template>
  </xsl:template>

  <xsl:template name="part">
    <xsl:param name="m"/>
    <xsl:param name="p"/>
    <xsl:call-template name="mark">
      <xsl:with-param name="type">part</xsl:with-param>
      <xsl:with-param name="name" select="concat('Part ', $m, '/', $p)"/>
      <xsl:with-param name="test" select="concat(&quot;//partIdent[@manufacturerCodeValue='&quot;, $m, &quot;' and @partNumberValue='&quot;, $p, &quot;']|//partid[@mfc='&quot;, $m, &quot;' and @pnr='&quot;, $p, &quot;']&quot;)"/>
    </xsl:call-template>
  </xsl:template>

  <!-- Supplies -->
  <xsl:template match="*[local-name()='supplyRef' or local-name()='con']">
    <xsl:variable name="n"><xsl:call-template name="either"><xsl:with-param name="a" select="@supplyNumber"/><xsl:with-param name="b" select="@connbr"/></xsl:call-template></xsl:variable>
    <xsl:variable name="t" select="string(@supplyNumberType)"/>
    <xsl:call-template name="mark">
      <xsl:with-param name="type">supply</xsl:with-param>
      <xsl:with-param name="name">
        <xsl:value-of select="concat('Supply ', $n)"/>
        <xsl:if test="$t != ''"><xsl:value-of select="concat(' (', $t, ')')"/></xsl:if>
      </xsl:with-param>
      <xsl:with-param name="test">
        <xsl:value-of select="concat(&quot;//supplyIdent[@supplyNumber='&quot;, $n, &quot;'&quot;)"/>
        <xsl:if test="$t != ''"><xsl:value-of select="concat(&quot; and @supplyNumberType='&quot;, $t, &quot;'&quot;)"/></xsl:if>
        <xsl:value-of select="concat(&quot;]|//conitemid[@itemnbr='&quot;, $n, &quot;']&quot;)"/>
      </xsl:with-param>
    </xsl:call-template>
  </xsl:template>

  <!-- Tools -->
  <xsl:template match="*[local-name()='toolRef'] | *[local-name()='tool' and @toolnbr]">
    <xsl:variable name="m"><xsl:call-template name="either"><xsl:with-param name="a" select="@manufacturerCodeValue"/><xsl:with-param name="b" select="@mfc"/></xsl:call-template></xsl:variable>
    <xsl:variable name="n"><xsl:call-template name="either"><xsl:with-param name="a" select="@toolNumber"/><xsl:with-param name="b" select="@toolnbr"/></xsl:call-template></xsl:variable>
    <xsl:call-template name="mark">
      <xsl:with-param name="type">tool</xsl:with-param>
      <xsl:with-param name="name">
        <xsl:text>Tool </xsl:text>
        <xsl:if test="$m != ''"><xsl:value-of select="concat($m, '/')"/></xsl:if>
        <xsl:value-of select="$n"/>
      </xsl:with-param>
      <xsl:with-param name="test">
        <xsl:value-of select="concat(&quot;//toolIdent[@toolNumber='&quot;, $n, &quot;'&quot;)"/>
        <xsl:if test="$m != ''"><xsl:value-of select="concat(&quot; and @manufacturerCodeValue='&quot;, $m, &quot;'&quot;)"/></xsl:if>
        <xsl:value-of select="concat(&quot;]|//toolid[@toolnbr='&quot;, $n, &quot;'&quot;)"/>
        <xsl:if test="$m != ''"><xsl:value-of select="concat(&quot; and @mfc='&quot;, $m, &quot;'&quot;)"/></xsl:if>
        <xsl:text>]</xsl:text>
      </xsl:with-param>
    </xsl:call-template>
  </xsl:template>

  <!-- Warnings -->
  <xsl:template match="*[local-name()='warningRef']">
    <xsl:call-template name="mark">
      <xsl:with-param name="type">warn</xsl:with-param>
      <xsl:with-param name="name" select="concat('Warning ', @warningIdentNumber)"/>
      <xsl:with-param name="test" select="concat(&quot;//warningIdent[@warningIdentNumber='&quot;, @warningIdentNumber, &quot;']&quot;)"/>
    </xsl:call-template>
  </xsl:template>

  <!-- Zones -->
  <xsl:template match="*[local-name()='zoneRef' and @zoneNumber] | *[local-name()='zone' and @zonenbr]">
    <xsl:variable name="n"><xsl:call-template name="either"><xsl:with-param name="a" select="@zoneNumber"/><xsl:with-param name="b" select="@zonenbr"/></xsl:call-template></xsl:variable>
    <xsl:call-template name="mark">
      <xsl:with-param name="type">zone</xsl:with-param>
      <xsl:with-param name="name" select="concat('Zone ', $n)"/>
      <xsl:with-param name="test" select="concat(&quot;//zoneIdent[@zoneNumber='&quot;, $n, &quot;']|//zoneid[@zonenbr='&quot;, $n, &quot;']&quot;)"/>
    </xsl:call-template>
  </xsl:template>

  <!--
    The CIR types of comrep.xsd that the reference program does not handle (REVIEW-rules F15):
    supply requirements and functional/physical areas (Issue 4.1+), hazards and terminology
    (Issue 6+). Info codes 00M, 0A1, 0A6, 0A7 (S1000D Chap 8.4.1).
  -->

  <!-- Supply requirements -->
  <xsl:template match="*[local-name()='supplyRqmtRef' and @supplyRqmtNumber]">
    <xsl:variable name="n" select="string(@supplyRqmtNumber)"/>
    <xsl:variable name="c" select="string(@materialCategory)"/>
    <xsl:call-template name="mark">
      <xsl:with-param name="type">sreq</xsl:with-param>
      <xsl:with-param name="name" select="concat('Supply requirement ', $n)"/>
      <xsl:with-param name="test">
        <xsl:value-of select="concat(&quot;//supplyRqmtIdent[@supplyRqmtNumber='&quot;, $n, &quot;'&quot;)"/>
        <xsl:if test="$c != ''"><xsl:value-of select="concat(&quot; and @materialCategory='&quot;, $c, &quot;'&quot;)"/></xsl:if>
        <xsl:text>]</xsl:text>
      </xsl:with-param>
    </xsl:call-template>
  </xsl:template>

  <!-- Functional/physical areas: all seven code attributes must agree (an absent one is empty) -->
  <xsl:template match="*[local-name()='functionalPhysicalAreaRef' and @systemCode]">
    <xsl:variable name="label">
      <xsl:if test="string(@systemDiffCode) != ''"><xsl:value-of select="concat(@systemDiffCode, '-')"/></xsl:if>
      <xsl:value-of select="@systemCode"/>
      <xsl:if test="concat(@subSystemCode, @subSubSystemCode) != ''"><xsl:value-of select="concat('-', @subSystemCode, @subSubSystemCode)"/></xsl:if>
      <xsl:if test="string(@assyCode) != ''"><xsl:value-of select="concat('-', @assyCode)"/></xsl:if>
      <xsl:if test="concat(@disassyCode, @disassyCodeVariant) != ''"><xsl:value-of select="concat('-', @disassyCode, @disassyCodeVariant)"/></xsl:if>
    </xsl:variable>
    <xsl:call-template name="mark">
      <xsl:with-param name="type">fpa</xsl:with-param>
      <xsl:with-param name="name" select="concat('Functional/physical area ', $label)"/>
      <xsl:with-param name="test" select="concat(&quot;//functionalPhysicalAreaIdent[string(@systemDiffCode)='&quot;, @systemDiffCode,
        &quot;' and string(@systemCode)='&quot;, @systemCode,
        &quot;' and string(@subSystemCode)='&quot;, @subSystemCode,
        &quot;' and string(@subSubSystemCode)='&quot;, @subSubSystemCode,
        &quot;' and string(@assyCode)='&quot;, @assyCode,
        &quot;' and string(@disassyCode)='&quot;, @disassyCode,
        &quot;' and string(@disassyCodeVariant)='&quot;, @disassyCodeVariant, &quot;']&quot;)"/>
    </xsl:call-template>
  </xsl:template>

  <!-- Hazards -->
  <xsl:template match="*[local-name()='hazardRef' and @hazardIdentNumber]">
    <xsl:call-template name="mark">
      <xsl:with-param name="type">haz</xsl:with-param>
      <xsl:with-param name="name" select="concat('Hazard ', @hazardIdentNumber)"/>
      <xsl:with-param name="test" select="concat(&quot;//hazardIdent[@hazardIdentNumber='&quot;, @hazardIdentNumber, &quot;']&quot;)"/>
    </xsl:call-template>
  </xsl:template>

  <!-- Terminology -->
  <xsl:template match="*[local-name()='terminologyRef' and @terminologyIdentNumber]">
    <xsl:call-template name="mark">
      <xsl:with-param name="type">term</xsl:with-param>
      <xsl:with-param name="name" select="concat('Terminology ', @terminologyIdentNumber)"/>
      <xsl:with-param name="test" select="concat(&quot;//terminologyIdent[@terminologyIdentNumber='&quot;, @terminologyIdentNumber, &quot;']&quot;)"/>
    </xsl:call-template>
  </xsl:template>

  <!--INDIRECT-->

</xsl:stylesheet>
