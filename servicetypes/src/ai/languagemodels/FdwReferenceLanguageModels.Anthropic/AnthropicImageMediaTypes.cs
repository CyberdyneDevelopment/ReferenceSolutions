using System;
using System.Collections.Generic;
using Anthropic.Models.Messages;

namespace FdwReferenceLanguageModels.Anthropic;

/// <summary>The image media types Anthropic takes, by the media type text an FDW image part states.</summary>
internal static class AnthropicImageMediaTypes
{
    private static readonly Dictionary<string, MediaType> Carried = new Dictionary<string, MediaType>(StringComparer.OrdinalIgnoreCase)
    {
        ["image/jpeg"] = MediaType.ImageJpeg,
        ["image/png"] = MediaType.ImagePng,
        ["image/gif"] = MediaType.ImageGif,
        ["image/webp"] = MediaType.ImageWebP,
    };

    public static bool For(string mediaType, out MediaType carried) => Carried.TryGetValue(mediaType, out carried);
}
