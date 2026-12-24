using Fdw.Messages;
using Fdw.Results;
using Fdw.Services.SecretManagers;
using Fdw.Services.SecretManagers.Abstractions;

namespace FdwReferenceLanguageModels.Anthropic.Tests;

/// <summary>A secret manager provider written for the tests: the one secret manager it knows answers the one secret name it is given, with a value that is no real key.</summary>
internal static class TestSecrets
{
    public const string ManagerName = "TestSecrets";

    public const string SecretName = "TestAnthropicKey";

    public const string FakeKey = "fake-key-for-tests-only";

    public static ISecretManagerProvider Providing(bool secretExists)
    {
        var manager = new Mock<ISecretManager>(MockBehavior.Strict);
        manager.Setup(m => m.Execute<SecretValue>(It.IsAny<ISecretManagerCommand<SecretValue>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => secretExists
                ? GenericResult<SecretValue>.Success(new SecretValue(SecretName, FakeKey))
                : GenericResult<SecretValue>.Failure(new GenericMessage("not found")));

        var provider = new Mock<ISecretManagerProvider>(MockBehavior.Strict);
        provider.Setup(p => p.Get(ManagerName, It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<ISecretManager>.Success(manager.Object));
        return provider.Object;
    }
}
