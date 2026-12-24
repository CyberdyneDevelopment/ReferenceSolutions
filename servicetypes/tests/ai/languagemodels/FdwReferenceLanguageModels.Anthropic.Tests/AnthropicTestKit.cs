using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.LanguageModels.Abstractions;
using Microsoft.Extensions.Logging;

namespace FdwReferenceLanguageModels.Anthropic.Tests;

/// <summary>Builds the model under test over the fake transport.</summary>
internal static class AnthropicTestKit
{
    public static AnthropicLanguageModelConfiguration Row(string[] capabilities, string[] efforts)
    {
        var row = new AnthropicLanguageModelConfiguration
        {
            Id = Guid.NewGuid(),
            Name = "Claude",
            Domain = "LanguageModel",
            Implementation = "Anthropic",
            ModelId = "claude-sonnet-5-5",
            SecretManagerName = TestSecrets.ManagerName,
            ApiKeySecretName = TestSecrets.SecretName,
        };
        foreach (var capability in capabilities)
            row.Capabilities.Add(new AnthropicLanguageModelCapabilityConfiguration { Name = capability });

        foreach (var effort in efforts)
            row.ReasoningEfforts.Add(new AnthropicLanguageModelReasoningEffortConfiguration { Name = effort });

        return row;
    }

    public static ILanguageModel Model(AnthropicLanguageModelConfiguration row, FakeAnthropicHandler handler, bool secretExists = true, ILoggerFactory? loggers = null)
    {
        var factory = new AnthropicLanguageModelFactory(TestSecrets.Providing(secretExists), new AuthenticationContextAccessor(), handler.Client, loggers);
        var created = factory.Create(row);
        return created.IsSuccess ? created.Value! : throw new InvalidOperationException("The factory did not build the model.");
    }
}
