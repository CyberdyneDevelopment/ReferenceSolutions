-- The ForeignAuthority domain: Id, Name, Domain and Implementation. Everything a ForeignAuthority is lives on
-- auth.ForeignAuthorityConfiguration, reached through this row.
CREATE TABLE auth.ForeignAuthority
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
        ,CONSTRAINT PK_ForeignAuthority PRIMARY KEY CLUSTERED (RowId)
    );
GO

CREATE INDEX IX_ForeignAuthority_Id
    ON auth.ForeignAuthority(Id);
GO

CREATE INDEX IX_ForeignAuthority_IsCurrent
    ON auth.ForeignAuthority(IsCurrent);
GO

CREATE INDEX IX_ForeignAuthority_IsDeleted
    ON auth.ForeignAuthority(IsDeleted);
GO

CREATE UNIQUE INDEX UX_ForeignAuthority_Name_Current
    ON auth.ForeignAuthority([Name])
    WHERE IsCurrent = 1 AND IsDeleted = 0;
GO

CREATE UNIQUE INDEX UX_ForeignAuthority_Id_Current
    ON auth.ForeignAuthority(Id)
    WHERE IsCurrent = 1;
GO


EXEC sys.sp_addextendedproperty
    @name = N'MS_Description', @value = N'The ForeignAuthority domain -- names the implementation that holds each ForeignAuthority.',
    @level0type = N'SCHEMA', @level0name = N'auth',
    @level1type = N'TABLE',  @level1name = N'ForeignAuthority';
GO
