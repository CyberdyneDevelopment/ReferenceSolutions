using System;
using System.Globalization;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Abstractions;
using Fdw.Documents.Records.Abstractions.Capabilities;
using Fdw.Documents.Records.Abstractions.Commands;
using Fdw.Documents.Records.Abstractions.Links;
using Fdw.Documents.Records.Abstractions.Results;
using Fdw.Results;
using Fdw.Services.Connections.Abstractions;
using FdwReferenceConnections.DocumentRecords.Handlers;
using FdwReferenceConnections.DocumentRecords.Logging;
using FdwReferenceConnections.DocumentRecords.Sql;
using FdwReferenceConnections.MsSql;
using Microsoft.Extensions.Logging;

namespace FdwReferenceConnections.DocumentRecords;

/// <summary>
/// SQL Server keeps an organization's document records (FDW-3731): this wraps a <see cref="MsSqlConnection"/> and carries out FDW's document
/// record commands (FDW-3673) as SQL over the doc tables of the database it reaches (databases/DocumentRecordsDb). Each write and the raise
/// of the organization's revision run in one transaction, so it declares <c>AtomicRevisionWrites</c>.
/// </summary>
/// <remarks>
/// Every statement runs on one of the SQL Server connection's pooled connections, with its command timeout and the caller's session
/// context, the way the script extension's do. Values are SQL parameters and never part of the text; the tables are named here and only
/// here. It holds no state of its own: FDW makes one for each lookup.
/// </remarks>
public sealed class MsSqlDocumentRecordConnection : IDocumentRecordConnection
{
    /// <summary>The kinds of target a link may reach.</summary>
    internal static readonly IReadOnlyList<string> TargetKinds = [LinkTargetKinds.Document, LinkTargetKinds.Record];

    private readonly MsSqlConnection _connection;
    private readonly IGenericConnection _generic;
    private readonly DocumentRecordSql _sql;

    /// <summary>Initializes a new instance of the <see cref="MsSqlDocumentRecordConnection"/> class.</summary>
    /// <param name="connection">The SQL Server connection the records are kept through.</param>
    public MsSqlDocumentRecordConnection(MsSqlConnection connection)
    {
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _generic = connection;
        _sql = new DocumentRecordSql(connection);
        RecordCapabilities = [DocumentRecordCapabilities.ByName("AtomicRevisionWrites")];
    }

    /// <inheritdoc/>
    public IReadOnlyCollection<IDocumentRecordCapability> RecordCapabilities { get; }

    /// <inheritdoc/>
    public string Id => _generic.Id;

    /// <inheritdoc/>
    public string ServiceType => _generic.ServiceType;

    /// <inheritdoc/>
    public bool IsAvailable => _generic.IsAvailable;

    /// <inheritdoc/>
    public string Name => _generic.Name;

    /// <inheritdoc/>
    public async Task<IGenericResult<T>> Execute<T>(IDocumentRecordCommand<T> command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.FirstProblem() is { } problem)
            return NotAnswered<T>(command.CommandType, problem);

        var handler = DocumentRecordCommandHandlers.ByName(command.CommandType);
        if (ReferenceEquals(handler, DocumentRecordCommandHandlers.NotFound))
            return NotAnswered<T>(command.CommandType, "no statement of this connection answers it");

