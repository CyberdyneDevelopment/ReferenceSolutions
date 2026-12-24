-- The Organization domain: Id, Name, Domain and Implementation, plus everything a list of organizations
-- shows (its tenant, its slug, and whether it is the tenant's default, its admin organization, and
-- active), so a list reads this table alone (FDW-1010). They live here and only here; the implementation
-- row, tenant.OrganizationConfiguration, holds only the key to this row.
-- TenantId is the tenant the organization belongs to. security.TenantPolicy covers it (FDW-9426): fn_TenantFilter lets a session
-- acting in tenant T read T's rows and the shared rows (global and default tenant), and a session acting in the global tenant read
-- every tenant's; fn_TenantWriteFilter guards the writes. The policy does not narrow a read to one tenant, so a list of one
-- tenant's organizations still filters on TenantId itself.
-- It is the tenant's durable Id, not the RowId of one version of it: a tenant has versions (FDW-9986) and an organization belongs to
-- all of them (FDW-9990). A foreign key cannot hold that, because Id repeats across versions; the writer checks that the tenant exists.
CREATE TABLE tenant.Organization
    (
         RowId               INT IDENTITY(1,1) NOT NULL
        ,Id                  UNIQUEIDENTIFIER   NOT NULL
        ,[Name]              VARCHAR(200)      NOT NULL
        ,Domain              VARCHAR(100)      NOT NULL
        ,Implementation      VARCHAR(100)      NOT NULL
        ,TenantId            UNIQUEIDENTIFIER   NOT NULL
        ,Slug                VARCHAR(100)      NOT NULL
        ,IsDefault           BIT                NOT NULL DEFAULT 0
        ,IsAdminOrg          BIT                NOT NULL DEFAULT 0
        ,IsActive            BIT                NOT NULL DEFAULT 1
        -- The logical Id of this organization's default workspace (FDW-3668): the one workspace where a thing owned by the organization
        -- and placed in no workspace goes. With the setting FoundingMakesDefaultWorkspace on (FDW-4599) the code that creates an organization
        -- makes it a workspace of its own and names it here; it may name another organization's workspace that this one shares and has
        -- access to (Mike, ask 79574507), so no index makes it unique. NULL when the organization was founded with the setting off: it has
        -- no default workspace and a thing owned by it is placed in none (FDW-4600). It carries no foreign key to workspace.Workspace(Id):
        -- the seed writes organizations before any workspace exists. A delete of an organization's own default workspace is refused.
        ,DefaultWorkspaceId  UNIQUEIDENTIFIER   NULL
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
        ,CONSTRAINT PK_Organization PRIMARY KEY CLUSTERED (RowId)
    );
GO

CREATE INDEX IX_Organization_Id
    ON tenant.Organization(Id);
GO

CREATE INDEX IX_Organization_IsCurrent
    ON tenant.Organization(IsCurrent);
GO

CREATE INDEX IX_Organization_IsDeleted
    ON tenant.Organization(IsDeleted);
GO

CREATE INDEX IX_Organization_Name
    ON tenant.Organization([Name]);
GO

CREATE INDEX IX_Organization_TenantId
    ON tenant.Organization(TenantId);
GO

CREATE UNIQUE INDEX UX_Organization_Id_Current
    ON tenant.Organization(Id)
    WHERE IsCurrent = 1;
GO

-- Why: A tenant's org Slugs must be unique among current, non-deleted orgs.
CREATE UNIQUE INDEX UX_Organization_TenantId_Slug_Current
    ON tenant.Organization(TenantId, Slug)
    WHERE IsCurrent = 1 AND IsDeleted = 0;
GO

-- FDW-9990: a tenant's organization is found by its name or its slug, so a name is one organization's within the tenant.
CREATE UNIQUE INDEX UX_Organization_TenantId_Name_Current
    ON tenant.Organization(TenantId, [Name])
    WHERE IsCurrent = 1 AND IsDeleted = 0;
GO

-- Why: At most one current default org per tenant.
CREATE UNIQUE INDEX UX_Organization_TenantId_Default_Current
    ON tenant.Organization(TenantId)
    WHERE IsDefault = 1 AND IsCurrent = 1 AND IsDeleted = 0;
GO

-- Why: At most one current admin org per tenant.
CREATE UNIQUE INDEX UX_Organization_TenantId_Admin_Current
    ON tenant.Organization(TenantId)
    WHERE IsAdminOrg = 1 AND IsCurrent = 1 AND IsDeleted = 0;
GO

EXEC sys.sp_addextendedproperty
    @name = N'MS_Description', @value = N'The Organization domain -- names the implementation that holds each Organization.',
    @level0type = N'SCHEMA', @level0name = N'tenant',
    @level1type = N'TABLE',  @level1name = N'Organization';
GO
