using Fdw.Operations.Abstractions.Execution;
using Fdw.Results;
using Fdw.Services.Etl.Projects.Execution;
using FdwReferenceEtlJobs.Endpoints;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceEtl.Endpoints.Tests;

/// <summary>
/// A project run offered to the project queue (FDW-5935): a run the queue takes is Queued and its item stays as it is; a run a full queue refuses has its item closed Failed with
/// the QueueFull code, as a pipeline run's is, so no item stays Scheduled for ever.
/// </summary>
public sealed class ProjectRunOfferTests
{
    private static readonly Guid Taken = Guid.Parse("00000000-0000-0000-0000-0000000000b1");
    private static readonly Guid Refused = Guid.Parse("00000000-0000-0000-0000-0000000000b2");

    private static Mock<IExecutionTracker> Tracker()
    {
        var tracker = new Mock<IExecutionTracker>();
        tracker
            .Setup(t => t.Complete(It.IsAny<Guid>(), It.IsAny<bool>(), It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult.Success());
        return tracker;
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Etl")]
    public async Task ARunTheQueueTakesIsQueuedAndItsItemIsNotClosed()
    {
        var tracker = Tracker();
        var queue = new ProjectExecutionQueue(1);

        var answer = await ProjectRunOffer.Offer(queue, tracker.Object, NullLogger.Instance, Taken, "Nfl", "Api", TestContext.Current.CancellationToken);

        answer.Status.ShouldBe("Queued");
        answer.ExecutionId.ShouldBe(Taken);
        answer.HttpStatus().ShouldBe(202);
        tracker.Verify(t => t.Complete(It.IsAny<Guid>(), It.IsAny<bool>(), It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Etl")]
    public async Task ARunAFullQueueRefusesHasItsItemClosedAsFailedWithTheQueueFullCode()
    {
        var tracker = Tracker();
        var queue = new ProjectExecutionQueue(1);
        (await ProjectRunOffer.Offer(queue, tracker.Object, NullLogger.Instance, Taken, "Nfl", "Api", TestContext.Current.CancellationToken)).Status.ShouldBe("Queued");

        var answer = await ProjectRunOffer.Offer(queue, tracker.Object, NullLogger.Instance, Refused, "Nfl", "Api", TestContext.Current.CancellationToken);

        answer.Status.ShouldBe("QueueFull");
        answer.ExecutionId.ShouldBe(Refused);
        answer.HttpStatus().ShouldBe(503);
        tracker.Verify(t => t.Complete(Refused, false, "QueueFull", It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Etl")]
    public async Task OnlyTheRefusedRunsItemIsClosed()
    {
        var tracker = Tracker();
        var queue = new ProjectExecutionQueue(1);
        _ = await ProjectRunOffer.Offer(queue, tracker.Object, NullLogger.Instance, Taken, "Nfl", "Api", TestContext.Current.CancellationToken);

        _ = await ProjectRunOffer.Offer(queue, tracker.Object, NullLogger.Instance, Refused, "Nfl", "Api", TestContext.Current.CancellationToken);

        tracker.Verify(t => t.Complete(Taken, It.IsAny<bool>(), It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Etl")]
    public async Task TheRefusedAnswerStatesWhyTheRunWasNotTaken()
    {
        var tracker = Tracker();
        var queue = new ProjectExecutionQueue(1);
        _ = await ProjectRunOffer.Offer(queue, tracker.Object, NullLogger.Instance, Taken, "Nfl", "Api", TestContext.Current.CancellationToken);

        var answer = await ProjectRunOffer.Offer(queue, tracker.Object, NullLogger.Instance, Refused, "Nfl", "Api", TestContext.Current.CancellationToken);

        answer.Reason.ShouldNotBeNullOrWhiteSpace();
    }
}
