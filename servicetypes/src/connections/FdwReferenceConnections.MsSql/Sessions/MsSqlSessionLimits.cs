using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

namespace FdwReferenceConnections.MsSql;

/// <summary>
/// What a host decides about limited sessions (FDW-10829): the connections its operator lets reach other databases, and how long the answer of the reach check
/// is kept. One instance serves every connection a factory builds.
/// </summary>
public sealed class MsSqlSessionLimits
{
    private readonly ConcurrentDictionary<(Guid ConnectionId, string ConnectionString), (bool Limited, long ReadAt)> _kept = new();
    private readonly HashSet<Guid> _listed;
    private readonly TimeSpan _keptFor;
    private readonly TimeProvider _clock;

    /// <summary>Initializes a new instance of the <see cref="MsSqlSessionLimits"/> class.</summary>
    /// <param name="keptFor">How long an answer is kept.</param>
    /// <param name="listed">The Ids of the connections that may reach other databases.</param>
    /// <param name="clock">The clock.</param>
    public MsSqlSessionLimits(TimeSpan keptFor, IReadOnlyCollection<Guid> listed, TimeProvider clock)
    {
        _keptFor = keptFor;
        _listed = [.. listed];
        _clock = clock;
    }

    /// <summary>Gets whether the operator lets the connection reach other databases.</summary>
    internal bool IsListed(Guid connectionId) => _listed.Contains(connectionId);

    /// <summary>Gets the kept answer, or null when there is none or it is too old.</summary>
    internal bool? Kept(Guid connectionId, string connectionString)
        => _kept.TryGetValue((connectionId, connectionString), out var answer) && !IsOld(answer.ReadAt) ? answer.Limited : null;

    /// <summary>Keeps an answer and drops the old ones.</summary>
    internal void Keep(Guid connectionId, string connectionString, bool limited)
    {
        foreach (var (key, answer) in _kept)
        {
            if (IsOld(answer.ReadAt))
                _kept.TryRemove(key, out _);
        }

        _kept[(connectionId, connectionString)] = (limited, _clock.GetTimestamp());
    }

    private bool IsOld(long readAt) => _clock.GetElapsedTime(readAt) >= _keptFor;
}
