CREATE TABLE hst.ResponseBufferingExcludePathPrefix
    (
         RowId               INT IDENTITY(1,1) NOT NULL
        ,HostResponseBufferingConfigurationId              UNIQUEIDENTIFIER   NOT NULL
        ,HostResponseBufferingConfigurationRowId           INT   NOT NULL
        ,[Name]              VARCHAR(200)      NOT NULL
        ,[Value]             VARCHAR(1000)     NULL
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
        ,CONSTRAINT FK_ResponseBufferingExcludePathPrefix_HostResponseBufferingConfiguration FOREIGN KEY (HostResponseBufferingConfigurationRowId) REFERENCES hst.HostResponseBufferingConfiguration(RowId)
        ,CONSTRAINT PK_ResponseBufferingExcludePathPrefix PRIMARY KEY CLUSTERED (RowId)
    );
GO

CREATE INDEX IX_ResponseBufferingExcludePathPrefix_HostResponseBufferingConfigurationId ON hst.ResponseBufferingExcludePathPrefix(HostResponseBufferingConfigurationId);
GO
CREATE INDEX IX_ResponseBufferingExcludePathPrefix_IsCurrent ON hst.ResponseBufferingExcludePathPrefix(IsCurrent);
GO

-- FDW-10108: a configuration write closes, deletes or claims this table's rows by HostResponseBufferingConfigurationRowId with a forced seek that only the key is open to. An index filtered on
-- IsCurrent = 1 does not serve it; without this one the write fails (Msg 8622) (scripts/read-key-index-check.py, write keys).
CREATE INDEX IX_ResponseBufferingExcludePathPrefix_HostResponseBufferingConfigurationRowId
    ON hst.ResponseBufferingExcludePathPrefix(HostResponseBufferingConfigurationRowId);
GO

EXEC sys.sp_addextendedproperty
    @name = N'MS_Description', @value = N'One path prefix excluded from response buffering.',
    @level0type = N'SCHEMA', @level0name = N'hst',
    @level1type = N'TABLE',  @level1name = N'ResponseBufferingExcludePathPrefix';
GO
