namespace FdwReferenceConnections.MsSql.Discovery;

/// <summary>
/// What SQL Server says of a table's keys, independent of whether the key rows themselves are visible to the login (FDW-6309).
/// </summary>
/// <param name="Schema">The table's schema.</param>
/// <param name="Table">The table's name.</param>
/// <param name="HasPrimaryKey">1 when the table has a primary key, 0 when it has none, null when SQL Server answers nothing because the login cannot see the table's metadata.</param>
/// <param name="HasForeignKey">1 when the table has a foreign key, 0 when it has none, null when SQL Server answers nothing because the login cannot see the table's metadata.</param>
public sealed record TableKeyProperties(string Schema, string Table, int? HasPrimaryKey, int? HasForeignKey);
