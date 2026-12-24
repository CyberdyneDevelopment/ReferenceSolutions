using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Anthropic.Models.Messages;
using Fdw.Results;
using Fdw.Services.LanguageModels.Abstractions;
using FdwReferenceLanguageModels.Anthropic.Logging;
using Microsoft.Extensions.Logging;

namespace FdwReferenceLanguageModels.Anthropic;

/// <summary>
/// Maps the tools offered: a tool the host runs becomes a tool with its input schema, a tool the provider runs becomes the Anthropic server tool of its
/// kind. A hosted kind this provider has no server tool for is a coded failure before any call.
/// </summary>
internal sealed class AnthropicToolMapper
{
    private static readonly Dictionary<string, Func<ToolUnion>> HostedTools = new Dictionary<string, Func<ToolUnion>>(StringComparer.OrdinalIgnoreCase)
    {
        ["WebSearch"] = () => new ToolUnion(new WebSearchTool20260209()),
    };

    private readonly string _modelName;
    private readonly ILogger _logger;

    public AnthropicToolMapper(string modelName, ILogger logger)
    {
        _modelName = modelName;
        _logger = logger;
    }

    public IGenericResult<IReadOnlyList<ToolUnion>> Map(IReadOnlyList<LanguageModelToolDefinition> tools)
    {
        var mapped = new List<ToolUnion>(tools.Count);
        foreach (var tool in tools)
        {
            var one = tool.Executor.RunsInHost ? HostTool(tool) : HostedTool(tool);
            if (!one.IsSuccess)
                return one.ToNewResult<IReadOnlyList<ToolUnion>>();

            mapped.Add(one.Value!);
        }

        return GenericResult<IReadOnlyList<ToolUnion>>.Success(mapped);
    }

    private IGenericResult<ToolUnion> HostedTool(LanguageModelToolDefinition tool)
    {
        var kindName = tool.HostedKind is { } kind ? kind.Name : tool.Name;
        return HostedTools.TryGetValue(kindName, out var make)
            ? GenericResult<ToolUnion>.Success(make())
            : GenericResult<ToolUnion>.Failure(AnthropicLanguageModelLog.HostedToolNotMapped(_logger, _modelName, kindName));
    }

    private IGenericResult<ToolUnion> HostTool(LanguageModelToolDefinition tool)
    {
        var schema = Schema(tool.InputSchema);
        return schema is null
            ? GenericResult<ToolUnion>.Failure(AnthropicLanguageModelLog.ToolInputSchemaInvalid(_logger, _modelName, tool.Name))
            : GenericResult<ToolUnion>.Success(new Tool { Name = tool.Name, Description = tool.Description, InputSchema = schema });
    }

    private static InputSchema? Schema(string? inputSchema)
    {
        if (string.IsNullOrWhiteSpace(inputSchema))
            return null;

        try
        {
            using var document = JsonDocument.Parse(inputSchema);
            return document.RootElement.ValueKind == JsonValueKind.Object ? FromObject(document.RootElement) : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static InputSchema FromObject(JsonElement root)
        => new()
        {
            Properties = root.TryGetProperty("properties", out var properties) && properties.ValueKind == JsonValueKind.Object
                ? properties.EnumerateObject().ToDictionary(property => property.Name, property => property.Value.Clone(), StringComparer.Ordinal)
                : null,
            Required = root.TryGetProperty("required", out var required) && required.ValueKind == JsonValueKind.Array
                ? [.. required.EnumerateArray().Select(item => item.GetString() ?? string.Empty)]
                : null,
        };
}
