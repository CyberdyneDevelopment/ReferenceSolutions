using Fdw.Operations.Abstractions.Execution;
using Fdw.Operations.Abstractions.TypeCollections.Execution;
using Fdw.Operations.Abstractions.TypeCollections.ExecutionStateOptions;
using Fdw.Results;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Scheduling.Abstractions.Configuration;
using FdwReferenceSchedulers.Quartz.Services;
using Microsoft.Extensions.DependencyInjection;
using Quartz;
using Quartz.Impl.Matchers;

namespace FdwReferenceSchedulers.Tests.Scenarios;

/// <summary>An execution tracker that keeps the items of schedule fires in memory (FDW-10397).</summary>
internal sealed class FireItems
{
    private readonly List<Item> _items = [];
    private readonly Mock<IExecutionTracker> _tracker = new();

    public FireItems()
    {
        _tracker.Setup(t => t.Running(It.IsAny<IExecutionItemType>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => GenericResult<IReadOnlyList<IExecutionItem>>.Success([.. _items.Where(item => !item.State.IsTerminal).Select(Read)]));
        _tracker.Setup(t => t.Last(It.IsAny<IExecutionItemType>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IExecutionItemType _, Guid schedule, CancellationToken _) => GenericResult<ExecutionItemFound>.Success(
                new ExecutionItemFound([.. _items.Where(item => item.Schedule == schedule).TakeLast(1).Select(Read)])));
        _tracker.Setup(t => t.GetItem(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid id, CancellationToken _) => GenericResult<IExecutionItem>.Success(Read(Find(id))));
        _tracker.Setup(t => t.GetEvents(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid id, CancellationToken _) => GenericResult<IReadOnlyList<IExecutionEvent>>.Success([.. Find(id).Events.Select(Read)]));
        _tracker.Setup(t => t.TransitionState(It.IsAny<Guid>(), It.IsAny<IExecutionStateType>(), It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid id, IExecutionStateType state, string? _, string? _, CancellationToken _) => Move(id, state));
        _tracker.Setup(t => t.Close(It.IsAny<Guid>(), It.IsAny<IExecutionStateType>(), It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid id, IExecutionStateType state, string? _, string? _, CancellationToken _) => Move(id, state));
    }

    public IExecutionTracker Tracker => _tracker.Object;

    public IReadOnlyList<string> States => [.. _items.Select(item => item.State.Name)];

    public Guid Open(Guid schedule, DateTimeOffset due)
    {
        var item = new Item(Guid.CreateVersion7(), schedule, due) { State = ExecutionStateTypes.Running };
        _items.Add(item);
        return item.Id;
    }

    // Refuses the moves the tracker refuses.
    public IGenericResult Move(Guid id, IExecutionStateType state)
    {
        var item = Find(id);
        item.State.CanTransitionTo(state.Name).ShouldBeTrue($"{item.State.Name} to {state.Name}");
        item.State = state;
        item.Events.Add((state.Name, DateTimeOffset.UtcNow));
        return GenericResult.Success();
    }

    public QuartzOwedFires Owed(IScheduleConfigurationProvider schedules, IScheduler scheduler)
    {
        var services = new ServiceCollection();
        services.AddSingleton(Tracker);
        services.AddSingleton<IAuthenticationContextAccessor>(new AuthenticationContextAccessor());
        var schedulers = new Mock<ISchedulerFactory>();
        schedulers.Setup(f => f.GetScheduler(It.IsAny<CancellationToken>())).ReturnsAsync(scheduler);
        return new QuartzOwedFires(schedulers.Object, services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(), schedules, TimeProvider.System);
    }

    /// <summary>The removal of jobs held by name, over an engine that holds none.</summary>
    public static QuartzJobsHeldByName NoneHeldByName()
    {
        var engine = new Mock<IScheduler>();
        engine.Setup(e => e.GetJobKeys(It.IsAny<GroupMatcher<JobKey>>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        var schedulers = new Mock<ISchedulerFactory>();
        schedulers.Setup(f => f.GetScheduler(It.IsAny<CancellationToken>())).ReturnsAsync(engine.Object);
        return new QuartzJobsHeldByName(schedulers.Object);
    }

    private Item Find(Guid id) => _items.Single(item => item.Id == id);

    private static IExecutionItem Read(Item item)
    {
        var read = new Mock<IExecutionItem>();
        read.SetupGet(i => i.Id).Returns(item.Id);
        read.SetupGet(i => i.State).Returns(item.State);
        read.SetupGet(i => i.SubjectId).Returns(item.Schedule);
        read.SetupGet(i => i.DueAt).Returns(item.Due);
        return read.Object;
    }

    private static IExecutionEvent Read((string State, DateTimeOffset At) entry)
    {
        var read = new Mock<IExecutionEvent>();
        read.SetupGet(e => e.NewState).Returns(entry.State);
        read.SetupGet(e => e.Timestamp).Returns(entry.At);
        return read.Object;
    }

    private sealed class Item(Guid id, Guid schedule, DateTimeOffset due)
    {
        public Guid Id { get; } = id;

        public Guid Schedule { get; } = schedule;

        public DateTimeOffset Due { get; } = due;

        public required IExecutionStateType State { get; set; }

        public List<(string State, DateTimeOffset At)> Events { get; } = [];
    }
}
