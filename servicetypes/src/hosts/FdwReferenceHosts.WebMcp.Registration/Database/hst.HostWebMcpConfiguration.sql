CREATE TABLE hst.HostWebMcpConfiguration
    (
         RowId               INT IDENTITY(1,1) NOT NULL
        ,Id                  UNIQUEIDENTIFIER  NOT NULL
        ,WebMcpRowId         INT               NOT NULL
        ,ApiKeyHeader        VARCHAR(200)      NOT NULL
        ,SecretManagerName   VARCHAR(1000)     NULL
        ,SecretKeyName       VARCHAR(1000)     NULL
        ,SelfBaseAddress     VARCHAR(500)      NULL
        ,SelfAddressSource   VARCHAR(200)      NULL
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
        ,CONSTRAINT FK_HostWebMcpConfiguration_WebMcp FOREIGN KEY (WebMcpRowId) REFERENCES hst.WebMcp(RowId)
        ,CONSTRAINT PK_HostWebMcpConfiguration PRIMARY KEY CLUSTERED (RowId)
    );
GO

CREATE INDEX IX_HostWebMcpConfiguration_IsCurrent ON hst.HostWebMcpConfiguration(IsCurrent);
GO

-- FDW-10108: a configuration write closes, deletes or claims this table's rows by Id with a forced seek that only the key is open to. An index filtered on
-- IsCurrent = 1 does not serve it; without this one the write fails (Msg 8622) (scripts/read-key-index-check.py, write keys).
CREATE INDEX IX_HostWebMcpConfiguration_Id
    ON hst.HostWebMcpConfiguration(Id);
GO

-- FDW-10108: a configuration write closes, deletes or claims this table's rows by WebMcpRowId with a forced seek that only the key is open to. An index filtered on
-- IsCurrent = 1 does not serve it; without this one the write fails (Msg 8622) (scripts/read-key-index-check.py, write keys).
CREATE INDEX IX_HostWebMcpConfiguration_WebMcpRowId
    ON hst.HostWebMcpConfiguration(WebMcpRowId);
GO

EXEC sys.sp_addextendedproperty
    @name = N'MS_Description', @value = N'The host implementation of the WebMcp domain: The Web MCP implementation of the hosting domain.',
    @level0type = N'SCHEMA', @level0name = N'hst',
    @level1type = N'TABLE',  @level1name = N'HostWebMcpConfiguration';
GO

EXEC sys.sp_addextendedproperty
    @name = N'MS_Description', @value = N'The secret manager holding the client key the WebMCP script and MCP tool calls carry. Named with SecretKeyName, or neither: then the host serves no client key.',
    @level0type = N'SCHEMA', @level0name = N'hst',
    @level1type = N'TABLE',  @level1name = N'HostWebMcpConfiguration',
    @level2type = N'COLUMN', @level2name = N'SecretManagerName';
GO

EXEC sys.sp_addextendedproperty
    @name = N'MS_Description', @value = N'The absolute address the host reaches its own routes on, read when SelfAddressSource is FixedAddress; MCP tool calls are sent there. Empty for any other source and when the host does not serve MCP.',
    @level0type = N'SCHEMA', @level0name = N'hst',
    @level1type = N'TABLE',  @level1name = N'HostWebMcpConfiguration',
    @level2type = N'COLUMN', @level2name = N'SelfBaseAddress';
GO

EXEC sys.sp_addextendedproperty
    @name = N'MS_Description', @value = N'Where the host''s own address comes from, a WebMcpSelfAddressSources option: ListeningAddress (the address the running process listens on) or FixedAddress (SelfBaseAddress). Required when the host serves MCP; empty when it does not.',
    @level0type = N'SCHEMA', @level0name = N'hst',
    @level1type = N'TABLE',  @level1name = N'HostWebMcpConfiguration',
    @level2type = N'COLUMN', @level2name = N'SelfAddressSource';
GO
