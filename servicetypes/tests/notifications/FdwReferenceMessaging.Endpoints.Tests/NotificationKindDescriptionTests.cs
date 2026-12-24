using System.Threading;
using Fdw.Configuration;
using Fdw.Results;
using Fdw.Services.Configuration;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.Descriptions;
using Fdw.Services.Descriptions.Abstractions;
using Fdw.Services.Notifications;
using Fdw.Services.Notifications.Abstractions;
using Fdw.Services.Notifications.Endpoints;
using FdwReferenceNotifications.Console;
using FdwReferenceNotifications.Email;
using FdwReferenceNotifications.Teams;
using FdwReferenceNotifications.Webhook;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceMessaging.Endpoints.Tests;

/// <summary>
/// FDW-9831, the RST side of FDW-9830: the notification contract holds no description, and FDW's notification provider writes and fills one only for a configuration
/// that states <see cref="IDescribedConfiguration"/>. Each of RST's four notification types states it, so a description saved with a Console, Email, Teams or Webhook
/// notification is written under the type Notification, read back onto a record of that type and answered by the detail route's mapper.
/// </summary>
/// <remarks>
/// FDW's real <see cref="NotificationConfigurationProvider"/>, over strict stand-ins for the description writer and reader that keep the texts in a dictionary, as FDW's
/// own <c>NotificationDescriptionsTests</c> does; <c>DescriptionServiceTests</c> in FDW covers the descriptions table itself.
/// </remarks>
[Trait("Category", "Descriptions")]
public sealed class NotificationKindDescriptionTests
{
    private const string Text = "Where a dev failure is announced";
    private const string NotificationName = "DevChannel";
    private static readonly Guid NotificationId = Guid.Parse("00000000-0000-0000-0000-000000009831");

    // One new configuration of each type, by the type's name.
    private static readonly IReadOnlyDictionary<string, Func<INotificationImplementationConfiguration>> Configurations =
        new Dictionary<string, Func<INotificationImplementationConfiguration>>(StringComparer.Ordinal)
        {
            ["Console"] = () => new ConsoleNotificationConfiguration(),
            ["Email"] = () => new EmailNotificationConfiguration(),
            ["Teams"] = () => new TeamsNotificationConfiguration(),
            ["Webhook"] = () => new WebhookNotificationConfiguration(),
        };

    private readonly Mock<IDescriptionWriter> _writer = new(MockBehavior.Strict);
    private readonly Mock<IDescriptionReader> _reader = new(MockBehavior.Strict);
    private readonly Dictionary<Guid, string> _stored = [];

    public static TheoryData<string> Kinds => ["Console", "Email", "Teams", "Webhook"];

    private NotificationConfigurationProvider Provider()
        => new(
            NullLogger<NotificationConfigurationProvider>.Instance, new Mock<IConfigurationGatewayProvider>(MockBehavior.Strict).Object, "PlatformConfiguration", "notify", "Notification",
            _writer.Object, _reader.Object, new Mock<IDescriptionQueries>(MockBehavior.Strict).Object);

    // A configuration of the type as a save carries it: its id, its name and the text the caller stated.
    private static INotificationImplementationConfiguration Saved(string kind, string? text)
    {
        var configuration = Configurations[kind]();
        configuration.Id = NotificationId;
        configuration.Name = NotificationName;
        ((IDescribedConfiguration)configuration).Description = text;
        return configuration;
    }

    // A configuration of the type as a read composes it, before its description is filled.
    private static INotificationImplementationConfiguration Composed(string kind)
    {
        var configuration = Configurations[kind]();
        configuration.Id = NotificationId;
        configuration.Name = NotificationName;
        return configuration;
    }

    // The writer keeps the text it is given under the notification's id, only when it is asked under the type Notification with the notification's own id and name.
    private void TheWriterKeeps(string? text)
        => _writer
            .Setup(w => w.Describe("Notification", "Text", NotificationId, NotificationName, text, It.IsAny<ConfigurationWriteScope>(), It.IsAny<CancellationToken>()))
            .Callback<string, string, Guid, string, string?, ConfigurationWriteScope, CancellationToken>(
                (_, _, id, _, kept, _, _) =>
                {
                    if (kept is not null) _stored[id] = kept;
                })
            .ReturnsAsync(GenericResult.Success());

    // The reader answers with the texts the writer kept, put on each record through the provider's own Id and fill delegates.
    private void TheReaderAnswersWhatWasKept()
        => _reader
            .Setup(r => r.Fill(
                "Notification", "Text", It.IsAny<IReadOnlyList<INotificationImplementationConfiguration>>(), It.IsAny<Func<INotificationImplementationConfiguration, Guid>>(),
                It.IsAny<Action<INotificationImplementationConfiguration, string>>(), It.IsAny<CancellationToken>()))
            .Callback<string, string, IReadOnlyList<INotificationImplementationConfiguration>, Func<INotificationImplementationConfiguration, Guid>, Action<INotificationImplementationConfiguration, string>, CancellationToken>(
                (_, _, things, idOf, fill, _) =>
                {
                    foreach (var thing in things)
                    {
                        if (_stored.TryGetValue(idOf(thing), out var kept)) fill(thing, kept);
                    }
                })
            .ReturnsAsync(GenericResult.Success());

    [Theory]
    [Trait("Priority", "P0")]
    [MemberData(nameof(Kinds))]
    public void EachNotificationTypeStatesThatItKeepsADescription(string kind)
        => Configurations[kind]().ShouldBeAssignableTo<IDescribedConfiguration>();

    [Theory]
    [Trait("Priority", "P0")]
    [MemberData(nameof(Kinds))]
    public async Task ADescriptionSavedWithANotificationOfEachTypeIsWrittenAndReadBack(string kind)
    {
        TheWriterKeeps(Text);
        TheReaderAnswersWhatWasKept();
        var provider = Provider();

        var written = await provider.Written(Saved(kind, Text), null!, TestContext.Current.CancellationToken);

        written.IsSuccess.ShouldBeTrue(written.CurrentMessage);
        _writer.VerifyAll();
        _stored[NotificationId].ShouldBe(Text);

        var readBack = Composed(kind);
        var read = await provider.Read([readBack], null, TestContext.Current.CancellationToken);

        read.IsSuccess.ShouldBeTrue(read.CurrentMessage);
        ((IDescribedConfiguration)readBack).Description.ShouldBe(Text);
        NotificationMapper.ToDetail(readBack).Description.ShouldBe(Text);
    }

    [Theory]
    [Trait("Priority", "P0")]
    [MemberData(nameof(Kinds))]
    public async Task ASaveOfEachTypeThatStatesNoDescriptionPassesNoneToTheWriter(string kind)
    {
        TheWriterKeeps(null);

        var written = await Provider().Written(Saved(kind, null), null!, TestContext.Current.CancellationToken);

        written.IsSuccess.ShouldBeTrue(written.CurrentMessage);
        _writer.VerifyAll();
        _stored.ShouldBeEmpty();
    }
}
