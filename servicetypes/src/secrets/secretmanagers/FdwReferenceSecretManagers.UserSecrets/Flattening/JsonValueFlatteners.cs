using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Fdw.Collections;
using Fdw.Collections.Attributes;
using Fdw.Results;
using FdwReferenceSecretManagers.UserSecrets.Logging;
using Microsoft.Extensions.Logging;

namespace FdwReferenceSecretManagers.UserSecrets.Flattening;

/// <summary>
/// The kinds of JSON value a user secrets file may hold, found by the value's own kind (<c>ByValueKind</c>); a kind that matches none gets
/// <c>NotFound</c> and the file is refused.
/// </summary>
[ExcludeFromCodeCoverage]
[TypeCollection(typeof(JsonValueFlattenerBase), typeof(IJsonValueFlattener), typeof(JsonValueFlatteners))]
public abstract partial class JsonValueFlatteners : TypeCollectionBase<JsonValueFlattenerBase, IJsonValueFlattener>
{
    /// <summary>Flattens a value by the flattener of its kind, refusing a kind none reads.</summary>
    /// <param name="element">The value.</param>
    /// <param name="prefix">The path to the value; empty at the root.</param>
    /// <param name="result">The secrets read so far.</param>
    /// <param name="logger">The logger a refusal is written to.</param>
    /// <returns>Success, or the refusal.</returns>
    public static IGenericResult FlattenValue(JsonElement element, string prefix, IDictionary<string, string> result, ILogger logger)
    {
        var flattener = ByValueKind(element.ValueKind);
        return ReferenceEquals(flattener, NotFound)
            ? GenericResult.Failure(UserSecretsLogger.JsonValueKindUnsupported(logger, element.ValueKind.ToString(), prefix))
            : flattener.Flatten(element, prefix, result, logger);
    }
}
