using System.Collections.Generic;
using Fdw.Results;
using Fdw.Services.Connections.MsSql;
using Fdw.Services.Connections.MsSql.Authentication;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;

namespace FdwReferenceConnections.MsSql;

/// <summary>
/// The part of a SQL Server connection string that carries what a connection states (server, database, application name and its authentication),
/// built through <see cref="SqlConnectionStringBuilder"/>'s typed properties, which quote every value, and read back by the identity check.
/// </summary>
/// <remarks>
/// The factory opens a connection on this builder plus the tuning settings it declares. The check that decides whether a connection acts as the host
/// reads the same builder, parsed again as the driver would parse the final string, so what it answers is what the string says.
/// </remarks>
public static class MsSqlConnectionString
{
    /// <summary>Builds the builder that carries the connection's server, database, application name and authentication.</summary>
    /// <param name="configuration">The connection's configuration.</param>
    /// <param name="authentication">The authentication type the connection names.</param>
    /// <param name="authenticationValues">The connection's authentication values.</param>
    /// <param name="resolvedPassword">The secret the provider fetched, or null when none was.</param>
    /// <param name="logger">The logger a refusal is written to.</param>
    /// <returns>The builder, or the failure that refused a value.</returns>
    public static IGenericResult<SqlConnectionStringBuilder> Identity(
        MsSqlConnectionConfiguration configuration,
        MsSqlAuthenticationConfiguration authentication,
        IReadOnlyDictionary<string, string?> authenticationValues,
        string? resolvedPassword,
        ILogger logger)
    {
        var builder = new SqlConnectionStringBuilder { DataSource = ServerPart(configuration) };

        if (!string.IsNullOrEmpty(configuration.Database))
            builder.InitialCatalog = configuration.Database;

        if (!string.IsNullOrEmpty(configuration.ApplicationName))
            builder.ApplicationName = configuration.ApplicationName;

        var applied = authentication.ApplyAuthentication(builder, authenticationValues, resolvedPassword, logger);
        return applied.IsSuccess
            ? GenericResult<SqlConnectionStringBuilder>.Success(builder)
            : applied.ToNewResult<SqlConnectionStringBuilder>();
    }

    /// <summary>Says whether the string the connection would be opened with signs in as the host.</summary>
    /// <param name="identity">The builder <see cref="Identity"/> returned.</param>
    /// <returns><see langword="true"/> when the string asks for integrated security, or for any authentication method that is not a login the connection itself carries (SQL password or service principal).</returns>
    /// <remarks>
    /// Read from the final string, parsed again: integrated security and trusted connection are one setting, and an authentication method other than SQL
    /// password or service principal takes the identity the host process has. No authentication type of this connection builds the Entra password method,
    /// which the driver has marked obsolete, so a string that states it is read as signing in as the host.
    /// </remarks>
    public static bool ActsAsHost(SqlConnectionStringBuilder identity)
    {
        var final = new SqlConnectionStringBuilder(identity.ConnectionString);
        return final.IntegratedSecurity
            || (final.Authentication != SqlAuthenticationMethod.NotSpecified
                && final.Authentication != SqlAuthenticationMethod.SqlPassword
                && final.Authentication != SqlAuthenticationMethod.ActiveDirectoryServicePrincipal);
    }

    // Why: named instances and non-default ports are both expressed as part of the DataSource value itself
    // (SqlConnectionStringBuilder has no separate Port/InstanceName property).
    private static string ServerPart(MsSqlConnectionConfiguration configuration)
    {
        if (!string.IsNullOrEmpty(configuration.InstanceName))
            return $"{configuration.Server}\\{configuration.InstanceName}";
        if (configuration.Port != 1433 && configuration.Port > 0)
            return $"{configuration.Server},{configuration.Port}";
        return configuration.Server;
    }
}
