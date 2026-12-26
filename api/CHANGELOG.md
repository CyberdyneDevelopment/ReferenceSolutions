# Changelog

All notable changes to Reference API will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.12.2] - 2026-12-26

### Changed

- **The host takes the packages of FDW 1.12.2 (FDW-10819).** What changes at its routes:
  - The connection of the platform's own rows (its runs and its messages, `OpsDb` in the seeds) is refused as the connection of a person's data: a route that saves another data store on it, and a data store, data set, pipeline or schema route that uses it, answers `ConnectionHoldsPlatformRows` (`Connections-120004`, 409), for every role. **Upgrade:** give such a data store a connection of its own before this version starts. `scripts/migrations/PurposedConnections-Uses.sql` of the databases repository lists them when the label of that connection is in `Declared`.
  - A notification rule or an Alert policy on a channel that neither its tenant nor the platform has is refused at the save (`ChannelNotInTenant`, `NOTIFICATION-21006`, 400) (FDW-10864).
  - The answers of `execute-ddl` and of the connection test also have `code`, the message code of a refusal or a failure; it is empty after a success (FDW-10899).
  - The host starts, and lists the data stores, when two tenants have a data store of the same name (FDW-10875).

## [1.12.1] - 2026-12-26

### Changed

- **The host takes the packages of FDW 1.12.1 (FDW-10801).** A connection that serves a purpose is refused as a data store's connection: the routes that save a data store on it or read through one answer `ConnectionServesPurpose` (`Connections-120002`, 409), for every role. The connection test, the health checks and the routes of the connection grants use it as before. Before the upgrade, run `scripts/migrations/PurposedConnections-Uses.sql` of the databases repository: it lists the data stores this applies to.

## [1.12.0] - 2026-12-25

### Breaking

- **There is one kind of workspace (FDW-10541, FDW 1.12.0).** `configurationSchema.json` declares `workspace.WorkspaceConfiguration` in place of `DataWorkspaceConfiguration` and `DataDevelopmentWorkspaceConfiguration`, and the new tables `WorkspaceItemType`, `WorkspaceRole`, `WorkspaceRoleRight`, `WorkspaceTemplate`, `WorkspaceTemplateConfiguration`, `WorkspaceTemplateItemType`, `WorkspaceTemplateRole` and `WorkspaceTemplateRoleRight`; `tenant.Organization.DefaultWorkspaceId` is no longer nullable. The host serves `GET /workspace-item-types`, `POST` and `DELETE /workspaces/{Name}/item-types/{ItemType}`, `POST /workspaces/{Name}/roles`, `DELETE /workspaces/{Name}/roles/{Role}`, `GET /workspaces/{Name}/items/{ItemType}`, `GET` and `POST /workspace-templates` and `DELETE /workspace-templates/{Name}`. **Upgrade:** the setting `DefaultWorkspaceType` is now `DefaultWorkspaceTemplate`, and a create request with an unknown field answers 400; run `scripts/migrations/FDW-10540.sql` of the databases repository, then publish the database, before this host starts; a schema that does not declare the new tables stops the host.

## [1.10.0] - 2026-12-22

### Fixed

- **Fixed: every restore failed on a new advisory of YamlDotNet (FDW-10298).** `YamlDotNet` 18.1.2 is pinned, the patched release for GHSA-r5w3-c3gf-w53h (high: deeply nested YAML can exhaust the stack). `FastEndpoints.Swagger` 8.1.0 brings 16.3.0 through NSwag and NJsonSchema.Yaml, and NuGet audit refused it (NU1903).

- **The schema file declares `workflow.EvaluationRule` in the table's column order (FDW-10042).** `PolicyId` and `EvaluationId` come last, `PolicyId` first, as FDW-9504 left them in the databases repository. No field is added, removed or renamed.

### Added

- **The host serves the app routes (FDW-9994).** `GET /apps`, `GET /apps/{Name}`, `POST /apps`, `PATCH /apps/{Name}`, `DELETE /apps/{Name}` and `GET /app-types`, from `FdwReferenceApps.Endpoints`; `configurationSchema.json` declares the `app` tables. **Upgrade:** the database must have the schema `app` (`scripts/migrations/FDW-9993.sql` of the databases repository, or the publish) and the seed the permissions `apps:read` and `apps:write` (`54i-seed-app-permissions.sql` of databases-seed) before this version starts.

- **The host serves the routes over a tenant's apps (FDW-9996).** `GET /tenants/{TenantId}/apps` and `PATCH /tenants/{TenantId}/apps/{App}`; `configurationSchema.json` declares `app.TenantApp`. **Upgrade:** the database must have the table (`scripts/migrations/FDW-9996.sql` of the databases repository, after `FDW-9993.sql`, or the publish) before this version starts.

