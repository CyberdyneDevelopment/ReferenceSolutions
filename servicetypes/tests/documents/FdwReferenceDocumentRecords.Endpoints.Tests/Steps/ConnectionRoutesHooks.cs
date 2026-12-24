using Reqnroll;

namespace FdwReferenceDocumentRecords.Endpoints.Tests.Steps;

/// <summary>Makes the scratch DocumentRecordsDb once for the run and drops it at its end (FDW-9062); it is the one the connection scenarios of FdwReferenceConnections.DocumentRecords.Tests make.</summary>
[Binding]
public static class ConnectionRoutesHooks
{
    /// <summary>Makes the scratch database, when the environment states a server and the DDL.</summary>
    /// <returns>A task that ends when the tables are made.</returns>
    [BeforeTestRun]
    public static Task Make() => FdwReferenceConnections.DocumentRecords.Tests.Scenarios.ScratchDocumentRecordsDb.Create();

    /// <summary>Drops the scratch database.</summary>
    /// <returns>A task that ends when it is dropped.</returns>
    [AfterTestRun]
    public static Task Drop() => FdwReferenceConnections.DocumentRecords.Tests.Scenarios.ScratchDocumentRecordsDb.Drop();
}
