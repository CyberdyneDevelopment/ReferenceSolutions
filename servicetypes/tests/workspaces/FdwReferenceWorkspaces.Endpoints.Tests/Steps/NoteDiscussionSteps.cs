using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using FastEndpoints;
using Fdw.Results;
using Fdw.Services.Abstractions;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Users;
using Fdw.Services.Users.Configuration;
using Fdw.Services.Workspaces;
using Fdw.Services.Workspaces.Results;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Reqnroll;
using FdwReference.Tests;

namespace FdwReferenceWorkspaces.Endpoints.Tests.Steps;

/// <summary>
/// The steps of NoteDiscussion.feature (FDW-8978): the real create, list and answer note endpoints, routed as a host routes them, over the real subject label
/// service and note rules. Only the stores behind them (the notes, the workspaces, the users), the workspace access decision and the caller are stood in for.
/// </summary>
[Binding]
internal sealed class NoteDiscussionSteps(HostAnswer hostAnswer) : IAsyncDisposable
{
    private const string UserHeader = "X-Test-User";

    private readonly Dictionary<string, Guid> _workspaceIds = [];
    private readonly Dictionary<string, Guid> _users = [];
    private readonly HashSet<Guid> _writers = [];
    private readonly Dictionary<string, Guid> _noteIds = [];
    private readonly List<INoteImplementationConfiguration> _notes = [];
    private readonly CallerAccessor _caller = new();
    private readonly Guid _dataSetId = Guid.NewGuid();
    private string _dataSetName = string.Empty;
    private bool _usersUnreadable;
    private WebApplication? _app;

    [Given("a host serving the notes of the workspaces {string} and {string}, written by {string} and {string} and only viewed by {string}")]
    public async Task Hosted(string first, string second, string writer, string otherWriter, string viewer)
    {
        foreach (var workspace in new[] { first, second })
            _workspaceIds[workspace] = Guid.NewGuid();
        foreach (var user in new[] { writer, otherWriter, viewer })
            _users[user] = Guid.NewGuid();
        _writers.Add(_users[writer]);
        _writers.Add(_users[otherWriter]);

        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.Logging.AddProvider(new ExceptionsToTestOutput());
        builder.WebHost.UseTestServer();
        builder.Services
            .AddAuthentication(HeaderScheme.Name)
            .AddScheme<AuthenticationSchemeOptions, HeaderScheme>(HeaderScheme.Name, _ => { });
        builder.Services.AddAuthorization();
        builder.Services.AddFastEndpoints(o =>
        {
            o.Assemblies = [typeof(CreateWorkspaceNoteEndpoint).Assembly];
            o.DisableAutoDiscovery = true;
            o.Filter = t => t == typeof(CreateWorkspaceNoteEndpoint) || t == typeof(ListWorkspaceNotesEndpoint) || t == typeof(AnswerWorkspaceNoteEndpoint);
        });

        var workspaces = Workspaces();
        builder.Services.AddSingleton(new WorkspaceLimits(1, 1, 1, 1, 1, 1000));
        builder.Services.AddSingleton(workspaces);
        var notes = Notes();
        builder.Services.AddSingleton(notes);
        builder.Services.AddSingleton<IPromotionSources>(NoPromotionSources());
        builder.Services.AddSingleton<IWorkspaceDiscussionReader>(sp => new WorkspaceDiscussionReader(
            notes, sp.GetRequiredService<IPromotionSources>(), sp.GetRequiredService<ILogger<WorkspaceDiscussionReader>>()));
        builder.Services.AddSingleton(Users());
        builder.Services.AddSingleton<IAuthenticationContextAccessor>(_caller);
        builder.Services.AddSingleton(Access());
        builder.Services.AddSingleton<IWorkspaceSubjectLabels>(new WorkspaceSubjectLabels(
            [new WorkspaceSubjectLabelSource(workspaces), new DataSetLabelSource(_dataSetId, () => _dataSetName)], NullLogger<WorkspaceSubjectLabels>.Instance));

        _app = builder.Build();
        _app.UseAuthentication();
        _app.UseAuthorization();
        FastEndpointsTestHost.Serve(_app, routePrefix: "api/v1", configurator: null);
        await _app.StartAsync(TestContext.Current.CancellationToken);
    }

    [Given("a data set {string} that notes can be about")]
    public void DataSet(string name) => _dataSetName = name;

