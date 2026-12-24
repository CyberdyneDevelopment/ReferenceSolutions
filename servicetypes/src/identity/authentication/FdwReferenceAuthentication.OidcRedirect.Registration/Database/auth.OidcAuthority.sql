-- The OidcAuthority domain: Id, Name, Domain and Implementation. Everything a OidcAuthority is lives on
-- auth.OidcAuthorityConfiguration, reached through this row.
CREATE TABLE auth.OidcAuthority
    (
         RowId               INT IDENTITY(1,1) NOT NULL
        ,Id                  UNIQUEIDENTIFIER   NOT NULL
        ,[Name]              VARCHAR(256)      NOT NULL
        ,Domain              VARCHAR(100)      NOT NULL
        ,Implementation      VARCHAR(100)      NOT NULL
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
        ,CONSTRAINT PK_OidcAuthority PRIMARY KEY CLUSTERED (RowId)
    );
GO

CREATE INDEX IX_OidcAuthority_Id
    ON auth.OidcAuthority(Id);
GO

CREATE INDEX IX_OidcAuthority_IsCurrent
    ON auth.OidcAuthority(IsCurrent);
GO

CREATE INDEX IX_OidcAuthority_IsDeleted
    ON auth.OidcAuthority(IsDeleted);
GO

CREATE UNIQUE INDEX UX_OidcAuthority_Name_Current
    ON auth.OidcAuthority([Name])
    WHERE IsCurrent = 1 AND IsDeleted = 0;
GO

CREATE UNIQUE INDEX UX_OidcAuthority_Id_Current
    ON auth.OidcAuthority(Id)
    WHERE IsCurrent = 1;
GO


EXEC sys.sp_addextendedproperty
    @name = N'MS_Description', @value = N'The OidcAuthority domain -- names the implementation that holds each OidcAuthority.',
    @level0type = N'SCHEMA', @level0name = N'auth',
    @level1type = N'TABLE',  @level1name = N'OidcAuthority';
GO
