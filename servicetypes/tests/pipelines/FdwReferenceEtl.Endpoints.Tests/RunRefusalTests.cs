using Fdw.Messages;
using Fdw.Operations.Abstractions.Execution;
using Fdw.Results;
using Fdw.Services.Etl.Abstractions.Execution;
using FdwReferenceEtlJobs.Endpoints;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceEtl.Endpoints.Tests;

/// <summary>
/// How a trigger ends the run record of a run it refuses (FDW-4277, FDW-5935): the item ends Failed with the refusal's code, exactly once, and the answer tells the caller why.
/// </summary>
public sealed class RunRefusalTests
{
    private static readonly Guid Run = Guid.Parse("00000000-0000-0000-0000-0000000000a1");

    private static Mock<IExecutionTracker> Tracker(bool closes = true)
    {
        var tracker = new Mock<IExecutionTracker>();
        tracker
            .Setup(t => t.Complete(It.IsAny<Guid>(), It.IsAny<bool>(), It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(closes ? GenericResult.Success() : GenericResult.Failure(Mock.Of<IGenericMessage>()));
        return tracker;
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Etl")]
    public async Task AFullQueueClosesTheItemAsFailedWithTheQueueFullCodeAndAnswersQueueFull()
    {
        var tracker = Tracker();

        var answer = await RunRefusal.Busy(tracker.Object, NullLogger.Instance, Run, "Orders", PipelineEnqueueResult.Full("The queue holds 1 and is full"));

        tracker.Verify(t => t.Complete(Run, false, "QueueFull", "The queue holds 1 and is full", It.IsAny<CancellationToken>()), Times.Once);
        tracker.Verify(t => t.Complete(It.IsAny<Guid>(), It.IsAny<bool>(), It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Once);
        answer.ExecutionId.ShouldBe(Run);
        answer.Status.ShouldBe("QueueFull");
        answer.Reason.ShouldBe("The queue holds 1 and is full");
        answer.HttpStatus().ShouldBe(503);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Etl")]
    public async Task AnEvaluationThatStoppedTheRunClosesTheItemAsFailedWithTheServerBusyCodeAndAnswersServerBusy()
    {
        var tracker = Tracker();

        var answer = await RunRefusal.Busy(tracker.Object, NullLogger.Instance, Run, "Orders", PipelineEnqueueResult.Stopped("Too many runs wait"));

        tracker.Verify(t => t.Complete(Run, false, PipelineEnqueueResult.ServerBusyCode, "Too many runs wait", It.IsAny<CancellationToken>()), Times.Once);
        answer.Status.ShouldBe("ServerBusy");
        answer.Reason.ShouldBe("Too many runs wait");
        answer.HttpStatus().ShouldBe(503);
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Etl")]
    public async Task ARefusedRequestThatCouldNotBeForgottenClosesTheItemWithItsOwnCode()
    {
        var tracker = Tracker();

        var answer = await RunRefusal.Busy(tracker.Object, NullLogger.Instance, Run, "Orders", PipelineEnqueueResult.NotForgotten("The stored request was not removed"));

        tracker.Verify(t => t.Complete(Run, false, PipelineEnqueueResult.RefusalNotRecordedCode, "The stored request was not removed", It.IsAny<CancellationToken>()), Times.Once);
        answer.Status.ShouldBe("ServerBusy");
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Etl")]
    public async Task AnItemThatCannotBeClosedIsLoggedAndTheCallerIsStillToldTheRunWasRefused()
    {
        var tracker = Tracker(closes: false);

        var answer = await RunRefusal.Busy(tracker.Object, NullLogger.Instance, Run, "Orders", PipelineEnqueueResult.Full("The queue holds 1 and is full"));

        tracker.Verify(t => t.Complete(Run, false, "QueueFull", It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Once);
        answer.Status.ShouldBe("QueueFull");
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Etl")]
    public async Task CloseEndsTheItemAsFailedWithTheCodeAndTheReason()
    {
        var tracker = Tracker();

        await RunRefusal.Close(tracker.Object, NullLogger.Instance, Run, "Orders", "PipelineNotFound", "No pipeline named Orders");

        tracker.Verify(t => t.Complete(Run, false, "PipelineNotFound", "No pipeline named Orders", It.IsAny<CancellationToken>()), Times.Once);
    }
}
