namespace FdwReferenceSchedulers.Tests.Scenarios;

/// <summary>One line a scenario's logger took: the event id and the text it was written with.</summary>
/// <param name="EventId">The line's event id; an id of 60000 or more is the number of a REFQUARTZ code.</param>
/// <param name="Text">The formatted text.</param>
internal sealed record LoggedLine(int EventId, string Text)
{
    /// <summary>The line's code as a message of the Quartz scheduler states it.</summary>
    public string Code => $"REFQUARTZ-{EventId}";
}
