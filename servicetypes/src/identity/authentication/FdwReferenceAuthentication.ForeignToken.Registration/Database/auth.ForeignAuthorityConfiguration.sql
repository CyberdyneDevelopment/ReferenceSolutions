-- The ForeignAuthority implementation: everything a ForeignAuthority carries. Reached only through its domain row --
-- ForeignAuthorityRowId is the foreign key to the domain row; the implementation carries no Id of its own.
CREATE TABLE auth.ForeignAuthorityConfiguration
    (
         RowId               INT IDENTITY(1,1) NOT NULL
        ,Id                  UNIQUEIDENTIFIER   NOT NULL
        ,ForeignAuthorityRowId  INT                NOT NULL
        ,Issuer                 VARCHAR(500)      NOT NULL
        ,JwksUri                VARCHAR(500)      NOT NULL
        ,ValidAudiences         VARCHAR(1000)     NOT NULL
        ,ValidAlgorithms        VARCHAR(500)      NOT NULL
        ,AssertableMethods      VARCHAR(500)      NULL
        ,ClockSkewSeconds       INT               NOT NULL DEFAULT 30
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
        ,CONSTRAINT FK_ForeignAuthorityConfiguration_ForeignAuthority FOREIGN KEY (ForeignAuthorityRowId) REFERENCES auth.ForeignAuthority(RowId)
        ,CONSTRAINT PK_ForeignAuthorityConfiguration PRIMARY KEY CLUSTERED (RowId)
    );
GO

CREATE INDEX IX_ForeignAuthorityConfiguration_IsCurrent
    ON auth.ForeignAuthorityConfiguration(IsCurrent);
GO

CREATE INDEX IX_ForeignAuthorityConfiguration_IsDeleted
    ON auth.ForeignAuthorityConfiguration(IsDeleted);
GO

CREATE UNIQUE INDEX UX_ForeignAuthorityConfiguration_ForeignAuthorityRowId_Current
    ON auth.ForeignAuthorityConfiguration(ForeignAuthorityRowId)
    WHERE IsCurrent = 1;
GO

-- FDW-10108: a configuration write closes, deletes or claims this table's rows by Id with a forced seek that only the key is open to. An index filtered on
-- IsCurrent = 1 does not serve it; without this one the write fails (Msg 8622) (scripts/read-key-index-check.py, write keys).
CREATE INDEX IX_ForeignAuthorityConfiguration_Id
    ON auth.ForeignAuthorityConfiguration(Id);
GO

-- FDW-10108: a configuration write closes, deletes or claims this table's rows by ForeignAuthorityRowId with a forced seek that only the key is open to. An index filtered on
-- IsCurrent = 1 does not serve it; without this one the write fails (Msg 8622) (scripts/read-key-index-check.py, write keys).
CREATE INDEX IX_ForeignAuthorityConfiguration_ForeignAuthorityRowId
    ON auth.ForeignAuthorityConfiguration(ForeignAuthorityRowId);
GO


EXEC sys.sp_addextendedproperty
    @name = N'MS_Description', @value = N'Configuration for the ForeignToken authentication step (ReferenceAuthentication.ForeignToken, reference-servicetypes): a remote OIDC authority whose already-issued tokens this host verifies directly, never mints or redirects for. The caller (a UI, a native app) obtained the token itself; this row is only what is needed to check its signature and claims -- Issuer/JwksUri/ValidAudiences/ValidAlgorithms match what ForeignAuthorityLog validates against, ClockSkewSeconds bounds the exp/nbf tolerance, and AssertableMethods lists which RFC 8176 amr values this authority is trusted to assert. No client id, secret, or redirect URI here -- this host is never a party to how the token was obtained, only to whether it is genuine. Name is what a flow''s ForeignToken step configuration selects by, and Issuer is what a sec.ExternalIdentityProvisionerBinding.ProviderName row should copy verbatim to select a JIT provisioner for subjects proven against this authority.',
    @level0type = N'SCHEMA', @level0name = N'auth',
    @level1type = N'TABLE',  @level1name = N'ForeignAuthorityConfiguration';
GO
