using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Fdw.Collections.Attributes;
using Fdw.Results;
using Microsoft.Extensions.Logging;

namespace FdwReferenceSecretManagers.UserSecrets.Flattening;

/// <summary>A number is a secret, kept as the text it was written as.</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(JsonValueFlatteners), "Number")]
public sealed class JsonNumberFlattener : JsonValueFlattenerBase
{
    /// <summary>Initializes a new instance of the <see cref="JsonNumberFlattener"/> class.</summary>
    public JsonNumberFlattener()
        : base("Number", JsonValueKind.Number)
    {
    }

    /// <inheritdoc/>
    public override IGenericResult Flatten(JsonElement element, string prefix, IDictionary<string, string> result, ILogger logger)
    {
        result[prefix] = element.GetRawText();
        return GenericResult.Success();
    }
}