- **The host serves the routes over an organization's apps and a person's own apps (FDW-9997).** `GET /organizations/{OrganizationId}/apps`, `PATCH /organizations/{OrganizationId}/apps/{App}` and `GET /users/me/apps`; `configurationSchema.json` declares `app.OrganizationAppRemoval`. **Upgrade:** the database must have the table (`scripts/migrations/FDW-9997.sql` of the databases repository, after `FDW-9996.sql`, or the publish) before this version starts.

- **`configurationSchema.json` declares `app.AppResource`, the things in each app (FDW-10000).** No route uses it yet. **Upgrade:** the database must have the table (`scripts/migrations/FDW-10000.sql` of the databases repository, after `FDW-9997.sql`) before this version starts to delete data sets, pipelines, connections or apps.

- **The host serves the data test routes (FDW-9927).** `POST /data-tests/suites/{Name}`, `POST /data-tests/suites/{Name}/runs` and `GET /data-tests/runs/{Id}`, from `FdwReferenceDataTests.Endpoints`; `configurationSchema.json` declares the `testing` tables.

### Changed

- **`configurationSchema.json` declares the organization of a data set, a pipeline and a connection (FDW-9999).** `data.DataSet`, `pipe.Pipeline` and `conn.Connection` have the new last field `OrganizationId`, and `pipe.GraphPipelineConfiguration.OrgId` is removed. **Upgrade:** run `scripts/migrations/FDW-9999.sql` of the databases repository before this version starts; without it every read of these tables fails.

## [1.8.1] - 2026-12-07

No changelog entry was written for this release.

## [1.8.0] - 2026-12-03

### Added

- **The host's schema declares the stored API key details (FDW-9744, FDW-9649).** `configurationSchema.json` declares the table `auth.ApiKeyAuthorizationDetails` (KeyId, AuthorizationDetails, CreateDate, CreateBy) and the column `StatesAuthorizationDetails` (bit, not null) on `auth.AgentKey` and `auth.PersonalAccessToken`. The database change (databases FDW-9649) is published before this host starts: a key that was created with authorization details is read with them, and a key whose marker is set but whose details row is gone is refused.
- **A HashiCorp Vault secret manager states its request timeout (FDW-8562).** `configurationSchema.json` declares `sec.HashiCorpVaultSecretManagerConfiguration.RequestTimeoutSeconds` (nullable). The database change (databases FDW-8562) is published before this host starts. A row that states none now waits 30 seconds for a Vault call, where it waited 100; see the reference-servicetypes changelog.
- **An Azure Key Vault secret manager states where its client secret is (FDW-8561, security).** `configurationSchema.json` declares `sec.AzureKeyVaultSecretManagerConfiguration.ClientSecretManagerName` and `ClientSecretKeyName`. The database change (databases FDW-8561) is published before this host starts. A row that still states `ClientSecret` or `CertificatePassword` is refused; the upgrade steps are in the databases and reference-servicetypes changelogs.

## [Before 1.8.0] (main's Unreleased, never cut into a section)

### Added
- **A copy on a slot reads its databases from its slot file (FDW-8427, FDW-5716).** `configurationSchema.json` names the `PlatformConfiguration` and `AuthDb` databases `${databases__devConfigurationDb}` and `${databases__devAuthDb}`, which the framework resolves from the file `APP_SLOT_FILE` points at (or from an environment variable of that name). Before, both copies of the app opened the same literal databases, so a standby copy used the live ones. **What changes for whoever starts the host:** it must be started with `APP_SLOT_FILE` set (the service manager does it on VM 104) or with `databases__devConfigurationDb` and `databases__devAuthDb` set; with neither, it refuses to start and says which names it needs. There is no default database name. The server and port stay literal in the file.
- The API host serves the on-request pipeline routes that only the ETL host served, relayed to it as the caller (FDW-7486, from the reference-servicetypes proxy package): `GET /etl/answer-requests` and `POST /etl/answer-requests/{Id}/answer` (`pipelines:answer`), `GET /etl/pipeline-runs/{ExecutionId}/stream?after=N&take=M` (`pipelines:read`), `GET` and `POST /etl/pipelines/{PipelineId}/offers` and `DELETE /etl/pipelines/{PipelineId}/offers/{OfferId}` (`pipelines:offer`), and `POST` and `DELETE /etl/pipeline-keys/{Key}/hold` (`pipelines:hold`).

