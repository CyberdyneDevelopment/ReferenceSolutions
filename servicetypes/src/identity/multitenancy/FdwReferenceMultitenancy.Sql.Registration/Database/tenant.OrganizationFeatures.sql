CREATE TABLE tenant.OrganizationFeatures
    (
         RowId              INT IDENTITY(1,1) NOT NULL
        ,Id                 UNIQUEIDENTIFIER   NOT NULL
        ,Feature            VARCHAR(200)      NOT NULL
        ,OrganizationId     UNIQUEIDENTIFIER   NOT NULL
        ,TenantId              UNIQUEIDENTIFIER   NOT NULL DEFAULT (COALESCE(CAST(SESSION_CONTEXT(N'TenantId') AS UNIQUEIDENTIFIER), 'EEEEEEEE-EEEE-EEEE-EEEE-EEEEEEEEEEEE'))
        ,VisibilityGroupId    UNIQUEIDENTIFIER   NULL
        ,IsCurrent          BIT                NOT NULL DEFAULT 1
        ,IsDeleted          BIT                NOT NULL DEFAULT 0
        ,SrcCreateDate      DATETIMEOFFSET     NULL
        ,CreateDate         DATETIMEOFFSET     NOT NULL DEFAULT (sysdatetimeoffset())
        ,CreateBy           VARCHAR(128)      NOT NULL DEFAULT (suser_sname())
        ,CreateOnBehalfOf   VARCHAR(128)      NOT NULL DEFAULT (suser_sname())
        ,ModifyDate         DATETIMEOFFSET     NOT NULL DEFAULT (sysdatetimeoffset())
        ,ModifyBy           VARCHAR(128)      NOT NULL DEFAULT (suser_sname())
        ,ModifyOnBehalfOf   VARCHAR(128)      NOT NULL DEFAULT (suser_sname())
        ,CONSTRAINT PK_OrganizationFeatures PRIMARY KEY CLUSTERED (RowId)
    );
GO

-- FDW-9487: a configuration write closes or deletes this table's rows by Id with a forced seek (WITH (FORCESEEK)); without an index a close can
-- seek on, the write fails (Msg 8622) (scripts/read-key-index-check.py, write keys).
CREATE INDEX IX_OrganizationFeatures_Id
    ON tenant.OrganizationFeatures(Id);
GO

CREATE INDEX IX_OrganizationFeatures_TenantId
    ON tenant.OrganizationFeatures(TenantId);
GO

CREATE UNIQUE INDEX UX_OrganizationFeatures_OrganizationId_Feature_Current
    ON tenant.OrganizationFeatures(OrganizationId, Feature)
    WHERE IsCurrent = 1 AND IsDeleted = 0;
GO

CREATE INDEX IX_OrganizationFeatures_IsCurrent
    ON tenant.OrganizationFeatures(IsCurrent);
GO

CREATE INDEX IX_OrganizationFeatures_IsDeleted
    ON tenant.OrganizationFeatures(IsDeleted);
GO

GO

