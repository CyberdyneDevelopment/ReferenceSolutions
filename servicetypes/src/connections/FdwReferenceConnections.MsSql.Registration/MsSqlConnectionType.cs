using Fdw.ServiceTypes;
using Fdw.Services.Connections.MsSql.Authentication;
using Fdw.Services.Connections.Logging;
using System.Linq;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Collections;
using Fdw.Data.Abstractions;
using Fdw.Results;
using Fdw.Services.Connections.Results;
using Fdw.Services.Connections;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Connections.MsSql.Logging;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.Data.DataNodes;
using Fdw.Services.SecretManagers.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Fdw.Services.Connections.MsSql;
using Fdw.Services.Connections.MsSql.Validation;
using FdwReferenceConnections.MsSql.Discovery;
using Fdw.Services.Connections.Abstractions.Authentication;
using Fdw.Commands.Data.Abstractions.Logging;
using Fdw.Schema.Ddl;
using Fdw.Schema.Ddl.Commands;
using Fdw.Schema.Ddl.Definitions;
using Fdw.Schema.Ddl.MsSql;
using FdwReferenceConnections.MsSql.ColumnTypes;

namespace FdwReferenceConnections.MsSql;

/// <summary>
/// Service type definition for Microsoft SQL Server connections.
/// Provides metadata, factory creation, and schema discovery capabilities for SQL Server connections.
/// </summary>
[ExcludeFromCodeCoverage]
[Implementation(typeof(ConnectionTypes), "MsSql")]
public sealed class MsSqlConnectionType
    : ConnectionTypeBase<IGenericConnection, IMsSqlConnectionFactory, MsSqlConnectionConfiguration>,
      ISchemaDiscovery<MsSqlConnection>,
      ISingleContainerDiscovery,
      IDdlExecution<MsSqlConnection>,
      ISupportsCalculationPushdown,
      ISupportsContainerTypes,
      ISupportsFieldTypes,
      ISupportsWriteModes,
      ISupportsDataPathFormats,
      ISupportsAuthenticationMethods
{
    private ILogger<MsSqlConnectionType>? _logger;
    private IMsSqlSchemaDiscoverer? _discoverer;

    /// <summary>
    /// Gets the tuning defaults this type carries (FDW-3823, Mike: "the thing you select carries it"), Port 1433, Encrypt true, EnableConnectionPooling true, MinPoolSize 0, MaxPoolSize 100, EnableMultipleActiveResultSets false, AutoDiscoverSchema false, CommandTimeoutSeconds 30, ConnectionTimeoutSeconds 15, ProbeTimeoutSeconds 5, SessionContextApplyTimeoutSeconds 5 (FDW-4904), BulkCopyBatchSize 1000, BulkCopyTimeoutSeconds 300, BulkCopyTableLock false (FDW-4959): a configuration that states its own
    /// value uses it, and a host can change one at registration with ServiceTypeDefaults.Override. What the caller chooses (where it connects,
    /// which schema, how it authenticates, whether it trusts a certificate) has no default.
    /// </summary>
    public override IReadOnlyDictionary<string, object> DeclaredDefaults
        => _declaredDefaults ??= ServiceTypeDefaults.With(base.DeclaredDefaults, (nameof(MsSqlConnectionConfiguration.Port), 1433), (nameof(MsSqlConnectionConfiguration.Encrypt), true), (nameof(MsSqlConnectionConfiguration.EnableConnectionPooling), true), (nameof(MsSqlConnectionConfiguration.MinPoolSize), 0), (nameof(MsSqlConnectionConfiguration.MaxPoolSize), 100), (nameof(MsSqlConnectionConfiguration.EnableMultipleActiveResultSets), false), (nameof(MsSqlConnectionConfiguration.AutoDiscoverSchema), false), (nameof(IDatabaseConnectionConfiguration.MaxParametersBeforeTempTable), 50), (nameof(MsSqlConnectionConfiguration.CommandTimeoutSeconds), 30), (nameof(MsSqlConnectionConfiguration.ConnectionTimeoutSeconds), 15), (nameof(MsSqlConnectionConfiguration.ProbeTimeoutSeconds), 5), (nameof(MsSqlConnectionConfiguration.SessionContextApplyTimeoutSeconds), 5), (nameof(MsSqlConnectionConfiguration.BulkCopyBatchSize), 1000), (nameof(MsSqlConnectionConfiguration.BulkCopyTimeoutSeconds), 300), (nameof(MsSqlConnectionConfiguration.BulkCopyTableLock), false), (MsSqlSessionSettings.KeptSeconds, 300), (MsSqlSessionSettings.Listed, (IReadOnlyList<Guid>)[]));

    private IReadOnlyDictionary<string, object>? _declaredDefaults;

    // The default of MaxParametersBeforeTempTable is declared in DeclaredDefaults (FDW-4267, FDW-3823) and read here through ServiceTypeDefaults, so a host changes it with
    // ServiceTypeDefaults.Override at registration and a connection that states its own number takes that instead. A kind that declares none returns a coded failure from
    // its Register phase, so the host stops with a named reason.
    private IGenericResult<int> ResolveMaxParametersBeforeTempTable(ILoggerFactory loggerFactory)
        => ServiceTypeDefaults.TryResolve(this, nameof(IDatabaseConnectionConfiguration.MaxParametersBeforeTempTable), out var value) && value is int number
            ? GenericResult<int>.Success(number)
            : GenericResult<int>.Failure(DatabaseCommandLog.MaxParametersBeforeTempTableNotDeclared(loggerFactory.CreateLogger<MsSqlConnectionType>(), Name));

    /// <summary>
    /// Initializes a new instance of the <see cref="MsSqlConnectionType"/> class.
    /// </summary>
    public MsSqlConnectionType() : base(
        name: "MsSql",
        sectionName: "MsSql",
        displayName: "SQL Server",
        description: "Microsoft SQL Server database connection",
        category: "Database",
        defaultContainerName: "MsSqlConnectionConfiguration")
    {
        // Endpoint behavior: the flat request's Authentication is this type's AdditionalProperties; which
        // of those are secret is the authentication type's to say; what a connection must state (where it connects, its
        // timeouts, MaxSerialInsert, its pool) is the configuration validator's, and the values its authentication type
        // requires are checked by CheckConfiguration.
        EndpointAlias("authentication", nameof(MsSqlConnectionConfiguration.AdditionalProperties));
        EndpointValidation(new MsSqlConnectionConfigurationValidator());
        EndpointValidation(CheckConfiguration);

        // Why Initialize: this wiring needs a LIVE container, and Register runs while the
        // container is still being built.
        Initialization((host, hostLoggerFactory) =>
        {
            var services = host.Services;
            // Why the elevation lives HERE and not in the registration generator: host bootstrap runs
            // with no ClaimsPrincipal and no request scope, so the AsyncLocal-backed accessor has
            // nothing to return — every boot-time read of PlatformConfiguration would resolve to the
            // deny-everywhere principal and the app could not read its own connection catalog to
            // start. A prior generator version bracketed EVERY domain's emitted Initialize in this
            // scope; that broke every host with no auth-context-consuming connection layer (a
            // FileSystem-only UI host) with "No service for type 'IAuthenticationContextAccessor'",
            // because only this option registers the accessor. It is guarded against by
            // PlatformServicesRegistrationGeneratorTests.NeverWrapsOrElevatesInitializeRegardlessOfAuthAbstractionsVisibility.
            // The sanctioned mechanism is exactly this: the one domain that needs something around
            // its own Initialize does it in its own Initialization override, so hosts that never
            // reference this option are unaffected.
            //
            // Why GetRequiredService: this same option's Registration phase (which runs before Build,
            // and therefore before this) registered the accessor. Its absence is a broken container.
            //
            // Why the scope is disposed at the end of the block: SystemAuthenticationContextScope
            // restores the accessor's PRIOR value, so the elevation cannot outlive initialization and
            // the request pipeline starts with none.
            using var systemScope = new SystemAuthenticationContextScope(
                services.GetRequiredService<IAuthenticationContextAccessor>());

            var loggerFactory = services.GetService<ILoggerFactory>();
            _logger = loggerFactory?.CreateLogger<MsSqlConnectionType>() ?? NullLogger<MsSqlConnectionType>.Instance;

            MsSqlSchemaDiscoveryLog.RegisterFactoryStarting(_logger);

            // Why the option registers itself here: the domain provider holds one implementation
            // provider per Implementation, and this option is the only thing that knows which one it
            // is. It registers into the domain provider, keyed by its own Name.
            services.GetRequiredService<IConnectionConfigurationProvider>().Register(Name, services.GetRequiredService<IMsSqlConnectionConfigurationProvider>());

            // The configuration provider above tells the domain how to READ this option's rows; this
            // hands the runtime connection provider what it BUILDS a connection with. Without it
            // IConnectionProvider's registry stays empty and every connection of this kind fails with
            // "no factory for service option" -- which is how the credential vault lost AuthDb.
            var implementationRegistered = services.GetRequiredService<IConnectionProvider>()
                .Register(Name, () => services.GetRequiredService<IMsSqlConnectionProvider>());
            if (!implementationRegistered.IsSuccess) return implementationRegistered.ToNewResult<IHost>();

            MsSqlSchemaDiscoveryLog.ConfigurationProviderRegistered(_logger);

            // Store IMsSqlSchemaDiscoverer directly — avoids circular dependency.
            // IMsSqlSchemaDiscoverer (MsSqlSchemaDiscoverer) only depends on ILogger — no cycle.
            // Why: resolving IDataConnectionProvider here (inside the IConnectionProvider singleton
            // factory) would re-enter the factory → infinite loop.
            _discoverer = services.GetService<IMsSqlSchemaDiscoverer>();

    
            return GenericResult<IHost>.Success(host);
        });

        Registration((builder, loggerFactory) =>
        {
            var maxParameters = ResolveMaxParametersBeforeTempTable(loggerFactory ?? NullLoggerFactory.Instance);
            if (maxParameters.IsFailure) return maxParameters.ToNewResult<IHostApplicationBuilder>();

            // The timeouts (FDW-4904) are read once, here, where a host has had its chance to change them, and the factory takes the values: a
            // change made after Register does not apply half-way. Each is refused here, naming it, when it is missing or not whole seconds.
            var registrationLogger = (loggerFactory ?? NullLoggerFactory.Instance).CreateLogger<MsSqlConnectionType>();
            var commandTimeout = DeclaredSeconds.Resolve(this, nameof(MsSqlConnectionConfiguration.CommandTimeoutSeconds), registrationLogger);
            if (commandTimeout.IsFailure) return commandTimeout.ToNewResult<IHostApplicationBuilder>();
            var connectTimeout = DeclaredSeconds.Resolve(this, nameof(MsSqlConnectionConfiguration.ConnectionTimeoutSeconds), registrationLogger);
            if (connectTimeout.IsFailure) return connectTimeout.ToNewResult<IHostApplicationBuilder>();
            // The probe's and the separate session context batch's own bounds: short, so a server that does not answer is reported promptly
            // however long the connection's command timeout is.
            var probeTimeout = DeclaredSeconds.Resolve(this, nameof(MsSqlConnectionConfiguration.ProbeTimeoutSeconds), registrationLogger);
            if (probeTimeout.IsFailure) return probeTimeout.ToNewResult<IHostApplicationBuilder>();
            var applyTimeout = DeclaredSeconds.Resolve(this, nameof(MsSqlConnectionConfiguration.SessionContextApplyTimeoutSeconds), registrationLogger);
            if (applyTimeout.IsFailure) return applyTimeout.ToNewResult<IHostApplicationBuilder>();

            // The bulk copy's batch size, timeout and table lock (FDW-4959), read once here like the timeouts and handed to the factory.
            var bulkBatchSize = DeclaredSetting.Count(this, nameof(MsSqlConnectionConfiguration.BulkCopyBatchSize), registrationLogger);
            if (bulkBatchSize.IsFailure) return bulkBatchSize.ToNewResult<IHostApplicationBuilder>();
            var bulkTimeout = DeclaredSeconds.Resolve(this, nameof(MsSqlConnectionConfiguration.BulkCopyTimeoutSeconds), registrationLogger);
            if (bulkTimeout.IsFailure) return bulkTimeout.ToNewResult<IHostApplicationBuilder>();
            var bulkTableLock = DeclaredSetting.Flag(this, nameof(MsSqlConnectionConfiguration.BulkCopyTableLock), registrationLogger);
            if (bulkTableLock.IsFailure) return bulkTableLock.ToNewResult<IHostApplicationBuilder>();

            // Sessions limited to their own database (FDW-10829): the operator's list, and how long the answer of the reach check is kept.
            var reachKept = DeclaredSetting.ConfiguredCount(builder, MsSqlSessionSettings.Section, this, MsSqlSessionSettings.KeptSeconds, registrationLogger);
            if (reachKept.IsFailure) return reachKept.ToNewResult<IHostApplicationBuilder>();
            var listed = MsSqlSessionSettings.ListedConnections(builder, this, registrationLogger);
            if (listed.IsFailure || listed.Value is not { } listedConnections) return listed.ToNewResult<IHostApplicationBuilder>();
            if (listedConnections.Count > 0)
            {
                builder.Services.AddSingleton<IHostedService>(sp => new MsSqlListedConnectionsReport(
                    listedConnections,
                    sp.GetRequiredService<IConnectionConfigurationProvider>(),
                    sp.GetRequiredService<IAuthenticationContextAccessor>(),
                    sp.GetRequiredService<ILogger<MsSqlListedConnectionsReport>>()));
            }

            // Why Singleton: MsSqlConnectionFactory is itself Singleton (required for the three-phase
            // eager-resolve/cache pattern), so it cannot safely ctor-inject a Scoped IAuthenticationContext
            // (captive dependency). IAuthenticationContextAccessor is AsyncLocal-backed, so it is safe to
            // register Singleton while still reflecting the CURRENT logical call flow's tenant context —
            // see IAuthenticationContextAccessor's remarks. TryAddSingleton keeps this idempotent across
            // every connection-kind option, mirroring ConnectionConfigurationProvider.RegisterDomainConfiguration below.
            builder.Services.TryAddSingleton<IAuthenticationContextAccessor, AuthenticationContextAccessor>();
            // Why: this option registers its factory WITH WHAT THAT FACTORY NEEDS, exactly as
            // HttpConnectionType registers AddHttpClient() for its own factory. MsSql supports SqlAuth,
            // which declares a secret-bearing property, so the secret-manager provider is a hard requirement — a
            // missing registration must throw at composition, never silently produce a factory that
            // cannot open a password-authenticated connection.
            // Why the ACCESSOR (registered just above) and not IAuthenticationContext: nothing
            // anywhere registers IAuthenticationContext, so GetService<IAuthenticationContext>()
            // returned null on every host, every time — and this factory is Singleton, so even a
            // registered Scoped context would be captured once at composition, before any request
            // exists. Either way every connection computed the deny-everywhere plan. The accessor is
            // AsyncLocal-backed: the connection reads .Current at PLAN TIME, on the flow actually
            // opening the connection. GetRequiredService, not GetService — this option registered
            // the accessor itself two lines up, so its absence is a broken container, not an
            // optional feature.
            builder.Services.TryAdd(new ServiceDescriptor(
                typeof(IMsSqlConnectionFactory),
                sp => new MsSqlConnectionFactory(
                sp.GetRequiredService<ILogger<MsSqlConnectionFactory>>(),
                sp.GetRequiredService<ILogger<MsSqlConnection>>(),
                sp.GetRequiredService<IAuthenticationContextAccessor>())
                {
                    DefaultMaxParametersBeforeTempTable = maxParameters.Value,
                    DefaultCommandTimeoutSeconds = commandTimeout.Value,
                    DefaultConnectionTimeoutSeconds = connectTimeout.Value,
                    DefaultProbeTimeoutSeconds = probeTimeout.Value,
                    DefaultSessionContextApplyTimeoutSeconds = applyTimeout.Value,
                    DefaultBulkCopyBatchSize = bulkBatchSize.Value,
                    DefaultBulkCopyTimeoutSeconds = bulkTimeout.Value,
                    DefaultBulkCopyTableLock = bulkTableLock.Value,
                    SessionLimits = new MsSqlSessionLimits(TimeSpan.FromSeconds(reachKept.Value), listedConnections, TimeProvider.System),
                },
                ServiceLifetime.Singleton));
            builder.Services.TryAdd(new ServiceDescriptor(
                typeof(IMsSqlConnectionProvider),
                sp => new MsSqlConnectionProvider(
                    sp.GetRequiredService<IMsSqlConnectionFactory>(),
                    sp.GetRequiredService<ISecretManagerProvider>(),
                    sp.GetRequiredService<IAuthenticationContextAccessor>()),
                ServiceLifetime.Singleton));
            builder.Services.AddSingleton<IMsSqlConnectionConfigurationProvider, MsSqlConnectionConfigurationProvider>(sp => new MsSqlConnectionConfigurationProvider(
                sp.GetRequiredService<ILoggerFactory>().CreateLogger<MsSqlConnectionConfigurationProvider>(),
                sp.GetRequiredService<IConfigurationGatewayProvider>(),
                ConnectionTypes.ConfigurationConnection, PathName, Container));

            // Why here: DiscoverSchema() on this type resolves the discoverer, so this type registers it.
            builder.Services.AddSingleton<IMsSqlSchemaDiscoverer, MsSqlSchemaDiscoverer>();

            return GenericResult<IHostApplicationBuilder>.Success(builder);

        });

    }



    // Why (no Configure override): connection configuration lives in PlatformConfiguration and is read
    // through the domain provider, so there is nothing to bind from appsettings. The Configure
    // phase still runs — ServiceTypeBase supplies the no-op.

    // ── IConnectionType ────────────────────────────────────────────────────────

    /// <summary>
    /// SQL Server supports structured queries, raw SQL, stored procedure execution,
    /// bulk insert, and streaming reads.
    /// </summary>
    // Why: ByName() returns the TypeCollection singleton — never instantiate capabilities inline.
    // Why no data commands: every data connection answers every data command, so the list holds modes. The
    // translator collection says which commands run natively; Upsert and BulkUpsert are set-based there: the rows
    // travel as one JSON parameter, are staged by OPENJSON into a temp table typed like the target, then an UPDATE
    // (or, versioned, a close) and an INSERT run (FDW-1107).
    // SoftDelete flags rows; UnitOfWork runs commands in one transaction.
    // KeyStage: an absent-key soft delete stages each batch's keys in a table on this connection and sweeps once, the count checked in the same batch (FDW-4956).
    // Vectorized: SQL Server 2025 holds vectors, and MsSqlConnection answers the nearest rows by VECTOR_DISTANCE (FDW-1354).
    public override IReadOnlyList<ICommandCapabilityType> SupportedCommands =>
    [
        CommandCapabilityTypes.ByName("CompoundQuery"),
        CommandCapabilityTypes.ByName("SoftDelete"),
        CommandCapabilityTypes.ByName("KeyStage"),
        CommandCapabilityTypes.ByName("UnitOfWork"),
        CommandCapabilityTypes.ByName("Stream"),
        CommandCapabilityTypes.ByName("Vectorized"),
    ];

    // ── DdlGenerator ───────────────────────────────────────────────────────────

    /// <summary>
    /// SQL Server states its DDL dialect: the generator that writes SQL Server DDL text (bracket-quoted identifiers,
    /// <c>IDENTITY</c> columns), so the generate-DDL endpoint answers a SQL Server connection with that text (FDW-5959).
    /// </summary>
    public override IGenericResult<IDdlGenerator> DdlGenerator(ILogger logger) =>
        GenericResult<IDdlGenerator>.Success(new MsSqlDdlGenerator());

    // ── IDdlExecution<MsSqlConnection> ─────────────────────────────────────────

    /// <summary>
    /// Runs DDL on a SQL Server connection (FDW-3617): the commands are written by this kind's own generator, a column's type is one of
    /// <see cref="SqlColumnTypes"/>, and the statements run in one transaction.
    /// </summary>
    /// <param name="connection">The live SQL Server connection.</param>
    /// <param name="commands">The commands.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A success once every command ran, or the refusal or the failure of the first that did not.</returns>
    public async Task<IGenericResult> ExecuteDdl(
        MsSqlConnection connection,
        IReadOnlyList<IDdlCommand> commands,
        CancellationToken cancellationToken = default)
    {
        var logger = _logger ?? NullLogger<MsSqlConnectionType>.Instance;
        var generator = new MsSqlDdlGenerator();
        var statements = new List<string>(commands.Count);

        foreach (var command in commands)
        {
            var typed = TypedColumns(command, logger);
            if (typed.IsFailure)
                return typed;

            var sql = generator.GenerateSql(typed.Value!);
            if (sql.IsFailure)
                return sql;

            statements.Add(sql.Value!);
        }

        return await connection.ExecuteStatements(statements, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Non-generic IDdlExecution implementation: refuses a connection that is not a SQL Server connection and delegates to the typed overload.
    /// </summary>
    /// <param name="connection">The live connection.</param>
    /// <param name="commands">The commands.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public Task<IGenericResult> ExecuteDdl(
        IGenericConnection connection,
        IReadOnlyList<IDdlCommand> commands,
        CancellationToken cancellationToken = default)
        => connection is MsSqlConnection msSql
            ? ExecuteDdl(msSql, commands, cancellationToken)
            : Task.FromResult(GenericResult.Failure(MsSqlDdlLog.ConnectionTypeMismatch(_logger ?? NullLogger<MsSqlConnectionType>.Instance)));

    // A table's columns state their type by name, and a name that is none of the SQL Server column types is refused naming the column and the
    // type; it is never taken as another type. The type is written as the option's own name, whatever spelling the request used.
    private static IGenericResult<IDdlCommand> TypedColumns(IDdlCommand command, ILogger logger)
    {
        if (command is not CreateTableCommand table)
            return GenericResult<IDdlCommand>.Success(command);

        var columns = new List<DdlColumnDefinition>(table.Columns.Count);
        foreach (var column in table.Columns)
        {
            var type = SqlColumnTypes.Named(column.SqlType);
            if (ReferenceEquals(type, SqlColumnTypes.NotFound))
                return GenericResult<IDdlCommand>.Failure(MsSqlDdlLog.ColumnTypeUnknown(logger, column.Name, column.SqlType));

            columns.Add(new DdlColumnDefinition
            {
                Name = column.Name,
                SqlType = type.Name,
                MaxLength = column.MaxLength,
                Precision = column.Precision,
                Scale = column.Scale,
                IsNullable = column.IsNullable,
                IsIdentity = column.IsIdentity,
                IsUnique = column.IsUnique,
                DefaultValue = column.DefaultValue,
                Collation = column.Collation,
                ComputedExpression = column.ComputedExpression,
            });
        }

        return GenericResult<IDdlCommand>.Success(new CreateTableCommand
        {
            SchemaName = table.SchemaName,
            TableName = table.TableName,
            Columns = columns,
            Indexes = table.Indexes,
            ForeignKeys = table.ForeignKeys,
            PrimaryKeyName = table.PrimaryKeyName,
            PrimaryKeyColumns = table.PrimaryKeyColumns,
        });
    }

    // ── SupportedDiscoveryTypes ────────────────────────────────────────────────

    /// <summary>
    /// SQL Server discovers its schema from its catalog (INFORMATION_SCHEMA); a connection of this kind may also
    /// decline with <c>None</c>.
    /// </summary>
    public override IReadOnlyList<ISchemaDiscoveryType> SupportedDiscoveryTypes =>
        [SchemaDiscoveryTypes.ByName("MsSql"), SchemaDiscoveryTypes.None];

    // ── SessionContextTypes ────────────────────────────────────────────────────

    /// <summary>
    /// This connection type participates in the <b>reference</b> row-level-security scheme, whose
    /// session contexts are <see cref="MsSqlSessionContextTypes"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Overriding the base default (<c>NoSessionContextTypes</c>) is what declares participation.
    /// The collection named here is the whole contract: its members are clause-level contracts with
    /// <c>security.fn_TenantFilter</c> as deployed, not neutral primitives. A consumer running a
    /// different scheme — different predicate, different key names, a tenancy model that is not
    /// tenant+org, or one that does not use <c>SESSION_CONTEXT</c> at all — points this at their own
    /// collection rather than adding a member to this one.
    /// </para>
    /// <para>
    /// A declared capability surface, at the same status as <see cref="SupportedDiscoveryTypes"/>:
    /// it feeds validation, logging and the option picker. It is not the runtime selection —
    /// <c>MsSqlConnection.SelectSessionContext</c> owns that, and buys no round-trips. Participation
    /// is per <i>kind</i>, and the kind is MsSql for PlatformConfiguration, OpsDb and NflDb alike, so all
    /// three keep <c>sp_set_session_context</c> on every pooled open exactly as before.
    /// </para>
    /// </remarks>
    public override IReadOnlyCollection<ISessionContext> SessionContextTypes =>
        MsSqlSessionContextTypes.All();

    // ── ISupportsAuthenticationMethods ─────────────────────────────────────────

    /// <inheritdoc/>
    /// <remarks>Read from the MsSqlAuthenticationTypes options' own declarations each time, never cached at construction.</remarks>
    public IReadOnlyList<ConnectionAuthenticationMethod> AuthenticationMethods
        => MsSqlAuthenticationTypes.All().Select(method => ConnectionAuthenticationMethod.Of(method)).ToList();

    // ── ISupportsCalculationPushdown ───────────────────────────────────────────

    /// <inheritdoc />
    public IReadOnlyList<string> SupportedCalculations =>
        ["Sum", "Average", "Min", "Max", "Count", "Percentile", "RunningTotal", "RowNumber", "Rank"];

    // ── ISupportsContainerTypes ────────────────────────────────────────────────

    /// <inheritdoc />
    public IReadOnlyList<string> SupportedContainerTypes =>
        ["Table", "View", "StoredProcedure", "Function"];

    // ── ISupportsFieldTypes ────────────────────────────────────────────────────

    /// <inheritdoc />
    public IReadOnlyList<FieldTypeInfo> SupportedFieldTypes =>
    [
        new("varchar",          "varchar(max)",       "Text (varchar)"),
        new("nvarchar",         "nvarchar(max)",      "Unicode Text (nvarchar)"),
        new("int",              "int",                "Integer (32-bit)"),
        new("bigint",           "bigint",             "Integer (64-bit)"),
        new("decimal",          "decimal(18,4)",      "Decimal"),
        new("datetime2",        "datetime2",          "Date/Time"),
        new("bit",              "bit",                "Boolean (bit)"),
        new("uniqueidentifier", "uniqueidentifier",   "GUID"),
        new("varbinary",        "varbinary(max)",     "Binary"),
        new("geography",        "geography",          "Geography (spatial)"),
        new("geometry",         "geometry",           "Geometry (spatial)"),
    ];

    // ── ISupportsWriteModes ────────────────────────────────────────────────────

    /// <inheritdoc />
    public IReadOnlyList<string> SupportedWriteModes =>
        ["Append", "Overwrite", "Upsert", "TruncateInsert"];

    // ── ISupportsDataPathFormats ───────────────────────────────────────────────

    /// <inheritdoc />
    public IReadOnlyList<string> SupportedPathFormats =>
        ["{schema}.{table}", "{schema}.{storedprocedure}"];

    // ── ISchemaDiscovery<MsSqlConnection> ──────────────────────────────────────

    /// <summary>
    /// Discovers the schema of a SQL Server database using the provided typed connection.
    /// </summary>
    /// <param name="connection">The open connection to discover through.</param>
    /// <param name="discoveryType">The connection's chosen option; this kind has one strategy, its catalog.</param>
    /// <param name="options">Which schemas and object kinds to include.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public async Task<IGenericResult<IReadOnlyList<IStorageContainer>>> DiscoverSchema(
        MsSqlConnection connection,
        ISchemaDiscoveryType discoveryType,
        DataStoreDiscoveryOptions options,
        CancellationToken cancellationToken)
    {
        var logger = _logger ?? NullLogger<MsSqlConnectionType>.Instance;
        if (_discoverer == null)
            return GenericResult<IReadOnlyList<IStorageContainer>>.Failure(
                MsSqlSchemaDiscoveryLog.SchemaDiscovererNotRegistered(logger));

        if (connection == null)
            return GenericResult<IReadOnlyList<IStorageContainer>>.Failure(
                MsSqlSchemaDiscoveryLog.DataStoreNull(logger));

        var msSqlOptions = new Fdw.Services.Connections.MsSql.Discovery.SchemaDiscoveryOptions
        {
            ExcludedSchemas = options.ExcludedSchemas,
            IncludeOnlySchemas = options.IncludeOnlySchemas,
            DiscoverViews = options.DiscoverViews,
            DiscoverIndexes = options.DiscoverIndexes,
            DiscoverForeignKeys = options.DiscoverForeignKeys,
            DiscoverDescriptions = options.DiscoverDescriptions,
        };

        var discoverResult = await _discoverer.DiscoverSchema(connection, msSqlOptions, cancellationToken).ConfigureAwait(false);
        return ContainersOf(logger, connection.Name, discoverResult);
    }

    /// <summary>
    /// Turns what the discoverer read into the containers a discovery returns, each carrying the keys the catalog declares on it (FDW-6309).
    /// </summary>
    /// <param name="logger">The logger the coded messages are written through.</param>
    /// <param name="connectionName">The connection the discovery was made through, for the log line.</param>
    /// <param name="discoverResult">The discoverer's result.</param>
    /// <returns>
    /// The containers; a foreign key whose target was not read, and what the login could not see, come back as coded warnings on the
    /// success; a failed discovery, and a key naming a column its container lacks, come back as a failure.
    /// </returns>
    public static IGenericResult<IReadOnlyList<IStorageContainer>> ContainersOf(
        ILogger logger,
        string connectionName,
        IGenericResult<Fdw.Services.Connections.MsSql.Discovery.SchemaDiscoveryResult> discoverResult)
    {
        if (!discoverResult.IsSuccess || discoverResult.Value == null)
            return discoverResult.ToNewResult<IReadOnlyList<IStorageContainer>>();

        var specs = new List<DiscoveredContainerSpec>();
        foreach (var path in discoverResult.Value.Paths)
        {
            foreach (var discovered in path.Containers)
            {
                var spec = MsSqlSchemaConversion.ToSpec(logger, path.SchemaName, discovered);
                if (spec.IsFailure || spec.Value is not { } described)
                    return spec.ToNewResult<IReadOnlyList<IStorageContainer>>();

                specs.Add(described);
            }
        }

        // Each container carries the keys the catalog declares on it; a foreign key whose target was not read, and what the login could not
        // see, come back as coded warnings on the success (FDW-6309).
        var assembled = DiscoveredContainers.AsStorageContainers(DiscoveredContainers.Assemble(
            specs,
            new DiscoveredKeyMessages(
                (key, schema, table, referencedSchema, referencedTable) =>
                    MsSqlSchemaDiscoveryLog.ForeignKeyTargetNotDiscovered(logger, key, schema, table, referencedSchema, referencedTable),
                (key, schema, table, column) => MsSqlSchemaDiscoveryLog.KeyColumnNotFound(logger, key, schema, table, column))));
        if (assembled.IsFailure || assembled.Value is not { } containers)
            return assembled;

        MsSqlSchemaDiscoveryLog.ContainersRegisteredFromDiscovery(logger, containers.Count, connectionName);
        return DiscoveredContainers.WithWarnings(assembled, discoverResult.Messages);
    }


    // ── ISingleContainerDiscovery ──────────────────────────────────────────────

    /// <summary>
    /// Reads one table or view of the SQL Server store from its catalog (FDW-7988): what a pipeline run uses for a table that is not a recorded container.
    /// </summary>
    /// <param name="connection">The open connection to read through.</param>
    /// <param name="discoveryType">The connection's chosen option; this kind has one strategy, its catalog.</param>
    /// <param name="pathValue">The schema the table is in.</param>
    /// <param name="containerName">The table or view.</param>
    /// <param name="cancellationToken">Cancellation token; a cancel is passed up as a cancel.</param>
    /// <returns>The table with its fields and primary key; a success that holds nothing when the login sees no such table; a failure when the read failed.</returns>
    public async Task<IGenericResult<IStorageContainer?>> DiscoverContainer(
        IGenericConnection connection,
        ISchemaDiscoveryType discoveryType,
        string pathValue,
        string containerName,
        CancellationToken cancellationToken)
    {
        var logger = _logger ?? NullLogger<MsSqlConnectionType>.Instance;
        if (_discoverer == null)
            return GenericResult<IStorageContainer?>.Failure(MsSqlSchemaDiscoveryLog.SchemaDiscovererNotRegistered(logger));

        if (connection is not MsSqlConnection typed)
            return GenericResult<IStorageContainer?>.Failure(MsSqlSchemaDiscoveryLog.ConnectionTypeMismatch(logger));

        var read = await _discoverer.DiscoverContainer(typed, pathValue, containerName, cancellationToken).ConfigureAwait(false);
        if (read.IsFailure || read.Value is not { } discovered)
            return read.ToNewResult<IStorageContainer?>();

        var described = MsSqlSchemaConversion.ToSpec(logger, pathValue, discovered);
        if (described.IsFailure || described.Value is not { } table)
            return described.ToNewResult<IStorageContainer?>();

        var assembled = DiscoveredContainers.AsStorageContainers(DiscoveredContainers.Assemble(
            [table],
            new DiscoveredKeyMessages(
                (key, schema, name, referencedSchema, referencedTable) =>
                    MsSqlSchemaDiscoveryLog.ForeignKeyTargetNotDiscovered(logger, key, schema, name, referencedSchema, referencedTable),
                (key, schema, name, column) => MsSqlSchemaDiscoveryLog.KeyColumnNotFound(logger, key, schema, name, column))));
        if (assembled.IsFailure || assembled.Value is not { } containers)
            return assembled.ToNewResult<IStorageContainer?>();

        return containers.Count == 1
            ? GenericResult<IStorageContainer?>.Success(containers[0])
            : GenericResult<IStorageContainer?>.Failure(MsSqlSchemaDiscoveryLog.ContainerDiscoveryFailed(
                logger, pathValue, containerName, $"the catalog read gave {containers.Count} containers for one table"));
    }

    /// <summary>
    /// Non-generic ISchemaDiscovery implementation — casts and delegates to the typed overload.
    /// </summary>
    /// <param name="connection">The open connection to discover through.</param>
    /// <param name="discoveryType">The connection's chosen option.</param>
    /// <param name="options">Which schemas and object kinds to include.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public Task<IGenericResult<IReadOnlyList<IStorageContainer>>> DiscoverSchema(
        IGenericConnection connection,
        ISchemaDiscoveryType discoveryType,
        DataStoreDiscoveryOptions options,
        CancellationToken cancellationToken)
    {
        var logger = _logger ?? NullLogger<MsSqlConnectionType>.Instance;
        if (connection is not MsSqlConnection msSql)
            return Task.FromResult(GenericResult<IReadOnlyList<IStorageContainer>>.Failure(
                MsSqlSchemaDiscoveryLog.ConnectionTypeMismatch(logger)));

        return DiscoverSchema(msSql, discoveryType, options, cancellationToken);
    }

    // What an MsSql connection must name before it is saved, beyond what its configuration validator states: every
    // value its authentication type requires. The authentication type's own RequiredProperties say which those are,
    // so a new authentication type needs no rule here. The values naming its stored credentials are the
    // server's to set, after the save stores them (FDW-1086), so they are not asked of the caller here.
    private static IGenericResult CheckConfiguration(MsSqlConnectionConfiguration configuration, ILogger logger)
    {
        var problems = new List<string>();
        var authentication = MsSqlAuthenticationTypes.ByName(configuration.AuthenticationType);
        if (authentication.IsEmpty)
        {
            problems.Add($"authentication type '{configuration.AuthenticationType}' is not one of: {string.Join(", ", MsSqlAuthenticationTypes.All().Select(type => type.Name))}");
        }
        else
        {
            problems.AddRange(authentication.RequiredProperties
                .Where(property => !authentication.IsServerSet(property))
                .Where(property => !configuration.AdditionalProperties.TryGetValue(property, out var value) || string.IsNullOrEmpty(value))
                .Select(property => $"{property} is required for {authentication.Name} authentication"));
        }

        // A name the method reads (a user name, a client id) that is not plain text is refused here, before anything is built or opened; the
        // refusal names the property, never its value.
        return problems.Count == 0
            ? authentication.ValidateNames(new System.Collections.Generic.Dictionary<string, string?>(configuration.AdditionalProperties, System.StringComparer.OrdinalIgnoreCase), logger)
            : GenericResult.Failure(ConnectionEndpointBehaviorLog.ConfigurationRejected(logger, "MsSql", string.Join("; ", problems)));
    }

    /// <inheritdoc/>
    protected override ConnectionAuthentication<MsSqlConnectionConfiguration> EndpointAuthenticationDeclaration
        => ConnectionAuthentication<MsSqlConnectionConfiguration>.Of(nameof(MsSqlConnectionConfiguration.AdditionalProperties), configuration => MsSqlAuthenticationTypes.ByName(configuration.AuthenticationType));

    /// <inheritdoc/>
    /// <remarks>Builds the kind's own provider, which reads a connection's secret from the managers it is handed (FDW-6360). At start-up those are the ones the schema declares; the factory it is given was registered without a secret-manager provider, so nothing here reads the configuration store.</remarks>
    protected override Fdw.Results.IGenericResult<Fdw.Services.Abstractions.IImplementationServiceProvider<Fdw.Services.Connections.Abstractions.IGenericConnection, Fdw.Services.Connections.Abstractions.IConnectionImplementationConfiguration>> BuildImplementationProvider(
        IMsSqlConnectionFactory factory, Fdw.Services.SecretManagers.Abstractions.ISecretManagerProvider secretManagers, Microsoft.Extensions.Logging.ILoggerFactory? loggerFactory)
        => Fdw.Results.GenericResult<Fdw.Services.Abstractions.IImplementationServiceProvider<Fdw.Services.Connections.Abstractions.IGenericConnection, Fdw.Services.Connections.Abstractions.IConnectionImplementationConfiguration>>.Success(
            new MsSqlConnectionProvider(factory, secretManagers, new AuthenticationContextAccessor(), loggerFactory?.CreateLogger<MsSqlConnectionProvider>()));

    /// <inheritdoc/>
    /// <remarks>
    /// Asked of the authentication method the connection names, which states its own answer
    /// (<c>ConnectionAuthenticationTypeBase.UsesHostIdentity</c>). A method this kind does not know cannot be
    /// answered for, so it is refused rather than read as "no".
    /// </remarks>
    protected override IGenericResult<bool> DecideHostIdentity(MsSqlConnectionConfiguration configuration, ILogger logger)
    {
        if (string.IsNullOrEmpty(configuration.AuthenticationType))
        {
            return GenericResult<bool>.Failure(
                ConnectionsResultCodes.ByName("HostIdentityUndetermined"),
                logger,
                ResultDetails.Create("name", configuration.Name, "reason", "it names no authentication method"));
        }

        var authentication = MsSqlAuthenticationTypes.ByName(configuration.AuthenticationType);
        if (authentication.IsEmpty)
        {
            return GenericResult<bool>.Failure(
                ConnectionsResultCodes.ByName("HostIdentityUndetermined"),
                logger,
                ResultDetails.Create(
                    "name", configuration.Name,
                    "reason", $"authentication method '{configuration.AuthenticationType}' is not a MsSql authentication method"));
        }

        // The method's own answer is not the whole answer: the string the connection would be opened with is built and read too, so a connection whose
        // string signs in as the host is a host-identity connection whatever its method says. Nothing is opened here; no secret is read.
        var values = new System.Collections.Generic.Dictionary<string, string?>(configuration.AdditionalProperties, System.StringComparer.OrdinalIgnoreCase);
        var identity = FdwReferenceConnections.MsSql.MsSqlConnectionString.Identity(configuration, authentication, values, null, logger);
        return identity.IsSuccess
            ? GenericResult<bool>.Success(authentication.UsesHostIdentity(values) || FdwReferenceConnections.MsSql.MsSqlConnectionString.ActsAsHost(identity.Value!))
            : identity.ToNewResult<bool>();
    }

    /// <inheritdoc/>
    /// <remarks>This kind calls no address that the platform administrator's list of allowed addresses governs: it opens what its configuration states (a server, a file, a path), not an http or https address.</remarks>
    protected override IGenericResult<System.Collections.Generic.IReadOnlyList<System.Uri>> DecideAddressesCalled(MsSqlConnectionConfiguration configuration, ILogger logger)
        => GenericResult<System.Collections.Generic.IReadOnlyList<System.Uri>>.Success([]);

    /// <inheritdoc/>
    /// <remarks>
    /// Asked of the authentication method the connection names: its credential fields, read against the connection's
    /// authentication values. Names only; a credential's value is never read here (FDW-1086).
    /// </remarks>
    protected override IGenericResult<ConnectionCredentialSlots> DescribeCredentials(MsSqlConnectionConfiguration configuration, ILogger logger)
    {
        var credentials = CredentialsOf(configuration, logger);
        return credentials.IsFailure
            ? credentials.ToNewResult<ConnectionCredentialSlots>()
            : GenericResult<ConnectionCredentialSlots>.Success(
                ConnectionCredentialSlots.From(credentials.Value.Method, credentials.Value.Credentials, configuration.AdditionalProperties));
    }

    /// <inheritdoc/>
    /// <remarks>
    /// A connection that names no authentication method reads no secret, so it answers <see langword="false"/> and is not asked for its
    /// credential slots at start-up (FDW-6387); <see cref="DescribeCredentials"/> still refuses it where connections are saved and read.
    /// A method this kind does not know is refused, as there. Otherwise the answer is whether the method has a secret credential.
    /// </remarks>
    protected override IGenericResult<bool> DecideReadsStoredSecret(MsSqlConnectionConfiguration configuration, ILogger logger)
    {
        if (string.IsNullOrEmpty(configuration.AuthenticationType))
            return GenericResult<bool>.Success(false);

        var credentials = CredentialsOf(configuration, logger);
        return credentials.IsFailure
            ? credentials.ToNewResult<bool>()
            : GenericResult<bool>.Success(credentials.Value.Credentials.Any(credential => credential.Secret));
    }

    /// <inheritdoc/>
    /// <remarks>Refuses a field the connection's authentication method does not use rather than storing a reference nothing reads.</remarks>
    protected override IGenericResult BindCredentialReferences(
        MsSqlConnectionConfiguration configuration,
        string secretManagerName,
        IReadOnlyDictionary<string, string> secretKeyByField, ILogger logger)
    {
        var credentials = CredentialsOf(configuration, logger);
        if (credentials.IsFailure)
            return credentials;

        var unused = secretKeyByField.Keys
            .Where(field => !credentials.Value.Credentials.Any(credential => string.Equals(credential.Field, field, StringComparison.OrdinalIgnoreCase)))
            .ToList();
        if (unused.Count > 0)
        {
            return GenericResult.Failure(
                ConnectionsResultCodes.ByName("CredentialsUndetermined"),
                logger,
                ResultDetails.Create(
                    "name", configuration.Name,
                    "reason", $"authentication method '{configuration.AuthenticationType}' uses no credential named {string.Join(", ", unused)}"));
        }

        ConnectionCredentialSlots.Bind(configuration.AdditionalProperties, secretManagerName, secretKeyByField);
        return GenericResult.Success();
    }

    // The authentication method the connection names and its credentials; a connection that names none, or
    // one this kind does not know, cannot say which credentials it uses. The method travels with the credentials so a
    // caller never reads the configuration's AuthenticationType again after this has checked it.
    private static IGenericResult<(string Method, IReadOnlyList<ConnectionCredentialField> Credentials)> CredentialsOf(MsSqlConnectionConfiguration configuration, ILogger logger)
    {
        if (string.IsNullOrEmpty(configuration.AuthenticationType))
        {
            return GenericResult<(string Method, IReadOnlyList<ConnectionCredentialField> Credentials)>.Failure(
                ConnectionsResultCodes.ByName("CredentialsUndetermined"),
                logger,
                ResultDetails.Create("name", configuration.Name, "reason", "it names no authentication method"));
        }

        var authentication = MsSqlAuthenticationTypes.ByName(configuration.AuthenticationType);
        if (authentication.IsEmpty)
        {
            return GenericResult<(string Method, IReadOnlyList<ConnectionCredentialField> Credentials)>.Failure(
                ConnectionsResultCodes.ByName("CredentialsUndetermined"),
                logger,
                ResultDetails.Create(
                    "name", configuration.Name,
                    "reason", $"authentication method '{configuration.AuthenticationType}' is not a MsSql authentication method"));
        }

        return GenericResult<(string Method, IReadOnlyList<ConnectionCredentialField> Credentials)>.Success((configuration.AuthenticationType, authentication.Credentials));
    }
}
