# Changelog

All notable changes to Reference ETL will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.12.2] - 2026-12-26

### Changed

- **The host takes the packages of FDW 1.12.2 (FDW-10819).** What changes at a run:
  - A pipeline that reads or writes a data store on the connection of the platform's own rows (its runs and its messages, `OpsDb` in the seeds) fails with `ConnectionHoldsPlatformRows` (`Connections-120004`). The host's own services use that connection as before, and a maintenance pipeline of the global tenant still maintains the store. **Upgrade:** give such a data store a connection of its own before this version starts. `scripts/migrations/PurposedConnections-Uses.sql` of the databases repository lists them when the label of that connection is in `Declared`.
  - A notification rule limited to a pipeline or a schedule is sent the end of its runs; before, it was sent nothing (FDW-10865). **Upgrade:** look at these rules first and disable the ones you do not want.
  - The end of a run goes to the notification rules of its tenant and of the platform, over the channels of the rule's own tenant or of the platform (FDW-10852, FDW-10864).
  - The host starts when two tenants have a data store of the same name (FDW-10875).

## [1.12.1] - 2026-12-26

### Changed

- **`configurationSchema.json` declares `tenant.ConnectionGrant` and `tenant.ConnectionGrantConfiguration` (FDW-10815, FDW 1.12.1).** FDW reads there whether a connection serves a purpose, and a host that declares the connections without them does not start (`CONNECTIONS-60393`).

## [1.12.0] - 2026-12-25

### Breaking

- **There is one kind of workspace (FDW-10541, FDW 1.12.0).** `configurationSchema.json` declares `workspace.WorkspaceConfiguration` in place of `DataWorkspaceConfiguration` and `DataDevelopmentWorkspaceConfiguration`, and the new tables `WorkspaceItemType`, `WorkspaceRole`, `WorkspaceRoleRight`, `WorkspaceTemplate`, `WorkspaceTemplateConfiguration`, `WorkspaceTemplateItemType`, `WorkspaceTemplateRole` and `WorkspaceTemplateRoleRight`; `tenant.Organization.DefaultWorkspaceId` is no longer nullable. **Upgrade:** run `scripts/migrations/FDW-10540.sql` of the databases repository, then publish the database, before this host starts; a schema that does not declare the new tables stops the host.

## [1.10.0] - 2026-12-22

### Fixed

- **Fixed: every restore failed on a new advisory of YamlDotNet (FDW-10298).** `YamlDotNet` 18.1.2 is pinned, the patched release for GHSA-r5w3-c3gf-w53h (high: deeply nested YAML can exhaust the stack). `FastEndpoints.Swagger` 8.1.0 brings 16.3.0 through NSwag and NJsonSchema.Yaml, and NuGet audit refused it (NU1903).

- **The schema file declares `workflow.EvaluationRule` in the table's column order (FDW-10043).** `PolicyId` and `EvaluationId` come last, `PolicyId` first, as FDW-9504 left them in the databases repository. No field is added, removed or renamed.

### Changed

- **The host has the apps (FDW-10001).** `configurationSchema.json` declares the `app` tables, as reference-api's does. `GET /pipelines` takes `?app=` and `?organizationId=`, and a pipeline deleted here is taken out of its apps. **Upgrade:** the database must have the schema `app` (`scripts/migrations/FDW-9993.sql`, `FDW-9996.sql`, `FDW-9997.sql` and `FDW-10000.sql` of the databases repository) before this version starts.

- **`configurationSchema.json` declares the organization of a data set, a pipeline and a connection (FDW-9999).** `data.DataSet`, `pipe.Pipeline` and `conn.Connection` have the new last field `OrganizationId`, and `pipe.GraphPipelineConfiguration.OrgId` is removed. **Upgrade:** run `scripts/migrations/FDW-9999.sql` of the databases repository before this version starts; without it every read of these tables fails.

## [1.8.1] - 2026-12-07

### Changed
- **A host's operational store is read from its server tier, not set in code (FDW-9891, FDW 1.9.0).** `Program.cs` sets no operational store. `server-config/hst/PipelineRuns.json` and `HostPipelineRunsConfiguration.json` state `OpsDb` with `HostsRuns` and `HostsQueuedRuns` true. `sched.ScheduleConfiguration` is declared with its new `DispatchConnectionName` column.
- **The release tier restores each Fdw package at its exact released version (FDW-9129).** `Directory.Packages.props` no longer floats `Fdw.*` on `FdwReleaseVersion` (`1.8.*` cannot find the packages a release left at an older version: NU1102 on RST main). For `FDW_TIER=release` it imports `FdwReleasePins.props`, which a cut generates from FDW's release record with `releasepins.py`, with no Exists condition, and the target `FdwReleasePinsCoverEveryPackage` refuses a release restore that leaves any `Fdw.*` id without a version. The file is part of a release commit; internal has none. Also removed: the PackageVersion lines of Fdw packages that no longer exist and nothing here references (Fdw.Configuration.MsSql, Fdw.Data.Transformations.Abstractions, Fdw.DependencyInjection, Fdw.Services.Authentication.OpenIddict, Fdw.Services.Authentication.Sql, Fdw.Services.Pipelines.Designer.Abstractions, Fdw.Services.SecretManagers.EnvironmentVariable, Fdw.Services.SecretManagers.MsSql, Fdw.Services.Transformations, Fdw.ServiceTypes, Fdw.UI.Components.Blazor.MsSql).

