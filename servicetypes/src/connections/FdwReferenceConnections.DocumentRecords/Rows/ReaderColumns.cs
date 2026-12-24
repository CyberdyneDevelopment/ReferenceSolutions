using System;
using Microsoft.Data.SqlClient;

namespace FdwReferenceConnections.DocumentRecords.Rows;

/// <summary>Reads a column that the table allows to be NULL; a NULL is the member's own "not stated", never a default (FDW-9096).</summary>
internal static class ReaderColumns
{
    /// <summary>Reads a text column that may be NULL.</summary>
    /// <param name="reader">The reader at a row.</param>
    /// <param name="column">The column's name.</param>
    /// <returns>The text, or null when the column is NULL.</returns>
    internal static string? StringOrNull(this SqlDataReader reader, string column) =>
        reader.IsDBNull(reader.GetOrdinal(column)) ? null : reader.GetString(reader.GetOrdinal(column));

    /// <summary>Reads a whole-number column that may be NULL.</summary>
    /// <param name="reader">The reader at a row.</param>
    /// <param name="column">The column's name.</param>
    /// <returns>The number, or null when the column is NULL.</returns>
    internal static int? IntOrNull(this SqlDataReader reader, string column) =>
        reader.IsDBNull(reader.GetOrdinal(column)) ? null : reader.GetInt32(reader.GetOrdinal(column));

    /// <summary>Reads a unique-identifier column that may be NULL.</summary>
    /// <param name="reader">The reader at a row.</param>
    /// <param name="column">The column's name.</param>
    /// <returns>The id, or null when the column is NULL.</returns>
    internal static Guid? GuidOrNull(this SqlDataReader reader, string column) =>
        reader.IsDBNull(reader.GetOrdinal(column)) ? null : reader.GetGuid(reader.GetOrdinal(column));

    /// <summary>Reads a date-time-offset column that may be NULL.</summary>
    /// <param name="reader">The reader at a row.</param>
    /// <param name="column">The column's name.</param>
    /// <returns>The time, or null when the column is NULL.</returns>
    internal static DateTimeOffset? DateTimeOffsetOrNull(this SqlDataReader reader, string column) =>
        reader.IsDBNull(reader.GetOrdinal(column)) ? null : reader.GetDateTimeOffset(reader.GetOrdinal(column));
}
