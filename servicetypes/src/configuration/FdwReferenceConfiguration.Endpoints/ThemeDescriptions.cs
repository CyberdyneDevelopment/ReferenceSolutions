using System;
using System.Collections.Generic;
using System.Threading;
using Fdw.Results;
using Fdw.Services.Descriptions.Abstractions;

namespace FdwReferenceConfiguration.Endpoints;

/// <summary>Reads the descriptions a theme answer shows (FDW-6208): the theme provider never fills a description on load, so each answer reads them once.</summary>
internal static class ThemeDescriptions
{
    // Why synchronous: the theme endpoints' base classes have synchronous contracts and bridge to the provider the same way (see FindTheme in GetThemeEndpoint): the endpoint
    // already runs on a thread-pool thread with no SynchronizationContext.
    internal static IGenericResult Fill<T>(IDescriptionReader reader, IReadOnlyList<T> themes, Func<T, Guid> idOf, Action<T, string> fill)
        => reader.Fill(ThemeDescriptionType.OptionName, DescriptionTextSubType.OptionName, themes, idOf, fill, CancellationToken.None).GetAwaiter().GetResult();
}
