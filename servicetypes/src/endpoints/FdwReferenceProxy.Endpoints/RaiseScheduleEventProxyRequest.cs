namespace FdwReferenceProxy.Endpoints;

/// <summary>The route of a raised schedule event, proxied (FDW-8220).</summary>
public sealed class RaiseScheduleEventProxyRequest
{
    /// <summary>Gets or sets the event's name.</summary>
    public string EventName { get; set; } = string.Empty;
}
