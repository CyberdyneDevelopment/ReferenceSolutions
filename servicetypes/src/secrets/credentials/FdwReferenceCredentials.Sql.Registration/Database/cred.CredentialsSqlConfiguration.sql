CREATE TABLE cred.CredentialsSqlConfiguration
    (
         RowId               INT IDENTITY(1,1) NOT NULL
        ,Id                  UNIQUEIDENTIFIER  NOT NULL
        ,CredentialStoreId   UNIQUEIDENTIFIER  NOT NULL
        ,CredentialStoreRowId INT              NOT NULL
        ,CredentialServiceName VARCHAR(1000)   NULL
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
        ,CONSTRAINT FK_CredentialsSqlConfiguration_CredentialStore FOREIGN KEY (CredentialStoreRowId) REFERENCES cred.CredentialStore(RowId)
        ,CONSTRAINT PK_CredentialsSqlConfiguration PRIMARY KEY CLUSTERED (RowId)
    );
GO

CREATE INDEX IX_CredentialsSqlConfiguration_CredentialStoreId ON cred.CredentialsSqlConfiguration(CredentialStoreId);
GO
CREATE INDEX IX_CredentialsSqlConfiguration_IsCurrent ON cred.CredentialsSqlConfiguration(IsCurrent);
GO

-- FDW-10108: a configuration write closes, deletes or claims this table's rows by Id with a forced seek that only the key is open to. An index filtered on
-- IsCurrent = 1 does not serve it; without this one the write fails (Msg 8622) (scripts/read-key-index-check.py, write keys).
CREATE INDEX IX_CredentialsSqlConfiguration_Id
    ON cred.CredentialsSqlConfiguration(Id);
GO

-- FDW-10108: a configuration write closes, deletes or claims this table's rows by CredentialStoreRowId with a forced seek that only the key is open to. An index filtered on
-- IsCurrent = 1 does not serve it; without this one the write fails (Msg 8622) (scripts/read-key-index-check.py, write keys).
CREATE INDEX IX_CredentialsSqlConfiguration_CredentialStoreRowId
    ON cred.CredentialsSqlConfiguration(CredentialStoreRowId);
GO

EXEC sys.sp_addextendedproperty
    @name = N'MS_Description', @value = N'The Sql implementation of the credential-store domain: names the credential service credential operations resolve through.',
    @level0type = N'SCHEMA', @level0name = N'cred',
    @level1type = N'TABLE',  @level1name = N'CredentialsSqlConfiguration';
GO
