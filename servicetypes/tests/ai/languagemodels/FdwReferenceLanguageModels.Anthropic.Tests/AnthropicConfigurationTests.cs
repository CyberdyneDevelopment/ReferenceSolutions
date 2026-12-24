using Fdw.Services.LanguageModels.Validators;
using FdwReferenceLanguageModels.Anthropic.Registration;

namespace FdwReferenceLanguageModels.Anthropic.Tests;

/// <summary>Guard rail 1: the model id is a required setting on the row and a row without it is refused. What the model carries is data on the row.</summary>
public sealed class AnthropicConfigurationTests
{
    private static readonly LanguageModelConfigurationValidator Validator = new();

    [Fact]
    public void TheCapabilityAndEffortNamesAreTheNamesOfTheRowsChildRows()
    {
        var row = AnthropicTestKit.Row(["Chat", "Vision"], ["Low", "High"]);

        row.CapabilityNames.ShouldBe(["Chat", "Vision"]);
        row.ReasoningEffortNames.ShouldBe(["Low", "High"]);
    }

    [Fact]
    public void AFullRowIsAccepted()
        => Validator.Validate(AnthropicTestKit.Row(["Chat"], ["Medium"])).IsValid.ShouldBeTrue();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void ARowWithoutAModelIdIsRefused(string? modelId)
    {
        var row = AnthropicTestKit.Row(["Chat"], ["Medium"]);
        row.ModelId = modelId;

        Validator.Validate(row).Errors.Select(e => e.PropertyName).ShouldContain("ModelId");
    }

    [Fact]
    public void TheOptionStatesItsOwnNameAndTheTableItsRowsAreIn()
    {
        var option = new AnthropicLanguageModelType();

        option.Name.ShouldBe("Anthropic");
        option.Container.ShouldBe("AnthropicLanguageModelConfiguration");
        option.PathName.ShouldBe("agent");
    }
}
