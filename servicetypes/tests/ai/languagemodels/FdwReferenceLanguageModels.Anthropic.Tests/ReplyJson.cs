using System.Globalization;

namespace FdwReferenceLanguageModels.Anthropic.Tests;

/// <summary>Recorded-shape bodies of Anthropic replies, for the fake transport to answer with.</summary>
internal static class ReplyJson
{
    private const string MessageTemplate =
        """{"id":"msg_test","type":"message","role":"assistant","model":"claude-sonnet-5-5","content":[@CONTENT@],"stop_reason":"@STOP@","stop_sequence":null,"usage":{"input_tokens":@IN@,"output_tokens":@OUT@,"cache_creation_input_tokens":0,"cache_read_input_tokens":0}}""";

    private const string StartTemplate =
        """{"type":"message_start","message":{"id":"msg_test","type":"message","role":"assistant","model":"claude-sonnet-5-5","content":[],"stop_reason":null,"stop_sequence":null,"usage":{"input_tokens":@IN@,"output_tokens":1}}}""";

    private const string DeltaTemplate =
        """{"type":"message_delta","delta":{"stop_reason":"@STOP@","stop_sequence":null},"usage":{"output_tokens":@OUT@}}""";

    public static string Message(string contentBlocksJson, string stopReason, int inputTokens, int outputTokens)
        => MessageTemplate
            .Replace("@CONTENT@", contentBlocksJson, StringComparison.Ordinal)
            .Replace("@STOP@", stopReason, StringComparison.Ordinal)
            .Replace("@IN@", inputTokens.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)
            .Replace("@OUT@", outputTokens.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);

    public static string Text(string text) => "{\"type\":\"text\",\"text\":\"" + text + "\"}";

    public static string Event(string name, string dataJson) => $"event: {name}\ndata: {dataJson}\n\n";

    public static string StreamStart(int inputTokens)
        => Event("message_start", StartTemplate.Replace("@IN@", inputTokens.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal));

    public static string StreamEnd(string stopReason, int outputTokens)
        => Event(
               "message_delta",
               DeltaTemplate
                   .Replace("@STOP@", stopReason, StringComparison.Ordinal)
                   .Replace("@OUT@", outputTokens.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal))
           + Event("message_stop", """{"type":"message_stop"}""");
}
