using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using FluentValidation.Results;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Fdw.Configuration;
using Fdw.Data;
using Fdw.Results;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.SecretManagers.Abstractions;
using Fdw.Services.SecretManagers.Abstractions.Logging;
using Fdw.Conventions;

namespace FdwReferenceSecretManagers.MsSql.Configuration;

/// <summary>
/// Configuration for MsSql secret management service.
/// Inherits from SecretManagerConfiguration for common secret manager properties.
/// </summary>
/// <remarks>
/// <para>
/// This configuration inherits common properties (Id, Name, Description)
/// from <c>SecretManagerConfiguration</c> and adds MsSql-specific
/// settings for connecting to SQL Server and accessing the secrets table.
/// </para>
/// <para>
/// When the [ManagedConfiguration] source generator is enabled, it detects this inheritance and creates:
/// <list type="bullet">
/// <item><description>Parent table: sec.SecretManager with common columns</description></item>
/// <item><description>Child table: sec.MsSqlSecretManager with FK to parent</description></item>
/// </list>
/// </para>
/// </remarks>
[ExcludeFromCodeCoverage]
[GenerateMapper]
[ManagedConfiguration( ServiceCategory = "SecretManager",
    ServiceType = "MsSql")]
public sealed partial class MsSqlSecretManagerConfiguration : ISecretManagerImplementationConfiguration, ISlotPlaceholderConfiguration
{
    private ILogger _logger = NullLogger<MsSqlSecretManagerConfiguration>.Instance;

    // ========================================
    // ISecretManagerImplementationConfiguration — typed body identity
    // ========================================

    /// <summary>Gets or sets the logical identity of this configuration record.</summary>
    // Why: NO Guid.NewGuid() default — the provider mints this before INSERT via CreateVersion7().
    public Guid Id { get; set; }

    /// <summary>Gets or sets the name this configuration is resolved by.</summary>
    // Why it maps with no column of its own: the name is the domain's, and there is one
    // name for a configured member. The domain provider joins the domain row to this one,
    // and the join's result set is what carries it in.
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the domain this implementation belongs to.</summary>
    /// <remarks>Set by the provider from the domain row; never persisted.</remarks>
    public string Domain { get; set; } = string.Empty;

    /// <inheritdoc/>
    /// <remarks>Set by the provider from the domain row; never persisted.</remarks>
    public string Implementation { get; set; } = string.Empty;

    /// <summary>
    /// Initializes a new instance of the <see cref="MsSqlSecretManagerConfiguration"/> class.
    /// </summary>
    public MsSqlSecretManagerConfiguration()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="MsSqlSecretManagerConfiguration"/> class.
    /// </summary>
    /// <param name="logger">Optional logger for validation and diagnostic messages.</param>
    public MsSqlSecretManagerConfiguration(ILogger<MsSqlSecretManagerConfiguration>? logger = null)
    {
        _logger = logger ?? NullLogger<MsSqlSecretManagerConfiguration>.Instance;
    }

    #region Connection Properties

    /// <summary>
    /// Gets or sets the SQL Server hostname or IP address.
    /// </summary>
    [CallerChoice]
    public string Server { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the database name. May state a slot placeholder <c>${name}</c>, filled where the secret manager is built (FDW-8433).
    /// </summary>
    public string Database { get; set; } = string.Empty;

    // Why explicit and [NotStored]: this declares which field may state a slot placeholder (FDW-8433); it is not a column of the row.
    [NotStored]
    IReadOnlyList<SlotPlaceholderField> ISlotPlaceholderConfiguration.SlotPlaceholderFields =>
        [new SlotPlaceholderField(nameof(Database), () => Database, value => Database = value)];

    ISlotPlaceholderConfiguration ISlotPlaceholderConfiguration.CopyForSlotValues() => (MsSqlSecretManagerConfiguration)MemberwiseClone();

    /// <summary>
    /// Gets or sets the SQL Server port.
    /// </summary>
    public int Port { get; set; }

    /// <summary>
    /// Gets or sets the authentication type (e.g., "SqlAuth", "WindowsAuth").
    /// </summary>
    public string? AuthenticationType { get; set; }

    /// <summary>
    /// Gets or sets the SQL login username for SqlAuth.
    /// </summary>
    public string? Username { get; set; }

    /// <summary>
    /// Gets or sets the secret key name for password resolution.
    /// </summary>
    public string? SecretKeyName { get; set; }

    /// <summary>
    /// Gets or sets the secret manager name for password resolution.
    /// </summary>
    public string? SecretManagerName { get; set; }

    /// <summary>
    /// Gets or sets whether to trust the server certificate.
    /// </summary>
    public bool TrustServerCertificate { get; set; }

    /// <summary>
    /// Gets or sets whether to encrypt the connection.
    /// </summary>
    public bool Encrypt { get; set; }

    #endregion

    #region Secret Table Properties

    /// <summary>
    /// Gets or sets the SQL schema containing the secrets table.
    /// </summary>
    [CallerChoice]
    public string Schema { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the name of the secrets table.
    /// </summary>
    [CallerChoice]
    public string TableName { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the command timeout in seconds for SQL operations, or <see langword="null"/> when the secret manager states none (FDW-3284).
    /// </summary>
    /// <remarks>
    /// No number is assumed here or in the column. A secret manager that states none takes the default its type declares
    /// (<c>MsSqlSecretManagerType</c>'s DeclaredDefaults), which a host changes with <c>ServiceTypeDefaults.Override</c> before Register (FDW-4904). A create that leaves it out stores
    /// nothing (<see cref="ResolvedAtUseAttribute"/>), so the default is resolved each time the secret manager is built.
    /// </remarks>
    [ResolvedAtUse]
    public int? CommandTimeoutSeconds { get; set; }

    #endregion

    /// <summary>
    /// Gets the configuration name.
    /// </summary>
    public static string ConfigurationName => "MsSql";

    /// <summary>
    /// Gets a value indicating whether this configuration is valid.
    /// </summary>
#pragma warning disable CA1822 // Mark members as static - instance property for API consistency
    public bool IsValid => !string.IsNullOrWhiteSpace(Server) && !string.IsNullOrWhiteSpace(Database);
#pragma warning restore CA1822

    /// <summary>
    /// Gets additional configuration properties as key-value pairs.
    /// </summary>
    public IReadOnlyDictionary<string, object> Properties => CreatePropertiesDictionary();

    private Dictionary<string, object> CreatePropertiesDictionary()
    {
        var properties = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            [nameof(Server)] = Server,
            [nameof(Database)] = Database,
            [nameof(Schema)] = Schema,
            [nameof(TableName)] = TableName
        };

        if (CommandTimeoutSeconds is { } seconds)
        {
            properties[nameof(CommandTimeoutSeconds)] = seconds;
        }

        return properties;
    }

    /// <inheritdoc/>
    public IGenericResult<ValidationResult> Validate()
    {
        var validator = new MsSqlSecretManagerConfigurationValidator();
        var validationResult = validator.Validate(this);

        if (validationResult.IsValid)
        {
            return GenericResult<ValidationResult>.Success(validationResult);
        }

        var errors = string.Join("; ", validationResult.Errors.Select(e => e.ErrorMessage));
        return GenericResult<ValidationResult>.Failure(SecretManagerLogger.ValidationFailed(_logger, errors));
    }
}
