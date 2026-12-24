using System;
using System.Linq;
using Fdw.Data.DataSets.Abstractions;
using Fdw.Services.Abstractions;
using FdwReferenceDataSets.Endpoints;
using FdwReferenceDataSets.Endpoints.DataSetEndpointOptions;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using Xunit;

namespace FdwReferenceData.Endpoints.Tests;

/// <summary>
/// FDW-4657: the two data set endpoints that show each data set's status declare the reader of the writing pipelines' runs, so a host that serves them without the pipelines stops at Initialize
/// naming it, where it used to fail at the first request. The check itself is proven in Fdw.Web.RestEndpoints.Tests; this states which options carry the declaration.
/// </summary>
public sealed class DataSetStatusEndpointRequirementsTests
{
    public static TheoryData<string> StatusEndpoints => new()
    {
        { "ListDataSets" },
        { "ListDataSetStatusCounts" },
    };

    [Theory]
    [MemberData(nameof(StatusEndpoints))]
    [Trait("Priority", "P1")]
    [Trait("Category", "Api")]
    public void TheOptionRequiresTheWriterRuns(string option)
    {
        var declared = DataSetEndpoints.All().Where(o => string.Equals(o.Name, option, StringComparison.Ordinal)).ToList();

        var requirements = declared.ShouldHaveSingleItem().ShouldBeAssignableTo<IServiceRequirements>().Requirements;

        requirements.Select(r => r.Service).ShouldBe([typeof(IDataSetWriterRuns)]);
    }

    [Theory]
    [MemberData(nameof(StatusEndpoints))]
    [Trait("Priority", "P1")]
    [Trait("Category", "Api")]
    public void TheOptionAnswersWithItsOwnCodedMessage(string option)
    {
        var requirement = DataSetEndpoints.All().Single(o => string.Equals(o.Name, option, StringComparison.Ordinal)).ShouldBeAssignableTo<IServiceRequirements>().Requirements.Single();

        var message = requirement.Message(NullLogger.Instance);

        message.Code.ShouldBe("DATAENDPOINTS-60345");
    }
}
