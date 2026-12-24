using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading.Tasks;
using Fdw.Operations;
using Fdw.Results;
using Fdw.ServiceTypes;
using FdwReference_Etl_Server.Generated;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Etl;
using Fdw.Services.Etl.Abstractions.Execution;
using Fdw.Services.Etl.Execution;
using Fdw.Services.Multitenancy;
using Fdw.Services.Pipelines;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Reference.Etl.Server.Logging;
using Microsoft.Extensions.Hosting;
using Serilog;

namespace Reference.Etl.Server;

[ExcludeFromCodeCoverage]
public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        try
        {
            var builder = WebApplication.CreateBuilder(args);

            if (PlatformServices.Logging.Configure(builder, null).IsFailure) return 1;

            var loggerFactory = LoggerFactory.Create(b => b
                .AddSerilog(Log.Logger)
                .SetMinimumLevel(LogLevel.Information));

            var startupLogger = loggerFactory.CreateLogger("Reference.Etl.Server.Startup");

            if (!Compose(builder, loggerFactory, startupLogger)) return 1;

            var app = builder.Build();

            using (new SystemAuthenticationContextScope(app.Services.GetRequiredService<IAuthenticationContextAccessor>()))
            {
                if (Failed(PlatformServices.SecretManager.Initialize(app, loggerFactory), startupLogger, "SecretManager.Initialize")) return 1;

                PlatformServices.Endpoints.Initialize(app, loggerFactory, defer: true);

                if (Failed(PlatformServices.Initialize(app, loggerFactory), startupLogger, "Initialize")) return 1;

                if (Failed(PlatformServices.Endpoints.Initialize(app, loggerFactory), startupLogger, "Endpoints.Initialize")) return 1;

                ProgramLog.ServerStarted(startupLogger);
            }

            await app.RunAsync();
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"ETL Server terminated unexpectedly: {ex}");
            Log.Fatal(ex, "ETL Server terminated unexpectedly");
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

        ProgramLog.ServerStarting(startupLogger);

        if (Failed(PlatformServices.Configure(builder, loggerFactory, force), startupLogger, "Configure")) return false;

        if (Failed(PlatformServices.Logging.Register(builder, loggerFactory, force: force), startupLogger, "Logging.Register")) return false;

        if (Failed(PlatformServices.Register(builder, loggerFactory, force), startupLogger, "Register")) return false;

        return true;
    }

    /// <summary>
    /// Says whether a platform phase failed, and when it did, prints every message the failure carries with its code and its text, so the host that stops says
    /// why in the message's own number (FDW-6433).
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
