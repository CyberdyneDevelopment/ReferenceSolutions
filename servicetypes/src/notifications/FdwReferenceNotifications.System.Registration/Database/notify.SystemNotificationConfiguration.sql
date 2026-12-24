CREATE TABLE notify.SystemNotificationConfiguration
    (
         RowId               INT IDENTITY(1,1) NOT NULL
        ,Id                  UNIQUEIDENTIFIER   NOT NULL
        ,NotificationRowId  INT                NOT NULL
        ,DefaultSeverity     VARCHAR(50)       NOT NULL
        ,DefaultMessageType  VARCHAR(50)       NOT NULL
        ,TenantId              UNIQUEIDENTIFIER   NOT NULL DEFAULT (COALESCE(CAST(SESSION_CONTEXT(N'TenantId') AS UNIQUEIDENTIFIER), 'EEEEEEEE-EEEE-EEEE-EEEE-EEEEEEEEEEEE'))
        ,VisibilityGroupId    UNIQUEIDENTIFIER   NULL
        ,IsCurrent           BIT                NOT NULL DEFAULT 1
        ,IsDeleted           BIT                NOT NULL DEFAULT 0
        ,SrcCreateDate       DATETIMEOFFSET     NULL
        ,CreateDate          DATETIMEOFFSET     NOT NULL DEFAULT (sysdatetimeoffset())
        ,CreateBy            VARCHAR(128)      NOT NULL DEFAULT (suser_sname())
        ,CreateOnBehalfOf    VARCHAR(128)      NOT NULL DEFAULT (suser_sname())
        ,ModifyDate          DATETIMEOFFSET     NOT NULL DEFAULT (sysdatetimeoffset())
        ,ModifyBy            VARCHAR(128)      NOT NULL DEFAULT (suser_sname())
        ,ModifyOnBehalfOf    VARCHAR(128)      NOT NULL DEFAULT (suser_sname())
        ,CONSTRAINT FK_SystemNotificationConfiguration_Notification FOREIGN KEY (NotificationRowId) REFERENCES notify.Notification(RowId)
        ,CONSTRAINT PK_SystemNotificationConfiguration PRIMARY KEY CLUSTERED (RowId)
    );
GO

-- FDW-9487: the configuration providers read this table by Id under the row filter predicate; without an index leading with it every such read
-- scans the table (scripts/read-key-index-check.py).
CREATE INDEX IX_SystemNotificationConfiguration_Id
    ON notify.SystemNotificationConfiguration(Id);
GO

CREATE UNIQUE INDEX UX_SystemNotificationConfiguration_NotificationRowId_Current
    ON notify.SystemNotificationConfiguration(NotificationRowId)
    WHERE IsCurrent = 1;
GO

EXEC sp_addextendedproperty @name = N'MS_Description', @value = N'System notification configuration - child of notify.Notification for in-app message delivery', @level0type = N'SCHEMA', @level0name = N'notify', @level1type = N'TABLE', @level1name = N'SystemNotificationConfiguration';
GO

CREATE INDEX IX_SystemNotificationConfiguration_TenantId
    ON notify.SystemNotificationConfiguration(TenantId);
GO

-- FDW-10108: a configuration write closes, deletes or claims this table's rows by NotificationRowId with a forced seek that only the key is open to. An index filtered on
-- IsCurrent = 1 does not serve it; without this one the write fails (Msg 8622) (scripts/read-key-index-check.py, write keys).
CREATE INDEX IX_SystemNotificationConfiguration_NotificationRowId
    ON notify.SystemNotificationConfiguration(NotificationRowId);
GO
