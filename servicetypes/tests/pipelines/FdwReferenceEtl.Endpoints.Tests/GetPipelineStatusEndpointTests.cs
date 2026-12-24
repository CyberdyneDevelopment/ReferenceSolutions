using System.Text.Json;
using FastEndpoints;
using Fdw.Messages;
using Fdw.Results;
using Fdw.Services.Abstractions;
using Fdw.Services.Etl.Abstractions;
using Fdw.Services.Etl.Graphs;
using Fdw.Services.Pipelines.Abstractions;
using Fdw.Services.Pipelines.Endpoints;
using Fdw.Services.Results;
using FdwReferencePipelines.Endpoints;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceEtl.Endpoints.Tests;

/// <summary>
/// The single-pipeline status route (FDW-8797). An abstract pipeline (FDW-8724) is found and is not ready, so it answers "Abstract" where it answered "Ready"; and a read that failed is
/// its own failure, never "Ready" (an unread pipeline is not known to be ready) and never "not found" (it may well be there).
/// </summary>
[Collection(nameof(FastEndpointsHostCollection))]
public sealed class GetPipelineStatusEndpointTests() : FastEndpointsUnitTests(typeof(GetPipelineStatusEndpoint))
{
    private const string Name = "monthly-sales";

    private static GraphPipelineConfiguration Graph(bool abstractPipeline)
    {
        var graph = new GraphPipelineConfiguration { Id = Guid.NewGuid(), Name = Name, Implementation = "Graph" };
        if (abstractPipeline)
            graph.IntendedFlows.Add(new PipelineIntendedFlowConfiguration { Direction = "Reads", TargetKind = "DataStore", DataStoreName = "Orders" });
        else
            graph.Components.Add(new PipelineComponentConfiguration { Name = "read", ComponentType = "DataSetSource" });

        return graph;
    }

    private static (GetPipelineStatusEndpoint Endpoint, MemoryStream Body) Endpoint(
        IGenericResult<IEtlPipeline> executable, IGenericResult<IPipelineImplementationConfiguration> configuration)
    {
        var pipelines = new Mock<IEtlPipelineProvider>(MockBehavior.Strict);
        pipelines.Setup(p => p.Get(Name, It.IsAny<CancellationToken>())).ReturnsAsync(executable);
        var configurations = new Mock<IPipelineConfigurationProvider>(MockBehavior.Strict);
        configurations
            .Setup(c => c.Get(Name, ConfigurationLevels.WholeAggregate, It.IsAny<ConfigurationReadOptions>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(configuration);
        var endpoint = Factory.Create<GetPipelineStatusEndpoint>(pipelines.Object, configurations.Object, NullLogger<GetPipelineStatusEndpoint>.Instance);
        var body = new MemoryStream();
        endpoint.HttpContext.Response.Body = body;
        return (endpoint, body);
    }

    private static IGenericResult<IEtlPipeline> Built()
    {
        var pipeline = new Mock<IEtlPipeline>();
        pipeline.SetupGet(p => p.PipelineType).Returns("Graph");
        return GenericResult<IEtlPipeline>.Success(pipeline.Object);
    }

    private static string MessageOf(MemoryStream body)
    {
        body.Position = 0;
        using var document = JsonDocument.Parse(body);
        return document.RootElement.GetProperty("message").GetString()!;
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Api.FDW8797")]
    public async Task AnAbstractPipelineIsFoundAndAnswersAbstract()
    {
        var (endpoint, body) = Endpoint(Built(), GenericResult<IPipelineImplementationConfiguration>.Success(Graph(abstractPipeline: true)));

        await endpoint.HandleAsync(new GetPipelineStatusRequest { Name = Name }, TestContext.Current.CancellationToken);

        endpoint.HttpContext.Response.StatusCode.ShouldBe(200);
        MessageOf(body).ShouldBe("Abstract");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Api.FDW8797")]
    public async Task APipelineWithComponentsAnswersReady()
    {
        var (endpoint, body) = Endpoint(Built(), GenericResult<IPipelineImplementationConfiguration>.Success(Graph(abstractPipeline: false)));

        await endpoint.HandleAsync(new GetPipelineStatusRequest { Name = Name }, TestContext.Current.CancellationToken);

        endpoint.HttpContext.Response.StatusCode.ShouldBe(200);
        MessageOf(body).ShouldBe("Ready");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Api.FDW8797")]
    public async Task AFailedReadOfThePipelineIsItsOwnFailureNotReadyAndNotFound()
    {
        var (endpoint, _) = Endpoint(Built(), GenericResult<IPipelineImplementationConfiguration>.Failure(new GenericMessage("the pipeline table could not be read")));

        await endpoint.HandleAsync(new GetPipelineStatusRequest { Name = Name }, TestContext.Current.CancellationToken);

        endpoint.HttpContext.Response.StatusCode.ShouldNotBe(200);
        endpoint.HttpContext.Response.StatusCode.ShouldNotBe(404);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Api.FDW8797")]
    public async Task APipelineThatIsNotThereIsNotFound()
    {
        var missing = GenericResult<IEtlPipeline>.Failure(ServicesResultCodes.ByName("ConfigurationNotFound"));
        var (endpoint, _) = Endpoint(missing, GenericResult<IPipelineImplementationConfiguration>.Failure(ServicesResultCodes.ByName("ConfigurationNotFound")));

        await endpoint.HandleAsync(new GetPipelineStatusRequest { Name = Name }, TestContext.Current.CancellationToken);

        endpoint.HttpContext.Response.StatusCode.ShouldBe(404);
    }
}
