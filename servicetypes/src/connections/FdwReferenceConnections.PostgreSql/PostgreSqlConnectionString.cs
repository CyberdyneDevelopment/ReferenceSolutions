using System;
using System.Collections.Generic;
using Fdw.Results;
using Fdw.Services.Connections.PostgreSql;
using Fdw.Services.Connections.PostgreSql.Authentication;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace FdwReferenceConnections.PostgreSql;

/// <summary>
/// The part of a PostgreSQL connection string that carries what a connection states (host, port, database, application name, search path and its
/// authentication), built through <see cref="NpgsqlConnectionStringBuilder"/>'s typed properties, which quote every value, and read back by the identity check.
/// </summary>
/// <remarks>
/// The factory opens a connection on this builder plus the tuning settings it declares. The check that decides whether a connection acts as the host
/// reads the same builder, parsed again as the driver would parse the final string, so what it answers is what the string says.
/// </remarks>
public static class PostgreSqlConnectionString
{
    /// <summary>Builds the builder that carries the connection's host, port, database, application name, search path and authentication.</summary>
    /// <param name="configuration">The connection's configuration.</param>
    /// <param name="authentication">The authentication type the connection names.</param>
    /// <param name="authenticationValues">The connection's authentication values.</param>
    /// <param name="resolvedSecret">The secret the provider fetched, or null when none was.</param>
    /// <param name="logger">The logger a refusal is written to.</param>
    /// <returns>The builder, or the failure that refused a value.</returns>
    public static IGenericResult<NpgsqlConnectionStringBuilder> Identity(
        PostgreSqlConnectionConfiguration configuration,
        PostgreSqlAuthenticationConfiguration authentication,
        IReadOnlyDictionary<string, string?> authenticationValues,
        string? resolvedSecret,
        ILogger logger)
    {
        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = configuration.Host,
            Port = configuration.Port,
        };

        if (!string.IsNullOrEmpty(configuration.Database))
            builder.Database = configuration.Database;

        if (!string.IsNullOrEmpty(configuration.ApplicationName))
            builder.ApplicationName = configuration.ApplicationName;

        if (!string.Equals(configuration.DefaultSchema, "public", StringComparison.Ordinal))
            builder.SearchPath = configuration.DefaultSchema;

        var applied = authentication.ApplyAuthentication(builder, authenticationValues, resolvedSecret, logger);
        return applied.IsSuccess
            ? GenericResult<NpgsqlConnectionStringBuilder>.Success(builder)
            : applied.ToNewResult<NpgsqlConnectionStringBuilder>();
    }

    /// <summary>Says whether the string the connection would be opened with signs in as the host.</summary>
    /// <param name="identity">The builder <see cref="Identity"/> returned.</param>
    /// <returns><see langword="true"/> when the string reads a password file, a client certificate or key or a root certificate from the host, or names no user, so the driver signs in as the operating-system user of the host process.</returns>
    /// <remarks>Read from the final string, parsed again, so what it answers is what the driver is given.</remarks>
    public static bool ActsAsHost(NpgsqlConnectionStringBuilder identity)
    {
        var final = new NpgsqlConnectionStringBuilder(identity.ConnectionString);
        return string.IsNullOrEmpty(final.Username)
            || !string.IsNullOrEmpty(final.Passfile)
            || !string.IsNullOrEmpty(final.SslCertificate)
            || !string.IsNullOrEmpty(final.SslKey)
            || !string.IsNullOrEmpty(final.RootCertificate);
    }
}
