using Serilog.Extensions.Logging;
using Serilog.Enrichers.Span;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using FastEndpoints;
using FastEndpoints.Swagger;
using Fdw.Configuration.Abstractions;
using Fdw.Services.Abstractions;
using FdwReferenceHost.Configuration;
using FdwReferenceHost.Extensions;
using FdwReferenceHost.Models;
using Fdw.Services.Agents;
using Fdw.Services.Authentication;
using Fdw.Services.Authentication.Abstractions;
using Fdw.Services.Authentication.Abstractions.Methods;
using Fdw.Services.Authorization;
using Fdw.Services.Calculations;
using Fdw.Services.Calculations.Abstractions;
using Fdw.Services.Calculations.Configuration;
using Fdw.Services.Connections;
using Fdw.Services.HealthChecks.Monitoring;
using Fdw.Services.Abstractions.Health.Monitoring;
using Fdw.Services.Connections.MsSql;
using Fdw.Services.Data;
using Fdw.Services.Data.Abstractions;

using Fdw.Services.Etl;
using Fdw.Services.Messaging;
using Fdw.Services.Multitenancy;
using Fdw.ServiceTypes;
using FdwReferenceApi.Generated;
using Fdw.Services.Notifications;
using Fdw.Services.Pipelines;
using Fdw.Services.Pipelines.Clients;
using Fdw.Services.Pipelines.Clients.Abstractions;
using Fdw.Services.Quality;
using Fdw.Services.Quality.Configuration;
using Fdw.Services.RateLimiting.Extensions;
using Fdw.Services.Resiliency;
using Fdw.Services.Scheduling;
using Fdw.Services.Scheduling.Clients;
using Fdw.Services.Scheduling.Clients.Abstractions;
using Fdw.Services.SecretManagers;
using Fdw.Services.SessionState;
using Fdw.Operations;
using Fdw.Operations.Endpoints;
using Fdw.Services.Settings;
using Fdw.Services.Credentials;
using Fdw.Services.DataVault;
using Fdw.Services.Users;
using Fdw.SignalR;
using Fdw.UI.Themes;
using Fdw.UI.Themes.Configuration;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Hosting;
using FdwReferenceApi.Logging;
using Microsoft.AspNetCore.HttpOverrides;
using Fdw.Web.RestEndpoints.Security;
using FdwReferenceEndpoints;
using Fdw.Web.RestEndpoints.EndpointTypeOptions;
using Fdw.Results;
using Serilog;
using Fdw.Services.Etl.Projects.Providers;
using FdwReferenceConnections.MsSql;
using FdwReferenceConnections.MsSql.DataVault.Registration;
using FdwReferenceCredentials.Sql.Registration;
using Fdw.Services.Credentials.Abstractions;
using Fdw.Services.DataVault.Abstractions;
using Fdw.Services.Identity.Abstractions;
using Fdw.Services.Etl.Abstractions;
using Fdw.Services.Etl.Pipelines;
using Fdw.Services.Pipelines.Abstractions;
using Fdw.Services.Notifications.Abstractions;
using Fdw.Services.Scheduling.Abstractions;
using Fdw.Services.Identity;
using Fdw.Services.Identity.ClientCredentials;
using Fdw.Services.Identity.JwtAssertion;
using Fdw.Services.ExternalIdentityProviders;
using Fdw.Services.ExternalIdentityProviders.Abstractions;
using Fdw.Services.ExternalIdentityProviders.ClaimMapped;
using Fdw.Services.ExternalIdentityProviders.Binding;
using Fdw.Services.Notifications.Services;
using Fdw.Services.Notifications.Configuration;
using Fdw.Services.Scheduling.Abstractions.OptionTypes;
using Fdw.Services.Scheduling.Abstractions.Configuration;
using FdwReferenceNotifications.Email.Registration;
using FdwReferenceNotifications.Teams.Registration;
using FdwReferenceNotifications.Console.Registration;
using FdwReferenceNotifications.System.Registration;
using FdwReferenceNotifications.Webhook.Registration;

namespace FdwReferenceApi;

