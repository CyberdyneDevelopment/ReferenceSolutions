using Fdw.Documents.Records.Abstractions;
using Fdw.Documents.Records.Abstractions.Definitions;
using Fdw.Documents.Records.Abstractions.Results;
using Fdw.Results;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceDocumentRecords.Endpoints.Tests.Steps;

/// <summary>
/// The store an organization's document records are kept in, as far as the routes ask it: the definitions of two kinds, the requirements, what was recorded
/// against them and the reminders, all in memory. The storage itself is FDW-9096.
/// </summary>
internal sealed class DocumentRecordStoreDouble
{
    private static readonly Guid TenantGuid = Guid.Parse("0193f200-0000-7000-8000-0000000000a1");
    private static readonly Guid OrganizationGuid = Guid.Parse("0193f200-0000-7000-8000-0000000000b1");

    /// <summary>Gets the tenant the organization belongs to.</summary>
    public Guid TenantId => TenantGuid;

    /// <summary>Gets the organization the host is asked about.</summary>
    public Guid OrganizationId => OrganizationGuid;

    /// <summary>Gets the workflows the store holds.</summary>
    public InMemoryDefinitions<IWorkflowDefinition> Workflows { get; } = new();

    /// <summary>Gets the reminder rules the store holds.</summary>
    public InMemoryDefinitions<IReminderRuleDefinition> ReminderRules { get; } = new();

    /// <summary>Gets the requirements the store holds.</summary>
    public List<StatedRequirement> Requirements { get; } = [];

    /// <summary>Gets the steps recorded against requirements.</summary>
    public List<StatedStep> Steps { get; } = [];

    /// <summary>Gets the documents the store holds.</summary>
    public List<StatedDocument> Documents { get; } = [];

    /// <summary>Gets the reminders sent.</summary>
    public List<StatedReminder> Reminders { get; } = [];

    /// <summary>Gets or sets whether the store of the organization cannot be found.</summary>
    public bool HasNoStore { get; set; }

    /// <summary>Builds what finds an organization's store, answering as the scenario states.</summary>
    /// <returns>The finder.</returns>
    public IDocumentRecordStores Stores()
    {
        var stores = new Mock<IDocumentRecordStores>(MockBehavior.Strict);
        stores.Setup(s => s.For(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid organization, CancellationToken _) => HasNoStore
                ? GenericResult<IDocumentRecordStore>.Failure(
                    DocumentRecordResultCodes.ByName("DocumentRecordNotFound"), NullLogger.Instance,
                    ResultDetails.Create("OrganizationId", organization.ToString("D"), "Entity", "store", "Id", organization.ToString("D")))
                : GenericResult<IDocumentRecordStore>.Success(Store()));
        return stores.Object;
    }

    private IDocumentRecordStore Store()
    {
        var store = new Mock<IDocumentRecordStore>();
        store.SetupGet(s => s.OrganizationId).Returns(OrganizationId);
        store.SetupGet(s => s.TenantId).Returns(TenantId);
        store.SetupGet(s => s.Workflows).Returns(Workflows);
        store.SetupGet(s => s.ReminderRules).Returns(ReminderRules);
        store.SetupGet(s => s.Records).Returns(DocumentReads());
        store.SetupGet(s => s.Requirements).Returns(RequirementReads());
        store.SetupGet(s => s.RequirementHistory).Returns(HistoryReads());
        store.SetupGet(s => s.Reminders).Returns(ReminderReads());
        return store.Object;
    }

    private IDocumentRecords DocumentReads()
    {
        var records = new Mock<IDocumentRecords>(MockBehavior.Strict);
        records.Setup(r => r.List(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid organization, string documentType, CancellationToken _) => GenericResult<IReadOnlyList<IDocumentRecord>>.Success(
                [.. Documents.Where(document => document.OrganizationId == organization && string.Equals(document.DocumentType, documentType, StringComparison.Ordinal))]));
        records.Setup(r => r.Get(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid organization, Guid id, CancellationToken _) => Documents.FirstOrDefault(document => document.OrganizationId == organization && document.Id == id) is { } found
                ? GenericResult<IDocumentRecord>.Success(found)
                : GenericResult<IDocumentRecord>.Failure(
                    DocumentRecordResultCodes.ByName("DocumentRecordNotFound"), NullLogger.Instance,
                    ResultDetails.Create("OrganizationId", organization.ToString("D"), "Entity", "document", "Id", id.ToString("D"))));
        return records.Object;
    }

    private IRecordRequirements RequirementReads()
    {
        var requirements = new Mock<IRecordRequirements>(MockBehavior.Strict);
        requirements.Setup(r => r.ListByStatus(It.IsAny<Guid>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid _, string? status, CancellationToken _) => GenericResult<IReadOnlyList<IRecordRequirement>>.Success(
                [.. Requirements.Where(requirement => status is null || string.Equals(requirement.Status, status, StringComparison.Ordinal))]));
        return requirements.Object;
    }

    private IRequirementHistory HistoryReads()
    {
        var history = new Mock<IRequirementHistory>(MockBehavior.Strict);
        history.Setup(h => h.List(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid _, Guid requirement, CancellationToken _) =>
                GenericResult<IReadOnlyList<IRequirementEvent>>.Success([.. Steps.Where(step => step.RequirementId == requirement)]));
        history.Setup(h => h.Record(It.IsAny<Guid>(), It.IsAny<IRequirementEvent>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid _, IRequirementEvent step, CancellationToken _) =>
            {
                Steps.Add(new StatedStep(step.Id, step.RequirementId, step.Outcome, step.At, step.By, step.ByUserId, step.Comment));
                return GenericResult.Success();
            });
        return history.Object;
    }

    private IReminderLog ReminderReads()
    {
        var log = new Mock<IReminderLog>(MockBehavior.Strict);
        log.Setup(l => l.List(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid _, Guid requirement, CancellationToken _) =>
                GenericResult<IReadOnlyList<IReminderEntry>>.Success([.. Reminders.Where(reminder => reminder.RequirementId == requirement)]));
        log.Setup(l => l.ListForDocument(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid _, Guid document, CancellationToken _) =>
                GenericResult<IReadOnlyList<IReminderEntry>>.Success([.. Reminders.Where(reminder => reminder.DocumentId == document)]));
        log.Setup(l => l.ListLatest(It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid _, int take, CancellationToken _) =>
                GenericResult<IReadOnlyList<IReminderEntry>>.Success([.. Reminders.OrderByDescending(reminder => reminder.SentAt).Take(take)]));
        return log.Object;
    }
}
