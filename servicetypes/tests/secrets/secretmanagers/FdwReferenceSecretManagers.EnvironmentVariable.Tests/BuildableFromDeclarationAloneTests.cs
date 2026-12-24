using FdwReferenceSecretManagers.EnvironmentVariable.Registration;
using Shouldly;
using Xunit;

namespace FdwReferenceSecretManagers.EnvironmentVariable.Tests;

/// <summary>An environment-variable secret manager is built from its declaration alone (FDW-6360): it reads the environment and nothing else.</summary>
public sealed class BuildableFromDeclarationAloneTests
{
    [Fact]
    [Trait("Priority", "P1")]
    public void TheEnvironmentVariableKindStatesItCanBeBuiltFromItsDeclarationAlone()
        => new EnvironmentVariableSecretManagerType().BuildableFromDeclarationAlone.ShouldBeTrue();
}
