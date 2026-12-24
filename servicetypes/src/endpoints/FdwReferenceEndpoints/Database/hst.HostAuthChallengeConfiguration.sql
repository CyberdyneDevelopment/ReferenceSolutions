CREATE TABLE hst.HostAuthChallengeConfiguration
    (
         RowId               INT IDENTITY(1,1) NOT NULL
        ,AuthChallengeId     UNIQUEIDENTIFIER  NOT NULL
        ,AuthChallengeRowId  INT               NOT NULL
        ,UnauthorizedCode    VARCHAR(1000)     NOT NULL
        ,UnauthorizedMessage VARCHAR(1000)     NOT NULL
        ,ForbiddenCode       VARCHAR(1000)     NOT NULL
        ,ForbiddenMessage    VARCHAR(1000)     NOT NULL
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
        ,CONSTRAINT FK_HostAuthChallengeConfiguration_AuthChallenge FOREIGN KEY (AuthChallengeRowId) REFERENCES hst.AuthChallenge(RowId)
        ,CONSTRAINT PK_HostAuthChallengeConfiguration PRIMARY KEY CLUSTERED (RowId)
    );
GO

CREATE INDEX IX_HostAuthChallengeConfiguration_AuthChallengeId
    ON hst.HostAuthChallengeConfiguration(AuthChallengeId);
GO
CREATE INDEX IX_HostAuthChallengeConfiguration_IsCurrent ON hst.HostAuthChallengeConfiguration(IsCurrent);
GO

-- FDW-10108: a configuration write closes, deletes or claims this table's rows by AuthChallengeRowId with a forced seek that only the key is open to. An index filtered on
-- IsCurrent = 1 does not serve it; without this one the write fails (Msg 8622) (scripts/read-key-index-check.py, write keys).
CREATE INDEX IX_HostAuthChallengeConfiguration_AuthChallengeRowId
    ON hst.HostAuthChallengeConfiguration(AuthChallengeRowId);
GO

EXEC sys.sp_addextendedproperty
    @name = N'MS_Description', @value = N'The host implementation of the AuthChallenge domain: What this endpoint surface says when it refuses a caller with a bare 401 or 403.',
    @level0type = N'SCHEMA', @level0name = N'hst',
    @level1type = N'TABLE',  @level1name = N'HostAuthChallengeConfiguration';
GO
