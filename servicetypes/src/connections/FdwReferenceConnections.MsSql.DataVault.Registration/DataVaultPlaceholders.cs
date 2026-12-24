using Fdw.Conventions;

namespace FdwReferenceConnections.MsSql.DataVault.Registration;

/// <summary>
/// Text the credential vault shows where a value is absent, which can never be a valid value itself (FDW-8471, FDW-8491).
/// </summary>
/// <remarks>Why declared here: FDW055 accepts a placeholder only as a [PlaceholderText] constant, never a bare literal.</remarks>
[PlaceholderText]
internal static class DataVaultPlaceholders
{
    /// <summary>The name logged for a vault whose configuration is missing, where its id would stand.</summary>
    public const string NoConfiguration = "(null)";
}
