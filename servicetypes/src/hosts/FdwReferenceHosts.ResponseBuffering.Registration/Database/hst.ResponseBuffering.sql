CREATE TABLE hst.ResponseBuffering
    (
         RowId               INT IDENTITY(1,1) NOT NULL
        ,Id                  UNIQUEIDENTIFIER  NOT NULL
        ,[Name]              VARCHAR(1000)     NOT NULL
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
        ,CONSTRAINT PK_ResponseBuffering PRIMARY KEY CLUSTERED (RowId)
    );
GO

CREATE INDEX IX_ResponseBuffering_Id
    ON hst.ResponseBuffering(Id);
GO
CREATE INDEX IX_ResponseBuffering_IsCurrent ON hst.ResponseBuffering(IsCurrent);
GO

EXEC sys.sp_addextendedproperty
    @name = N'MS_Description', @value = N'The ResponseBuffering domain -- one configured response buffering policy, naming which implementation applies it.',
    @level0type = N'SCHEMA', @level0name = N'hst',
    @level1type = N'TABLE',  @level1name = N'ResponseBuffering';
GO
