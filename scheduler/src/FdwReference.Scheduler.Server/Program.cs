using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading.Tasks;
using FastEndpoints;
using Fdw.ServiceTypes;
using Fdw.Results;
using FdwReference_Scheduler_Server.Generated;
using Fdw.Services.Authentication;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Connections;
using Fdw.Services.Connections.MsSql;
using Fdw.Services.Data;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.Multitenancy.Abstractions;
using Fdw.Services.Abstractions;
using Fdw.Services.Resiliency;
using Fdw.Services.Scheduling;
using Fdw.Services.Scheduling.Abstractions;
using Fdw.Services.Credentials;
using Fdw.Services.DataVault;
using Fdw.Services.SecretManagers;
using Fdw.Services.Users;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Reference.Scheduler.Server.Logging;
using Fdw.Web.RestEndpoints.Security;
using Microsoft.Extensions.Hosting;
using Serilog;
using FdwReferenceConnections.MsSql;

namespace Reference.Scheduler.Server;

[ExcludeFromCodeCoverage]
public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        try
        {
            var builder = WebApplication.CreateBuilder(args);

            // The logging domain reads its sinks from server-config/log, as reference-api and reference-etl do;
            // a hand-built UseSerilog reading the (deleted) appsettings left every runtime log without a sink.
            var loggingConfigured = PlatformServices.Logging.Configure(builder, null);
            if (loggingConfigured.IsFailure)
            {
                Log.Fatal("PlatformServices.Logging.Configure failed: {Reason}", loggingConfigured.CurrentMessage);
                return 1;
            }

            var loggerFactory = LoggerFactory.Create(b => b
                .AddSerilog(Log.Logger)
                .SetMinimumLevel(LogLevel.Information));

            var startupLogger = loggerFactory.CreateLogger("Reference.Scheduler.Server.Startup");

            StartupLog.ServerStarting(startupLogger);

            if (!Compose(builder, loggerFactory, startupLogger)) return 1;

            var app = builder.Build();

            var authContextAccessor = app.Services.GetRequiredService<IAuthenticationContextAccessor>();
            authContextAccessor.Current = new SystemAuthenticationContext();

            // Why endpoints are deferred, initialized, then run: the host features (forwarded headers at
            // position 10, empty-body handling) install their middleware in PlatformServices.Initialize, and the
            // composed request pipeline must come after them. Behind the TLS-terminating proxy, HTTPS redirection
            // that ran before the forwarded headers were read would see every request as http.
            PlatformServices.Endpoints.Initialize(app, loggerFactory, defer: true);

            if (Failed(PlatformServices.Initialize(app, loggerFactory), startupLogger, "Initialize")) return 1;

            if (Failed(PlatformServices.Endpoints.Initialize(app, loggerFactory), startupLogger, "Endpoints.Initialize")) return 1;

            var schedulerProvider = app.Services.GetRequiredService<ISchedulerConfigurationProvider>();

            var domainResult = await schedulerProvider.Get().ConfigureAwait(false);
            if (!domainResult.IsSuccess)
            {
                StartupLog.SchedulerConfigurationUnreadable(
                    startupLogger, domainResult.CurrentMessage ?? string.Empty);
                return 1;
            }

            if (domainResult.Value is not { Count: > 0 } list)
            {
                StartupLog.SchedulerConfigurationMissing(startupLogger);
                return 1;
            }

            var schedulerImplementation = list[0];
            if (string.IsNullOrEmpty(schedulerImplementation.DataStoreName) ||
                string.IsNullOrEmpty(schedulerImplementation.PathName) ||
                string.IsNullOrEmpty(schedulerImplementation.ScheduleContainerName))
            {
                StartupLog.SchedulerConfigurationIncomplete(
                    startupLogger,
                    schedulerImplementation.DataStoreName,
                    schedulerImplementation.PathName,
                    schedulerImplementation.ScheduleContainerName);
                return 1;
            }

            StartupLog.ServerStarted(startupLogger);

            authContextAccessor.Current = null;

            await app.RunAsync();
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Scheduler Server terminated unexpectedly: {ex}");
            Log.Fatal(ex, "Scheduler Server terminated unexpectedly");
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
    /// Says whether a platform phase failed, and when it did, prints every message the failure carries with its code and its text, so the host that stops says why in the message's own number (FDW-6433).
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
                StartupLog.PlatformPhaseFailed(logger, phase, failure.Message.Code ?? string.Empty, failure.Message.Message);
        }
        else if (result.CurrentMessage is { } reason)
            StartupLog.PlatformPhaseFailed(logger, phase, string.Empty, reason);
        else
            StartupLog.PlatformPhaseFailedWithoutMessage(logger, phase);

        return true;
    }
}
