using System;
using System.IO;
using System.Linq;
using Fdw.Services.Apps;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Configuration;
using Fdw.Services.Data;
using Fdw.ServiceTypes;
using Fdw.Services.Etl.Execution;
using Fdw.Services.Etl.Execution.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using Reference_Etl_Server_Tests.Generated;
using Xunit;

namespace Reference.Etl.Server.Tests;

/// <summary>
/// FDW-9172 (hs876): the host's container, built as the host builds it, is resolvable before any hosted service has started. FastEndpoints builds a route's endpoint, and its services,
/// while the host maps its routes, which is before the hosted services start; on 1.8.1 a singleton that read the claim settings' holder when it was resolved stopped the ETL host there, and
/// no test built the container or mapped a route, so the next round did not see it.
/// </summary>
/// <remarks>
/// What this builds and what it does not: <see cref="Program.Compose"/> is the sequence Main runs up to the Register phase, over the host's real <c>configurationSchema.json</c>; the
/// provider is built with scope validation and validation on build; no hosted service is started, and the phases that read the configuration store (PlatformServices.Initialize) are not run, since
/// a CI test job has no store; the Endpoints phase runs, which is where hs876 failed. The started host and its scenarios are the build owner's hosts round.
/// </remarks>
[Collection("HostSchemaEnvironment")]
public sealed class HostResolvesBeforeStartTests
{
    private static (WebApplication App, IServiceCollection Services) Built()
    {
        // The host's own name, as the entry assembly gives it to Main: a role declaration is made for the application that registers it, and the test runner's name is not that application.
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(Program).Assembly.GetName().Name,
            ContentRootPath = AppContext.BaseDirectory,
        });
        var captured = new CapturedLog();
        // Not disposed: the platform keeps the factory it is given in process-wide state, and a later test in the process (the Multitenancy start tests) is handed it (ABSTRACTIONS3-11067).
        var loggerFactory = LoggerFactory.Create(logging => logging.AddProvider(captured).SetMinimumLevel(LogLevel.Information));
        PlatformServices.Logging.Configure(builder, null, force: true).IsSuccess.ShouldBeTrue("Logging.Configure");

        // The schema file the host ships sits in the test's output folder; the loader reads the name it is given from the working directory, which the runner does not set there.
        var schemaFileName = ConfigurationGatewayTypes.SchemaFileName;
        ConfigurationGatewayTypes.SchemaFileName = Path.Combine(AppContext.BaseDirectory, schemaFileName);
        try
        {
            Program.Compose(builder, loggerFactory, loggerFactory.CreateLogger("Startup"), force: true).ShouldBeTrue("the host's registration sequence failed:" + Environment.NewLine + captured.Text);
        }
        finally
        {
            ConfigurationGatewayTypes.SchemaFileName = schemaFileName;
        }

        builder.Host.UseServiceProviderFactory(new DefaultServiceProviderFactory(ContainerValidation.Options));
        return (builder.Build(), builder.Services);
    }

    [Fact]
    public void EverySingletonTheHostRegistersIsResolvedBeforeAnyHostedServiceHasStarted()
    {
        using var environment = SlotFileScope.OnSlotA();
        var (app, services) = Built();
        using var _ = app;

        var findings = SingletonResolution.ResolveAll(services, app.Services, NullLogger.Instance);

        findings.ShouldBeEmpty(string.Join(" | ", findings.Select(finding => $"{finding.Code}: {finding.Message}")));
    }

    [Fact]
    public void EveryRouteIsMappedBeforeAnyHostedServiceHasStarted()
    {
        using var environment = SlotFileScope.OnSlotA();
        var (app, _) = Built();
        using var _ = app;

        // The host's own Endpoints phase: FastEndpoints builds every endpoint, and so the services its factory or constructor takes, while it maps the routes.
        using var system = new SystemAuthenticationContextScope(app.Services.GetRequiredService<IAuthenticationContextAccessor>());
        var mapped = PlatformServices.Endpoints.Initialize(app, NullLoggerFactory.Instance, force: true);

        mapped.IsSuccess.ShouldBeTrue(string.Join(" | ", mapped.Messages.Select(message => $"{message.Code}: {message.Message}")));
    }

    /// <summary>
    /// This host lists pipelines and deletes them, so it requires the links between a pipeline and its apps (FDW-10001): without the apps package it refuses <c>?app=</c>, and a pipeline it
    /// deletes keeps its links.
    /// </summary>
    [Fact]
    public void TheHostHasTheLinksBetweenPipelinesAndApps()
    {
        using var environment = SlotFileScope.OnSlotA();
        var (app, _) = Built();
        using var _ = app;

        app.Services.GetService<IConfigurationAppLinks>().ShouldBeOfType<AppLinks>();
    }

    [Fact]
    public void NoHostedServiceIsRegisteredAfterTheServerThatServesRequests()
    {
        using var environment = SlotFileScope.OnSlotA();
        var (app, _) = Built();
        using var _ = app;

        // Hosted services start in the order they are registered, so a service registered after the server starts after the first request can be served: the guarantee that the
        // services which fill a holder (the claim settings, the trigger queue, the stop grace) have started before a request is read here.
        var hosted = app.Services.GetServices<IHostedService>().ToList();
        var server = hosted.FindIndex(service => string.Equals(service.GetType().Name, "GenericWebHostService", StringComparison.Ordinal));

        server.ShouldBeGreaterThanOrEqualTo(0, "the host registers no web server as a hosted service");
        server.ShouldBe(hosted.Count - 1, "a hosted service is registered after the server: " + string.Join(", ", hosted.Skip(server + 1).Select(service => service.GetType().Name)));
        hosted.FindIndex(service => service is PipelineRunClaimSettingsHolder).ShouldBeGreaterThanOrEqualTo(0, "the ETL host registers the holder of the claim settings");
        hosted.FindIndex(service => service is PipelineStopGrace).ShouldBeGreaterThanOrEqualTo(0, "the ETL host registers the stop grace");
        hosted.FindIndex(service => service is PipelineExecutionBackgroundService).ShouldBeGreaterThanOrEqualTo(0, "the ETL host registers the executor that opens the trigger queue");
    }
}
