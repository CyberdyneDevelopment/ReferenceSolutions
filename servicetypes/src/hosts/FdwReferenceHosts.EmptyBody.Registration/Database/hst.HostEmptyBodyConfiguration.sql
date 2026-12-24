CREATE TABLE hst.HostEmptyBodyConfiguration
    (
         RowId               INT IDENTITY(1,1) NOT NULL
        ,EmptyBodyId         UNIQUEIDENTIFIER  NOT NULL
        ,EmptyBodyRowId      INT               NOT NULL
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
        ,CONSTRAINT FK_HostEmptyBodyConfiguration_EmptyBody FOREIGN KEY (EmptyBodyRowId) REFERENCES hst.EmptyBody(RowId)
        ,CONSTRAINT PK_HostEmptyBodyConfiguration PRIMARY KEY CLUSTERED (RowId)
    );
GO

CREATE INDEX IX_HostEmptyBodyConfiguration_EmptyBodyId
    ON hst.HostEmptyBodyConfiguration(EmptyBodyId);
GO
CREATE INDEX IX_HostEmptyBodyConfiguration_IsCurrent ON hst.HostEmptyBodyConfiguration(IsCurrent);
GO

-- FDW-10108: a configuration write closes, deletes or claims this table's rows by EmptyBodyRowId with a forced seek that only the key is open to. An index filtered on
-- IsCurrent = 1 does not serve it; without this one the write fails (Msg 8622) (scripts/read-key-index-check.py, write keys).
CREATE INDEX IX_HostEmptyBodyConfiguration_EmptyBodyRowId
    ON hst.HostEmptyBodyConfiguration(EmptyBodyRowId);
GO

EXEC sys.sp_addextendedproperty
    @name = N'MS_Description', @value = N'The host implementation of the EmptyBody domain: The routes on a host whose requests may arrive without a body.',
    @level0type = N'SCHEMA', @level0name = N'hst',
    @level1type = N'TABLE',  @level1name = N'HostEmptyBodyConfiguration';
GO
