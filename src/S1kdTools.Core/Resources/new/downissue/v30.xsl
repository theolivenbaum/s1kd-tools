<?xml version="1.0" encoding="UTF-8"?>
<!-- SPDX-License-Identifier: MIT
     Down-issue to 3.0 (new-common.md §10.5): the pre-4.0 vocabulary. Also the base of 2.3 and older.

     Rules that turn an attribute into an element, or into an attribute of another name, carry the
     attribute's value (new-common.md §10.7: the reference program loses it; this build follows the
     stylesheet's intent, so the output validates against the 3.0/2.x schemas). -->
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">

  <xsl:import href="base.xsl"/>
  <xsl:include href="csn.xsl"/>

  <!-- Attribute value as element/attribute content (§10.7). An empty value adds no text node, so
       an empty element still serialises as before. -->
  <xsl:template name="attr-content">
    <xsl:if test="string(.)"><xsl:value-of select="."/></xsl:if>
  </xsl:template>

  <!-- ===== Identification and status ===== -->

  <xsl:template match="identAndStatusSection">
    <idstatus><xsl:apply-templates select="node()"/></idstatus>
  </xsl:template>

  <xsl:template match="dmAddress">
    <dmaddres><xsl:apply-templates select="node()"/></dmaddres>
  </xsl:template>

  <xsl:template match="dmIdent">
    <dmc><xsl:apply-templates select="dmCode"/></dmc>
    <xsl:apply-templates select="../dmAddressItems/dmTitle"/>
    <xsl:apply-templates select="issueInfo"/>
    <xsl:apply-templates select="../dmAddressItems/issueDate"/>
    <xsl:apply-templates select="language"/>
  </xsl:template>

  <xsl:template match="dmAddressItems"/>

  <xsl:template match="dmCode">
    <avee><xsl:apply-templates select="@*"/></avee>
  </xsl:template>

  <xsl:template match="dmCode/@modelIdentCode"><modelic><xsl:call-template name="attr-content"/></modelic></xsl:template>
  <xsl:template match="dmCode/@systemDiffCode"><sdc><xsl:call-template name="attr-content"/></sdc></xsl:template>
  <xsl:template match="dmCode/@systemCode"><chapnum><xsl:call-template name="attr-content"/></chapnum></xsl:template>
  <xsl:template match="dmCode/@subSystemCode"><section><xsl:call-template name="attr-content"/></section></xsl:template>
  <xsl:template match="dmCode/@subSubSystemCode"><subsect><xsl:call-template name="attr-content"/></subsect></xsl:template>
  <xsl:template match="dmCode/@assyCode"><subject><xsl:call-template name="attr-content"/></subject></xsl:template>
  <xsl:template match="dmCode/@disassyCode"><discode><xsl:call-template name="attr-content"/></discode></xsl:template>
  <xsl:template match="dmCode/@disassyCodeVariant"><discodev><xsl:call-template name="attr-content"/></discodev></xsl:template>
  <xsl:template match="dmCode/@infoCode"><incode><xsl:call-template name="attr-content"/></incode></xsl:template>
  <xsl:template match="dmCode/@infoCodeVariant"><incodev><xsl:call-template name="attr-content"/></incodev></xsl:template>
  <xsl:template match="dmCode/@itemLocationCode"><itemloc><xsl:call-template name="attr-content"/></itemloc></xsl:template>

  <xsl:template match="issueInfo">
    <issno>
      <xsl:apply-templates select="@*"/>
      <xsl:apply-templates select="node()"/>
      <xsl:apply-templates select="//dmStatus/@issueType"/>
    </issno>
  </xsl:template>

  <xsl:template match="issueInfo/@issueNumber">
    <xsl:attribute name="issno"><xsl:call-template name="attr-content"/></xsl:attribute>
  </xsl:template>

  <xsl:template match="issueInfo/@inWork">
    <xsl:attribute name="inwork"><xsl:call-template name="attr-content"/></xsl:attribute>
  </xsl:template>

  <xsl:template match="dmStatus/@issueType">
    <xsl:attribute name="type"><xsl:call-template name="attr-content"/></xsl:attribute>
  </xsl:template>

  <xsl:template match="dmTitle">
    <dmtitle><xsl:apply-templates select="@*|techName|infoName"/></dmtitle>
  </xsl:template>

  <xsl:template match="techName">
    <techname><xsl:apply-templates select="@*|node()"/></techname>
  </xsl:template>

  <xsl:template match="infoName">
    <infoname>
      <xsl:apply-templates select="@*|node()"/>
      <xsl:if test="parent::dmTitle/infoNameVariant">
        <xsl:text>, </xsl:text>
        <xsl:apply-templates select="parent::dmTitle/infoNameVariant[1]/node()"/>
      </xsl:if>
    </infoname>
  </xsl:template>

  <xsl:template match="issueDate">
    <issdate><xsl:apply-templates select="@*|node()"/></issdate>
  </xsl:template>

  <xsl:template match="language">
    <language><xsl:apply-templates select="@*|node()"/></language>
  </xsl:template>

  <xsl:template match="language/@languageIsoCode">
    <xsl:attribute name="language"><xsl:call-template name="attr-content"/></xsl:attribute>
  </xsl:template>

  <xsl:template match="language/@countryIsoCode">
    <xsl:attribute name="country"><xsl:call-template name="attr-content"/></xsl:attribute>
  </xsl:template>

  <xsl:template match="dmStatus">
    <status><xsl:apply-templates select="node()"/></status>
  </xsl:template>

  <xsl:template match="sourceDmIdent">
    <srcdmaddres>
      <dmc><xsl:apply-templates select="dmCode"/></dmc>
      <xsl:apply-templates select="issueInfo"/>
      <xsl:apply-templates select="language"/>
    </srcdmaddres>
  </xsl:template>

  <xsl:template match="security">
    <security><xsl:apply-templates select="@*|node()"/></security>
  </xsl:template>

  <xsl:template match="security/@securityClassification">
    <xsl:attribute name="class"><xsl:call-template name="attr-content"/></xsl:attribute>
  </xsl:template>

  <xsl:template match="security/@commercialClass">
    <xsl:attribute name="commcls"><xsl:call-template name="attr-content"/></xsl:attribute>
  </xsl:template>

  <xsl:template match="responsiblePartnerCompany">
    <rpc>
      <xsl:call-template name="enterprise">
        <xsl:with-param name="attr">rpcname</xsl:with-param>
      </xsl:call-template>
    </rpc>
  </xsl:template>

  <xsl:template match="originator">
    <orig>
      <xsl:call-template name="enterprise">
        <xsl:with-param name="attr">origname</xsl:with-param>
      </xsl:call-template>
    </orig>
  </xsl:template>

  <xsl:template name="enterprise">
    <xsl:param name="attr"/>
    <xsl:if test="enterpriseName">
      <xsl:attribute name="{$attr}"><xsl:value-of select="enterpriseName"/></xsl:attribute>
    </xsl:if>
    <xsl:for-each select="@enterpriseCode">
      <xsl:call-template name="attr-content"/>
    </xsl:for-each>
  </xsl:template>

  <xsl:template match="applicCrossRefTableRef">
    <actref><xsl:apply-templates select="@*|node()"/></actref>
  </xsl:template>

  <xsl:template match="brexDmRef">
    <brexref><xsl:apply-templates select="@*|node()"/></brexref>
  </xsl:template>

  <xsl:template match="dmRef">
    <refdm>
      <xsl:apply-templates select="@*"/>
      <xsl:apply-templates select="dmRefIdent"/>
    </refdm>
  </xsl:template>

  <xsl:template match="dmRefIdent">
    <xsl:apply-templates select="dmCode"/>
    <xsl:apply-templates select="issueInfo"/>
    <xsl:apply-templates select="../dmRefAddressItems/dmTitle"/>
    <xsl:apply-templates select="language"/>
  </xsl:template>

  <xsl:template match="qualityAssurance">
    <qa><xsl:apply-templates select="@*|node()"/></qa>
  </xsl:template>

  <xsl:template match="unverified"><unverif/></xsl:template>

  <xsl:template match="displayText">
    <displaytext><xsl:apply-templates select="@*|node()"/></displaytext>
  </xsl:template>

  <xsl:template match="simplePara">
    <p><xsl:apply-templates select="@*|node()"/></p>
  </xsl:template>

  <xsl:template match="skillLevel">
    <skill><xsl:apply-templates select="@*|node()"/></skill>
  </xsl:template>

  <xsl:template match="skillLevel/@skillLevelCode">
    <xsl:attribute name="skill"><xsl:call-template name="attr-content"/></xsl:attribute>
  </xsl:template>

  <!-- ===== Content ===== -->

  <xsl:template match="description">
    <descript><xsl:apply-templates select="node()"/></descript>
  </xsl:template>

  <xsl:template match="procedure"><proced><xsl:apply-templates select="@*|node()"/></proced></xsl:template>
  <xsl:template match="preliminaryRqmts"><prelreqs><xsl:apply-templates select="@*|node()"/></prelreqs></xsl:template>
  <xsl:template match="reqCondGroup"><reqconds><xsl:apply-templates select="@*|node()"/></reqconds></xsl:template>
  <xsl:template match="reqSupportEquips"><supequip><xsl:apply-templates select="@*|node()"/></supequip></xsl:template>
  <xsl:template match="reqSupplies"><supplies><xsl:apply-templates select="@*|node()"/></supplies></xsl:template>
  <xsl:template match="reqSpares"><spares><xsl:apply-templates select="@*|node()"/></spares></xsl:template>
  <xsl:template match="reqSafety"><safety><xsl:apply-templates select="@*|node()"/></safety></xsl:template>
  <xsl:template match="mainProcedure"><mainfunc><xsl:apply-templates select="@*|node()"/></mainfunc></xsl:template>
  <xsl:template match="closeRqmts"><closereqs><xsl:apply-templates select="@*|node()"/></closereqs></xsl:template>
  <xsl:template match="proceduralStep"><step1><xsl:apply-templates select="@*|node()"/></step1></xsl:template>

  <xsl:template match="noConds"><noconds/></xsl:template>
  <xsl:template match="noSupportEquips"><nosupeq/></xsl:template>
  <xsl:template match="noSupplies"><nosupply/></xsl:template>
  <xsl:template match="noSpares"><nospares/></xsl:template>
  <xsl:template match="noSafety"><nosafety/></xsl:template>

  <xsl:template match="faultIsolation"><afi><xsl:apply-templates select="@*|node()"/></afi></xsl:template>
  <xsl:template match="faultIsolationProcedure"><afi-proc><xsl:apply-templates select="@*|node()"/></afi-proc></xsl:template>
  <xsl:template match="isolationProcedure"><isoproc><xsl:apply-templates select="@*|node()"/></isoproc></xsl:template>
  <xsl:template match="isolationMainProcedure"><isolatep><xsl:apply-templates select="@*|node()"/></isolatep></xsl:template>
  <xsl:template match="isolationProcedureEnd"><isoend><xsl:apply-templates select="@*|node()"/></isoend></xsl:template>
  <xsl:template match="isolationProcedure/closeRqmts"><closetxt/></xsl:template>

  <xsl:template match="snsRules|nonContextRules"/>
  <xsl:template match="contextRules"><contextrules><xsl:apply-templates select="@*|node()"/></contextrules></xsl:template>

  <xsl:template match="applicCrossRefTable"><act><xsl:apply-templates select="@*|node()"/></act></xsl:template>
  <xsl:template match="condCrossRefTable"><cct><xsl:apply-templates select="@*|node()"/></cct></xsl:template>
  <xsl:template match="productCrossRefTable"><pct><xsl:apply-templates select="@*|node()"/></pct></xsl:template>
  <!-- The placeholder entries of the ACT and CCT templates in their 3.0 vocabulary. -->
  <xsl:template match="productAttributeList"><productattributes><xsl:apply-templates select="@*|node()"/></productattributes></xsl:template>
  <xsl:template match="productAttribute"><prodattr><xsl:apply-templates select="@*|node()"/></prodattr></xsl:template>
  <xsl:template match="condTypeList"><conditiontypelist><xsl:apply-templates select="@*|node()"/></conditiontypelist></xsl:template>
  <xsl:template match="condType"><conditiontype><xsl:apply-templates select="@*|node()"/></conditiontype></xsl:template>
  <xsl:template match="condList"><conditionlist><xsl:apply-templates select="@*|node()"/></conditionlist></xsl:template>
  <xsl:template match="cond"><condition><xsl:apply-templates select="@*|node()"/></condition></xsl:template>
  <xsl:template match="cond/@condTypeRefId"><xsl:attribute name="condtyperef"><xsl:value-of select="."/></xsl:attribute></xsl:template>
  <xsl:template match="productAttribute/descr|condType/descr|cond/descr"><description><xsl:apply-templates select="@*|node()"/></description></xsl:template>

  <xsl:template match="dmSeq"><dm-seq><xsl:apply-templates select="@*|node()"/></dm-seq></xsl:template>
  <xsl:template match="dmNode"><dm-node><xsl:apply-templates select="@*|node()"/></dm-node></xsl:template>

  <xsl:template match="illustratedPartsCatalog"><ipc><xsl:apply-templates select="@*|node()"/></ipc></xsl:template>

  <xsl:template match="catalogSeqNumber">
    <csn>
      <xsl:attribute name="csn"><xsl:call-template name="csn-value"/></xsl:attribute>
      <xsl:apply-templates select="@indenture"/>
      <xsl:apply-templates select="node()"/>
    </csn>
  </xsl:template>

  <xsl:template match="catalogSeqNumber/@indenture">
    <xsl:attribute name="ind"><xsl:call-template name="attr-content"/></xsl:attribute>
  </xsl:template>

  <xsl:template match="catalogSeqNumberRef">
    <csnref>
      <xsl:attribute name="refcsn"><xsl:call-template name="csn-value"/></xsl:attribute>
      <xsl:apply-templates select="@itemSeqNumberValue"/>
      <xsl:apply-templates select="node()"/>
    </csnref>
  </xsl:template>

  <xsl:template match="catalogSeqNumberRef/@itemSeqNumberValue">
    <xsl:attribute name="refisn"><xsl:call-template name="attr-content"/></xsl:attribute>
  </xsl:template>

  <xsl:template match="itemSeqNumber">
    <isn>
      <xsl:apply-templates select="@*|node()"/>
      <xsl:call-template name="isn-extra"/>
    </isn>
  </xsl:template>

  <xsl:template name="isn-extra">
    <applics><applic><displaytext><p>All</p></displaytext></applic></applics>
  </xsl:template>

  <xsl:template match="itemSeqNumber/@itemSeqNumberValue">
    <xsl:attribute name="isn"><xsl:call-template name="attr-content"/></xsl:attribute>
  </xsl:template>

  <xsl:template match="quantityPerNextHigherAssy"><qna><xsl:apply-templates select="@*|node()"/></qna></xsl:template>

  <xsl:template match="partRef">
    <xsl:apply-templates select="@manufacturerCodeValue|@partNumberValue"/>
    <xsl:call-template name="partref-extra"/>
  </xsl:template>

  <xsl:template name="partref-extra"/>

  <xsl:template match="partRef/@manufacturerCodeValue"><mfc><xsl:call-template name="attr-content"/></mfc></xsl:template>
  <xsl:template match="partRef/@partNumberValue"><pnr><xsl:call-template name="attr-content"/></pnr></xsl:template>

  <xsl:template match="crew"><acrw><xsl:apply-templates select="@*|node()"/></acrw></xsl:template>
  <xsl:template match="crewRefCard"><frc><xsl:apply-templates select="@*|node()"/></frc></xsl:template>
  <xsl:template match="maintPlanning"><schedule><xsl:apply-templates select="@*|node()"/></schedule></xsl:template>
  <xsl:template match="inspectionDefinition"><definspec><xsl:apply-templates select="@*|node()"/></definspec></xsl:template>
  <xsl:template match="wiringData"><wrngdata><xsl:apply-templates select="@*|node()"/></wrngdata></xsl:template>
  <xsl:template match="wiringFields"><wrngflds><xsl:apply-templates select="@*|node()"/></wrngflds></xsl:template>
  <xsl:template match="techRepository"><techrep><xsl:apply-templates select="@*|node()"/></techrep></xsl:template>

  <!-- ===== Publication modules ===== -->

  <xsl:template match="pmAddress">
    <pmaddres>
      <xsl:apply-templates select="pmIdent/pmCode"/>
      <xsl:apply-templates select="pmAddressItems/pmTitle"/>
      <xsl:apply-templates select="pmIdent/issueInfo"/>
      <xsl:apply-templates select="pmAddressItems/issueDate"/>
      <xsl:apply-templates select="pmIdent/language"/>
    </pmaddres>
  </xsl:template>

  <xsl:template match="pmCode">
    <pmc><xsl:apply-templates select="@*"/></pmc>
  </xsl:template>

  <xsl:template match="pmCode/@modelIdentCode"><modelic><xsl:call-template name="attr-content"/></modelic></xsl:template>
  <xsl:template match="pmCode/@pmIssuer"><pmissuer><xsl:call-template name="attr-content"/></pmissuer></xsl:template>
  <xsl:template match="pmCode/@pmNumber"><pmnumber><xsl:call-template name="attr-content"/></pmnumber></xsl:template>
  <xsl:template match="pmCode/@pmVolume"><pmvolume><xsl:call-template name="attr-content"/></pmvolume></xsl:template>

  <xsl:template match="pmIdent|pmRefIdent">
    <xsl:apply-templates select="pmCode"/>
  </xsl:template>

  <xsl:template match="pmTitle">
    <pmtitle><xsl:apply-templates select="node()"/></pmtitle>
  </xsl:template>

  <xsl:template match="pmStatus">
    <pmstatus>
      <xsl:apply-templates select="security"/>
      <xsl:apply-templates select="responsiblePartnerCompany"/>
      <xsl:apply-templates select="originator"/>
      <xsl:call-template name="pmstatus-act"/>
      <xsl:apply-templates select="applic"/>
      <xsl:apply-templates select="qualityAssurance"/>
    </pmstatus>
  </xsl:template>

  <xsl:template name="pmstatus-act">
    <xsl:choose>
      <xsl:when test="applicCrossRefTableRef">
        <xsl:apply-templates select="applicCrossRefTableRef"/>
      </xsl:when>
      <xsl:otherwise>
        <actref><refdm/></actref>
      </xsl:otherwise>
    </xsl:choose>
  </xsl:template>

  <xsl:template match="pmEntry"><pmentry><xsl:apply-templates select="@*|node()"/></pmentry></xsl:template>
  <xsl:template match="pmEntryTitle"><title><xsl:apply-templates select="@*|node()"/></title></xsl:template>

  <xsl:template match="pmEntry/dmRef/dmRefIdent">
    <dmc><xsl:apply-templates select="dmCode"/></dmc>
    <xsl:apply-templates select="../dmAddressItems/dmTitle"/>
    <xsl:apply-templates select="issueInfo"/>
    <xsl:apply-templates select="../dmAddressItems/issueDate"/>
    <xsl:apply-templates select="language"/>
  </xsl:template>

  <!-- ===== Comments ===== -->

  <xsl:template match="comment/identAndStatusSection">
    <cstatus><xsl:apply-templates select="@*|node()"/></cstatus>
  </xsl:template>

  <xsl:template match="commentAddress">
    <xsl:apply-templates select="commentIdent/commentCode"/>
    <xsl:apply-templates select="commentAddressItems/issueDate"/>
    <xsl:call-template name="comment-language"/>
    <xsl:apply-templates select="commentAddressItems/commentOriginator"/>
  </xsl:template>

  <xsl:template name="comment-language">
    <xsl:apply-templates select="commentIdent/language"/>
  </xsl:template>

  <xsl:template match="commentCode">
    <ccode><xsl:apply-templates select="@*"/></ccode>
  </xsl:template>

  <xsl:template match="commentCode/@modelIdentCode"><modelic><xsl:call-template name="attr-content"/></modelic></xsl:template>
  <xsl:template match="commentCode/@senderIdent"><sendid><xsl:call-template name="attr-content"/></sendid></xsl:template>
  <xsl:template match="commentCode/@yearOfDataIssue"><diyear><xsl:call-template name="attr-content"/></diyear></xsl:template>
  <xsl:template match="commentCode/@seqNumber"><seqnum><xsl:call-template name="attr-content"/></seqnum></xsl:template>
  <xsl:template match="commentCode/@commentType"><ctype type="{.}"/></xsl:template>

  <xsl:template match="commentStatus">
    <xsl:apply-templates select="security"/>
    <xsl:apply-templates select="commentPriority"/>
    <xsl:apply-templates select="commentResponse"/>
    <xsl:apply-templates select="commentRefs"/>
  </xsl:template>

  <xsl:template match="commentPriority">
    <priority><xsl:apply-templates select="@*"/></priority>
  </xsl:template>

  <xsl:template match="commentPriority/@commentPriorityCode">
    <xsl:attribute name="cprio"><xsl:call-template name="attr-content"/></xsl:attribute>
  </xsl:template>

  <xsl:template match="commentResponse">
    <response><xsl:apply-templates select="@*"/></response>
  </xsl:template>

  <xsl:template match="commentResponse/@responseType">
    <xsl:attribute name="rsptype"><xsl:call-template name="attr-content"/></xsl:attribute>
  </xsl:template>

  <xsl:template match="commentOriginator"><corig><xsl:apply-templates select="@*|node()"/></corig></xsl:template>
  <xsl:template match="dispatchAddress"><dispaddr><xsl:apply-templates select="@*|node()"/></dispaddr></xsl:template>
  <xsl:template match="commentRefs"><crefs><xsl:apply-templates select="@*|node()"/></crefs></xsl:template>
  <xsl:template match="commentContent"><ccontent><xsl:apply-templates select="@*|node()"/></ccontent></xsl:template>
  <xsl:template match="enterprise/enterpriseName"><ent-name><xsl:apply-templates select="@*|node()"/></ent-name></xsl:template>
  <xsl:template match="noReferences"><cnorefs/></xsl:template>

  <!-- ===== Data dispatch notes ===== -->

  <xsl:template match="ddn/identAndStatusSection">
    <xsl:apply-templates select="ddnAddress/ddnIdent/ddnCode"/>
    <xsl:call-template name="ddn-after-code"/>
    <xsl:apply-templates select="ddnAddress/ddnAddressItems/issueDate"/>
    <xsl:apply-templates select="ddnStatus/security"/>
    <xsl:apply-templates select="ddnAddress/ddnAddressItems/dispatchTo"/>
    <xsl:apply-templates select="ddnAddress/ddnAddressItems/dispatchFrom"/>
    <xsl:apply-templates select="ddnStatus/authorization"/>
  </xsl:template>

  <xsl:template name="ddn-after-code"/>

  <xsl:template match="ddnCode">
    <ddnc><xsl:apply-templates select="@*"/></ddnc>
  </xsl:template>

  <xsl:template match="ddnCode/@modelIdentCode"><modelic><xsl:call-template name="attr-content"/></modelic></xsl:template>
  <xsl:template match="ddnCode/@senderIdent"><sendid><xsl:call-template name="attr-content"/></sendid></xsl:template>
  <xsl:template match="ddnCode/@receiverIdent"><recvid><xsl:call-template name="attr-content"/></recvid></xsl:template>
  <xsl:template match="ddnCode/@yearOfDataIssue"><diyear><xsl:call-template name="attr-content"/></diyear></xsl:template>
  <xsl:template match="ddnCode/@seqNumber"><seqnum><xsl:call-template name="attr-content"/></seqnum></xsl:template>

  <xsl:template match="dispatchTo"><dispto><xsl:apply-templates select="node()"/></dispto></xsl:template>
  <xsl:template match="dispatchFrom"><dispfrom><xsl:apply-templates select="node()"/></dispfrom></xsl:template>
  <xsl:template match="authorization"><authrtn><xsl:apply-templates select="node()"/></authrtn></xsl:template>
  <xsl:template match="deliveryList"><delivlst><xsl:apply-templates select="node()"/></delivlst></xsl:template>
  <xsl:template match="dispatchFileName"><ddnfilen><xsl:apply-templates select="node()"/></ddnfilen></xsl:template>
  <xsl:template match="ddnContent|deliveryListItem"><xsl:apply-templates select="node()"/></xsl:template>

  <!-- ===== Data management lists ===== -->

  <xsl:template match="dml/identAndStatusSection">
    <xsl:apply-templates select="dmlAddress/dmlIdent/dmlCode"/>
    <xsl:apply-templates select="dmlAddress/dmlIdent/issueInfo"/>
    <xsl:apply-templates select="dmlAddress/dmlAddressItems/issueDate"/>
    <xsl:apply-templates select="dmlStatus/security"/>
  </xsl:template>

  <xsl:template match="dmlCode">
    <dmlc><xsl:apply-templates select="@*"/></dmlc>
  </xsl:template>

  <xsl:template match="dmlCode/@modelIdentCode"><modelic><xsl:call-template name="attr-content"/></modelic></xsl:template>
  <xsl:template match="dmlCode/@senderIdent"><sendid><xsl:call-template name="attr-content"/></sendid></xsl:template>
  <xsl:template match="dmlCode/@dmlType"><dmltype type="{.}"/></xsl:template>
  <xsl:template match="dmlCode/@yearOfDataIssue"><diyear><xsl:call-template name="attr-content"/></diyear></xsl:template>
  <xsl:template match="dmlCode/@seqNumber"><seqnum><xsl:call-template name="attr-content"/></seqnum></xsl:template>

  <xsl:template match="dmlContent"><xsl:apply-templates select="node()"/></xsl:template>

  <xsl:template match="dmlEntry"><dmentry><xsl:apply-templates select="node()"/></dmentry></xsl:template>

  <xsl:template match="dmlEntry/dmRef">
    <addresdm>
      <dmc><xsl:apply-templates select="dmRefIdent/dmCode"/></dmc>
      <xsl:apply-templates select="../dmAddressItems/dmTitle"/>
      <xsl:apply-templates select="issueInfo"/>
      <xsl:apply-templates select="../dmAddressItems/issueDate"/>
      <xsl:apply-templates select="language"/>
    </addresdm>
  </xsl:template>

</xsl:stylesheet>
