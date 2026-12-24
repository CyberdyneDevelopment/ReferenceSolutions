using System;
using Fdw.Services.Etl.Graphs;

namespace FdwReferenceEtl.Endpoints.Tests;

/// <summary>
/// A graph pipeline a trigger may start (FDW-8724): one with a step. A graph with no components is abstract, a pipeline planned with what it reads and writes and no
/// steps built, and the trigger refuses to start it before it judges or records anything. The step reaches no data set, data store or connection, so a test that
/// stubs none of them is judged on what it is about.
/// </summary>
internal static class StartablePipeline
{
    /// <summary>Makes a pipeline that is real: it has one step, and the step reaches nothing.</summary>
    /// <param name="id">The pipeline's id.</param>
    /// <param name="name">The pipeline's name.</param>
    /// <returns>The pipeline.</returns>
    internal static GraphPipelineConfiguration Of(Guid id, string name) => new()
    {
        Id = id,
        Name = name,
        Implementation = GraphPipelineType.OptionName,
        Components = [new PipelineComponentConfiguration { Name = "Step", ComponentType = "Compute" }],
    };
}
