using System.Diagnostics.CodeAnalysis;
using Fdw.Abstractions;
using Fdw.Collections;
using Fdw.Results;
using Fdw.Services.Abstractions;
using Fdw.Services.Connections;
using Fdw.Services.Connections.Abstractions;
using Fdw.ServiceTypes;
using Microsoft.Extensions.Logging;
using Sample.Connection;
using Fdw.Services.Connections.Abstractions.Authentication;
using System.Collections.Generic;
using Fdw.Services.Connections.Results;

namespace Sample.Connection.ServiceType;

/// <summary>Registers SAMPLE_CONNECTION as a connection type.</summary>
/// <remarks>
/// Referencing the package is the intent; this option is the act. A connection type that is never
/// registered fails at resolution with "no registered service type", which reads like a
/// configuration problem and is not one.
///
/// The parameterless constructor is required — the module initializer that collects options
/// constructs each one with no arguments and silently skips any that lacks one, so an option that
/// never appears in its collection usually failed here rather than in the attribute.
/// </remarks>
[ExcludeFromCodeCoverage]
[Implementation(typeof(ConnectionTypes), "SAMPLE_CONNECTION")]
public sealed class SampleConnectionType
    : ConnectionTypeBase<IGenericConnection, ISampleConnectionFactory, SampleConnectionConfiguration>
{
    /// <summary>Initializes a new instance of the <see cref="SampleConnectionType"/> class.</summary>
    public SampleConnectionType()
        : base(
            name: "SAMPLE_CONNECTION",
            sectionName: "Connections",
            displayName: "SAMPLE_CONNECTION connection",
            description: "A SAMPLE_CONNECTION connection.",
            category: "SAMPLE_CATEGORY",
            defaultContainerName: "SAMPLE_CONNECTIONConnection")
    {
    }

    /// <inheritdoc/>
    protected override Fdw.Services.Connections.Abstractions.Authentication.ConnectionAuthentication<SampleConnectionConfiguration> EndpointAuthenticationDeclaration
        => Fdw.Services.Connections.Abstractions.Authentication.ConnectionAuthentication<SampleConnectionConfiguration>.None;

    /// <inheritdoc/>
    /// <remarks>
    /// A new kind states how its provider is built (FDW-6360). This template has no provider, so it answers the coded refusal that says so; replace this with
    /// <c>new YourConnectionProvider(factory, secretManagers, loggerFactory?.CreateLogger&lt;YourConnectionProvider&gt;())</c>, as MsSqlConnectionType does, when the
    /// kind builds one. A kind that reads no secret ignores <paramref name="secretManagers"/>.
    /// </remarks>
    protected override IGenericResult<IImplementationServiceProvider<IGenericConnection, IConnectionImplementationConfiguration>> BuildImplementationProvider(
        ISampleConnectionFactory factory, Fdw.Services.SecretManagers.Abstractions.ISecretManagerProvider secretManagers, Microsoft.Extensions.Logging.ILoggerFactory? loggerFactory)
        => GenericResult<IImplementationServiceProvider<IGenericConnection, IConnectionImplementationConfiguration>>.Failure(
            ConnectionsResultCodes.ByName("ImplementationProviderNotOffered"),
            ResultDetails.Create("connectionType", Name));

    /// <inheritdoc/>
    /// <remarks>
    /// State the fact for this kind. A connection that signs in as the host (Windows or Kerberos, a managed
    /// identity, the host's file system) answers true, and only a platform administrator may then create or change
    /// one. A kind with authentication methods asks the method its configuration names instead; see
    /// MsSqlConnectionType. Replace this answer with the fact for the kind you are building.
    /// </remarks>
    protected override IGenericResult<bool> DecideHostIdentity(SampleConnectionConfiguration configuration, ILogger logger)
        => GenericResult<bool>.Success(false);

    /// <inheritdoc/>
    /// <remarks>This kind calls no address that the platform administrator's list of allowed addresses governs: it opens what its configuration states (a server, a file, a path), not an http or https address.</remarks>
    protected override IGenericResult<System.Collections.Generic.IReadOnlyList<System.Uri>> DecideAddressesCalled(SampleConnectionConfiguration configuration, ILogger logger)
        => GenericResult<System.Collections.Generic.IReadOnlyList<System.Uri>>.Success([]);

    /// <inheritdoc/>
    /// <remarks>The sample carries no stored credential; a kind that authenticates reads its method's credential fields here.</remarks>
    protected override IGenericResult<ConnectionCredentialSlots> DescribeCredentials(SampleConnectionConfiguration configuration, ILogger logger)
        => GenericResult<ConnectionCredentialSlots>.Success(ConnectionCredentialSlots.None);

    /// <inheritdoc/>
    /// <remarks>
    /// Say whether a connection of this kind reads a stored secret. The sample carries none, so it answers false. A kind with authentication
    /// methods answers false for a connection that names none, a failure for a method it does not know, and otherwise whether the method
    /// has a secret credential; see MsSqlConnectionType.
    /// </remarks>
    protected override IGenericResult<bool> DecideReadsStoredSecret(SampleConnectionConfiguration configuration, ILogger logger)
        => GenericResult<bool>.Success(false);

    /// <inheritdoc/>
    protected override IGenericResult BindCredentialReferences(
        SampleConnectionConfiguration configuration,
        string secretManagerName,
        IReadOnlyDictionary<string, string> secretKeyByField, ILogger logger)
        => GenericResult.Failure(
            ConnectionsResultCodes.ByName("CredentialsUndetermined"),
            logger,
            ResultDetails.Create("name", configuration.Name, "reason", "this kind of connection carries no stored credential"));
}
