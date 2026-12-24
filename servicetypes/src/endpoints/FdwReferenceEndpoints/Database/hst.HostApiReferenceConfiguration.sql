CREATE TABLE hst.HostApiReferenceConfiguration
    (
         RowId               INT IDENTITY(1,1) NOT NULL
        ,ApiReferenceId      UNIQUEIDENTIFIER  NOT NULL
        ,ApiReferenceRowId   INT               NOT NULL
        ,RoutePath            VARCHAR(1000)     NOT NULL
        ,FallbackFontFamilyMono VARCHAR(1000)   NOT NULL
        ,FallbackBorderRadius INT               NOT NULL DEFAULT 0
        ,FallbackThemeName    VARCHAR(1000)     NOT NULL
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
        ,CONSTRAINT FK_HostApiReferenceConfiguration_ApiReference FOREIGN KEY (ApiReferenceRowId) REFERENCES hst.ApiReference(RowId)
        ,CONSTRAINT PK_HostApiReferenceConfiguration PRIMARY KEY CLUSTERED (RowId)
    );
GO

CREATE INDEX IX_HostApiReferenceConfiguration_ApiReferenceId
    ON hst.HostApiReferenceConfiguration(ApiReferenceId);
GO
CREATE INDEX IX_HostApiReferenceConfiguration_IsCurrent ON hst.HostApiReferenceConfiguration(IsCurrent);
GO

-- FDW-10108: a configuration write closes, deletes or claims this table's rows by ApiReferenceRowId with a forced seek that only the key is open to. An index filtered on
-- IsCurrent = 1 does not serve it; without this one the write fails (Msg 8622) (scripts/read-key-index-check.py, write keys).
CREATE INDEX IX_HostApiReferenceConfiguration_ApiReferenceRowId
    ON hst.HostApiReferenceConfiguration(ApiReferenceRowId);
GO

EXEC sys.sp_addextendedproperty
    @name = N'MS_Description', @value = N'The host implementation of the ApiReference domain: where the host root redirects (RoutePath), and the theme fallbacks its API reference pages use. Each page''s own route and OpenAPI document are declared with the page (FDW-919).',
    @level0type = N'SCHEMA', @level0name = N'hst',
    @level1type = N'TABLE',  @level1name = N'HostApiReferenceConfiguration';
GO
