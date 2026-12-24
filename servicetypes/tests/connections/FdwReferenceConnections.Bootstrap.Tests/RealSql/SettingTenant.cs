namespace FdwReferenceConnections.Bootstrap.Tests.RealSql;

/// <summary>One tenant of the scratch database: its member, its organization and the values its rows hold.</summary>
public sealed class SettingTenant(string label)
{
    /// <summary>Gets the tenant's short label.</summary>
    public string Label { get; } = label;

    /// <summary>Gets the tenant.</summary>
    public Guid Id { get; } = Guid.NewGuid();

    /// <summary>Gets the tenant's member.</summary>
    public Guid UserId { get; } = Guid.NewGuid();

    /// <summary>Gets the tenant's organization.</summary>
    public Guid OrganizationId { get; } = Guid.NewGuid();

    /// <summary>Gets the tenant row's value.</summary>
    public string TenantValue => $"{Label}-tenant";

    /// <summary>Gets the organization row's value.</summary>
    public string OrganizationValue => $"{Label}-organization";

    /// <summary>Gets the role row's value.</summary>
    public string RoleValue => $"{Label}-role";
}
