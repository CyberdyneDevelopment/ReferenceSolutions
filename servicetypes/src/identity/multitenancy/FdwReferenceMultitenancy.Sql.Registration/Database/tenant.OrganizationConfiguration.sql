-- The Organization implementation. An organization carries nothing beyond the fields its list shows, and
-- those live on tenant.Organization (FDW-1010), so this row holds only the key to its domain row.
-- Reached only through its domain row -- OrganizationRowId is the foreign key to it; the implementation
-- carries no Id of its own.
CREATE TABLE tenant.OrganizationConfiguration
    (
         RowId               INT IDENTITY(1,1) NOT NULL
        ,OrganizationRowId   INT                NOT NULL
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
        ,CONSTRAINT FK_OrganizationConfiguration_Organization FOREIGN KEY (OrganizationRowId) REFERENCES tenant.Organization(RowId)
        ,CONSTRAINT PK_OrganizationConfiguration PRIMARY KEY CLUSTERED (RowId)
    );
GO

CREATE INDEX IX_OrganizationConfiguration_IsCurrent
    ON tenant.OrganizationConfiguration(IsCurrent);
GO

CREATE INDEX IX_OrganizationConfiguration_IsDeleted
    ON tenant.OrganizationConfiguration(IsDeleted);
GO

CREATE UNIQUE INDEX UX_OrganizationConfiguration_OrganizationRowId_Current
    ON tenant.OrganizationConfiguration(OrganizationRowId)
    WHERE IsCurrent = 1;
GO

CREATE INDEX IX_OrganizationConfiguration_TenantId
    ON tenant.OrganizationConfiguration(TenantId);
GO

-- FDW-10108: a configuration write closes, deletes or claims this table's rows by OrganizationRowId with a forced seek that only the key is open to. An index filtered on
-- IsCurrent = 1 does not serve it; without this one the write fails (Msg 8622) (scripts/read-key-index-check.py, write keys).
CREATE INDEX IX_OrganizationConfiguration_OrganizationRowId
    ON tenant.OrganizationConfiguration(OrganizationRowId);
GO

EXEC sys.sp_addextendedproperty
    @name = N'MS_Description', @value = N'The Organization configuration.',
    @level0type = N'SCHEMA', @level0name = N'tenant',
    @level1type = N'TABLE',  @level1name = N'OrganizationConfiguration';
GO
