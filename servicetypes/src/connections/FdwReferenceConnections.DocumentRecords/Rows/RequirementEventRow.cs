using System;
using Fdw.Documents.Records.Abstractions;
using Fdw.Results;
using Microsoft.Data.SqlClient;

namespace FdwReferenceConnections.DocumentRecords.Rows;

/// <summary>A row of doc.RequirementEvent, one step taken on a requirement (FDW-9032, FDW-9096).</summary>
internal sealed class RequirementEventRow : IRequirementEvent
{
    /// <summary>Initializes a new instance of the <see cref="RequirementEventRow"/> class.</summary>
    /// <param name="id">The Id.</param>
    /// <param name="requirementId">The requirement it was taken on.</param>
    /// <param name="outcome">What was done.</param>
    /// <param name="at">When it was done.</param>
    /// <param name="by">Who did it.</param>
    /// <param name="byUserId">The signed-in user who did it, or null.</param>
    /// <param name="comment">The comment given with it, or null.</param>
    internal RequirementEventRow(Guid id, Guid requirementId, string outcome, DateTimeOffset at, string by, Guid? byUserId, string? comment)
    {
        Id = id;
        RequirementId = requirementId;
        Outcome = outcome;
        At = at;
        By = by;
        ByUserId = byUserId;
        Comment = comment;
    }

    /// <inheritdoc/>
    public Guid Id { get; }

    /// <inheritdoc/>
    public Guid RequirementId { get; }

    /// <inheritdoc/>
    public string Outcome { get; }

    /// <inheritdoc/>
    public DateTimeOffset At { get; }

    /// <inheritdoc/>
    public string By { get; }

    /// <inheritdoc/>
    public Guid? ByUserId { get; }

    /// <inheritdoc/>
    public string? Comment { get; }

    /// <summary>Reads the row the reader is at.</summary>
    /// <param name="reader">The reader at a row.</param>
    /// <returns>The row.</returns>
    internal static IGenericResult<IRequirementEvent> From(SqlDataReader reader) =>
        GenericResult<IRequirementEvent>.Success(new RequirementEventRow(
            reader.GetGuid(reader.GetOrdinal("Id")),
            reader.GetGuid(reader.GetOrdinal("RequirementId")),
            reader.GetString(reader.GetOrdinal("Outcome")),
            reader.GetDateTimeOffset(reader.GetOrdinal("At")),
            reader.GetString(reader.GetOrdinal("By")),
            reader.GuidOrNull("ByUserId"),
            reader.StringOrNull("Comment")));
}
