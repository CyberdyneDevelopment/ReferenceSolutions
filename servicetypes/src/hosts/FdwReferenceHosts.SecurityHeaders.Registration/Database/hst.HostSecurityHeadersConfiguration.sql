CREATE TABLE hst.HostSecurityHeadersConfiguration
    (
         RowId               INT IDENTITY(1,1) NOT NULL
        ,Id                  UNIQUEIDENTIFIER  NOT NULL
        ,SecurityHeadersId   UNIQUEIDENTIFIER  NOT NULL
        ,SecurityHeadersRowId INT               NOT NULL
        ,AllowFraming        BIT               NOT NULL DEFAULT 0
        ,EnableDefaultCsp    BIT               NOT NULL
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
        ,CONSTRAINT FK_HostSecurityHeadersConfiguration_SecurityHeaders FOREIGN KEY (SecurityHeadersRowId) REFERENCES hst.SecurityHeaders(RowId)
        ,CONSTRAINT PK_HostSecurityHeadersConfiguration PRIMARY KEY CLUSTERED (RowId)
    );
GO

CREATE INDEX IX_HostSecurityHeadersConfiguration_SecurityHeadersId
    ON hst.HostSecurityHeadersConfiguration(SecurityHeadersId);
GO
CREATE INDEX IX_HostSecurityHeadersConfiguration_IsCurrent ON hst.HostSecurityHeadersConfiguration(IsCurrent);
GO

-- FDW-10108: a configuration write closes, deletes or claims this table's rows by Id with a forced seek that only the key is open to. An index filtered on
-- IsCurrent = 1 does not serve it; without this one the write fails (Msg 8622) (scripts/read-key-index-check.py, write keys).
CREATE INDEX IX_HostSecurityHeadersConfiguration_Id
    ON hst.HostSecurityHeadersConfiguration(Id);
GO

-- FDW-10108: a configuration write closes, deletes or claims this table's rows by SecurityHeadersRowId with a forced seek that only the key is open to. An index filtered on
-- IsCurrent = 1 does not serve it; without this one the write fails (Msg 8622) (scripts/read-key-index-check.py, write keys).
CREATE INDEX IX_HostSecurityHeadersConfiguration_SecurityHeadersRowId
    ON hst.HostSecurityHeadersConfiguration(SecurityHeadersRowId);
GO

EXEC sys.sp_addextendedproperty
    @name = N'MS_Description', @value = N'The host implementation of the SecurityHeaders domain: The security response headers a host sets.',
    @level0type = N'SCHEMA', @level0name = N'hst',
    @level1type = N'TABLE',  @level1name = N'HostSecurityHeadersConfiguration';
GO
