using System.Collections.Generic;
using System.Text.Json;
using Fdw.Collections;
using Fdw.Results;
using Microsoft.Extensions.Logging;

namespace FdwReferenceSecretManagers.UserSecrets.Flattening;

/// <summary>Flattens one kind of JSON value of a user secrets file into the secrets it holds.</summary>
public interface IJsonValueFlattener : ITypeOption<int, IJsonValueFlattener>
{
    /// <summary>Gets the kind of JSON value this flattener reads.</summary>
    JsonValueKind Kind { get; }

    /// <summary>Adds the secrets the value holds to <paramref name="result"/>, keyed by the path that reaches them.</summary>
    /// <param name="element">The value.</param>
    /// <param name="prefix">The path to the value; empty at the root.</param>
    /// <param name="result">The secrets read so far.</param>
    /// <param name="logger">The logger a refusal is written to.</param>
    /// <returns>Success, or the failure when a value inside it is of a kind no flattener reads.</returns>
    IGenericResult Flatten(JsonElement element, string prefix, IDictionary<string, string> result, ILogger logger);
}
