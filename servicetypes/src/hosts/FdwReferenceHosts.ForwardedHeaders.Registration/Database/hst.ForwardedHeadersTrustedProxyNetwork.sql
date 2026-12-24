CREATE TABLE hst.ForwardedHeadersTrustedProxyNetwork
    (
         RowId               INT IDENTITY(1,1) NOT NULL
        ,Id                  UNIQUEIDENTIFIER  NOT NULL
        ,HostForwardedHeadersConfigurationId  UNIQUEIDENTIFIER  NOT NULL
        ,HostForwardedHeadersConfigurationRowId INT               NOT NULL
        ,Network             VARCHAR(1000)     NOT NULL
        ,TenantId            UNIQUEIDENTIFIER   NOT NULL DEFAULT (COALESCE(CAST(SESSION_CONTEXT(N'TenantId') AS UNIQUEIDENTIFIER), 'EEEEEEEE-EEEE-EEEE-EEEE-EEEEEEEEEEEE'))
        ,VisibilityGroupId   UNIQUEIDENTIFIER   NULL
        ,IsCurrent           BIT                NOT NULL DEFAULT 1
        ,IsDeleted           BIT                NOT NULL DEFAULT 0
        ,SrcCreateDate       DATETIMEOFFSET     NULL
        ,CreateDate          DATETIMEOFFSET     NOT NULL DEFAULT (sysdatetimeoffset())
        ,CreateBy            VARCHAR(128)      NOT NULL DEFAULT (suser_sname())
        ,CreateOnBehalfOf    VARCHAR(128)      NOT NULL DEFAULT (suser_sname())
        ,ModifyDate          DATETIMEOFFSET     NOT NULL DEFAULT (sysdatetimeoffset())
        ,ModifyBy            VARCHAR(128)      NOT NULL DEFAULT (suser_sname())
        ,ModifyOnBehalfOf    VARCHAR(128)      NOT NULL DEFAULT (suser_sname())
        ,CONSTRAINT FK_ForwardedHeadersTrustedProxyNetwork_HostForwardedHeadersConfiguration FOREIGN KEY (HostForwardedHeadersConfigurationRowId) REFERENCES hst.HostForwardedHeadersConfiguration(RowId)
        ,CONSTRAINT PK_ForwardedHeadersTrustedProxyNetwork PRIMARY KEY CLUSTERED (RowId)
    );
GO

CREATE INDEX IX_ForwardedHeadersTrustedProxyNetwork_HostForwardedHeadersConfigurationId ON hst.ForwardedHeadersTrustedProxyNetwork(HostForwardedHeadersConfigurationId);
GO
CREATE INDEX IX_ForwardedHeadersTrustedProxyNetwork_IsCurrent ON hst.ForwardedHeadersTrustedProxyNetwork(IsCurrent);
GO

-- FDW-10108: a configuration write closes, deletes or claims this table's rows by Id with a forced seek that only the key is open to. An index filtered on
-- IsCurrent = 1 does not serve it; without this one the write fails (Msg 8622) (scripts/read-key-index-check.py, write keys).
CREATE INDEX IX_ForwardedHeadersTrustedProxyNetwork_Id
    ON hst.ForwardedHeadersTrustedProxyNetwork(Id);
GO

-- FDW-10108: a configuration write closes, deletes or claims this table's rows by HostForwardedHeadersConfigurationRowId with a forced seek that only the key is open to. An index filtered on
-- IsCurrent = 1 does not serve it; without this one the write fails (Msg 8622) (scripts/read-key-index-check.py, write keys).
CREATE INDEX IX_ForwardedHeadersTrustedProxyNetwork_HostForwardedHeadersConfigurationRowId
    ON hst.ForwardedHeadersTrustedProxyNetwork(HostForwardedHeadersConfigurationRowId);
GO

EXEC sys.sp_addextendedproperty
    @name = N'MS_Description', @value = N'One proxy network whose forwarded headers are trusted.',
    @level0type = N'SCHEMA', @level0name = N'hst',
    @level1type = N'TABLE',  @level1name = N'ForwardedHeadersTrustedProxyNetwork';
GO
