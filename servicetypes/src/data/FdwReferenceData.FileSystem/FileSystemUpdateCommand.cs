using System.Collections.Generic;
using Fdw.Commands.Data.Abstractions;
using Fdw.Data.Abstractions;

namespace FdwReferenceData.FileSystem;

/// <summary>
/// The native FileSystem command that mutates existing rows IN PLACE (the literal, non-versioning
/// <c>Update</c> the config <c>UpdateCommand</c> emits). Carries the record POCO whose mapped values
/// replace the matched rows' non-key columns, plus the <see cref="Filter"/> that identifies which rows
/// to mutate. The <c>FileSystemConfigurationWriter</c> keeps each matched row's physical RowId and
/// version flags untouched and rewrites the whole file.
/// </summary>
public sealed class FileSystemUpdateCommand : FileSystemRecordCommand
{
    /// <summary>
    /// Initializes a new instance of the <see cref="FileSystemUpdateCommand"/> class.
    /// </summary>
    /// <param name="relativePath">The file path relative to the connection root.</param>
    /// <param name="container">The configured container to write.</param>
    /// <param name="record">The record POCO whose mapped values replace the matched rows' columns.</param>
    /// <param name="filter">The filter expression identifying which rows to mutate.</param>
    /// <param name="returnColumns">The columns to return for each row modified, already validated against the container; none answers a row count.</param>
    /// <param name="sets">The columns the update states it sets (FDW-8698); none writes every column the record carries.</param>
    /// <param name="selection">The selection of fields and null handling the update states (FDW-8719); none states no selection.</param>
    public FileSystemUpdateCommand(
        string relativePath,
        IDataContainer container,
        object record,
        IFilterExpression? filter,
        IReadOnlyList<string>? returnColumns = null,
        IReadOnlyList<string>? sets = null,
        UpdateFieldSelection? selection = null)
        : base("Update", relativePath, container)
    {
        Record = record;
        Filter = filter;
        ReturnColumns = returnColumns;
        Sets = sets;
        Selection = selection;
    }

    /// <summary>Gets the record POCO whose mapped values replace the matched rows' non-key columns.</summary>
    public object Record { get; }

    /// <summary>Gets the filter expression (WHERE clause) identifying which rows to mutate.</summary>
    public IFilterExpression? Filter { get; }

    /// <summary>Gets the names of the columns to return for each row modified; none or empty answers a row count.</summary>
    public IReadOnlyList<string>? ReturnColumns { get; }

    /// <summary>Gets the columns the update states it sets (FDW-8698): only these are written. None writes every column the record carries.</summary>
    public IReadOnlyList<string>? Sets { get; }

    /// <summary>Gets the fields the update selects by column list, datum type list or all, with what it does with a null value (FDW-8719); none states no selection.</summary>
    public UpdateFieldSelection? Selection { get; }
}
