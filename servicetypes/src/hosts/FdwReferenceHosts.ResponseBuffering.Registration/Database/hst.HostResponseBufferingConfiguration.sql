CREATE TABLE hst.HostResponseBufferingConfiguration
    (
         RowId               INT IDENTITY(1,1) NOT NULL
        ,Id                  UNIQUEIDENTIFIER  NOT NULL
        ,ResponseBufferingId UNIQUEIDENTIFIER  NOT NULL
        ,ResponseBufferingRowId INT               NOT NULL
        ,Enabled             BIT               NOT NULL DEFAULT 0
        ,MaxBufferBytes      INT               NOT NULL DEFAULT 0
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
        ,CONSTRAINT FK_HostResponseBufferingConfiguration_ResponseBuffering FOREIGN KEY (ResponseBufferingRowId) REFERENCES hst.ResponseBuffering(RowId)
        ,CONSTRAINT PK_HostResponseBufferingConfiguration PRIMARY KEY CLUSTERED (RowId)
    );
GO

CREATE INDEX IX_HostResponseBufferingConfiguration_ResponseBufferingId
    ON hst.HostResponseBufferingConfiguration(ResponseBufferingId);
GO
CREATE INDEX IX_HostResponseBufferingConfiguration_IsCurrent ON hst.HostResponseBufferingConfiguration(IsCurrent);
GO

-- FDW-10108: a configuration write closes, deletes or claims this table's rows by Id with a forced seek that only the key is open to. An index filtered on
-- IsCurrent = 1 does not serve it; without this one the write fails (Msg 8622) (scripts/read-key-index-check.py, write keys).
CREATE INDEX IX_HostResponseBufferingConfiguration_Id
    ON hst.HostResponseBufferingConfiguration(Id);
GO

-- FDW-10108: a configuration write closes, deletes or claims this table's rows by ResponseBufferingRowId with a forced seek that only the key is open to. An index filtered on
-- IsCurrent = 1 does not serve it; without this one the write fails (Msg 8622) (scripts/read-key-index-check.py, write keys).
CREATE INDEX IX_HostResponseBufferingConfiguration_ResponseBufferingRowId
    ON hst.HostResponseBufferingConfiguration(ResponseBufferingRowId);
GO

EXEC sys.sp_addextendedproperty
    @name = N'MS_Description', @value = N'The host implementation of the ResponseBuffering domain: Whether a host buffers responses, and how large a buffer it allows.',
    @level0type = N'SCHEMA', @level0name = N'hst',
    @level1type = N'TABLE',  @level1name = N'HostResponseBufferingConfiguration';
GO
