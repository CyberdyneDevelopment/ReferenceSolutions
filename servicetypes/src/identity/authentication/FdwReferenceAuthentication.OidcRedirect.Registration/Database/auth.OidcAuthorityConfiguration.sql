-- The OidcAuthority implementation: everything a OidcAuthority carries. Reached only through its domain row --
-- OidcAuthorityRowId is the foreign key to the domain row; the implementation carries no Id of its own.
CREATE TABLE auth.OidcAuthorityConfiguration
    (
         RowId               INT IDENTITY(1,1) NOT NULL
        ,OidcAuthorityRowId     INT                NOT NULL
        ,Issuer                 VARCHAR(500)      NOT NULL
        ,AuthorizationEndpoint  VARCHAR(500)      NOT NULL
        ,TokenEndpoint          VARCHAR(500)      NOT NULL
        ,JwksUri                VARCHAR(500)      NOT NULL
        ,ClientId               VARCHAR(256)      NOT NULL
        ,ClientAuthenticationType VARCHAR(50)     NOT NULL DEFAULT 'None'
        ,RedirectUri            VARCHAR(500)      NOT NULL
        ,Scopes                 VARCHAR(500)      NOT NULL
        ,SubjectClaim           VARCHAR(100)      NOT NULL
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
        -- FDW-5730: where the callback address comes from. Declared last because the migration appends them, so an upgraded
        -- database and a created one have the same column order and the dacpac plan is a plain ADD COLUMN. No DEFAULT.
        ,RedirectAddressSource  VARCHAR(50)       NULL
        ,AllowedRedirectOrigins VARCHAR(2000)     NULL
        ,CONSTRAINT FK_OidcAuthorityConfiguration_OidcAuthority FOREIGN KEY (OidcAuthorityRowId) REFERENCES auth.OidcAuthority(RowId)
        ,CONSTRAINT PK_OidcAuthorityConfiguration PRIMARY KEY CLUSTERED (RowId)
    );
GO

CREATE INDEX IX_OidcAuthorityConfiguration_IsCurrent
    ON auth.OidcAuthorityConfiguration(IsCurrent);
GO

CREATE INDEX IX_OidcAuthorityConfiguration_IsDeleted
    ON auth.OidcAuthorityConfiguration(IsDeleted);
GO

CREATE UNIQUE INDEX UX_OidcAuthorityConfiguration_OidcAuthorityRowId_Current
    ON auth.OidcAuthorityConfiguration(OidcAuthorityRowId)
    WHERE IsCurrent = 1;
GO

-- FDW-10108: a configuration write closes, deletes or claims this table's rows by OidcAuthorityRowId with a forced seek that only the key is open to. An index filtered on
-- IsCurrent = 1 does not serve it; without this one the write fails (Msg 8622) (scripts/read-key-index-check.py, write keys).
CREATE INDEX IX_OidcAuthorityConfiguration_OidcAuthorityRowId
    ON auth.OidcAuthorityConfiguration(OidcAuthorityRowId);
GO


EXEC sys.sp_addextendedproperty
    @name = N'MS_Description', @value = N'Configuration for the OidcRedirect authentication step (ReferenceAuthentication.OidcRedirect, reference-servicetypes): a remote OIDC provider this host itself performs the authorization-code redirect against (POST /auth/oidc/redirect / GET /auth/oidc/callback), as opposed to ForeignAuthority, which verifies a token some other party already obtained. Issuer/AuthorizationEndpoint/TokenEndpoint/JwksUri come from the provider''s own discovery document -- copy them verbatim, since IssuerSchemeSelector-style ordinal matching means a retyped trailing slash silently breaks validation. ClientId/ClientAuthenticationType/RedirectUri/Scopes are what this host presents to the provider -- ClientAuthenticationType names the authentication type this host proves its client identity with at the token endpoint, stored the way a connection stores its authentication (a type here, its values as rows in auth.OidcAuthorityProperty): None is a public client (PKCE only, no secret), ClientSecret is a client secret read from a secret manager, whose SecretManagerName and SecretKeyName properties name the manager and the key that hold it, never the secret itself; SubjectClaim/ValidAudiences/ValidAlgorithms/AssertableMethods/ClockSkewSeconds govern how the returned token is checked, same as ForeignAuthority. Name is what a flow''s OidcRedirect step configuration selects by, and Issuer is what a sec.ExternalIdentityProvisionerBinding.ProviderName row should copy verbatim to select a JIT provisioner for subjects proven against this authority -- that binding matches on the free-string issuer, not a foreign key to this table.',
    @level0type = N'SCHEMA', @level0name = N'auth',
    @level1type = N'TABLE',  @level1name = N'OidcAuthorityConfiguration';
GO

-- FDW-5730: where the callback address comes from. No DEFAULT on either column: a row that names no source is
-- refused by the reader with its own message, never read as a fixed address.
EXEC sys.sp_addextendedproperty
    @name = N'MS_Description', @value = N'Where the callback address sent to the provider comes from (FDW-5730), naming an option of OidcRedirectAddressSources (Fdw.Services.Authentication): RequestHost is the scheme and host of the sign-in request as the host''s forwarded-headers middleware reports them, joined to the callback path RedirectUri gives (the path alone, or the path of an absolute http(s) address whose origin must be listed but is not used, so a row shared by A/B slots keeps the absolute address an older build reads), and refused unless that origin is listed in AllowedRedirectOrigins, so a sign-in on an A/B slot''s staging hostname returns to that slot; FixedAddress is RedirectUri as an absolute address, the same for every request. NULL is refused, never read as either.',
    @level0type = N'SCHEMA', @level0name = N'auth',
    @level1type = N'TABLE',  @level1name = N'OidcAuthorityConfiguration',
    @level2type = N'COLUMN', @level2name = N'RedirectAddressSource';
GO

EXEC sys.sp_addextendedproperty
    @name = N'MS_Description', @value = N'The origins (scheme://host[:port], comma separated, no path and no wildcard) a RequestHost callback may be built on (FDW-5730). Every origin listed here, joined to RedirectUri, must also be a redirect URI registered with the provider, which matches it exactly. Stated only with RedirectAddressSource RequestHost; refused beside FixedAddress, which does not read it.',
    @level0type = N'SCHEMA', @level0name = N'auth',
    @level1type = N'TABLE',  @level1name = N'OidcAuthorityConfiguration',
    @level2type = N'COLUMN', @level2name = N'AllowedRedirectOrigins';
GO
