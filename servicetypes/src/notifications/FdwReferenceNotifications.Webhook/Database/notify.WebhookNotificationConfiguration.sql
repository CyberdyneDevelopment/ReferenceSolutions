CREATE TABLE notify.WebhookNotificationConfiguration
    (
         RowId              INT IDENTITY(1,1) NOT NULL
        ,Id                 UNIQUEIDENTIFIER   NOT NULL
        ,NotificationRowId  INT                NOT NULL
        ,Url                VARCHAR(500)      NULL
        ,Method             VARCHAR(50)       NOT NULL
        ,ContentType        VARCHAR(200)      NOT NULL
        ,PayloadTemplate    VARCHAR(MAX)      NULL
        ,RetryCount         INT                NOT NULL
        ,TimeoutSeconds     INT                NOT NULL
        ,TenantId              UNIQUEIDENTIFIER   NOT NULL DEFAULT (COALESCE(CAST(SESSION_CONTEXT(N'TenantId') AS UNIQUEIDENTIFIER), 'EEEEEEEE-EEEE-EEEE-EEEE-EEEEEEEEEEEE'))
        ,VisibilityGroupId    UNIQUEIDENTIFIER   NULL
        ,IsCurrent          BIT                NOT NULL DEFAULT 1
        ,IsDeleted          BIT                NOT NULL DEFAULT 0
        ,SrcCreateDate      DATETIMEOFFSET     NULL
        ,CreateDate         DATETIMEOFFSET     NOT NULL DEFAULT (sysdatetimeoffset())
        ,CreateBy           VARCHAR(128)      NOT NULL DEFAULT (suser_sname())
        ,CreateOnBehalfOf   VARCHAR(128)      NOT NULL DEFAULT (suser_sname())
        ,ModifyDate         DATETIMEOFFSET     NOT NULL DEFAULT (sysdatetimeoffset())
        ,ModifyBy           VARCHAR(128)      NOT NULL DEFAULT (suser_sname())
        ,ModifyOnBehalfOf   VARCHAR(128)      NOT NULL DEFAULT (suser_sname())
        ,CONSTRAINT FK_WebhookNotificationConfiguration_Notification FOREIGN KEY (NotificationRowId) REFERENCES notify.Notification(RowId)
        ,CONSTRAINT PK_WebhookNotificationConfiguration PRIMARY KEY CLUSTERED (RowId)
    );
GO

-- FDW-9487: the configuration providers read this table by Id under the row filter predicate; without an index leading with it every such read
-- scans the table (scripts/read-key-index-check.py).
CREATE INDEX IX_WebhookNotificationConfiguration_Id
    ON notify.WebhookNotificationConfiguration(Id);
GO

CREATE INDEX IX_WebhookNotificationConfiguration_IsCurrent
    ON notify.WebhookNotificationConfiguration(IsCurrent);
GO

CREATE INDEX IX_WebhookNotificationConfiguration_IsDeleted
    ON notify.WebhookNotificationConfiguration(IsDeleted);
GO

CREATE INDEX IX_WebhookNotificationConfiguration_NotificationRowId
    ON notify.WebhookNotificationConfiguration(NotificationRowId);
GO

CREATE UNIQUE INDEX UX_WebhookNotificationConfiguration_NotificationRowId_Current
    ON notify.WebhookNotificationConfiguration(NotificationRowId)
    WHERE IsCurrent = 1;
GO

CREATE INDEX IX_WebhookNotificationConfiguration_TenantId
    ON notify.WebhookNotificationConfiguration(TenantId);
GO
