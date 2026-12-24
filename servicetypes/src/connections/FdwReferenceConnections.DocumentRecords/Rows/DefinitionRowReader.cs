using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Fdw.Documents.Records.Abstractions.Definitions;
using Fdw.Documents.Records.Abstractions.Results;
using Fdw.Results;
using FdwReferenceConnections.DocumentRecords.Logging;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceConnections.DocumentRecords.Rows;

/// <summary>
/// Reads the parts of a stored definition that are not plain columns: a principal's kind and value, a workflow point and the child lists a read carries as JSON
/// (FDW-9096). A part that is not what the table says it holds is a coded, logged failure of the read, never a substituted value.
/// </summary>
internal sealed class DefinitionRowReader
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    private readonly ILogger _logger;
    private readonly string _kind;
    private readonly string _code;

    /// <summary>Initializes a new instance of the <see cref="DefinitionRowReader"/> class.</summary>
    /// <param name="logger">The connection's logger.</param>
    /// <param name="kind">The kind of definition the row is, a <see cref="DefinitionKinds"/> name.</param>
    /// <param name="code">The row's code, for a failure.</param>
    internal DefinitionRowReader(ILogger logger, string kind, string code)
    {
        _logger = logger ?? NullLogger.Instance;
        _kind = kind;
        _code = code;
    }

    /// <summary>Reads a principal stored as a kind column and a value column.</summary>
    /// <param name="kind">The stored kind name, or null.</param>
    /// <param name="value">The stored value, or null.</param>
    /// <param name="member">The member the pair is, for a failure.</param>
    /// <returns>The principal; a success with no value when both are NULL; a failure when only one is, or the kind is not one of the principal kinds.</returns>
    internal IGenericResult<IDefinitionPrincipal?> Principal(string? kind, string? value, string member)
    {
        if (kind is null && value is null)
            return GenericResult<IDefinitionPrincipal?>.Success(null);

        if (kind is null || value is null)
            return Invalid<IDefinitionPrincipal?>($"{member} states a principal kind or a value but not both");

        var resolved = PrincipalKinds.ByName(kind);
        return ReferenceEquals(resolved, PrincipalKinds.NotFound)
            ? Invalid<IDefinitionPrincipal?>($"{member} names the principal kind '{kind}', and the kinds are {string.Join(", ", PrincipalKinds.All().Select(known => known.Name))}")
            : GenericResult<IDefinitionPrincipal?>.Success(new PrincipalValue(resolved, value));
    }

    /// <summary>Reads the principals of a child table, carried as the JSON of a FOR JSON subquery in position order.</summary>
    /// <param name="json">The JSON text; NULL when the child table has no row for the definition.</param>
    /// <param name="member">The member the list is, for a failure.</param>
    /// <returns>The principals in position order, none when the child table has no row.</returns>
    internal IGenericResult<IReadOnlyList<IDefinitionPrincipal>> Principals(string? json, string member)
    {
        var stored = Items<StoredPrincipal>(json, member);
        if (stored.IsFailure || stored.Value is not { } rows)
            return stored.ToNewResult<IReadOnlyList<IDefinitionPrincipal>>();

        var principals = new List<IDefinitionPrincipal>();
        foreach (var row in rows)
        {
            var principal = Principal(row.Kind, row.Value, member);
            if (principal.IsFailure || principal.Value is not { } found)
                return principal.ToNewResult<IReadOnlyList<IDefinitionPrincipal>>();

            principals.Add(found);
        }

        return GenericResult<IReadOnlyList<IDefinitionPrincipal>>.Success(principals);
    }

    /// <summary>Reads a workflow point stored as a kind column and a code column.</summary>
    /// <param name="kind">The stored kind name.</param>
    /// <param name="code">The stored code.</param>
    /// <param name="member">The member the point is, for a failure.</param>
    /// <returns>The point, or a failure when the kind is not one of the workflow point kinds.</returns>
    internal IGenericResult<IWorkflowPoint> Point(string kind, string code, string member)
    {
        var resolved = WorkflowPointKinds.ByName(kind);
        return ReferenceEquals(resolved, WorkflowPointKinds.NotFound)
            ? Invalid<IWorkflowPoint>($"{member} names the workflow point kind '{kind}', and the kinds are {string.Join(", ", WorkflowPointKinds.All().Select(known => known.Name))}")
            : GenericResult<IWorkflowPoint>.Success(new WorkflowPointValue(resolved, code));
    }

    /// <summary>Reads a child list carried as the JSON of a FOR JSON subquery in position order.</summary>
    /// <typeparam name="TItem">The item type the JSON rows bind to.</typeparam>
    /// <param name="json">The JSON text; NULL when the child table has no row for the definition.</param>
    /// <param name="member">The member the list is, for a failure.</param>
    /// <returns>The items in position order, none when the child table has no row; a failure when the text is not JSON of the item type.</returns>
    internal IGenericResult<IReadOnlyList<TItem>> Items<TItem>(string? json, string member)
    {
        if (json is null)
            return GenericResult<IReadOnlyList<TItem>>.Success([]);

        try
        {
            return JsonSerializer.Deserialize<List<TItem>>(json, Json) is { } items
                ? GenericResult<IReadOnlyList<TItem>>.Success(items)
                : Invalid<IReadOnlyList<TItem>>($"{member} is not a list");
        }
        catch (JsonException ex)
        {
            return Invalid<IReadOnlyList<TItem>>($"{member} is not readable: {ex.Message}");
        }
    }

    /// <summary>Reads a stored text the definition must state: a blank one is a failure, never replaced by another field.</summary>
    /// <param name="value">The stored text.</param>
    /// <param name="member">The member the text is of.</param>
    /// <returns>The text, or the failure of a blank one.</returns>
    internal IGenericResult<string> Required(string value, string member) =>
        string.IsNullOrWhiteSpace(value)
            ? Invalid<string>($"{member} is blank")
            : GenericResult<string>.Success(value);

    private IGenericResult<T> Invalid<T>(string reason)
    {
        return GenericResult<T>.Failure(
            DocumentRecordResultCodes.ByName("DocumentDefinitionBodyInvalid"),
            _logger,
            ResultDetails.Create("Kind", _kind, "Code", _code, "Reason", reason));
    }
}
