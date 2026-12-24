using Fdw.Aegis;
using Fdw.Aegis.McpServer;
using Fdw.Results;
using Fdw.Services.Connections;
using Fdw.Services.Data;
using Fdw.Services.Multitenancy.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace FdwReferenceAegis.McpServer.Tests;

/// <summary>
/// Builds the Aegis host's registration graph once, through the same phases <c>Program</c> drives and over the
/// schema and rows the host ships, so what the tests read is what the deployed tool reads.
/// </summary>
public sealed class DeclaredConfigurationSourceFixture : IDisposable
{
    private const string SchemaFileName = "aegisSchema.json";

    private readonly IHost _host;

    public DeclaredConfigurationSourceFixture()
    {
        // The schema declares the store's Root relative to the install, as the host anchors it.
        Directory.SetCurrentDirectory(AppContext.BaseDirectory);

        var builder = Host.CreateApplicationBuilder();

        // Why stated here: the connection registration builds the disabled-state service for every host, and that service takes the policy
        // that decides whether one tenant may change another's object (FDW-4459). Only the settings service type registers the real one, and
        // this host has no tenants and never enables a connection, so the policy is never asked.
        builder.Services.AddSingleton<ICrossTenantChangePolicy, UnaskedCrossTenantChangePolicy>();

        // The same choice Program states, at the same point (FDW-9498): the Aegis host never judges a connection's health, so it does not
        // run the connection health monitor and registers no evaluations; the collection reads this in the Register that
        // RegisterConfigurationSource runs.
        ConnectionTypes.HealthMonitorRuns = false;

        Succeeded(AegisHostRegistration.RegisterConfigurationSource(builder, SchemaFileName), nameof(AegisHostRegistration.RegisterConfigurationSource));
        Succeeded(AegisHostRegistration.Configure(builder), nameof(AegisHostRegistration.Configure));
        Succeeded(AegisHostRegistration.Register(builder, ConfigurationSchemaLoader.Load(SchemaFileName)), nameof(AegisHostRegistration.Register));

        _host = builder.Build();

        Succeeded(AegisHostRegistration.InitializeConfigurationSource(_host), nameof(AegisHostRegistration.InitializeConfigurationSource));
        Succeeded(AegisHostRegistration.Initialize(_host), nameof(AegisHostRegistration.Initialize));
    }

    // A refused phase says which phase, its code and its message, so a red fixture names its reason (batch 7 RST gate: the refusal printed nothing).
    private static void Succeeded(IGenericResult result, string phase)
        => result.IsSuccess.ShouldBeTrue($"{phase}: {result.FirstFailureMessage()?.Message.Code} {result.CurrentMessage}");

    public IAegisCommandConfigurationProvider Commands => _host.Services.GetRequiredService<IAegisCommandConfigurationProvider>();

    public void Dispose() => _host.Dispose();

    private sealed class UnaskedCrossTenantChangePolicy : ICrossTenantChangePolicy
    {
        public Task<IGenericResult> Permit(string changeName, Guid ownerTenantId, Guid? actorTenantId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IGenericResult>(GenericResult.Success());
    }
}