### Changed
- **A host's operational store is read from its server tier, not set in code (FDW-9891, FDW 1.9.0).** `Program.cs` sets no operational store. `server-config/hst/PipelineRuns.json` and `HostPipelineRunsConfiguration.json` state `OpsDb` with `HostsRuns` and `HostsQueuedRuns` false, and `server-config/pipe/PipelineJobDispatch.json` and `PipelineJobDispatchConfiguration.json` state `PipelineJobClient` as the connection pipeline job requests and the ETL relays go to. `sched.ScheduleConfiguration` is declared with its new `DispatchConnectionName` column.
- `configurationSchema.json` declares `usr.UsersConfiguration.AudienceTenantId`, a nullable unique identifier: the tenant a user serves (FDW-8366). There are two rules. **The database:** upgrade it first, because a read that does not choose its own columns selects every declared field, on any FDW pack. That is read from the code and has not been run; the column proof on dev is its first run. **The declaration:** from the FDW pack that carries FDW-8366, a host that declares the users table and not this column does not start (USERS-61004). That check reads only the declaration, never the database.
- The configurationSchema.json declares the Evaluation containers under their new names (FDW-7479, part of the Evaluation change of FDW 1.7.0; FDW-7476, FDW-7478): workflow.Evaluation, EvaluationConfiguration, EvaluationRule, EvaluationRuleNotification, EvaluationFilterGroup, EvaluationFilterCondition and EvaluationParameter, and the link containers of each subject kind (`ThresholdId` is `EvaluationId`). **Breaking: a database that keeps its data must run `FDW-7478.sql` (databases `scripts/migrations`) before this host starts**, or its first read of an Evaluation container fails; the permissions `thresholds:read` and `thresholds:write` are `evaluations:read` and `evaluations:write` (the seed renames them in place, so a role keeps them).

- `configurationSchema.json` no longer declares the `pipe.WaitThreshold` and `pipe.WaitThresholdRule` containers: the thresholds on waiting runs are threshold types now (FDW-3975), and the level routes answer the mode only. The tables stay in ConfigurationDb for one release.
- `configurationSchema.json` declares the `conn.ConnectionDisabled` container (FDW-3951): the connection provider reads the disabled state of a connection through it each time it resolves one, so a host that resolves connections must declare it. The table is in databases (deploy the database before this host).

### Removed
- **The internal tier's six manual route jobs are removed from the CI (FDW-8427).** The create and teardown jobs for the
  `internal-proj` connect, docs and auth routes pointed at slot a's port; app-slot manages those routes now and they follow
  the live slot. The develop tier's route jobs are unchanged.

## [1.4.4] - 2026-10-30

The reference API host for FractalDataWorks 1.4.4: the framework changes it carries are in FractalDataWorks' changelog; this lists what changed in the host. Its `configurationSchema.json` declares the new and changed configuration columns of 1.4.4.

### Breaking

- The promotion API is removed: every `/promotion` route (environments, requests, approve, reject, compare and execute) answers 404, and the promotion tables in the quality schema, their configuration classes and providers, and the hosts' declarations for them are dropped.
- `GET /secret-manager-types` requires the platform administrator and names each type's settings container. The reference API references all six secret manager Registration packages, including the new `FdwReferenceSecretManagers.HashiCorpVault.Registration`.
- `GET /search` and `POST /find` are removed from the API.
- Each pipeline states how many of its runs may run at once (`MaxParallelRuns`, at least 1) and what happens to a run triggered while that many are active (`OverflowBehavior`: `Queue`, the run waits its turn, or `Refuse`, the run ends as failed with reason `RunRefused`.
- Removed with it: `POST /calculation-entities/validate-formula`, `ICalculationApiClient.ValidateFormula` and `GetFunctions`, the Formula step executor, the Fdw.Expressions package, the Formula editor client types and the console's FormulaTokenizer; CALCULATIONS-21024 and CALCULATIONS-21025 are retired.
- Pipeline wait thresholds are new configuration, and every configuration database a host of this version reads must carry it before the host starts: three tables, `pipe.WaitThresholdLevel` (one row per owner that states a level: the server, a pipeline or a schedule, with its mode Inherit, Own or None), `pipe.WaitThreshold` and `pipe.WaitThresholdRule`, declared in every host's `configurationSchema.json`, and the server's level row, which databases-seed writes with mode None (no alert, today's behaviour).
- A pipeline destination states what it writes, as a source does: `targetKind` File writes one file and Files writes one file per value of the destination's split field, each holding only that value's rows, with the required `truncateFirst` deciding whether an existing file is replaced or added to.
- A connection or secret manager that states no command timeout no longer gets 30 seconds from the code or the column: it takes the required server setting `DefaultCommandTimeoutSeconds`, and is not built where neither is present (SETTINGS-62030 to 62033 name it). The SQL Server, PostgreSQL and SQLite connection columns and the SQL Server and SQLite secret manager columns lose their `DEFAULT 30`. A host's bootstrap connections state their own `CommandTimeoutSeconds` in `configurationSchema.json`.

### Added

- A person who belongs to more than one organization marks one as default, and a sign-in issues a token already acting in it.
- A person's dark mode is kept as light, dark or follow-my-computer, and a person who never chose reads as not chosen.
- A pipeline load target is picked from a type collection: a container, a data set, a file, or an array of files.
- A pipeline can delay a run triggered past its limit: start after a set delay, or at a set time.

### Fixed

- POST /catalog/annotations/{AnnotationId}/resolve saves the note unchanged and answers it as resolved.