    [Given("{string} has written a {string} saying {string} about the {string} {string} in {string}")]
    public async Task HasWritten(string user, string kind, string text, string subjectKind, string subject, string workspace)
    {
        await Write(user, workspace, kind, text, subjectKind, subject, null);
        hostAnswer.Response.ShouldNotBeNull().StatusCode.ShouldBe(HttpStatusCode.Created, hostAnswer.Body);
        Remember(text);
    }

    [When("{string} writes a {string} saying {string} about the {string} {string} in {string}")]
    public async Task Writes(string user, string kind, string text, string subjectKind, string subject, string workspace)
    {
        await Write(user, workspace, kind, text, subjectKind, subject, null);
        Remember(text);
    }

    [When("{string} writes a {string} saying {string} answering {string} about the {string} {string} in {string}")]
    public async Task WritesAnswering(string user, string kind, string text, string parent, string subjectKind, string subject, string workspace)
    {
        await Write(user, workspace, kind, text, subjectKind, subject, _noteIds[parent]);
        Remember(text);
    }

    [When("{string} writes a note with no kind saying {string} about the {string} {string} in {string}")]
    public async Task WritesWithNoKind(string user, string text, string subjectKind, string subject, string workspace)
        => await Write(user, workspace, null, text, subjectKind, subject, null);

    [Given("{string} has replied {string} to {string} about the {string} {string} in {string}")]
    public async Task HasReplied(string user, string text, string parent, string subjectKind, string subject, string workspace)
    {
        await Write(user, workspace, "Reply", text, subjectKind, subject, _noteIds[parent]);
        hostAnswer.Response.ShouldNotBeNull().StatusCode.ShouldBe(HttpStatusCode.Created, hostAnswer.Body);
        Remember(text);
    }

    [When("{string} replies {string} to {string} about the {string} {string} in {string}")]
    public async Task Replies(string user, string text, string parent, string subjectKind, string subject, string workspace)
    {
        await Write(user, workspace, "Reply", text, subjectKind, subject, _noteIds[parent]);
        Remember(text);
    }

    [Given("the user store can no longer be read")]
    public void UsersUnreadable() => _usersUnreadable = true;

    [Given("{string} no longer writes {string}")]
    public void NoLongerWrites(string user, string workspace) => _writers.Remove(_users[user]).ShouldBeTrue(workspace);

    [Given("{string} has marked {string} in {string} answered")]
    public async Task HasMarked(string user, string text, string workspace)
    {
        await Answer(user, workspace, text, "{\"answered\":true}");
        hostAnswer.Response.ShouldNotBeNull().StatusCode.ShouldBe(HttpStatusCode.OK, hostAnswer.Body);
    }

    [When("{string} marks {string} in {string} answered")]
    public async Task Marks(string user, string text, string workspace) => await Answer(user, workspace, text, "{\"answered\":true}");

    [When("{string} opens {string} in {string} again")]
    public async Task Opens(string user, string text, string workspace) => await Answer(user, workspace, text, "{\"answered\":false}");

    [When("{string} marks {string} in {string} with no answered value")]
    public async Task MarksWithNoValue(string user, string text, string workspace) => await Answer(user, workspace, text, "{}");

    [When("{string} lists the notes of {string} about the {string} {string}")]
    public async Task ListsAbout(string user, string workspace, string subjectKind, string subject)
        => await Send(user, HttpMethod.Get, $"/api/v1/workspaces/{workspace}/notes?subjectKind={subjectKind}&subjectId={SubjectId(subjectKind, subject)}", null);

    [When("{string} lists the notes of {string} about the subject kind {string} alone")]
    public async Task ListsAboutKindAlone(string user, string workspace, string subjectKind)
        => await Send(user, HttpMethod.Get, $"/api/v1/workspaces/{workspace}/notes?subjectKind={subjectKind}", null);

    [When("{string} lists the notes of {string} about the subject id of the {string} {string} alone")]
    public async Task ListsAboutIdAlone(string user, string workspace, string subjectKind, string subject)
        => await Send(user, HttpMethod.Get, $"/api/v1/workspaces/{workspace}/notes?subjectId={SubjectId(subjectKind, subject)}", null);

    [When("{string} lists the {string} notes of {string} that are not answered")]
    public async Task ListsOpen(string user, string kind, string workspace)
        => await Send(user, HttpMethod.Get, $"/api/v1/workspaces/{workspace}/notes?kind={kind}&answered=false", null);

