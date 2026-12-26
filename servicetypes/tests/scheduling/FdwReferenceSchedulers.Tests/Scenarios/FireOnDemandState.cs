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

    /// <summary>The Id of each schedule, by its name.</summary>
    public Dictionary<string, Guid> Ids { get; } = new(StringComparer.Ordinal);

    public List<IGenericSchedule> Live { get; } = [];

    /// <summary>What the pass asked the engine to do, in order: "store Name Kind", "delete Name", "pause Name", "update Name", "resume Name".</summary>
    public List<string> EngineCalls { get; } = [];

    /// <summary>The name of the schedule a call to the engine is for; a call by anything else than an Id shows as such.</summary>
    public string NameOf(string key)
    {
        foreach (var (name, id) in Ids)
        {
            if (string.Equals(id.ToString("D"), key, StringComparison.Ordinal))
                return name;
        }

        return $"(not an Id: {key})";
    }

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
