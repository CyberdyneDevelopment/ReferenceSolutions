using System;
using System.Collections.Generic;
using System.Linq;
using Fdw.Collections;
using Fdw.Results;
using Fdw.ServiceTypes;
using FdwReferenceConnections.MsSql.Logging;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FdwReferenceConnections.MsSql;

/// <summary>The host's settings for sessions limited to their own database (FDW-10829), read from the configuration section <c>MsSql</c>.</summary>
public static class MsSqlSessionSettings
{
    /// <summary>The configuration section.</summary>
    public const string Section = "MsSql";

    /// <summary>The setting that holds the Ids of the connections that may reach other databases.</summary>
    public const string Listed = "ConnectionsThatMayReachOtherDatabases";

    /// <summary>The setting that holds how many seconds the answer of the reach check is kept.</summary>
    public const string KeptSeconds = "SessionReachKeptSeconds";

    /// <summary>Reads the listed connections: the host's configuration, else the host's override, else what the type declares.</summary>
    /// <param name="builder">The host being built.</param>
    /// <param name="option">The connection type.</param>
    /// <param name="logger">The logger.</param>
    /// <returns>The Ids, or the coded refusal of a text that is not an Id.</returns>
    public static IGenericResult<IReadOnlyList<Guid>> ListedConnections(IHostApplicationBuilder builder, ITypeOption option, ILogger logger)
    {
        var section = builder.Configuration.GetSection(Section + ":" + Listed);
        List<string> texts = [.. section.GetChildren().Select(child => child.Value).Prepend(section.Value).OfType<string>().Where(text => text.Length > 0)];
        if (texts.Count == 0)
        {
            return ServiceTypeDefaults.TryResolve(option, Listed, out var value) && value is IReadOnlyList<Guid> declared
                ? GenericResult<IReadOnlyList<Guid>>.Success(declared)
                : GenericResult<IReadOnlyList<Guid>>.Failure(MsSqlSessionLogger.ListNotDeclared(logger));
        }

        List<Guid> listed = [];
        foreach (var text in texts)
        {
            if (!Guid.TryParse(text, out var id))
                return GenericResult<IReadOnlyList<Guid>>.Failure(MsSqlSessionLogger.ListedIdNotAnId(logger, text));

            listed.Add(id);
        }

        return GenericResult<IReadOnlyList<Guid>>.Success(listed);
    }
}
