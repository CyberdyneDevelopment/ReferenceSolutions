using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Fdw.Collections.Attributes;
using Fdw.Results;
using Microsoft.Extensions.Logging;

namespace FdwReferenceSecretManagers.UserSecrets.Flattening;

/// <summary>A null holds no secret and is skipped.</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(JsonValueFlatteners), "Null")]
public sealed class JsonNullFlattener : JsonValueFlattenerBase
{
    /// <summary>Initializes a new instance of the <see cref="JsonNullFlattener"/> class.</summary>
    public JsonNullFlattener()
        : base("Null", JsonValueKind.Null)
    {
    }

    /// <inheritdoc/>
    public override IGenericResult Flatten(JsonElement element, string prefix, IDictionary<string, string> result, ILogger logger)
        => GenericResult.Success();
}