        return await handler.Invoke(command, this, cancellationToken).ConfigureAwait(false) is IGenericResult<T> typed
            ? typed
            : NotAnswered<T>(command.CommandType, "its answer is not the result type the command asks for");
    }

    /// <inheritdoc/>
    public Task<IGenericResult<T>> Execute<T>(IGenericCommand command, CancellationToken cancellationToken = default) =>
        _generic.Execute<T>(command, cancellationToken);

    /// <inheritdoc/>
    public Task<IGenericResult> Execute(IGenericCommand command, CancellationToken cancellationToken = default) =>
        _generic.Execute(command, cancellationToken);

    /// <inheritdoc/>
    public Task<IGenericResult> TestConnection(CancellationToken cancellationToken = default) =>
        _generic.TestConnection(cancellationToken);

    /// <inheritdoc/>
    public void Dispose() => _connection.Dispose();

    /// <summary>Gets the SQL Server connection the records are kept through.</summary>
    internal MsSqlConnection Connection => _connection;

    /// <summary>Gets the logger the connection's rows and statements write to.</summary>
    internal ILogger Logger => _connection.ScriptLogger;

    /// <summary>Gets the statements the handlers run.</summary>
    internal DocumentRecordSql Sql => _sql;

    /// <summary>Refuses a command this connection does not carry out, logging and coding the refusal.</summary>
    /// <typeparam name="T">What the command asks for.</typeparam>
    /// <param name="command">The command type, for the refusal.</param>
    /// <param name="reason">Why it is refused.</param>
    /// <returns>The failure, coded DocumentRecordCommandRefused.</returns>
    internal IGenericResult<T> NotAnswered<T>(string command, string reason)
    {
        return GenericResult<T>.Failure(
            DocumentRecordResultCodes.ByName("DocumentRecordCommandRefused"),
            _connection.ScriptLogger,
            ResultDetails.Create("Command", command, "Reason", reason));
    }

    /// <summary>Refuses a definition a save cannot write.</summary>
    /// <typeparam name="T">What the caller asks for.</typeparam>
    /// <param name="kind">The kind of definition.</param>
    /// <param name="code">The definition's code.</param>
    /// <param name="reason">Why it is refused.</param>
    /// <returns>The failure, coded DocumentDefinitionBodyInvalid.</returns>
    internal IGenericResult<T> DefinitionRefused<T>(string kind, string code, string reason)
    {
        return GenericResult<T>.Failure(
            DocumentRecordResultCodes.ByName("DocumentDefinitionBodyInvalid"),
            _connection.ScriptLogger,
            ResultDetails.Create("Kind", kind, "Reason", reason));
    }

    /// <summary>Refuses the removal of a definition the level holds none of.</summary>
    /// <typeparam name="T">What the caller asks for.</typeparam>
    /// <param name="kind">The kind of definition.</param>
    /// <param name="tenantId">The tenant.</param>
    /// <param name="organizationId">The organization that holds it, or null for one the tenant holds.</param>
    /// <param name="definitionId">The definition's public id.</param>
    /// <returns>The failure, coded DocumentDefinitionNotFound, with the organization among its details only for an organization's definition.</returns>
    internal IGenericResult<T> DefinitionNotFound<T>(string kind, Guid tenantId, Guid? organizationId, Guid definitionId)
    {
        var details = ResultDetails.Create(
            "Kind", kind,
            "DefinitionId", definitionId.ToString("D", CultureInfo.InvariantCulture),
            "TenantId", tenantId.ToString("D", CultureInfo.InvariantCulture));
        return GenericResult<T>.Failure(
            DocumentRecordResultCodes.ByName("DocumentDefinitionNotFound"),
            _connection.ScriptLogger,
            organizationId is { } held ? details.With("OrganizationId", held.ToString("D", CultureInfo.InvariantCulture)) : details);
    }

    /// <summary>Refuses a kind of definition this connection stores none of.</summary>
    /// <typeparam name="T">What the caller asks for.</typeparam>
    /// <param name="kind">The kind that was named.</param>
    /// <param name="kinds">The kinds it stores, joined.</param>
    /// <returns>The failure, coded DocumentDefinitionKindUnknown.</returns>
    internal IGenericResult<T> DefinitionKindUnknown<T>(string kind, string kinds)
    {
        return GenericResult<T>.Failure(
            DocumentRecordResultCodes.ByName("DocumentDefinitionKindUnknown"),
            _connection.ScriptLogger,
            ResultDetails.Create("Kind", kind, "Kinds", kinds));
    }

    /// <summary>Refuses a command that lacks a part its <c>FirstProblem</c> should have caught.</summary>
    /// <typeparam name="T">What the command asks for.</typeparam>
    /// <param name="command">The command type, for the refusal.</param>
    /// <param name="part">The missing part.</param>
    /// <returns>The failure, coded DocumentRecordCommandRefused.</returns>
    internal IGenericResult<T> PartMissing<T>(string command, string part) =>
        NotAnswered<T>(command, $"its {part} is missing");
}
