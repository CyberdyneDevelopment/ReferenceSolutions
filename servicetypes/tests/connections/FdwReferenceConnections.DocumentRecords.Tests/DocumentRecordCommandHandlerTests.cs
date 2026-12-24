using System;
using System.Linq;
using Fdw.Documents.Records.Abstractions.Commands;
using FdwReferenceConnections.DocumentRecords.Handlers;

namespace FdwReferenceConnections.DocumentRecords.Tests;

/// <summary>
/// Every command of the document record family has a handler on the SQL Server connection (FDW-9096): the connection finds a handler by the
/// command's own type name and refuses a command it has none for, so a command the framework adds without a handler here fails this test
/// before a caller meets the refusal.
/// </summary>
[Collection(nameof(DocumentRecordsTestCollection))]
public sealed class DocumentRecordCommandHandlerTests
{
    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "CoreFramework")]
    public void EveryDocumentRecordCommandHasAHandler()
    {
        DocumentRecordCommands.All()
            .Where(command => ReferenceEquals(DocumentRecordCommandHandlers.ByName(command.CommandType), DocumentRecordCommandHandlers.NotFound))
            .Select(command => command.CommandType)
            .Order()
            .ShouldBeEmpty();
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "CoreFramework")]
    public void EveryHandlerAnswersACommandOfTheFamily()
    {
        var commands = DocumentRecordCommands.All().Select(command => command.CommandType).ToHashSet(StringComparer.Ordinal);

        DocumentRecordCommandHandlers.All().Select(handler => handler.Name).Where(name => !commands.Contains(name)).Order().ShouldBeEmpty();
    }
}
