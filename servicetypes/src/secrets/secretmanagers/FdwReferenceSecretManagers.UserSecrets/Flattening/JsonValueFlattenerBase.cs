using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Fdw.Collections;
using Fdw.Collections.Attributes;
using Fdw.Results;
using Microsoft.Extensions.Logging;

namespace FdwReferenceSecretManagers.UserSecrets.Flattening;

/// <summary>The type the JSON value flattener collection is built on.</summary>
[ExcludeFromCodeCoverage]
public abstract class JsonValueFlattenerBase : TypeOptionBase<JsonValueFlattenerBase>, IJsonValueFlattener
{
    /// <summary>Initializes the flattener with the name and the JSON kind the collection finds it by.</summary>
    /// <param name="name">The flattener's name.</param>
    /// <param name="kind">The kind of JSON value it reads.</param>
    protected JsonValueFlattenerBase(string name, JsonValueKind kind)
        : base(name)
    {
        Kind = kind;
    }

    /// <summary>Gets the kind of JSON value this flattener reads.</summary>
    [TypeLookup("ByValueKind")]
    public JsonValueKind Kind { get; }

    /// <inheritdoc/>
    public abstract IGenericResult Flatten(JsonElement element, string prefix, IDictionary<string, string> result, ILogger logger);
}
