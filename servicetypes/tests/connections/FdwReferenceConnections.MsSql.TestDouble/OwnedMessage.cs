using Fdw.Data;

namespace FdwReferenceConnections.MsSql.TestDouble;

/// <summary>A row only its owner sees.</summary>
[GenerateMapper]
public sealed class OwnedMessage
{
    /// <summary>Gets or sets the row's id.</summary>
    public Guid Id { get; set; }

    /// <summary>Gets or sets the person who owns the row.</summary>
    public Guid OwnerId { get; set; }

    /// <summary>Gets or sets the text.</summary>
    public string Body { get; set; } = string.Empty;
}
