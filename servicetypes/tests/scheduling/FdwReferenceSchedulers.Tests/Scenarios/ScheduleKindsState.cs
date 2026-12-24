using Fdw.Results;
using Fdw.Services.Scheduling.Abstractions;

namespace FdwReferenceSchedulers.Tests.Scenarios;

/// <summary>What one scenario of ScheduleKinds.feature holds between its steps.</summary>
internal sealed class ScheduleKindsState
{
    /// <summary>The schedule a create or update scenario asks the engine to translate.</summary>
    public IGenericSchedule? Schedule { get; set; }

    /// <summary>The translation's answer; its value is the engine call, which the scenario never runs.</summary>
    public IGenericResult? Translated { get; set; }
}
