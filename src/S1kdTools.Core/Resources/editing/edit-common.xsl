<?xml version="1.0" encoding="utf-8"?>
<!--
  SPDX-License-Identifier: MIT

  The shared half of the editing projection: block shapes, paths, runs, flags,
  the attribute panel, prose/table/requirement/field rules and the fall-through.
  Included by edit.xsl; importable by leaf name from any house stylesheet.

  Every default-mode template takes a "level" parameter and hands level + 1 to
  the children it projects.
-->
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">

  <xsl:variable name="edit-upper" select="'ABCDEFGHIJKLMNOPQRSTUVWXYZ'"/>
  <xsl:variable name="edit-lower" select="'abcdefghijklmnopqrstuvwxyz'"/>
  <xsl:variable name="edit-ws-chars" select="' &#10;&#9;'"/>

  <xsl:key name="edit-ids" match="*[@id]" use="@id"/>

  <!-- ===================================================================
       Paths: one step per element from the document element down, each
       carrying the qualified name and its position among same-named
       sibling elements.
       =================================================================== -->

  <xsl:template name="path">
    <xsl:for-each select="ancestor-or-self::*">
      <xsl:text>/</xsl:text>
      <xsl:value-of select="name()"/>
      <xsl:text>[</xsl:text>
      <xsl:value-of select="count(preceding-sibling::*[name() = name(current())]) + 1"/>
      <xsl:text>]</xsl:text>
    </xsl:for-each>
  </xsl:template>

  <xsl:template name="path-attr">
    <xsl:attribute name="path">
      <xsl:call-template name="path"/>
    </xsl:attribute>
  </xsl:template>

  <!-- ===================================================================
       Element names as words: reqSupportEquips -> Req support equips
       =================================================================== -->

  <xsl:template name="camel-to-words">
    <xsl:param name="text"/>
    <xsl:param name="first" select="true()"/>
    <xsl:if test="string-length($text) &gt; 0">
      <xsl:variable name="c" select="substring($text, 1, 1)"/>
      <xsl:choose>
        <xsl:when test="contains($edit-upper, $c)">
          <xsl:if test="not($first)">
            <xsl:text> </xsl:text>
          </xsl:if>
          <xsl:value-of select="translate($c, $edit-upper, $edit-lower)"/>
        </xsl:when>
        <xsl:otherwise>
          <xsl:value-of select="$c"/>
        </xsl:otherwise>
      </xsl:choose>
      <xsl:call-template name="camel-to-words">
        <xsl:with-param name="text" select="substring($text, 2)"/>
        <xsl:with-param name="first" select="false()"/>
      </xsl:call-template>
    </xsl:if>
  </xsl:template>

  <xsl:template name="element-heading">
    <xsl:variable name="words">
      <xsl:call-template name="camel-to-words">
        <xsl:with-param name="text" select="name()"/>
      </xsl:call-template>
    </xsl:variable>
    <xsl:value-of select="concat(translate(substring($words, 1, 1), $edit-lower, $edit-upper), substring($words, 2))"/>
  </xsl:template>

  <!-- ===================================================================
       Flags: canDelete when the element repeats or sits in a list-like
       parent; canMove when it repeats.
       =================================================================== -->

  <xsl:template name="block-flags">
    <xsl:variable name="repeatable"
                  select="boolean(preceding-sibling::*[name() = name(current())] or following-sibling::*[name() = name(current())])"/>
    <xsl:variable name="in-list"
                  select="boolean(parent::mainProcedure or parent::proceduralStep or parent::isolationStep
                          or parent::levelledPara or parent::description or parent::commonInfo
                          or parent::safetyRqmts or parent::reqCondGroup or parent::listItem
                          or parent::randomList or parent::sequentialList or parent::definitionList
                          or parent::supportEquipDescrGroup or parent::supplyDescrGroup
                          or parent::spareDescrGroup or parent::closeRqmts or parent::correctiveProcedure)"/>
    <xsl:if test="$repeatable or $in-list">
      <xsl:attribute name="canDelete">1</xsl:attribute>
    </xsl:if>
    <xsl:if test="$repeatable">
      <xsl:attribute name="canMove">1</xsl:attribute>
    </xsl:if>
  </xsl:template>

  <!-- ===================================================================
       The attribute panel.
       =================================================================== -->

  <xsl:template name="attrs">
    <xsl:if test="@id or @applicRefId or @changeType or @changeMark or @reasonForUpdateRefIds">
      <attrs>
        <xsl:if test="@id">
          <attr name="id" value="{@id}" label="Identifier" type="text"/>
        </xsl:if>
        <xsl:if test="@applicRefId">
          <attr name="applicRefId" value="{@applicRefId}" label="Applicability" type="applic"/>
        </xsl:if>
        <xsl:if test="@changeType">
          <attr name="changeType" value="{@changeType}" label="Change" type="choice" options="add,delete,modify"/>
        </xsl:if>
        <xsl:if test="@changeMark">
          <attr name="changeMark" value="{@changeMark}" label="Change mark" type="choice" options="0,1"/>
        </xsl:if>
      </attrs>
    </xsl:if>
  </xsl:template>

  <!-- ===================================================================
       Block shapes.
       =================================================================== -->

  <xsl:template name="text-block">
    <xsl:param name="kind"/>
    <xsl:param name="label" select="''"/>
    <xsl:param name="level" select="0"/>
    <xsl:param name="placeholder" select="''"/>
    <block element="{name()}" kind="{$kind}" level="{$level}" editable="text">
      <xsl:call-template name="path-attr"/>
      <xsl:if test="string($label) != ''">
        <xsl:attribute name="label">
          <xsl:value-of select="$label"/>
        </xsl:attribute>
      </xsl:if>
      <xsl:if test="string($placeholder) != ''">
        <xsl:attribute name="placeholder">
          <xsl:value-of select="$placeholder"/>
        </xsl:attribute>
      </xsl:if>
      <xsl:call-template name="block-flags"/>
      <xsl:call-template name="runs"/>
      <xsl:call-template name="attrs"/>
    </block>
  </xsl:template>

  <xsl:template name="container-block">
    <xsl:param name="kind"/>
    <xsl:param name="label" select="''"/>
    <xsl:param name="level" select="0"/>
    <xsl:param name="children" select="*"/>
    <xsl:param name="heading" select="''"/>
    <block element="{name()}" kind="{$kind}" level="{$level}" editable="none">
      <xsl:call-template name="path-attr"/>
      <xsl:if test="string($label) != ''">
        <xsl:attribute name="label">
          <xsl:value-of select="$label"/>
        </xsl:attribute>
      </xsl:if>
      <xsl:if test="string($heading) != ''">
        <xsl:attribute name="heading">
          <xsl:value-of select="$heading"/>
        </xsl:attribute>
      </xsl:if>
      <xsl:call-template name="block-flags"/>
      <xsl:call-template name="attrs"/>
      <blocks>
        <xsl:apply-templates select="$children">
          <xsl:with-param name="level" select="$level + 1"/>
        </xsl:apply-templates>
      </blocks>
    </block>
  </xsl:template>

  <!-- A container whose heading is its element name in words. -->
  <xsl:template name="named-group">
    <xsl:param name="level" select="0"/>
    <xsl:call-template name="container-block">
      <xsl:with-param name="kind" select="'group'"/>
      <xsl:with-param name="level" select="$level"/>
      <xsl:with-param name="heading">
        <xsl:call-template name="element-heading"/>
      </xsl:with-param>
    </xsl:call-template>
  </xsl:template>

  <!-- ===================================================================
       Inline content: runs.
       =================================================================== -->

  <xsl:template name="runs">
    <runs>
      <xsl:apply-templates select="node()" mode="run"/>
    </runs>
  </xsl:template>

  <xsl:template match="text()" mode="run">
    <xsl:variable name="norm" select="normalize-space(.)"/>
    <xsl:if test="$norm != ''">
      <run>
        <xsl:attribute name="text">
          <xsl:if test="contains($edit-ws-chars, substring(., 1, 1))">
            <xsl:text> </xsl:text>
          </xsl:if>
          <xsl:value-of select="$norm"/>
          <xsl:if test="contains($edit-ws-chars, substring(., string-length(.), 1))">
            <xsl:text> </xsl:text>
          </xsl:if>
        </xsl:attribute>
      </run>
    </xsl:if>
  </xsl:template>

  <xsl:template match="comment() | processing-instruction()" mode="run"/>

  <xsl:template name="styled-run">
    <xsl:param name="style"/>
    <run src="{count(preceding-sibling::*) + 1}" element="{name()}" style="{$style}" text="{normalize-space(.)}"/>
  </xsl:template>

  <xsl:template match="emphasis" mode="run">
    <xsl:call-template name="styled-run">
      <xsl:with-param name="style">
        <xsl:choose>
          <xsl:when test="@emphasisType = 'em02'">italic</xsl:when>
          <xsl:when test="@emphasisType = 'em03'">underline</xsl:when>
          <xsl:otherwise>bold</xsl:otherwise>
        </xsl:choose>
      </xsl:with-param>
    </xsl:call-template>
  </xsl:template>

  <xsl:template match="subScript" mode="run">
    <xsl:call-template name="styled-run">
      <xsl:with-param name="style" select="'subscript'"/>
    </xsl:call-template>
  </xsl:template>

  <xsl:template match="superScript" mode="run">
    <xsl:call-template name="styled-run">
      <xsl:with-param name="style" select="'superscript'"/>
    </xsl:call-template>
  </xsl:template>

  <xsl:template match="verbatimText" mode="run">
    <xsl:call-template name="styled-run">
      <xsl:with-param name="style" select="'code'"/>
    </xsl:call-template>
  </xsl:template>

  <xsl:template name="atomic-run">
    <xsl:param name="kind"/>
    <xsl:param name="text"/>
    <xsl:param name="target" select="''"/>
    <run kind="element" atomic="1" element="{name()}" refKind="{$kind}" src="{count(preceding-sibling::*) + 1}" text="{$text}">
      <xsl:if test="string($target) != ''">
        <xsl:attribute name="target">
          <xsl:value-of select="$target"/>
        </xsl:attribute>
      </xsl:if>
    </run>
  </xsl:template>

  <!-- The title of a referenced data module, or its code. -->
  <xsl:template name="dm-ref-title">
    <xsl:choose>
      <xsl:when test="dmRefAddressItems/dmTitle">
        <xsl:value-of select="normalize-space(dmRefAddressItems/dmTitle/techName)"/>
        <xsl:if test="dmRefAddressItems/dmTitle/infoName">
          <xsl:text> &#8212; </xsl:text>
          <xsl:value-of select="normalize-space(dmRefAddressItems/dmTitle/infoName)"/>
        </xsl:if>
      </xsl:when>
      <xsl:otherwise>
        <xsl:call-template name="dm-code"/>
      </xsl:otherwise>
    </xsl:choose>
  </xsl:template>

  <xsl:template match="dmRef" mode="run">
    <xsl:call-template name="atomic-run">
      <xsl:with-param name="kind" select="'dmRef'"/>
      <xsl:with-param name="text">
        <xsl:call-template name="dm-ref-title"/>
      </xsl:with-param>
      <xsl:with-param name="target">
        <xsl:call-template name="dm-code"/>
      </xsl:with-param>
    </xsl:call-template>
  </xsl:template>

  <xsl:template match="pmRef" mode="run">
    <xsl:call-template name="atomic-run">
      <xsl:with-param name="kind" select="'pmRef'"/>
      <xsl:with-param name="text">
        <xsl:choose>
          <xsl:when test="pmRefAddressItems/pmTitle">
            <xsl:value-of select="normalize-space(pmRefAddressItems/pmTitle)"/>
          </xsl:when>
          <xsl:otherwise>Publication</xsl:otherwise>
        </xsl:choose>
      </xsl:with-param>
    </xsl:call-template>
  </xsl:template>

  <xsl:template match="externalPubRef" mode="run">
    <xsl:call-template name="atomic-run">
      <xsl:with-param name="kind" select="'externalPubRef'"/>
      <xsl:with-param name="text"
                      select="normalize-space((externalPubRefAddressItems/externalPubTitle | externalPubRefIdent/externalPubCode)[1])"/>
    </xsl:call-template>
  </xsl:template>

  <xsl:template match="internalRef" mode="run">
    <xsl:variable name="titles" select="key('edit-ids', @internalRefId)/title"/>
    <xsl:call-template name="atomic-run">
      <xsl:with-param name="kind" select="'internalRef'"/>
      <xsl:with-param name="text">
        <xsl:choose>
          <xsl:when test="$titles">
            <xsl:value-of select="normalize-space($titles[1])"/>
          </xsl:when>
          <xsl:when test="normalize-space(.) != ''">
            <xsl:value-of select="normalize-space(.)"/>
          </xsl:when>
          <xsl:otherwise>
            <xsl:value-of select="@internalRefId"/>
          </xsl:otherwise>
        </xsl:choose>
      </xsl:with-param>
      <xsl:with-param name="target" select="string(@internalRefId)"/>
    </xsl:call-template>
  </xsl:template>

  <xsl:template match="acronym" mode="run">
    <xsl:call-template name="atomic-run">
      <xsl:with-param name="kind" select="'acronym'"/>
      <xsl:with-param name="text" select="normalize-space(acronymTerm)"/>
      <xsl:with-param name="target" select="normalize-space(acronymDefinition)"/>
    </xsl:call-template>
  </xsl:template>

  <xsl:template match="quantity" mode="run">
    <xsl:variable name="value" select="quantityGroup/quantityValue"/>
    <xsl:call-template name="atomic-run">
      <xsl:with-param name="kind" select="'quantity'"/>
      <xsl:with-param name="text">
        <xsl:value-of select="normalize-space($value[1])"/>
        <!-- The unit is the first one any value carries (the oracle shows this), not only the first value's. -->
        <xsl:if test="$value/@quantityUnitOfMeasure">
          <xsl:text> </xsl:text>
          <xsl:value-of select="$value/@quantityUnitOfMeasure"/>
        </xsl:if>
      </xsl:with-param>
    </xsl:call-template>
  </xsl:template>

  <xsl:template match="warningRef" mode="run">
    <xsl:call-template name="atomic-run">
      <xsl:with-param name="kind" select="'warningRef'"/>
      <xsl:with-param name="text" select="'WARNING'"/>
      <xsl:with-param name="target" select="string(@refId)"/>
    </xsl:call-template>
  </xsl:template>

  <xsl:template match="cautionRef" mode="run">
    <xsl:call-template name="atomic-run">
      <xsl:with-param name="kind" select="'cautionRef'"/>
      <xsl:with-param name="text" select="'CAUTION'"/>
      <xsl:with-param name="target" select="string(@refId)"/>
    </xsl:call-template>
  </xsl:template>

  <xsl:template match="footnote" mode="run">
    <xsl:call-template name="atomic-run">
      <xsl:with-param name="kind" select="'footnote'"/>
      <xsl:with-param name="text" select="normalize-space(.)"/>
    </xsl:call-template>
  </xsl:template>

  <!-- Any other element inside a text block is one chip. -->
  <xsl:template match="*" mode="run">
    <xsl:call-template name="atomic-run">
      <xsl:with-param name="kind" select="name()"/>
      <xsl:with-param name="text">
        <xsl:choose>
          <xsl:when test="normalize-space(.) != ''">
            <xsl:value-of select="normalize-space(.)"/>
          </xsl:when>
          <xsl:otherwise>
            <xsl:value-of select="name()"/>
          </xsl:otherwise>
        </xsl:choose>
      </xsl:with-param>
    </xsl:call-template>
  </xsl:template>

  <!-- ===================================================================
       Default mode: prose.
       =================================================================== -->

  <xsl:template match="text()"/>

  <xsl:template match="para | simplePara | notePara | warningAndCautionPara | attentionListItemPara
                       | reqCond | listItemTerm | listItemDefinition | attentionSequentialListItemPara">
    <xsl:param name="level" select="0"/>
    <xsl:call-template name="text-block">
      <xsl:with-param name="kind" select="'para'"/>
      <xsl:with-param name="level" select="$level"/>
      <xsl:with-param name="placeholder" select="'Paragraph text'"/>
    </xsl:call-template>
  </xsl:template>

  <xsl:template match="title">
    <xsl:param name="level" select="0"/>
    <xsl:call-template name="text-block">
      <xsl:with-param name="kind" select="'title'"/>
      <xsl:with-param name="level" select="$level"/>
      <xsl:with-param name="placeholder" select="'Title'"/>
    </xsl:call-template>
  </xsl:template>

  <xsl:template match="levelledPara">
    <xsl:param name="level" select="0"/>
    <xsl:call-template name="container-block">
      <xsl:with-param name="kind" select="'section'"/>
      <xsl:with-param name="level" select="$level"/>
      <xsl:with-param name="label">
        <xsl:number level="multiple" count="levelledPara" format="1.1"/>
      </xsl:with-param>
    </xsl:call-template>
  </xsl:template>

  <xsl:template match="warning | caution | note | attention">
    <xsl:param name="level" select="0"/>
    <xsl:call-template name="container-block">
      <xsl:with-param name="kind" select="name()"/>
      <xsl:with-param name="level" select="$level"/>
      <xsl:with-param name="heading" select="translate(name(), $edit-lower, $edit-upper)"/>
    </xsl:call-template>
  </xsl:template>

  <xsl:template name="step-number">
    <xsl:variable name="depth"
                  select="count(ancestor-or-self::*[self::proceduralStep or self::isolationStep or self::crewDrillStep])"/>
    <!-- The number is that of the nearest step at or above the context among its sibling steps. -->
    <xsl:choose>
      <xsl:when test="$depth = 1">
        <xsl:number count="proceduralStep | isolationStep | crewDrillStep" format="1"/>
        <xsl:text>.</xsl:text>
      </xsl:when>
      <xsl:when test="$depth = 2">
        <xsl:number count="proceduralStep | isolationStep | crewDrillStep" format="A"/>
        <xsl:text>.</xsl:text>
      </xsl:when>
      <xsl:when test="$depth = 3">
        <xsl:text>(</xsl:text>
        <xsl:number count="proceduralStep | isolationStep | crewDrillStep" format="1"/>
        <xsl:text>)</xsl:text>
      </xsl:when>
      <xsl:when test="$depth = 4">
        <xsl:text>(</xsl:text>
        <xsl:number count="proceduralStep | isolationStep | crewDrillStep" format="a"/>
        <xsl:text>)</xsl:text>
      </xsl:when>
      <xsl:otherwise>
        <xsl:number count="proceduralStep | isolationStep | crewDrillStep" format="a"/>
        <xsl:text>)</xsl:text>
      </xsl:otherwise>
    </xsl:choose>
  </xsl:template>

  <xsl:template match="proceduralStep | isolationStep | crewDrillStep">
    <xsl:param name="level" select="0"/>
    <xsl:call-template name="container-block">
      <xsl:with-param name="kind" select="'step'"/>
      <xsl:with-param name="level" select="$level"/>
      <xsl:with-param name="label">
        <xsl:call-template name="step-number"/>
      </xsl:with-param>
    </xsl:call-template>
  </xsl:template>

  <xsl:template match="randomList | sequentialList | definitionList">
    <xsl:param name="level" select="0"/>
    <xsl:call-template name="container-block">
      <xsl:with-param name="kind" select="'list'"/>
      <xsl:with-param name="level" select="$level"/>
    </xsl:call-template>
  </xsl:template>

  <xsl:template match="listItem | definitionListItem">
    <xsl:param name="level" select="0"/>
    <xsl:call-template name="container-block">
      <xsl:with-param name="kind" select="'listItem'"/>
      <xsl:with-param name="level" select="$level"/>
      <xsl:with-param name="label">
        <xsl:choose>
          <xsl:when test="parent::sequentialList">
            <xsl:value-of select="count(preceding-sibling::listItem) + 1"/>
            <xsl:text>.</xsl:text>
          </xsl:when>
          <xsl:when test="parent::randomList">&#8226;</xsl:when>
        </xsl:choose>
      </xsl:with-param>
    </xsl:call-template>
  </xsl:template>

  <xsl:template match="figure | foldout">
    <xsl:param name="level" select="0"/>
    <xsl:call-template name="container-block">
      <xsl:with-param name="kind" select="'figure'"/>
      <xsl:with-param name="level" select="$level"/>
      <xsl:with-param name="label">
        <xsl:text>Fig </xsl:text>
        <xsl:number level="any" count="figure | foldout" format="1"/>
      </xsl:with-param>
    </xsl:call-template>
  </xsl:template>

  <xsl:template match="graphic | multimediaObject">
    <xsl:param name="level" select="0"/>
    <block element="{name()}" kind="graphic" level="{$level}" editable="none" heading="{@infoEntityIdent}">
      <xsl:call-template name="path-attr"/>
      <xsl:call-template name="block-flags"/>
      <attrs>
        <attr name="infoEntityIdent" value="{@infoEntityIdent}" label="ICN" type="text"/>
        <xsl:if test="@reproductionWidth">
          <attr name="reproductionWidth" value="{@reproductionWidth}" label="Width" type="text"/>
        </xsl:if>
      </attrs>
    </block>
  </xsl:template>

  <!-- ===================================================================
       Default mode: tables.
       =================================================================== -->

  <xsl:template match="table">
    <xsl:param name="level" select="0"/>
    <xsl:call-template name="container-block">
      <xsl:with-param name="kind" select="'table'"/>
      <xsl:with-param name="level" select="$level"/>
      <xsl:with-param name="label">
        <xsl:text>Table </xsl:text>
        <xsl:number level="any" count="table" format="1"/>
      </xsl:with-param>
    </xsl:call-template>
  </xsl:template>

  <xsl:template match="thead">
    <xsl:param name="level" select="0"/>
    <xsl:call-template name="container-block">
      <xsl:with-param name="kind" select="'tableHead'"/>
      <xsl:with-param name="level" select="$level"/>
      <xsl:with-param name="children" select="*[not(self::colspec)]"/>
    </xsl:call-template>
  </xsl:template>

  <xsl:template match="tgroup | tbody | tfoot">
    <xsl:param name="level" select="0"/>
    <xsl:call-template name="container-block">
      <xsl:with-param name="kind" select="'tableBody'"/>
      <xsl:with-param name="level" select="$level"/>
      <xsl:with-param name="children" select="*[not(self::colspec)]"/>
    </xsl:call-template>
  </xsl:template>

  <xsl:template match="row">
    <xsl:param name="level" select="0"/>
    <xsl:call-template name="container-block">
      <xsl:with-param name="kind" select="'row'"/>
      <xsl:with-param name="level" select="$level"/>
    </xsl:call-template>
  </xsl:template>

  <xsl:template match="entry">
    <xsl:param name="level" select="0"/>
    <xsl:call-template name="text-block">
      <xsl:with-param name="kind" select="'cell'"/>
      <xsl:with-param name="level" select="$level"/>
      <xsl:with-param name="placeholder" select="'Cell'"/>
    </xsl:call-template>
  </xsl:template>

  <xsl:template match="entry[para or simplePara or randomList or sequentialList or figure or warning or caution or note]">
    <xsl:param name="level" select="0"/>
    <xsl:call-template name="container-block">
      <xsl:with-param name="kind" select="'cell'"/>
      <xsl:with-param name="level" select="$level"/>
    </xsl:call-template>
  </xsl:template>

  <xsl:template match="colspec"/>

  <!-- ===================================================================
       Default mode: requirements and fields.
       =================================================================== -->

  <xsl:template match="reqCondDm | reqCondPm | reqCondNoRef | reqCondExternalPub">
    <xsl:param name="level" select="0"/>
    <xsl:call-template name="container-block">
      <xsl:with-param name="kind" select="'requirement'"/>
      <xsl:with-param name="level" select="$level"/>
    </xsl:call-template>
  </xsl:template>

  <xsl:template match="supportEquipDescr | supplyDescr | spareDescr | person">
    <xsl:param name="level" select="0"/>
    <xsl:call-template name="container-block">
      <xsl:with-param name="kind" select="'requirement'"/>
      <xsl:with-param name="level" select="$level"/>
      <xsl:with-param name="children"
                      select="name | shortName | reqQuantity | personCategory | personSkill | estimatedTime
                              | identNumber/partAndSerialNumber/partNumber | identNumber/manufacturerCode"/>
    </xsl:call-template>
  </xsl:template>

  <xsl:template match="name | shortName | reqQuantity | partNumber | manufacturerCode | estimatedTime
                       | techName | infoName | acronymTerm | acronymDefinition
                       | descrForPart | quantityPerNextHigherAssy">
    <xsl:param name="level" select="0"/>
    <xsl:call-template name="text-block">
      <xsl:with-param name="kind" select="'field'"/>
      <xsl:with-param name="level" select="$level"/>
      <xsl:with-param name="label">
        <xsl:call-template name="element-heading"/>
      </xsl:with-param>
    </xsl:call-template>
  </xsl:template>

  <!-- ===================================================================
       The fall-through: an element no rule names.
       =================================================================== -->

  <xsl:template match="*">
    <xsl:param name="level" select="0"/>
    <xsl:choose>
      <xsl:when test="*">
        <xsl:call-template name="container-block">
          <xsl:with-param name="kind" select="'unknown'"/>
          <xsl:with-param name="level" select="$level"/>
          <xsl:with-param name="heading">
            <xsl:call-template name="element-heading"/>
          </xsl:with-param>
        </xsl:call-template>
      </xsl:when>
      <xsl:when test="normalize-space(.) != ''">
        <xsl:call-template name="text-block">
          <xsl:with-param name="kind" select="'field'"/>
          <xsl:with-param name="level" select="$level"/>
          <xsl:with-param name="label">
            <xsl:call-template name="element-heading"/>
          </xsl:with-param>
        </xsl:call-template>
      </xsl:when>
    </xsl:choose>
  </xsl:template>

</xsl:stylesheet>
