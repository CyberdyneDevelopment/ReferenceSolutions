CREATE TABLE hst.HostForwardedHeadersConfiguration
    (
         RowId               INT IDENTITY(1,1) NOT NULL
        ,Id                  UNIQUEIDENTIFIER  NOT NULL
        ,ForwardedHeadersId  UNIQUEIDENTIFIER  NOT NULL
        ,ForwardedHeadersRowId INT               NOT NULL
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
        ,ForwardedForHeaderName VARCHAR(128)   NULL
        ,CONSTRAINT FK_HostForwardedHeadersConfiguration_ForwardedHeaders FOREIGN KEY (ForwardedHeadersRowId) REFERENCES hst.ForwardedHeaders(RowId)
        ,CONSTRAINT PK_HostForwardedHeadersConfiguration PRIMARY KEY CLUSTERED (RowId)
    );
GO

CREATE INDEX IX_HostForwardedHeadersConfiguration_ForwardedHeadersId
    ON hst.HostForwardedHeadersConfiguration(ForwardedHeadersId);
GO
CREATE INDEX IX_HostForwardedHeadersConfiguration_IsCurrent ON hst.HostForwardedHeadersConfiguration(IsCurrent);
GO

-- FDW-10108: a configuration write closes, deletes or claims this table's rows by Id with a forced seek that only the key is open to. An index filtered on
-- IsCurrent = 1 does not serve it; without this one the write fails (Msg 8622) (scripts/read-key-index-check.py, write keys).
CREATE INDEX IX_HostForwardedHeadersConfiguration_Id
    ON hst.HostForwardedHeadersConfiguration(Id);
GO

-- FDW-10108: a configuration write closes, deletes or claims this table's rows by ForwardedHeadersRowId with a forced seek that only the key is open to. An index filtered on
-- IsCurrent = 1 does not serve it; without this one the write fails (Msg 8622) (scripts/read-key-index-check.py, write keys).
CREATE INDEX IX_HostForwardedHeadersConfiguration_ForwardedHeadersRowId
    ON hst.HostForwardedHeadersConfiguration(ForwardedHeadersRowId);
GO

EXEC sys.sp_addextendedproperty
    @name = N'MS_Description', @value = N'The host implementation of the ForwardedHeaders domain: Which forwarded headers a host trusts.',
    @level0type = N'SCHEMA', @level0name = N'hst',
    @level1type = N'TABLE',  @level1name = N'HostForwardedHeadersConfiguration';
GO

EXEC sys.sp_addextendedproperty
    @name = N'MS_Description', @value = N'The request header that names the address of the person who made the request, for example X-Forwarded-For, or CF-Connecting-IP behind Cloudflare, which sets it to the one address it saw. The host type applies it to the connection''s remote address when the header is present, and leaves the address alone when it is not. The host type refuses a row that does not state one, so the column is nullable only to let an existing table take the column without a value.',
    @level0type = N'SCHEMA', @level0name = N'hst',
    @level1type = N'TABLE',  @level1name = N'HostForwardedHeadersConfiguration',
    @level2type = N'COLUMN', @level2name = N'ForwardedForHeaderName';
GO
