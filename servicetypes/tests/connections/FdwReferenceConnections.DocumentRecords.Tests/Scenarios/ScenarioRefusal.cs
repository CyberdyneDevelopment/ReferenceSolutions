using Fdw.Documents.Records.Abstractions.Results;
using Fdw.Results;

namespace FdwReferenceConnections.DocumentRecords.Tests.Scenarios;

/// <summary>
/// The refusal the last step of a scenario got back. Reqnroll hands one instance to every step class of a scenario, so the steps that read
/// a refusal (and the one binding that checks its code) are written once and work for the Stored and the Vocabularies features alike.
/// </summary>
internal sealed class ScenarioRefusal
{
    /// <summary>Gets or sets the failure of the last step, or null when it succeeded.</summary>
    internal IGenericResult? Refusal { get; set; }

    /// <summary>Checks the last step was refused with a code.</summary>
    /// <param name="code">The result code's name.</param>
    internal void Refused(string code)
    {
        Refusal.ShouldNotBeNull();
        Refusal.Code.ShouldBeSameAs(DocumentRecordResultCodes.ByName(code));
    }
}
