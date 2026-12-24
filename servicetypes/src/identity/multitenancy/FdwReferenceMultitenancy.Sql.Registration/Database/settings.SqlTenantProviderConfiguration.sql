CREATE TABLE settings.SqlTenantProviderConfiguration
    (
         RowId                     INT IDENTITY(1,1) NOT NULL
        ,MultitenancyRowId        INT                NOT NULL
        ,DataStoreName             VARCHAR(200)      NULL
        ,PathName                  VARCHAR(200)      NULL
        ,TenantsTableName          VARCHAR(200)      NULL
        ,TenantFeaturesTableName   VARCHAR(200)      NULL
        ,TenantSettingsTableName   VARCHAR(200)      NULL
        ,TenantRolesTableName      VARCHAR(200)      NULL
        ,UserTenantsTableName      VARCHAR(200)      NULL
        ,TenantId              UNIQUEIDENTIFIER   NOT NULL DEFAULT (COALESCE(CAST(SESSION_CONTEXT(N'TenantId') AS UNIQUEIDENTIFIER), 'EEEEEEEE-EEEE-EEEE-EEEE-EEEEEEEEEEEE'))
        ,VisibilityGroupId    UNIQUEIDENTIFIER   NULL
        ,IsCurrent                 BIT                NOT NULL DEFAULT 1
        ,IsDeleted                 BIT                NOT NULL DEFAULT 0
        ,SrcCreateDate             DATETIMEOFFSET     NULL
        ,CreateDate                DATETIMEOFFSET     NOT NULL DEFAULT (sysdatetimeoffset())
        ,CreateBy                  VARCHAR(128)      NOT NULL DEFAULT (suser_sname())
        ,CreateOnBehalfOf          VARCHAR(128)      NOT NULL DEFAULT (suser_sname())
        ,ModifyDate                DATETIMEOFFSET     NOT NULL DEFAULT (sysdatetimeoffset())
        ,ModifyBy                  VARCHAR(128)      NOT NULL DEFAULT (suser_sname())
        ,ModifyOnBehalfOf          VARCHAR(128)      NOT NULL DEFAULT (suser_sname())
        ,CONSTRAINT FK_SqlTenantProviderConfiguration_Multitenancy FOREIGN KEY (MultitenancyRowId) REFERENCES settings.Multitenancy(RowId)
        ,CONSTRAINT PK_SqlTenantProviderConfiguration PRIMARY KEY CLUSTERED (RowId)
    );
GO

CREATE INDEX IX_SqlTenantProviderConfiguration_IsCurrent
    ON settings.SqlTenantProviderConfiguration(IsCurrent);
GO

CREATE INDEX IX_SqlTenantProviderConfiguration_IsDeleted
    ON settings.SqlTenantProviderConfiguration(IsDeleted);
GO

CREATE INDEX IX_SqlTenantProviderConfiguration_TenantId
    ON settings.SqlTenantProviderConfiguration(TenantId);
GO

CREATE UNIQUE INDEX UX_SqlTenantProviderConfiguration_MultitenancyRowId_Current
    ON settings.SqlTenantProviderConfiguration(MultitenancyRowId)
    WHERE IsCurrent = 1;
GO

-- FDW-10108: a configuration write closes, deletes or claims this table's rows by MultitenancyRowId with a forced seek that only the key is open to. An index filtered on
-- IsCurrent = 1 does not serve it; without this one the write fails (Msg 8622) (scripts/read-key-index-check.py, write keys).
CREATE INDEX IX_SqlTenantProviderConfiguration_MultitenancyRowId
    ON settings.SqlTenantProviderConfiguration(MultitenancyRowId);
GO
