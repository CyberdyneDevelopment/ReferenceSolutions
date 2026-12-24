CREATE TABLE hst.HostResponseStreamingConfiguration
    (
         RowId               INT IDENTITY(1,1) NOT NULL
        ,ResponseStreamingId UNIQUEIDENTIFIER  NOT NULL
        ,ResponseStreamingRowId INT               NOT NULL
        ,MaxRows             BIGINT            NOT NULL
        ,MaxConcurrentStreams INT              NOT NULL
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
        ,CONSTRAINT FK_HostResponseStreamingConfiguration_ResponseStreaming FOREIGN KEY (ResponseStreamingRowId) REFERENCES hst.ResponseStreaming(RowId)
        ,CONSTRAINT PK_HostResponseStreamingConfiguration PRIMARY KEY CLUSTERED (RowId)
    );
GO

CREATE INDEX IX_HostResponseStreamingConfiguration_ResponseStreamingId
    ON hst.HostResponseStreamingConfiguration(ResponseStreamingId);
GO
CREATE INDEX IX_HostResponseStreamingConfiguration_IsCurrent ON hst.HostResponseStreamingConfiguration(IsCurrent);
GO

-- FDW-10108: a configuration write closes, deletes or claims this table's rows by ResponseStreamingRowId with a forced seek that only the key is open to. An index filtered on
-- IsCurrent = 1 does not serve it; without this one the write fails (Msg 8622) (scripts/read-key-index-check.py, write keys).
CREATE INDEX IX_HostResponseStreamingConfiguration_ResponseStreamingRowId
    ON hst.HostResponseStreamingConfiguration(ResponseStreamingRowId);
GO

EXEC sys.sp_addextendedproperty
    @name = N'MS_Description', @value = N'The host implementation of the ResponseStreaming domain: The row ceiling and concurrent-stream limit every streaming endpoint on a host runs under.',
    @level0type = N'SCHEMA', @level0name = N'hst',
    @level1type = N'TABLE',  @level1name = N'HostResponseStreamingConfiguration';
GO
