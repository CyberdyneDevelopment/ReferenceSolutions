-- The OidcAuthority implementation's key/value properties: the values of its ClientAuthenticationType, same shape as conn.MsSqlConnectionProperty --
-- For ClientAuthenticationType 'ClientSecret' the properties are SecretManagerName (the secret manager that holds the client secret) and SecretKeyName (the key within it). 'None' carries no properties.
CREATE TABLE auth.OidcAuthorityProperty
    (
         RowId                  INT IDENTITY(1,1) NOT NULL
        ,OidcAuthorityConfigurationRowId   INT    NOT NULL
        ,Name                   VARCHAR(400)      NOT NULL
        ,Value                  VARCHAR(4000)     NULL
        ,TenantId               UNIQUEIDENTIFIER   NOT NULL DEFAULT (COALESCE(CAST(SESSION_CONTEXT(N'TenantId') AS UNIQUEIDENTIFIER), 'EEEEEEEE-EEEE-EEEE-EEEE-EEEEEEEEEEEE'))
        ,VisibilityGroupId      UNIQUEIDENTIFIER   NULL
        ,IsCurrent              BIT                NOT NULL DEFAULT 1
        ,IsDeleted              BIT                NOT NULL DEFAULT 0
        ,SrcCreateDate          DATETIMEOFFSET     NULL
        ,CreateDate             DATETIMEOFFSET     NOT NULL DEFAULT (sysdatetimeoffset())
        ,CreateBy               VARCHAR(256)      NOT NULL DEFAULT (suser_sname())
        ,CreateOnBehalfOf       VARCHAR(256)      NOT NULL DEFAULT (suser_sname())
        ,ModifyDate             DATETIMEOFFSET     NOT NULL DEFAULT (sysdatetimeoffset())
        ,ModifyBy               VARCHAR(256)      NOT NULL DEFAULT (suser_sname())
        ,ModifyOnBehalfOf       VARCHAR(256)      NOT NULL DEFAULT (suser_sname())
        ,CONSTRAINT PK_OidcAuthorityProperty PRIMARY KEY CLUSTERED (RowId)
        ,CONSTRAINT FK_OidcAuthorityProperty_OidcAuthorityConfiguration FOREIGN KEY (OidcAuthorityConfigurationRowId) REFERENCES auth.OidcAuthorityConfiguration(RowId)
    );
GO

CREATE INDEX IX_OidcAuthorityProperty_OidcAuthorityConfigurationRowId
    ON auth.OidcAuthorityProperty(OidcAuthorityConfigurationRowId);
GO

CREATE INDEX IX_OidcAuthorityProperty_Name
    ON auth.OidcAuthorityProperty(Name);
GO

CREATE INDEX IX_OidcAuthorityProperty_IsCurrent
    ON auth.OidcAuthorityProperty(IsCurrent);
GO

CREATE INDEX IX_OidcAuthorityProperty_IsDeleted
    ON auth.OidcAuthorityProperty(IsDeleted);
GO

CREATE INDEX IX_OidcAuthorityProperty_TenantId
    ON auth.OidcAuthorityProperty(TenantId);
GO

CREATE UNIQUE INDEX UX_OidcAuthorityProperty_OidcAuthorityConfigurationRowId_Name_Current
    ON auth.OidcAuthorityProperty(OidcAuthorityConfigurationRowId, Name)
    WHERE IsCurrent = 1 AND IsDeleted = 0;
GO


EXEC sys.sp_addextendedproperty
    @name = N'MS_Description', @value = N'The values of an OidcAuthorityConfiguration''s ClientAuthenticationType, one row per property, read the way a connection reads its authentication properties (conn.MsSqlConnectionProperty). ClientAuthenticationType ClientSecret reads SecretManagerName (the secret manager holding the client secret) and SecretKeyName (the key within that manager); both name where the secret lives and are never the secret itself. ClientAuthenticationType None (a public client, PKCE only) has no rows. Only one current row may exist per configuration and Name.',
    @level0type = N'SCHEMA', @level0name = N'auth',
    @level1type = N'TABLE',  @level1name = N'OidcAuthorityProperty';
GO