    [Then("the answered note is a {string} and is not answered")]
    public void IsNotAnswered(string kind)
    {
        using var answer = JsonDocument.Parse(hostAnswer.Body);
        answer.RootElement.GetProperty("noteKind").GetString().ShouldBe(kind, hostAnswer.Body);
        answer.RootElement.GetProperty("isAnswered").GetBoolean().ShouldBeFalse(hostAnswer.Body);
        answer.RootElement.GetProperty("answeredByUserId").ValueKind.ShouldBe(JsonValueKind.Null, hostAnswer.Body);
        answer.RootElement.GetProperty("answeredAt").ValueKind.ShouldBe(JsonValueKind.Null, hostAnswer.Body);
    }

    [Then("the answered note is a {string} and is answered by {string}")]
    public void IsAnsweredBy(string kind, string user)
    {
        using var answer = JsonDocument.Parse(hostAnswer.Body);
        answer.RootElement.GetProperty("noteKind").GetString().ShouldBe(kind, hostAnswer.Body);
        answer.RootElement.GetProperty("isAnswered").GetBoolean().ShouldBeTrue(hostAnswer.Body);
        answer.RootElement.GetProperty("answeredByUserId").GetGuid().ShouldBe(_users[user], hostAnswer.Body);
        answer.RootElement.GetProperty("answeredAt").ValueKind.ShouldBe(JsonValueKind.String, hostAnswer.Body);
    }

    [Then("the answered note answers {string}")]
    public void AnswersNote(string text)
    {
        using var answer = JsonDocument.Parse(hostAnswer.Body);
        answer.RootElement.GetProperty("parentNoteId").GetGuid().ShouldBe(_noteIds[text], hostAnswer.Body);
    }

    [Then("the answered note's subject label is {string} with the state {string}")]
    public void HasLabel(string label, string state)
    {
        using var answer = JsonDocument.Parse(hostAnswer.Body);
        answer.RootElement.GetProperty("subjectLabel").GetString().ShouldBe(label, hostAnswer.Body);
        answer.RootElement.GetProperty("subjectLabelState").GetString().ShouldBe(state, hostAnswer.Body);
    }

    [Then("the answered note has no subject label and the state {string}")]
    public void HasNoLabel(string state)
    {
        using var answer = JsonDocument.Parse(hostAnswer.Body);
        answer.RootElement.GetProperty("subjectLabel").ValueKind.ShouldBe(JsonValueKind.Null, hostAnswer.Body);
        answer.RootElement.GetProperty("subjectLabelState").GetString().ShouldBe(state, hostAnswer.Body);
    }

    [Then("the list holds {int} note(s)")]
    public void ListHolds(int count)
    {
        using var answer = JsonDocument.Parse(hostAnswer.Body);
        answer.RootElement.GetProperty("items").GetArrayLength().ShouldBe(count, hostAnswer.Body);
    }