-- Extended properties. Why they live here rather than in a separate script:
-- ConfigurationDb.ExtendedProperties.sql was excluded from the build (<Build Remove>), so every
-- property it held described the schema without ever reaching it. Beside the table, they deploy.
EXEC sys.sp_addextendedproperty @name=N'MS_Description', @value=N'Feature flags a tenant has switched on for each of its organizations. A row exists for an organization only while its tenant also has the feature in tenant.TenantFeatures.', @level0type=N'SCHEMA', @level0name=N'tenant', @level1type=N'TABLE', @level1name=N'OrganizationFeatures';
GO
EXEC sys.sp_addextendedproperty @name=N'MS_Description', @value=N'Surrogate primary key (auto-generated sequential GUID)', @level0type=N'SCHEMA', @level0name=N'tenant', @level1type=N'TABLE', @level1name=N'OrganizationFeatures', @level2type=N'COLUMN', @level2name=N'RowId';
GO
EXEC sys.sp_addextendedproperty @name=N'MS_Description', @value=N'Business identifier (unique across current versions)', @level0type=N'SCHEMA', @level0name=N'tenant', @level1type=N'TABLE', @level1name=N'OrganizationFeatures', @level2type=N'COLUMN', @level2name=N'Id';
GO
EXEC sys.sp_addextendedproperty @name=N'MS_Description', @value=N'The tenant the organization belongs to; it scopes who may read the row', @level0type=N'SCHEMA', @level0name=N'tenant', @level1type=N'TABLE', @level1name=N'OrganizationFeatures', @level2type=N'COLUMN', @level2name=N'TenantId';
GO
EXEC sys.sp_addextendedproperty @name=N'MS_Description', @value=N'Feature flag name (e.g., AdvancedAnalytics, DataExport)', @level0type=N'SCHEMA', @level0name=N'tenant', @level1type=N'TABLE', @level1name=N'OrganizationFeatures', @level2type=N'COLUMN', @level2name=N'Feature';
GO
EXEC sys.sp_addextendedproperty @name=N'MS_Description', @value=N'Current version indicator (1=active, 0=superseded)', @level0type=N'SCHEMA', @level0name=N'tenant', @level1type=N'TABLE', @level1name=N'OrganizationFeatures', @level2type=N'COLUMN', @level2name=N'IsCurrent';
GO
EXEC sys.sp_addextendedproperty @name=N'MS_Description', @value=N'Soft delete flag (1=deleted, 0=active)', @level0type=N'SCHEMA', @level0name=N'tenant', @level1type=N'TABLE', @level1name=N'OrganizationFeatures', @level2type=N'COLUMN', @level2name=N'IsDeleted';
GO
EXEC sys.sp_addextendedproperty @name=N'MS_Description', @value=N'Original source system creation timestamp', @level0type=N'SCHEMA', @level0name=N'tenant', @level1type=N'TABLE', @level1name=N'OrganizationFeatures', @level2type=N'COLUMN', @level2name=N'SrcCreateDate';
GO
EXEC sys.sp_addextendedproperty @name=N'MS_Description', @value=N'Record creation timestamp', @level0type=N'SCHEMA', @level0name=N'tenant', @level1type=N'TABLE', @level1name=N'OrganizationFeatures', @level2type=N'COLUMN', @level2name=N'CreateDate';
GO
EXEC sys.sp_addextendedproperty @name=N'MS_Description', @value=N'Database principal who created the record', @level0type=N'SCHEMA', @level0name=N'tenant', @level1type=N'TABLE', @level1name=N'OrganizationFeatures', @level2type=N'COLUMN', @level2name=N'CreateBy';
GO
EXEC sys.sp_addextendedproperty @name=N'MS_Description', @value=N'Application user who initiated the creation', @level0type=N'SCHEMA', @level0name=N'tenant', @level1type=N'TABLE', @level1name=N'OrganizationFeatures', @level2type=N'COLUMN', @level2name=N'CreateOnBehalfOf';
GO
EXEC sys.sp_addextendedproperty @name=N'MS_Description', @value=N'Last modification timestamp', @level0type=N'SCHEMA', @level0name=N'tenant', @level1type=N'TABLE', @level1name=N'OrganizationFeatures', @level2type=N'COLUMN', @level2name=N'ModifyDate';
GO
EXEC sys.sp_addextendedproperty @name=N'MS_Description', @value=N'Database principal who last modified the record', @level0type=N'SCHEMA', @level0name=N'tenant', @level1type=N'TABLE', @level1name=N'OrganizationFeatures', @level2type=N'COLUMN', @level2name=N'ModifyBy';
GO
EXEC sys.sp_addextendedproperty @name=N'MS_Description', @value=N'Application user who initiated the modification', @level0type=N'SCHEMA', @level0name=N'tenant', @level1type=N'TABLE', @level1name=N'OrganizationFeatures', @level2type=N'COLUMN', @level2name=N'ModifyOnBehalfOf';
GO
