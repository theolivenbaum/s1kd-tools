<?xml version="1.0" encoding="UTF-8"?>
<!-- SPDX-License-Identifier: MIT -->
<!-- List of tables: each titled table with a reference to the data module holding it. -->
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">

  <xsl:include href="common.xsl"/>

  <xsl:template match="/">
    <xsl:variable name="tables" select="//table[title]"/>
    <content>
      <description>
        <table pgwide="1">
          <tgroup cols="2">
            <colspec colname="c1"/>
            <colspec colname="c2"/>
            <thead>
              <row>
                <entry><para>Data module</para></entry>
                <entry><para>Title</para></entry>
              </row>
            </thead>
            <tbody>
              <xsl:choose>
                <xsl:when test="$tables">
                  <xsl:for-each select="$tables">
                    <row>
                      <entry>
                        <para>
                          <xsl:variable name="dm" select="ancestor::dmodule[1]"/>
                          <xsl:choose>
                            <xsl:when test="$dm">
                              <xsl:for-each select="$dm">
                                <xsl:call-template name="built-dm-ref">
                                  <xsl:with-param name="applic" select="false()"/>
                                </xsl:call-template>
                              </xsl:for-each>
                            </xsl:when>
                            <xsl:otherwise>
                              <dmRef><dmRefIdent/><dmRefAddressItems/></dmRef>
                            </xsl:otherwise>
                          </xsl:choose>
                        </para>
                      </entry>
                      <entry><para><xsl:value-of select="title"/></para></entry>
                    </row>
                  </xsl:for-each>
                </xsl:when>
                <xsl:otherwise>
                  <row>
                    <entry namest="c1" nameend="c2"><para>None</para></entry>
                  </row>
                </xsl:otherwise>
              </xsl:choose>
            </tbody>
          </tgroup>
        </table>
      </description>
    </content>
  </xsl:template>

</xsl:stylesheet>
