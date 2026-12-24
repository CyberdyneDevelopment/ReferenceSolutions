using System;

namespace FdwReferenceMultitenancy.Sql.Services;

/// <summary>
/// Holds the read of the Sql option's row of <c>settings.SqlTenantProviderConfiguration</c>, so that resolving a service that needs the row reads nothing (FDW-9172, h925).
/// </summary>
/// <remarks>
/// A host's container is built and resolved before the store is there (a composition test, the Endpoints phase mapping its routes), so the row is read the first time it is asked for, not
/// when the singleton is resolved. A read that fails throws and is not kept, so the next ask reads again, and no row is assumed while there is none. <c>SqlMultitenancyType</c>'s
/// Initialize asks once, so a host whose store has no row stops at start.
/// </remarks>
public sealed class SqlTenantConfigurationSource
{
    private readonly Func<SqlTenantConfiguration> _read;
    private SqlTenantConfiguration? _row;

    /// <summary>Initializes a new instance of the <see cref="SqlTenantConfigurationSource"/> class.</summary>
    /// <param name="read">Reads the row from the store; it throws when the row is not there, and that is not kept.</param>
    public SqlTenantConfigurationSource(Func<SqlTenantConfiguration> read)
    {
        _read = read;
    }

    /// <summary>Gets the row, reading it the first time it is asked for.</summary>
    public SqlTenantConfiguration Current => _row ??= _read();
}
