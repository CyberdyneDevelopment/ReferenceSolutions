using Fdw.Messages;
using Fdw.Results;
using Fdw.Services.Scheduling.Abstractions;
using Fdw.Services.Scheduling.Abstractions.Configuration;
using FdwReferenceSchedulers.Quartz.Services;
using Quartz;

namespace FdwReferenceSchedulers.Tests.Scenarios;

/// <summary>What one scenario of FireOnDemand.feature holds between its steps.</summary>
internal sealed class FireOnDemandState
{
    public JobDataMap FireData { get; } = new();

    public ScheduledFireKind? FireKind { get; set; }

    public List<IScheduleImplementationConfiguration> Rows { get; } = [];

    public List<IGenericSchedule> Live { get; } = [];

    /// <summary>What the pass asked the engine to do, in order: "store Name Kind", "delete Name", "pause Name", "update Name", "resume Name".</summary>
    public List<string> EngineCalls { get; } = [];

    public Mock<IScheduler> Engine { get; } = new();

    /// <summary>What the reconciliation pass logged, in order (FDW-8373).</summary>
    public List<LoggedLine> Logged { get; } = [];

    /// <summary>The messages the schedule list answers with its rows: a schedule the list left out is stated in one (FDW-8360).</summary>
    public List<IGenericMessage> ListMessages { get; } = [];

    public IGenericResult? FireAnswer { get; set; }

    /// <summary>The answer to a second fire, for a scenario whose role changes between two fires (FDW-8450).</summary>
    public IGenericResult? SecondFireAnswer { get; set; }

    /// <summary>The role of this copy, for a fire through the engine (FDW-8450).</summary>
    public Fdw.Services.Data.Abstractions.ISlotRole? Role { get; set; }
}
