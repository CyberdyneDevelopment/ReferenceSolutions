using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Fdw.Collections.Attributes;
using Fdw.Results;
using Microsoft.Extensions.Logging;

namespace FdwReferenceSecretManagers.UserSecrets.Flattening;

/// <summary>True is a secret, kept as "true".</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(JsonValueFlatteners), "True")]
public sealed class JsonTrueFlattener : JsonValueFlattenerBase
{
    /// <summary>Initializes a new instance of the <see cref="JsonTrueFlattener"/> class.</summary>
    public JsonTrueFlattener()
        : base("True", JsonValueKind.True)
    {
    }

    /// <inheritdoc/>
    public override IGenericResult Flatten(JsonElement element, string prefix, IDictionary<string, string> result, ILogger logger)
    {
        result[prefix] = element.GetBoolean().ToString().ToLowerInvariant();
        return GenericResult.Success();
    }
}
