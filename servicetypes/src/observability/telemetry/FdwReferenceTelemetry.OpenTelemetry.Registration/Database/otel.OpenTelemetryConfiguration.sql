CREATE TABLE otel.OpenTelemetryConfiguration
    (
         RowId               INT IDENTITY(1,1) NOT NULL
        ,Id                  UNIQUEIDENTIFIER  NOT NULL
        ,TelemetryId         UNIQUEIDENTIFIER  NOT NULL
        ,TelemetryRowId      INT               NOT NULL
        ,ServiceName         VARCHAR(1000)     NOT NULL
        ,TracingEnabled      BIT               NOT NULL DEFAULT 0
        ,MetricsEnabled      BIT               NOT NULL DEFAULT 0
        ,ExportToConsole     BIT               NOT NULL DEFAULT 0
        ,CollectorEndpoint   VARCHAR(1000)     NULL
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
        ,CONSTRAINT FK_OpenTelemetryConfiguration_Telemetry FOREIGN KEY (TelemetryRowId) REFERENCES otel.Telemetry(RowId)
        ,CONSTRAINT PK_OpenTelemetryConfiguration PRIMARY KEY CLUSTERED (RowId)
    );
GO

CREATE INDEX IX_OpenTelemetryConfiguration_TelemetryId
    ON otel.OpenTelemetryConfiguration(TelemetryId);
GO
CREATE INDEX IX_OpenTelemetryConfiguration_IsCurrent ON otel.OpenTelemetryConfiguration(IsCurrent);
GO

-- FDW-10108: a configuration write closes, deletes or claims this table's rows by Id with a forced seek that only the key is open to. An index filtered on
-- IsCurrent = 1 does not serve it; without this one the write fails (Msg 8622) (scripts/read-key-index-check.py, write keys).
CREATE INDEX IX_OpenTelemetryConfiguration_Id
    ON otel.OpenTelemetryConfiguration(Id);
GO

-- FDW-10108: a configuration write closes, deletes or claims this table's rows by TelemetryRowId with a forced seek that only the key is open to. An index filtered on
-- IsCurrent = 1 does not serve it; without this one the write fails (Msg 8622) (scripts/read-key-index-check.py, write keys).
CREATE INDEX IX_OpenTelemetryConfiguration_TelemetryRowId
    ON otel.OpenTelemetryConfiguration(TelemetryRowId);
GO

EXEC sys.sp_addextendedproperty
    @name = N'MS_Description', @value = N'The OpenTelemetry implementation of the telemetry domain.',
    @level0type = N'SCHEMA', @level0name = N'otel',
    @level1type = N'TABLE',  @level1name = N'OpenTelemetryConfiguration';
GO