[ExcludeFromCodeCoverage]
public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        try
        {
            var builder = WebApplication.CreateBuilder(args);

            if (PlatformServices.Logging.Configure(builder, null).IsFailure)
            {
                await Console.Error.WriteLineAsync(
                    "Platform phase 'Logging.Configure' failed before the logger existed, so the host stops.").ConfigureAwait(false);
                return 1;
            }

            var loggerFactory = LoggerFactory.Create(b => b
                .AddSerilog(Log.Logger)
                .SetMinimumLevel(LogLevel.Information));

            var startupLogger = loggerFactory.CreateLogger("FdwReferenceApi.Startup");

            ProgramLog.ApplicationStarting(startupLogger);

            if (!Compose(builder, loggerFactory, startupLogger)) return 1;

            var app = builder.Build();

            if (Failed(PlatformServices.SecretManager.Initialize(app, loggerFactory), startupLogger, "SecretManager.Initialize")) return 1;

            if (Failed(PlatformServices.Endpoints.Initialize(app, loggerFactory, defer: true), startupLogger, "Endpoints.Initialize (deferred)")) return 1;

            if (Failed(PlatformServices.Initialize(app, loggerFactory), startupLogger, "Initialize")) return 1;

            if (Failed(PlatformServices.Endpoints.Initialize(app, loggerFactory), startupLogger, "Endpoints.Initialize")) return 1;

            ProgramLog.ApplicationStarted(startupLogger);
            ProgramLog.SeqAvailable(startupLogger, "http://localhost:5341");

            await app.RunAsync();
            return 0;
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Application terminated unexpectedly");
            return 1;
        }
        finally
        {
            try
            {
                await Log.CloseAndFlushAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);
            }
            catch (TimeoutException)
            {
                await Console.Error.WriteLineAsync(
                    "Serilog teardown exceeded 5.0s — proceeding with shutdown.").ConfigureAwait(false);
            }
            catch (Exception problem)
            {
                // A flush that fails is said here and does not end a host that has stopped cleanly with an exception thrown from this block.
                await Console.Error.WriteLineAsync($"Serilog teardown failed — proceeding with shutdown: {problem}").ConfigureAwait(false);
            }
        }
    }

    /// <summary>
    /// Registers the host's services in the order Main does, up to and including the Register phase: the one sequence a started host and a test of the container share, so the test
    /// builds the provider the host builds (FDW-9172).
    /// </summary>
    /// <param name="builder">The host builder.</param>
    /// <param name="loggerFactory">The logger factory the phases write to.</param>
    /// <param name="startupLogger">The logger a failed phase is written to.</param>
    /// <param name="force">True to run every phase again in a process that has run them (a test), which a host never does.</param>
    /// <returns>True when every phase succeeded; false when one failed and was written to <paramref name="startupLogger"/>.</returns>
    public static bool Compose(WebApplicationBuilder builder, ILoggerFactory loggerFactory, Microsoft.Extensions.Logging.ILogger startupLogger, bool force = false)
    {
        if (Failed(PlatformServices.Connection.Register(builder, loggerFactory, force: force), startupLogger, "Connection.Register")) return false;

        if (Failed(PlatformServices.SecretManager.Register(builder, loggerFactory, force: force), startupLogger, "SecretManager.Register")) return false;

        if (Failed(PlatformServices.ConfigurationGateway.Register(builder, loggerFactory, force: force), startupLogger, "ConfigurationGateway.Register")) return false;

        if (Failed(PlatformServices.Configure(builder, loggerFactory, force), startupLogger, "Configure")) return false;

        if (Failed(PlatformServices.Logging.Register(builder, loggerFactory, force: force), startupLogger, "Logging.Register")) return false;

        if (Failed(PlatformServices.Register(builder, loggerFactory, force), startupLogger, "Register")) return false;

        return true;
    }

    /// <summary>
    /// Whether a platform phase failed. A failed phase is logged by name, with its message or with the fact that it carries none; the caller then stops the host.
    /// </summary>
    private static bool Failed(IGenericResult result, Microsoft.Extensions.Logging.ILogger logger, string phase)
    {
        if (!result.IsFailure)
            return false;

        var failures = result.FailureMessages();
        if (failures.Count > 0)
        {
            // Every message the failure carries, each with its code and its text: the code is the message's number (FDW-6433).
            foreach (var failure in failures)
                ProgramLog.PlatformPhaseFailed(logger, phase, failure.Message.Code ?? string.Empty, failure.Message.Message);
        }
        else if (result.CurrentMessage is { } reason)
            ProgramLog.PlatformPhaseFailed(logger, phase, string.Empty, reason);
        else
            ProgramLog.PlatformPhaseFailedWithoutMessage(logger, phase);

        return true;
    }
}
