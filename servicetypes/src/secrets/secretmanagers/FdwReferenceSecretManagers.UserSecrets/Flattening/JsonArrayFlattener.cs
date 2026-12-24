using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Fdw.Collections.Attributes;
using Fdw.Results;
using Microsoft.Extensions.Logging;

namespace FdwReferenceSecretManagers.UserSecrets.Flattening;

/// <summary>An array holds the secrets of its items, keyed by the item's index below the path to the array.</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(JsonValueFlatteners), "Array")]
public sealed class JsonArrayFlattener : JsonValueFlattenerBase
{
    /// <summary>Initializes a new instance of the <see cref="JsonArrayFlattener"/> class.</summary>
    public JsonArrayFlattener()
        : base("Array", JsonValueKind.Array)
    {
    }

    /// <inheritdoc/>
    public override IGenericResult Flatten(JsonElement element, string prefix, IDictionary<string, string> result, ILogger logger)
    {
        var index = 0;
        foreach (var item in element.EnumerateArray())
        {
            var flattened = JsonValueFlatteners.FlattenValue(item, $"{prefix}:{index}", result, logger);
            if (flattened.IsFailure)
                return flattened;

            index++;
        }

        return GenericResult.Success();
    }
}
