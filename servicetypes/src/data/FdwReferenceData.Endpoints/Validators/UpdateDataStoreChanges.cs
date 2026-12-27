using System;
using System.Collections.Generic;
using System.Linq;
using Fdw.Services.Data.Endpoints;

namespace FdwReferenceDataStores.Endpoints.Validators;

/// <summary>
/// The members of an update body that change a saved data store, held in one place so the rule that an update must state something, its refusal message and the list
/// of members that message names cannot drift apart (FDW-6548).
/// </summary>
/// <remarks>
/// <para>
/// Why the list is data: the "at least one field" rule was a hand-written list in the update validator, kept beside the request that declares the members. FDW-6394 added
/// <see cref="UpdateDataStoreRequest.WorkingPaths"/> to the request and the copy was not updated, so a body that stated only the working areas was refused as stating
/// nothing and the setting could not be saved on its own. The same shape exists for connections (<c>UpdateConnectionChanges</c>, FDW-1177). Every member the update applies
/// is a row here with what counts as stated for it, and a test requires every public property of the request to be on this list, on <see cref="Unapplied"/>, or the route's name.
/// </para>
/// <para>
/// What counts as stated is what the update applies: a supplied value, whatever it is. An empty list of paths, working areas or organizations is a statement too, because a supplied
/// list replaces what the store has, so an empty one clears it. Not a member: the store's name (the route's). <see cref="UpdateDataStoreRequest.DisplayName"/> is read by neither
/// update endpoint, so a body that states only it would be accepted and change nothing; it is on <see cref="Unapplied"/> and does not count.
/// </para>
/// </remarks>
public static class UpdateDataStoreChanges
{
    private static readonly Member[] Members =
    [
        new(nameof(UpdateDataStoreRequest.StoreType), request => request.StoreType is not null),
        new(nameof(UpdateDataStoreRequest.ConnectionName), request => request.ConnectionName is not null),
        new(nameof(UpdateDataStoreRequest.Description), request => request.Description is not null),
        new(nameof(UpdateDataStoreRequest.WriteMode), request => request.WriteMode is not null),
        new(nameof(UpdateDataStoreRequest.IsActive), request => request.IsActive.HasValue),
        new(nameof(UpdateDataStoreRequest.ClassificationId), request => request.ClassificationId.HasValue),
        new(nameof(UpdateDataStoreRequest.ShowInLineage), request => request.ShowInLineage.HasValue),
        new(nameof(UpdateDataStoreRequest.VisibleToOrganizations), request => request.VisibleToOrganizations is not null),
        new(nameof(UpdateDataStoreRequest.Paths), request => request.Paths is not null),
        new(nameof(UpdateDataStoreRequest.WorkingPaths), request => request.WorkingPaths is not null),
    ];

    /// <summary>Gets the names of the members an update may change, in the order the refusal lists them.</summary>
    public static IReadOnlyList<string> Names { get; } = [.. Members.Select(member => member.Name)];

    /// <summary>Gets the names of the members of the request that no update endpoint applies, so stating one alone is not a change.</summary>
    public static IReadOnlyList<string> Unapplied { get; } = [nameof(UpdateDataStoreRequest.DisplayName)];

    /// <summary>Gets the refusal message for a body that states no member to change, naming every member that could be stated.</summary>
    public static string RefusalMessage { get; } = string.Concat("At least one updateable field must be supplied (", string.Join(", ", Names), ")");

    /// <summary>Gets whether the body states at least one member to change.</summary>
    /// <param name="request">The update body.</param>
    /// <returns><see langword="true"/> when the body states any member on the list.</returns>
    public static bool Stated(UpdateDataStoreRequest request) => Members.Any(member => member.Stated(request));

    private sealed record Member(string Name, Func<UpdateDataStoreRequest, bool> Stated);
}
