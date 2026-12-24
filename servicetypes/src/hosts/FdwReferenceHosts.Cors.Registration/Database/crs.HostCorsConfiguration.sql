CREATE TABLE crs.HostCorsConfiguration
    (
         RowId               INT IDENTITY(1,1) NOT NULL
        ,Id                  UNIQUEIDENTIFIER  NOT NULL
        ,CorsId              UNIQUEIDENTIFIER  NOT NULL
        ,CorsRowId           INT               NOT NULL
        ,Enabled             BIT               NOT NULL DEFAULT 0
        ,AllowCredentials    BIT               NOT NULL DEFAULT 0
        ,PreflightMaxAgeSeconds INT               NOT NULL DEFAULT 0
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
        ,CONSTRAINT FK_HostCorsConfiguration_Cors FOREIGN KEY (CorsRowId) REFERENCES crs.Cors(RowId)
        ,CONSTRAINT PK_HostCorsConfiguration PRIMARY KEY CLUSTERED (RowId)
    );
GO

CREATE INDEX IX_HostCorsConfiguration_CorsId
    ON crs.HostCorsConfiguration(CorsId);
GO
CREATE INDEX IX_HostCorsConfiguration_IsCurrent ON crs.HostCorsConfiguration(IsCurrent);
GO

-- FDW-10108: a configuration write closes, deletes or claims this table's rows by Id with a forced seek that only the key is open to. An index filtered on
-- IsCurrent = 1 does not serve it; without this one the write fails (Msg 8622) (scripts/read-key-index-check.py, write keys).
CREATE INDEX IX_HostCorsConfiguration_Id
    ON crs.HostCorsConfiguration(Id);
GO

-- FDW-10108: a configuration write closes, deletes or claims this table's rows by CorsRowId with a forced seek that only the key is open to. An index filtered on
-- IsCurrent = 1 does not serve it; without this one the write fails (Msg 8622) (scripts/read-key-index-check.py, write keys).
CREATE INDEX IX_HostCorsConfiguration_CorsRowId
    ON crs.HostCorsConfiguration(CorsRowId);
GO

EXEC sys.sp_addextendedproperty
    @name = N'MS_Description', @value = N'The host implementation of the CORS domain: the policy a host applies to inbound requests.',
    @level0type = N'SCHEMA', @level0name = N'crs',
    @level1type = N'TABLE',  @level1name = N'HostCorsConfiguration';
GO