    [Then("the list holds the note {string}")]
    public void ListHoldsNote(string text)
    {
        using var answer = JsonDocument.Parse(hostAnswer.Body);
        answer.RootElement.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid()).ShouldContain(_noteIds[text], hostAnswer.Body);
    }

    [Then("the note {string} holds the reply {string}")]
    public void NoteHoldsReply(string text, string reply)
    {
        using var answer = JsonDocument.Parse(hostAnswer.Body);
        var note = answer.RootElement.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("id").GetGuid() == _noteIds[text]);
        note.GetProperty("replies").EnumerateArray().Select(r => r.GetProperty("id").GetGuid()).ToList().ShouldBe(new List<Guid> { _noteIds[reply] }, hostAnswer.Body);
    }

    public async ValueTask DisposeAsync()
    {
        if (_app is null)
            return;

        await _app.StopAsync();
        await _app.DisposeAsync();
    }

    private Guid SubjectId(string subjectKind, string subject) =>
        string.Equals(subjectKind, WorkspaceNoteSubjects.WorkspaceKind, StringComparison.Ordinal) ? _workspaceIds[subject] : _dataSetId;

    private async Task Write(string user, string workspace, string? kind, string text, string subjectKind, string subject, Guid? parent)
    {
        var body = new Dictionary<string, object?>
        {
            ["body"] = text,
            ["subjectKind"] = subjectKind,
            ["subjectKey"] = SubjectId(subjectKind, subject),
        };
        if (kind is not null)
            body["kind"] = kind;
        if (parent is { } parentId)
            body["parentNoteId"] = parentId;

        await Send(user, HttpMethod.Post, $"/api/v1/workspaces/{workspace}/notes", JsonSerializer.Serialize(body));
    }

    private async Task Answer(string user, string workspace, string text, string json)
        => await Send(user, HttpMethod.Patch, $"/api/v1/workspaces/{workspace}/notes/{_noteIds[text]}", json);

    // The id of a note just written, found by its text, so a later step names it by what it says.
    private void Remember(string text)
    {
        using var answer = JsonDocument.Parse(hostAnswer.Body);
        if (answer.RootElement.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String)
            _noteIds[text] = id.GetGuid();
    }

    private async Task Send(string user, HttpMethod method, string route, string? json)
    {
        _caller.Current = Context(_users[user]);
        using var client = _app.ShouldNotBeNull().GetTestClient();
        using var request = new HttpRequestMessage(method, new Uri(route, UriKind.Relative));
        request.Headers.Add(UserHeader, user);
        if (json is not null)
            request.Content = new StringContent(json, Encoding.UTF8, "application/json");

        hostAnswer.Response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        hostAnswer.Body = await hostAnswer.Response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
    }

    // The host reads a subject's notes through the discussion reader, which asks the promotion sources which workspaces the subject was promoted from: here none, so a
    // subject is discussed in the workspace the request names.
    private static IPromotionSources NoPromotionSources()
    {
        var sources = new Mock<IPromotionSources>();
        sources
            .Setup(s => s.ViewableSources(It.IsAny<IWorkspaceImplementationConfiguration>(), It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IReadOnlyList<IWorkspaceImplementationConfiguration>>.Success([]));
        return sources.Object;
    }

    private static IAuthenticationContext Context(Guid userId)
    {
        var context = new Mock<IAuthenticationContext>();
        context.SetupGet(c => c.UserId).Returns(userId.ToString());
        context.SetupGet(c => c.IsAuthenticated).Returns(true);
        return context.Object;
    }

    private IWorkspaceConfigurationProvider Workspaces()
    {
        var all = _workspaceIds.Select(w =>
        {
            var workspace = new Mock<IWorkspaceImplementationConfiguration>();
            workspace.SetupGet(x => x.Id).Returns(w.Value);
            workspace.SetupGet(x => x.Name).Returns(w.Key);
            workspace.SetupGet(x => x.IsDeleted).Returns(false);
            return workspace.Object;
        }).ToList();

        var provider = new Mock<IWorkspaceConfigurationProvider>();
        provider
            .Setup(p => p.Get(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string name, CancellationToken _) =>
                GenericResult<IWorkspaceImplementationConfiguration>.Success(all.Single(w => string.Equals(w.Name, name, StringComparison.Ordinal))));
        provider
            .Setup(p => p.Get(It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid id, int _, CancellationToken _) =>
                GenericResult<IWorkspaceImplementationConfiguration>.Success(all.Single(w => w.Id == id)));
        provider
            .Setup(p => p.Get(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<int>(), It.IsAny<ConfigurationReadOptions>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyCollection<Guid> ids, int _, ConfigurationReadOptions _, CancellationToken _) =>
                GenericResult<IReadOnlyList<IWorkspaceImplementationConfiguration>>.Success([.. all.Where(w => ids.Contains(w.Id))]));
        return provider.Object;
    }

    // The notes are a list in memory: a create adds (the note route calls Create, never Save, FDW-9487), an update replaces the stored note by its id.
    private INoteConfigurationProvider Notes()
    {
        var provider = new Mock<INoteConfigurationProvider>();
        provider
            .Setup(p => p.Get(It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => GenericResult<IReadOnlyList<INoteImplementationConfiguration>>.Success([.. _notes]));
        provider
            .Setup(p => p.Create<NoteImplementationConfiguration>(It.IsAny<NoteImplementationConfiguration>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns((NoteImplementationConfiguration note, string _, string _, string _, CancellationToken _) =>
            {
                _notes.Add(note);
                return Task.FromResult<IGenericResult>(GenericResult.Success());
            });
        provider
            .Setup(p => p.Get(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid id, CancellationToken _) =>
                GenericResult<INoteImplementationConfiguration>.Success(_notes.SingleOrDefault(n => n.Id == id)!));
        // An update replaces the stored note by its id, as the store does: the endpoint saves a copy of the note it read, never the instance it read.
        provider
            .Setup(p => p.Update<INoteImplementationConfiguration>(It.IsAny<INoteImplementationConfiguration>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns((INoteImplementationConfiguration note, string _, string _, string _, CancellationToken _) =>
            {
                _notes[_notes.FindIndex(n => n.Id == note.Id)] = note;
                return Task.FromResult<IGenericResult>(GenericResult.Success());
            });
        return provider.Object;
    }

    private IUserConfigurationProvider Users()
    {
        var provider = new Mock<IUserConfigurationProvider>();
        provider
            .Setup(p => p.Get(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid id, CancellationToken _) =>
            {
                // A read that fails answers its own failure, as the store would; a user the store does not hold is a read that succeeded and found none.
                if (_usersUnreadable)
                    return GenericResult<IUserImplementationConfiguration>.Failure(WorkspacesResultCodes.ByName("WorkspaceLoadReturnedNoValue"), NullLogger.Instance, ResultDetails.Create("name", "users"));

                var user = new Mock<IUserImplementationConfiguration>();
                user.SetupGet(u => u.Name).Returns(_users.Single(u => u.Value == id).Key);
                return GenericResult<IUserImplementationConfiguration>.Success(user.Object);
            });
        return provider.Object;
    }

    // Every caller may view the workspaces; only the writers may write them.
    private IWorkspaceAccessPolicy Access()
    {
        var policy = new Mock<IWorkspaceAccessPolicy>();
        policy
            .Setup(p => p.MayView(It.IsAny<IWorkspaceImplementationConfiguration>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult.Success());
        policy
            .Setup(p => p.MayWrite(It.IsAny<IWorkspaceImplementationConfiguration>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IWorkspaceImplementationConfiguration workspace, CancellationToken _) =>
                _caller.Current is { } caller && _writers.Contains(Guid.Parse(caller.UserId))
                    ? GenericResult.Success()
                    : GenericResult.Failure(
                        WorkspacesResultCodes.ByName("WorkspaceWriteNotPermitted"), NullLogger.Instance,
                        ResultDetails.Create("name", workspace.Name, "reason", "the caller is not a writer of the workspace")));
        return policy.Object;
    }

    /// <summary>The label source of the data set kind: the one data set the scenario holds.</summary>
    private sealed class DataSetLabelSource(Guid dataSetId, Func<string> dataSetName) : IWorkspaceSubjectLabelSource
    {
        public string Kind => "DataSet";

        public Task<IGenericResult<IReadOnlyDictionary<Guid, string>>> Labels(IReadOnlyCollection<Guid> subjectIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IGenericResult<IReadOnlyDictionary<Guid, string>>>(GenericResult<IReadOnlyDictionary<Guid, string>>.Success(
                subjectIds.Contains(dataSetId) ? new Dictionary<Guid, string> { [dataSetId] = dataSetName() } : new Dictionary<Guid, string>()));
    }

    /// <summary>
    /// Writes every exception the host logs to the test output. The host answers an exception its endpoint throws with a 500 that carries a reference id and no text, so
    /// a failed scenario would otherwise say a route failed and not why.
    /// </summary>
    private sealed class ExceptionsToTestOutput : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => new Writer(categoryName);

        public void Dispose()
        {
        }

        private sealed class Writer(string category) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Error;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                if (exception is not null)
                    TestContext.Current.SendDiagnosticMessage($"{category}: {formatter(state, exception)}{Environment.NewLine}{exception}");
            }
        }
    }

    /// <summary>The caller the next request is made by, which the endpoints read the user from.</summary>
    private sealed class CallerAccessor : IAuthenticationContextAccessor
    {
        public IAuthenticationContext? Current { get; set; }
    }

    /// <summary>Authenticates a caller who names a user in one header; no header, no identity.</summary>
    private sealed class HeaderScheme(
        IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public const string Name = "Test";

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue(UserHeader, out var user))
                return Task.FromResult(AuthenticateResult.NoResult());

            var identity = new ClaimsIdentity([new Claim(ClaimTypes.Name, user.ToString())], Name);
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Name)));
        }
    }
}
