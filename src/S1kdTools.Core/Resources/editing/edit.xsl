<?xml version="1.0" encoding="utf-8"?>
<!--
  SPDX-License-Identifier: MIT

  The editing projection: a CSDB object as an addressed tree of editable blocks.

  This file is the entry point: the document header, the identification
  section, the per-schema structure rules, parts, references and applicability.
  The shared shapes and the prose rules are in edit-common.xsl.

  A house stylesheet xsl:imports this file and overrides templates by import
  precedence, or xsl:includes it and adds templates for new element names.
-->
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">

  <xsl:include href="edit-common.xsl"/>

  <xsl:output method="xml" indent="no" omit-xml-declaration="yes" encoding="utf-8"/>

  <!-- ===================================================================
       The document.
       =================================================================== -->

  <!-- The header is written here; the document element, in mode "document", supplies the sections. -->
  <xsl:template match="/">
    <editDocument root="{name(*)}">
      <xsl:attribute name="schema">
        <xsl:call-template name="schema-name"/>
      </xsl:attribute>
      <xsl:attribute name="objectType">
        <xsl:call-template name="object-type"/>
      </xsl:attribute>
      <xsl:attribute name="code">
        <xsl:call-template name="object-code"/>
      </xsl:attribute>
      <xsl:attribute name="title">
        <xsl:call-template name="object-title"/>
      </xsl:attribute>
      <xsl:apply-templates select="*" mode="document"/>
    </editDocument>
  </xsl:template>

  <xsl:template match="*" mode="document">
    <xsl:call-template name="ident-section"/>
    <section key="content" label="Content">
      <blocks>
        <xsl:apply-templates select="content/* | *[not(self::content or self::identAndStatusSection
                                     or self::imfIdentAndStatusSection or self::updateIdentAndStatusSection)]">
          <xsl:with-param name="level" select="0"/>
        </xsl:apply-templates>
      </blocks>
    </section>
  </xsl:template>

  <!-- ===================================================================
       Header helpers.
       =================================================================== -->

  <xsl:template name="edit-after-last-slash">
    <xsl:param name="text"/>
    <xsl:choose>
      <xsl:when test="contains($text, '/')">
        <xsl:call-template name="edit-after-last-slash">
          <xsl:with-param name="text" select="substring-after($text, '/')"/>
        </xsl:call-template>
      </xsl:when>
      <xsl:otherwise>
        <xsl:value-of select="$text"/>
      </xsl:otherwise>
    </xsl:choose>
  </xsl:template>

  <xsl:template name="schema-name">
    <xsl:variable name="location" select="string(/*/@*[local-name() = 'noNamespaceSchemaLocation'])"/>
    <xsl:choose>
      <xsl:when test="contains($location, '.xsd')">
        <xsl:variable name="leaf">
          <xsl:call-template name="edit-after-last-slash">
            <xsl:with-param name="text" select="$location"/>
          </xsl:call-template>
        </xsl:variable>
        <xsl:value-of select="substring-before($leaf, '.xsd')"/>
      </xsl:when>
      <xsl:otherwise>
        <xsl:value-of select="name(/*)"/>
      </xsl:otherwise>
    </xsl:choose>
  </xsl:template>

  <xsl:template name="object-type">
    <xsl:choose>
      <xsl:when test="//procedure">Procedure</xsl:when>
      <xsl:when test="//description">Descriptive</xsl:when>
      <xsl:when test="//illustratedPartsCatalog">Illustrated parts data</xsl:when>
      <xsl:when test="//faultIsolation">Fault isolation</xsl:when>
      <xsl:when test="//crew">Crew</xsl:when>
      <xsl:when test="//maintPlanning">Maintenance planning</xsl:when>
      <xsl:when test="//checkList">Checklist</xsl:when>
      <xsl:when test="//process">Process</xsl:when>
      <xsl:when test="//sb">Service bulletin</xsl:when>
      <xsl:when test="//frontMatter">Front matter</xsl:when>
      <xsl:when test="/pm">Publication module</xsl:when>
      <xsl:otherwise>
        <xsl:value-of select="name(/*)"/>
      </xsl:otherwise>
    </xsl:choose>
  </xsl:template>

  <!-- The code of the first dmCode at or below the context node. -->
  <xsl:template name="dm-code">
    <xsl:for-each select="(descendant-or-self::dmCode)[1]">
      <xsl:value-of select="concat('DMC-', @modelIdentCode, '-', @systemDiffCode, '-', @systemCode, '-',
                            @subSystemCode, @subSubSystemCode, '-', @assyCode, '-',
                            @disassyCode, @disassyCodeVariant, '-', @infoCode, @infoCodeVariant, '-',
                            @itemLocationCode)"/>
    </xsl:for-each>
  </xsl:template>

  <xsl:template name="object-code">
    <xsl:choose>
      <xsl:when test="//dmIdent/dmCode">
        <xsl:for-each select="//dmIdent/dmCode">
          <xsl:call-template name="dm-code"/>
        </xsl:for-each>
      </xsl:when>
      <xsl:when test="//pmIdent/pmCode">
        <xsl:for-each select="//pmIdent/pmCode">
          <xsl:value-of select="concat('PMC-', @modelIdentCode, '-', @pmIssuer, '-', @pmNumber, '-', @pmVolume)"/>
        </xsl:for-each>
      </xsl:when>
    </xsl:choose>
  </xsl:template>

  <xsl:template name="object-title">
    <xsl:choose>
      <xsl:when test="//dmTitle">
        <xsl:value-of select="normalize-space(//dmTitle/techName)"/>
        <xsl:if test="//dmTitle/infoName">
          <xsl:text> &#8212; </xsl:text>
          <xsl:value-of select="normalize-space(//dmTitle/infoName)"/>
        </xsl:if>
      </xsl:when>
      <xsl:when test="//pmTitle">
        <xsl:value-of select="normalize-space(//pmTitle)"/>
      </xsl:when>
    </xsl:choose>
  </xsl:template>

  <!-- ===================================================================
       The identification section.
       =================================================================== -->

  <xsl:template name="ident-section">
    <xsl:variable name="ident"
                  select="identAndStatusSection | imfIdentAndStatusSection | updateIdentAndStatusSection"/>
    <xsl:variable name="status" select="$ident/dmStatus | $ident/pmStatus"/>
    <section key="ident" label="Identification and status">
      <blocks>
        <xsl:apply-templates select="$ident//dmTitle/techName | $ident//pmTitle" mode="meta">
          <xsl:with-param name="label" select="'Technical name'"/>
        </xsl:apply-templates>
        <xsl:apply-templates select="$ident//dmTitle/infoName" mode="meta">
          <xsl:with-param name="label" select="'Information name'"/>
        </xsl:apply-templates>
        <xsl:apply-templates select="$ident//dmTitle/infoNameVariant" mode="meta">
          <xsl:with-param name="label" select="'Information name variant'"/>
        </xsl:apply-templates>
        <xsl:apply-templates select="$ident//issueInfo/@issueNumber" mode="meta-attr">
          <xsl:with-param name="label" select="'Issue number'"/>
        </xsl:apply-templates>
        <xsl:apply-templates select="$ident//issueInfo/@inWork" mode="meta-attr">
          <xsl:with-param name="label" select="'In work'"/>
        </xsl:apply-templates>
        <xsl:apply-templates select="$ident//issueDate/@year" mode="meta-attr">
          <xsl:with-param name="label" select="'Issue year'"/>
        </xsl:apply-templates>
        <xsl:apply-templates select="$ident//issueDate/@month" mode="meta-attr">
          <xsl:with-param name="label" select="'Issue month'"/>
        </xsl:apply-templates>
        <xsl:apply-templates select="$ident//issueDate/@day" mode="meta-attr">
          <xsl:with-param name="label" select="'Issue day'"/>
        </xsl:apply-templates>
        <xsl:apply-templates select="$status/@issueType" mode="meta-attr">
          <xsl:with-param name="label" select="'Issue type'"/>
          <xsl:with-param name="options" select="'new,changed,deleted,revised,rinstate-changed,rinstate-revised,rinstate-status,status'"/>
        </xsl:apply-templates>
        <xsl:apply-templates select="$ident//security/@securityClassification" mode="meta-attr">
          <xsl:with-param name="label" select="'Security classification'"/>
        </xsl:apply-templates>
        <xsl:apply-templates select="$ident//responsiblePartnerCompany/enterpriseName" mode="meta">
          <xsl:with-param name="label" select="'Responsible partner company'"/>
        </xsl:apply-templates>
        <xsl:apply-templates select="$ident//originator/enterpriseName" mode="meta">
          <xsl:with-param name="label" select="'Originator'"/>
        </xsl:apply-templates>
        <xsl:apply-templates select="$status/applic/displayText/simplePara" mode="meta">
          <xsl:with-param name="label" select="'Applicability'"/>
        </xsl:apply-templates>
        <xsl:apply-templates select="$ident//reasonForUpdate/simplePara" mode="meta">
          <xsl:with-param name="label" select="'Reason for update'"/>
        </xsl:apply-templates>
      </blocks>
    </section>
  </xsl:template>

  <xsl:template match="*" mode="meta">
    <xsl:param name="label"/>
    <block element="{name()}" kind="metaField" level="0" editable="text" label="{$label}">
      <xsl:call-template name="path-attr"/>
      <xsl:call-template name="runs"/>
    </block>
  </xsl:template>

  <xsl:template match="@*" mode="meta-attr">
    <xsl:param name="label"/>
    <xsl:param name="options" select="''"/>
    <block kind="metaField" level="0" editable="attr" label="{$label}" attrName="{name()}" value="{.}" element="{name(..)}">
      <xsl:for-each select="..">
        <xsl:call-template name="path-attr"/>
      </xsl:for-each>
      <xsl:if test="string($options) != ''">
        <xsl:attribute name="options">
          <xsl:value-of select="$options"/>
        </xsl:attribute>
      </xsl:if>
    </block>
  </xsl:template>

  <!-- Never reached from the document template, but never shown elsewhere either. -->
  <xsl:template match="identAndStatusSection | imfIdentAndStatusSection | updateIdentAndStatusSection"/>

  <!-- ===================================================================
       Structure and headings.
       =================================================================== -->

  <xsl:template match="procedure | description">
    <xsl:param name="level" select="0"/>
    <xsl:call-template name="container-block">
      <xsl:with-param name="kind" select="'group'"/>
      <xsl:with-param name="level" select="$level"/>
    </xsl:call-template>
  </xsl:template>

  <xsl:template match="faultIsolation | faultDescr | faultIsolationProcedure | isolationProcedure
                       | isolationMainProcedure | isolationStepQuestion | isolationStepAnswer
                       | correctiveProcedure | checkList | checkListInfo | crew | crewRefCard | crewDrill
                       | maintPlanning | process | sb | frontMatter">
    <xsl:param name="level" select="0"/>
    <xsl:call-template name="named-group">
      <xsl:with-param name="level" select="$level"/>
    </xsl:call-template>
  </xsl:template>

  <xsl:template name="edit-group">
    <xsl:param name="level" select="0"/>
    <xsl:param name="heading" select="''"/>
    <xsl:call-template name="container-block">
      <xsl:with-param name="kind" select="'group'"/>
      <xsl:with-param name="level" select="$level"/>
      <xsl:with-param name="heading" select="$heading"/>
    </xsl:call-template>
  </xsl:template>

  <xsl:template match="illustratedPartsCatalog">
    <xsl:param name="level" select="0"/>
    <xsl:call-template name="edit-group">
      <xsl:with-param name="level" select="$level"/>
      <xsl:with-param name="heading" select="'Illustrated parts catalogue'"/>
    </xsl:call-template>
  </xsl:template>

  <xsl:template match="catalogSeqNumber">
    <xsl:param name="level" select="0"/>
    <xsl:call-template name="edit-group">
      <xsl:with-param name="level" select="$level"/>
      <xsl:with-param name="heading"
                      select="concat('Item ', @systemCode, '-', @subSystemCode, @subSubSystemCode, '-', @assyCode, '-', @figureNumber)"/>
    </xsl:call-template>
  </xsl:template>

  <xsl:template match="referencedApplicGroup">
    <xsl:param name="level" select="0"/>
    <xsl:call-template name="edit-group">
      <xsl:with-param name="level" select="$level"/>
      <xsl:with-param name="heading" select="'Applicability definitions'"/>
    </xsl:call-template>
  </xsl:template>

  <xsl:template match="refs">
    <xsl:param name="level" select="0"/>
    <xsl:call-template name="edit-group">
      <xsl:with-param name="level" select="$level"/>
      <xsl:with-param name="heading" select="'References'"/>
    </xsl:call-template>
  </xsl:template>

  <xsl:template match="preliminaryRqmts">
    <xsl:param name="level" select="0"/>
    <xsl:call-template name="edit-group">
      <xsl:with-param name="level" select="$level"/>
      <xsl:with-param name="heading" select="'Job set-up information'"/>
    </xsl:call-template>
  </xsl:template>

  <xsl:template match="closeRqmts">
    <xsl:param name="level" select="0"/>
    <xsl:call-template name="edit-group">
      <xsl:with-param name="level" select="$level"/>
      <xsl:with-param name="heading" select="'Requirements after job completion'"/>
    </xsl:call-template>
  </xsl:template>

  <xsl:template match="commonInfo">
    <xsl:param name="level" select="0"/>
    <xsl:call-template name="edit-group">
      <xsl:with-param name="level" select="$level"/>
      <xsl:with-param name="heading" select="'General information'"/>
    </xsl:call-template>
  </xsl:template>

  <xsl:template match="reqCondGroup">
    <xsl:param name="level" select="0"/>
    <xsl:call-template name="edit-group">
      <xsl:with-param name="level" select="$level"/>
      <xsl:with-param name="heading" select="'Required conditions'"/>
    </xsl:call-template>
  </xsl:template>

  <xsl:template match="reqSupportEquips">
    <xsl:param name="level" select="0"/>
    <xsl:call-template name="edit-group">
      <xsl:with-param name="level" select="$level"/>
      <xsl:with-param name="heading" select="'Support equipment'"/>
    </xsl:call-template>
  </xsl:template>

  <xsl:template match="reqSupplies">
    <xsl:param name="level" select="0"/>
    <xsl:call-template name="edit-group">
      <xsl:with-param name="level" select="$level"/>
      <xsl:with-param name="heading" select="'Consumables, materials and expendables'"/>
    </xsl:call-template>
  </xsl:template>

  <xsl:template match="reqSpares">
    <xsl:param name="level" select="0"/>
    <xsl:call-template name="edit-group">
      <xsl:with-param name="level" select="$level"/>
      <xsl:with-param name="heading" select="'Spares'"/>
    </xsl:call-template>
  </xsl:template>

  <xsl:template match="reqPersons | personnel">
    <xsl:param name="level" select="0"/>
    <xsl:call-template name="edit-group">
      <xsl:with-param name="level" select="$level"/>
      <xsl:with-param name="heading" select="'Personnel'"/>
    </xsl:call-template>
  </xsl:template>

  <xsl:template match="reqSafety">
    <xsl:param name="level" select="0"/>
    <xsl:call-template name="edit-group">
      <xsl:with-param name="level" select="$level"/>
      <xsl:with-param name="heading" select="'Safety conditions'"/>
    </xsl:call-template>
  </xsl:template>

  <xsl:template match="reqTechInfoGroup">
    <xsl:param name="level" select="0"/>
    <xsl:call-template name="edit-group">
      <xsl:with-param name="level" select="$level"/>
      <xsl:with-param name="heading" select="'Technical information'"/>
    </xsl:call-template>
  </xsl:template>

  <xsl:template match="mainProcedure">
    <xsl:param name="level" select="0"/>
    <xsl:call-template name="edit-group">
      <xsl:with-param name="level" select="$level"/>
      <xsl:with-param name="heading" select="'Procedure'"/>
    </xsl:call-template>
  </xsl:template>

  <xsl:template match="supportEquipDescrGroup | supplyDescrGroup | spareDescrGroup | safetyRqmts">
    <xsl:param name="level" select="0"/>
    <xsl:call-template name="edit-group">
      <xsl:with-param name="level" select="$level"/>
    </xsl:call-template>
  </xsl:template>

  <!-- ===================================================================
       Parts.
       =================================================================== -->

  <xsl:template match="itemSeqNumber">
    <xsl:param name="level" select="0"/>
    <block element="{name()}" kind="partRow" level="{$level}" editable="none" label="{@itemSeqNumberValue}">
      <xsl:call-template name="path-attr"/>
      <xsl:call-template name="block-flags"/>
      <blocks>
        <xsl:apply-templates select=".//partNumber | .//manufacturerCode | .//descrForPart
                                     | .//quantityPerNextHigherAssy | partSegment/itemIdentData/name">
          <xsl:with-param name="level" select="$level + 1"/>
        </xsl:apply-templates>
      </blocks>
    </block>
  </xsl:template>

  <!-- ===================================================================
       Applicability.
       =================================================================== -->

  <xsl:template match="applic">
    <xsl:param name="level" select="0"/>
    <block element="{name()}" kind="applic" level="{$level}" editable="none" heading="{@id}">
      <xsl:call-template name="path-attr"/>
      <xsl:call-template name="block-flags"/>
      <blocks>
        <xsl:for-each select="displayText/simplePara">
          <xsl:call-template name="text-block">
            <xsl:with-param name="kind" select="'para'"/>
            <xsl:with-param name="level" select="$level + 1"/>
            <xsl:with-param name="placeholder" select="'Paragraph text'"/>
          </xsl:call-template>
        </xsl:for-each>
      </blocks>
    </block>
  </xsl:template>

  <!-- ===================================================================
       References.
       =================================================================== -->

  <xsl:template match="refs/dmRef | refs/pmRef | refs/externalPubRef | reqCondDm/dmRef | reqTechInfo/dmRef | reqCondPm/pmRef">
    <xsl:param name="level" select="0"/>
    <block element="{name()}" kind="reference" level="{$level}" editable="none">
      <xsl:call-template name="path-attr"/>
      <xsl:attribute name="heading">
        <xsl:call-template name="dm-ref-title"/>
      </xsl:attribute>
      <xsl:attribute name="value">
        <xsl:call-template name="dm-code"/>
      </xsl:attribute>
      <xsl:call-template name="block-flags"/>
    </block>
  </xsl:template>

</xsl:stylesheet>