## [1.8.0] - 2026-12-03

### Changed
- **A HashiCorp Vault secret manager states its request timeout (FDW-8562).** `configurationSchema.json` declares `sec.HashiCorpVaultSecretManagerConfiguration.RequestTimeoutSeconds` (nullable). The database change (databases FDW-8562) is published before this host starts. A row that states none now waits 30 seconds for a Vault call, where it waited 100; see the reference-servicetypes changelog.
- **An Azure Key Vault secret manager states where its client secret is (FDW-8561, security).** `configurationSchema.json` declares `sec.AzureKeyVaultSecretManagerConfiguration.ClientSecretManagerName` and `ClientSecretKeyName`. The database change (databases FDW-8561) is published before this host starts. A row that still states `ClientSecret` or `CertificatePassword` is refused; the upgrade steps are in the databases and reference-servicetypes changelogs.

## [Before 1.8.0] (main's Unreleased, never cut into a section)

### Changed
- **A copy on a slot reads its databases from its slot file (FDW-8427, FDW-5716).** `configurationSchema.json` names the `PlatformConfiguration` and `AuthDb` databases `${databases__devConfigurationDb}` and `${databases__devAuthDb}`, which the framework resolves from the file `APP_SLOT_FILE` points at (or from an environment variable of that name). Before, both copies of the app opened the same literal databases, so a standby copy used the live ones. **What changes for whoever starts the host:** it must be started with `APP_SLOT_FILE` set (the service manager does it on VM 104) or with `databases__devConfigurationDb` and `databases__devAuthDb` set; with neither, it refuses to start and says which names it needs. There is no default database name. The server and port stay literal in the file.
- `configurationSchema.json` declares `usr.UsersConfiguration.AudienceTenantId`, a nullable unique identifier: the tenant a user serves (FDW-8366). There are two rules. **The database:** upgrade it first, because a read that does not choose its own columns selects every declared field, on any FDW pack. That is read from the code and has not been run; the column proof on dev is its first run. **The declaration:** from the FDW pack that carries FDW-8366, a host that declares the users table and not this column does not start (USERS-61004). That check reads only the declaration, never the database.
- The configurationSchema.json declares the Evaluation containers under their new names (FDW-7479, part of the Evaluation change of FDW 1.7.0; FDW-7476, FDW-7478): workflow.Evaluation, EvaluationConfiguration, EvaluationRule, EvaluationRuleNotification, EvaluationFilterGroup, EvaluationFilterCondition and EvaluationParameter, and the link containers of each subject kind (`ThresholdId` is `EvaluationId`). **Breaking: a database that keeps its data must run `FDW-7478.sql` (databases `scripts/migrations`) before this host starts**, or its first read of an Evaluation container fails; the permissions `thresholds:read` and `thresholds:write` are `evaluations:read` and `evaluations:write` (the seed renames them in place, so a role keeps them).

- `configurationSchema.json` no longer declares the `pipe.WaitThreshold` and `pipe.WaitThresholdRule` containers: the thresholds on waiting runs are threshold types now (FDW-3975), and the level routes answer the mode only. The tables stay in ConfigurationDb for one release.
- `configurationSchema.json` declares the `conn.ConnectionDisabled` container (FDW-3951): the connection provider reads the disabled state of a connection through it each time it resolves one, so a host that resolves connections must declare it. The table is in databases (deploy the database before this host).

## [1.4.4] - 2026-10-30

The reference ETL host for FractalDataWorks 1.4.4; the framework changes are in FractalDataWorks' changelog. Its `configurationSchema.json` declares the new and changed configuration columns of 1.4.4.

### Breaking

- The promotion API is removed: every `/promotion` route (environments, requests, approve, reject, compare and execute) answers 404, and the promotion tables in the quality schema, their configuration classes and providers, and the hosts' declarations for them are dropped.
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
- Run history cannot be read: the ETL host never sets PipelineServiceTypes.OperationalConnection, so every history read answers 500.

## [0.9.6] - 2026-03-17

### Changed

- **FDW dependency** — bumped to `0.9.6-Build.7` (adds ctl schema Connection/DataStore support via SchemaOverride + IndexOffset).
