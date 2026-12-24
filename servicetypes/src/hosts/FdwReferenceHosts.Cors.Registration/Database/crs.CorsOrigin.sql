CREATE TABLE crs.CorsOrigin
    (
         RowId               INT IDENTITY(1,1) NOT NULL
        ,Id                  UNIQUEIDENTIFIER  NOT NULL
        ,HostCorsConfigurationId          UNIQUEIDENTIFIER  NOT NULL
        ,HostCorsConfigurationRowId       INT               NOT NULL
        ,Origin              VARCHAR(1000)     NOT NULL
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
        ,CONSTRAINT FK_CorsOrigin_HostCorsConfiguration FOREIGN KEY (HostCorsConfigurationRowId) REFERENCES crs.HostCorsConfiguration(RowId)
        ,CONSTRAINT PK_CorsOrigin PRIMARY KEY CLUSTERED (RowId)
    );
GO

CREATE INDEX IX_CorsOrigin_HostCorsConfigurationId
    ON crs.CorsOrigin(HostCorsConfigurationId);
GO
CREATE INDEX IX_CorsOrigin_IsCurrent ON crs.CorsOrigin(IsCurrent);
GO

-- FDW-10108: a configuration write closes, deletes or claims this table's rows by Id with a forced seek that only the key is open to. An index filtered on
-- IsCurrent = 1 does not serve it; without this one the write fails (Msg 8622) (scripts/read-key-index-check.py, write keys).
CREATE INDEX IX_CorsOrigin_Id
    ON crs.CorsOrigin(Id);
GO

-- FDW-10108: a configuration write closes, deletes or claims this table's rows by HostCorsConfigurationRowId with a forced seek that only the key is open to. An index filtered on
-- IsCurrent = 1 does not serve it; without this one the write fails (Msg 8622) (scripts/read-key-index-check.py, write keys).
CREATE INDEX IX_CorsOrigin_HostCorsConfigurationRowId
    ON crs.CorsOrigin(HostCorsConfigurationRowId);
GO

EXEC sys.sp_addextendedproperty
    @name = N'MS_Description', @value = N'An origin the CORS policy permits.',
    @level0type = N'SCHEMA', @level0name = N'crs',
    @level1type = N'TABLE',  @level1name = N'CorsOrigin';
GO
