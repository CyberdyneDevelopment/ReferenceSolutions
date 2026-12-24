using System;

namespace FdwReferenceSchedulers.Quartz.Services;

/// <summary>A fire whose execution item is open (FDW-10397).</summary>
/// <param name="ItemId">The fire's execution item.</param>
/// <param name="ScheduleId">The schedule's Id.</param>
/// <param name="TenantId">The schedule's tenant.</param>
/// <param name="DueAt">When the fire was due.</param>
/// <param name="FailedAttempts">The number of failed attempts.</param>
/// <param name="LastFailedAt">When the last attempt failed; null when none has.</param>
public sealed record OwedFire(Guid ItemId, Guid ScheduleId, Guid TenantId, DateTimeOffset DueAt, int FailedAttempts, DateTimeOffset? LastFailedAt);
