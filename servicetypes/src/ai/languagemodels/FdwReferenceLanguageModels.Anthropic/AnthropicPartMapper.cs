using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using Anthropic.Models.Messages;
using Fdw.Results;
using Fdw.Services.LanguageModels.Abstractions;
using FdwReferenceLanguageModels.Anthropic.Logging;
using Microsoft.Extensions.Logging;

namespace FdwReferenceLanguageModels.Anthropic;

/// <summary>
/// Maps one part of an FDW message to an Anthropic content block, by the part's kind. A kind this provider has no mapping for (one a consumer added) is a
/// coded failure before any call.
/// </summary>
internal sealed class AnthropicPartMapper
{
    private readonly string _modelName;
    private readonly ILogger _logger;
    private readonly Dictionary<string, Func<LanguageModelMessagePart, IGenericResult<ContentBlockParam>>> _mappers;

    public AnthropicPartMapper(string modelName, ILogger logger)
    {
        _modelName = modelName;
        _logger = logger;
        _mappers = new Dictionary<string, Func<LanguageModelMessagePart, IGenericResult<ContentBlockParam>>>(StringComparer.OrdinalIgnoreCase)
        {
            ["Text"] = Text,
            ["File"] = File,
            ["Image"] = Image,
            ["ToolCall"] = ToolCall,
            ["ToolResult"] = ToolResult,
        };
    }

    public IGenericResult<ContentBlockParam> Map(LanguageModelMessagePart part)
        => _mappers.TryGetValue(part.Kind.Name, out var mapper)
            ? mapper(part)
            : Refused(AnthropicLanguageModelLog.PartKindNotMapped(_logger, _modelName, part.Kind.Name));

    private IGenericResult<ContentBlockParam> Text(LanguageModelMessagePart part)
        => part is TextPart text
            ? Carried(new TextBlockParam { Text = text.Text })
            : Refused(AnthropicLanguageModelLog.PartKindNotMapped(_logger, _modelName, part.Kind.Name));

    private IGenericResult<ContentBlockParam> File(LanguageModelMessagePart part)
    {
        if (part is not FilePart file)
            return Refused(AnthropicLanguageModelLog.PartKindNotMapped(_logger, _modelName, part.Kind.Name));

        if (string.Equals(file.MediaType, "application/pdf", StringComparison.OrdinalIgnoreCase))
            return Carried(new DocumentBlockParam { Source = new Base64PdfSource { Data = Convert.ToBase64String(file.Data) } });

        return string.Equals(file.MediaType, "text/plain", StringComparison.OrdinalIgnoreCase)
            ? Carried(new DocumentBlockParam { Source = new PlainTextSource { Data = Encoding.UTF8.GetString(file.Data) } })
            : Refused(AnthropicLanguageModelLog.FileMediaTypeNotCarried(_logger, _modelName, file.MediaType));
    }

    private IGenericResult<ContentBlockParam> Image(LanguageModelMessagePart part)
    {
        if (part is not ImagePart image)
            return Refused(AnthropicLanguageModelLog.PartKindNotMapped(_logger, _modelName, part.Kind.Name));

        return AnthropicImageMediaTypes.For(image.MediaType, out var mediaType)
            ? Carried(new ImageBlockParam { Source = new Base64ImageSource { Data = Convert.ToBase64String(image.Data), MediaType = mediaType } })
            : Refused(AnthropicLanguageModelLog.ImageMediaTypeNotCarried(_logger, _modelName, image.MediaType));
    }

    private IGenericResult<ContentBlockParam> ToolCall(LanguageModelMessagePart part)
    {
        if (part is not ToolCallPart call)
            return Refused(AnthropicLanguageModelLog.PartKindNotMapped(_logger, _modelName, part.Kind.Name));

        var arguments = ParseArguments(call.ArgumentsJson);
        return arguments is null
            ? Refused(AnthropicLanguageModelLog.ToolCallArgumentsInvalid(_logger, _modelName, call.ToolName))
            : Carried(new ToolUseBlockParam { ID = call.CallId, Name = call.ToolName, Input = arguments });
    }

    private IGenericResult<ContentBlockParam> ToolResult(LanguageModelMessagePart part)
        => part is ToolResultPart result
            ? Carried(new ToolResultBlockParam { ToolUseID = result.CallId, Content = result.Content, IsError = result.IsError })
            : Refused(AnthropicLanguageModelLog.PartKindNotMapped(_logger, _modelName, part.Kind.Name));

    private static Dictionary<string, JsonElement>? ParseArguments(string argumentsJson)
    {
        try
        {
            using var document = JsonDocument.Parse(argumentsJson);
            return document.RootElement.ValueKind == JsonValueKind.Object
                ? document.RootElement.EnumerateObject().ToDictionary(property => property.Name, property => property.Value.Clone(), StringComparer.Ordinal)
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static IGenericResult<ContentBlockParam> Carried(ContentBlockParam block) => GenericResult<ContentBlockParam>.Success(block);

    private static IGenericResult<ContentBlockParam> Refused(Fdw.Messages.IGenericMessage message) => GenericResult<ContentBlockParam>.Failure(message);
}
