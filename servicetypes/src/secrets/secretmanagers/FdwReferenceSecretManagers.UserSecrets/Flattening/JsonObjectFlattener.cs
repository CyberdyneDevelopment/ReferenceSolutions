using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Fdw.Collections.Attributes;
using Fdw.Results;
using Microsoft.Extensions.Logging;

namespace FdwReferenceSecretManagers.UserSecrets.Flattening;

/// <summary>An object holds the secrets of its properties, keyed by the property name below the path to the object.</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(JsonValueFlatteners), "Object")]
public sealed class JsonObjectFlattener : JsonValueFlattenerBase
{
    /// <summary>Initializes a new instance of the <see cref="JsonObjectFlattener"/> class.</summary>
    public JsonObjectFlattener()
        : base("Object", JsonValueKind.Object)
    {
    }

    /// <inheritdoc/>
    public override IGenericResult Flatten(JsonElement element, string prefix, IDictionary<string, string> result, ILogger logger)
    {
        foreach (var property in element.EnumerateObject())
        {
            var flattened = JsonValueFlatteners.FlattenValue(
                property.Value, string.IsNullOrEmpty(prefix) ? property.Name : $"{prefix}:{property.Name}", result, logger);
            if (flattened.IsFailure)
                return flattened;
        }

        return GenericResult.Success();
    }
}
