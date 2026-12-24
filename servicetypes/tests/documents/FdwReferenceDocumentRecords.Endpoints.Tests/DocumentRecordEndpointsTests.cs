using FdwReferenceDocumentRecords.Endpoints.DocumentRecordEndpointOptions;
using Shouldly;
using Xunit;

namespace FdwReferenceDocumentRecords.Endpoints.Tests;

/// <summary>FDW-9062, FDW-9111, FDW-9121: the collection is the route table, so a route with no option in it answers 404.</summary>
public sealed class DocumentRecordEndpointsTests
{
    private static readonly string[] Routes =
    [
        "ListDocumentDefinitionKinds", "ListDocumentDefinitions", "SaveDocumentDefinition", "RemoveDocumentDefinition", "ListRequirements", "ListRequirementHistory",
        "RecordRequirementStep", "ListRequirementReminders", "ListLatestReminders", "ListDocumentReminders", "ListDocumentRecords", "GetDocumentRecord",
    ];

    [Fact]
    public void TheCollectionDeclaresOneOptionForEachOfTheTwelveRoutes()
    {
        DocumentRecordEndpoints.All().Select(option => option.Name).OrderBy(name => name, StringComparer.Ordinal)
            .ShouldBe(Routes.OrderBy(name => name, StringComparer.Ordinal));
    }

    [Fact]
    public void EachOptionDeclaresItsOwnClosureOfThisAssembly()
    {
        var endpoints = DocumentRecordEndpoints.All().Select(option => option.EndpointType).ToList();

        endpoints.Distinct().Count().ShouldBe(Routes.Length);
        endpoints.ShouldAllBe(endpoint => endpoint.Assembly == typeof(DocumentRecordEndpoints).Assembly);
    }
}
