using System.Threading.Tasks;
using Reqnroll;

namespace FdwReferenceConnections.DocumentRecords.Tests.Scenarios;

/// <summary>Makes the scratch database once for the run and drops it at its end (FDW-9096).</summary>
[Binding]
internal static class DocumentRecordsStoredHooks
{
    [BeforeTestRun]
    public static Task Make() => ScratchDocumentRecordsDb.Create();

    [AfterTestRun]
    public static Task Drop() => ScratchDocumentRecordsDb.Drop();
}
