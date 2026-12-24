using System.Globalization;
using System.Text.Json;
using Fdw.Documents.Records.Endpoints;
using Reqnroll;

namespace FdwReferenceDocumentRecords.Endpoints.Tests.Steps;

/// <summary>
/// The steps of DocumentRecordRoutes.feature (FDW-9062): the real closures of this project, routed as a host routes them, over the real route bases and kinds of
/// <c>Fdw.Documents.Records.Endpoints</c>. Only the store an organization's records are kept in is stood in, in memory.
/// </summary>
[Binding]
public sealed class DocumentRecordRoutesSteps(RoutesSession session)
{
    private readonly DocumentRecordStoreDouble _store = new();
    private DateTimeOffset _clock = DateTimeOffset.Parse("2026-12-03T09:00:00+00:00", CultureInfo.InvariantCulture);

    [Given("a host serving the document record routes for an organization, with {string} who may read and write and {string} who may only read")]
    public async Task Hosted(string writer, string reader)
    {
        session.AddPeople(writer, reader);
        await session.Start(_store.Stores(), _store.OrganizationId);
    }

    [Given("the platform defines the workflow {string}, the tenant the workflow {string} and the organization the workflow {string}")]
    public void ThreeLevels(string platform, string tenant, string organization)
    {
        Define(platform, null, null);
        Define(tenant, _store.TenantId, null);
        Define(organization, _store.TenantId, _store.OrganizationId);
    }

    [Given("the platform defines the workflow {string} and the organization defines the workflow {string} too")]
    public void PlatformAndOrganization(string platform, string organization)
    {
        Define(platform, null, null);
        Define(organization, _store.TenantId, _store.OrganizationId);
    }

    [Given("the organization defines the workflow {string}")]
    public void OrganizationDefines(string workflow) => Define(workflow, _store.TenantId, _store.OrganizationId);

    [Given("the store refuses to hold the workflow {string} because the platform locked it")]
    public void RefusesToHold(string workflow) => _store.Workflows.RefusesToSave = workflow;

    [Given("the store refuses to remove the workflow {string} because the platform locked it")]
    public void RefusesToRemove(string workflow)
    {
        Define(workflow, _store.TenantId, _store.OrganizationId);
        _store.Workflows.RefusesToRemove = workflow;
    }

    [Given("the organization holds the requirement {string} Open and the requirement {string} Satisfied")]
    public void TwoRequirements(string open, string satisfied)
    {
        Require(open, "Open");
        Require(satisfied, "Satisfied");
    }

    [Given("the organization holds the requirement {string} Open")]
    public void OneRequirement(string open) => Require(open, "Open");

    [Given("the requirement {string} has the step {string} recorded by {string}")]
    public void HasAStep(string requirement, string outcome, string by) =>
        _store.Steps.Add(new StatedStep(Guid.CreateVersion7(), RequirementId(requirement), outcome, Tick(), by, null, null));

    [Given("the reminder {string} was sent for the requirement {string} to {string}")]
    public void ReminderForARequirement(string reminder, string requirement, string recipient) =>
        _store.Reminders.Add(new StatedReminder(Guid.CreateVersion7(), RequirementId(requirement), null, reminder, [recipient], Tick()));

    [Given("the reminders {string} then {string} then {string} were sent")]
    public void ThreeReminders(string first, string second, string third)
    {
        foreach (var reminder in new[] { first, second, third })
            _store.Reminders.Add(new StatedReminder(Guid.CreateVersion7(), null, null, reminder, ["bob@acme.test"], Tick()));
    }

    [Given("the reminder {string} was sent for the document {string}")]
    public void ReminderForADocument(string reminder, string document) =>
        _store.Reminders.Add(new StatedReminder(Guid.CreateVersion7(), null, DocumentId(document), reminder, ["bob@acme.test"], Tick()));

    [Given("the organization holds the document {string} of the type {string}, in the state {string}")]
    public void HoldsADocument(string title, string documentType, string state) =>
        _store.Documents.Add(new StatedDocument(session.DocumentId(title), _store.OrganizationId, documentType, title, state, null, Tick(), null));

    [Given("another organization holds the document {string} of the type {string}")]
    public void AnotherOrganizationHoldsADocument(string title, string documentType) =>
        _store.Documents.Add(new StatedDocument(session.DocumentId(title), Guid.CreateVersion7(), documentType, title, "Received", null, Tick(), null));

    [Given("the organization has no store of document records")]
    public void HasNoStore() => _store.HasNoStore = true;

    [When("{string} reads the kinds the routes know")]
    public Task ReadKinds(string user) => Send(user, HttpMethod.Get, "definition-kinds", null);

    [When("{string} reads the definitions of the kind {string}")]
    public Task ReadDefinitions(string user, string kind) => Send(user, HttpMethod.Get, $"definitions/{kind}", null);

    [When("{string} sends {word} to the definitions of the kind {string}")]
    public Task SendToDefinitions(string user, string verb, string kind) =>
        Send(user, new HttpMethod(verb), verb == "DELETE" ? $"definitions/{kind}/{Guid.CreateVersion7():D}" : $"definitions/{kind}", verb == "POST" ? """{"code":"x","name":"X"}""" : null);

    [When("{string} saves the workflow {string} at the organization")]
    public Task SaveAtOrganization(string user, string workflow) => Send(user, HttpMethod.Post, "definitions/Workflow", $$"""{"code":"{{workflow}}","name":"{{workflow}}"}""");

    [When("{string} saves the workflow {string} at the tenant")]
    public Task SaveAtTenant(string user, string workflow) => Send(user, HttpMethod.Post, "definitions/Workflow?atTenant=true", $$"""{"code":"{{workflow}}","name":"{{workflow}}"}""");

    [When("{string} saves a reminder rule that starts at a point of the kind {string}")]
    public Task SaveARuleOfAnUnknownPoint(string user, string pointKind) => Send(
        user, HttpMethod.Post, "definitions/ReminderRule",
        $$"""{"code":"late","name":"Late","workflowCode":"intake","startsAt":{"kind":"{{pointKind}}","code":"a"},"endsAt":{"kind":"{{pointKind}}","code":"b"},"endsWhen":"Satisfied","daysAllowed":3,"channel":"Email"}""");

    [When("{string} saves a workflow whose code is a number")]
    public Task SaveAWorkflowWithANumberForACode(string user) => Send(user, HttpMethod.Post, "definitions/Workflow", """{"code":5,"name":"Five"}""");

    [When("{string} removes the workflow {string} at the organization")]
    public Task RemoveAtOrganization(string user, string workflow) =>
        Send(user, HttpMethod.Delete, $"definitions/Workflow/{_store.Workflows.Held.First(row => row.Code == workflow).Id:D}", null);

    [When("{string} reads the requirements")]
    public Task ReadRequirements(string user) => Send(user, HttpMethod.Get, "requirements", null);

    [When("{string} reads the requirements in the status {string}")]
    public Task ReadRequirementsIn(string user, string status) => Send(user, HttpMethod.Get, $"requirements?status={status}", null);

    [When("{string} reads the history of {string}")]
    public Task ReadHistory(string user, string requirement) => Send(user, HttpMethod.Get, $"requirements/{RequirementId(requirement):D}/history", null);

    [When("{string} records the step {string} with the comment {string} on {string}")]
    public Task RecordAStep(string user, string outcome, string comment, string requirement) =>
        Send(user, HttpMethod.Post, $"requirements/{RequirementId(requirement):D}/history", $$"""{"outcome":"{{outcome}}","comment":"{{comment}}"}""");

    [When("{string} reads the reminders of the requirement {string}")]
    public Task ReadRequirementReminders(string user, string requirement) => Send(user, HttpMethod.Get, $"requirements/{RequirementId(requirement):D}/reminders", null);

    [When("{string} reads the latest {int} reminders")]
    public Task ReadLatest(string user, int take) => Send(user, HttpMethod.Get, $"reminders?take={take}", null);

    [When("{string} reads the documents of the type {string}")]
    public Task ReadDocuments(string user, string documentType) => Send(user, HttpMethod.Get, $"documents?documentType={Uri.EscapeDataString(documentType)}", null);

    [When("{string} reads the documents without a type")]
    public Task ReadDocumentsWithoutAType(string user) => Send(user, HttpMethod.Get, "documents", null);

    [When("{string} reads the document {string}")]
    public Task ReadDocument(string user, string title) => Send(user, HttpMethod.Get, $"documents/{DocumentId(title):D}", null);

    [When("{string} reads the reminders of the document {string}")]
    public Task ReadDocumentReminders(string user, string document) => Send(user, HttpMethod.Get, $"documents/{DocumentId(document):D}/reminders", null);

    [When("{string} sends {word} to {word}")]
    public Task SendTo(string user, string verb, string route) => Send(user, new HttpMethod(verb), Stated(route), BodyOf(verb, route));

    [When("nobody signed in sends {word} to {word}")]
    public Task NobodySendsTo(string verb, string route) => Send(null, new HttpMethod(verb), Stated(route), BodyOf(verb, route));

    [Then("the host answers {int}")]
    public void Answers(int status) => session.Status.ShouldBe(status, session.Body);

    [Then("the refusal is {string}")]
    public void Refused(string number) => session.Body.ShouldContain(number, customMessage: session.Body);

    [Then("the refusal lists the kinds the routes know")]
    public void ListsTheKinds()
    {
        foreach (var kind in DocumentDefinitionKinds.All().Select(option => option.Name))
            session.Body.ShouldContain(kind, customMessage: session.Body);
    }

    [Then("the answer lists the documents {string} and {string}")]
    public void ListsTwoDocuments(string first, string second)
    {
        using var answer = JsonDocument.Parse(session.Body);
        answer.RootElement.EnumerateArray().Select(entry => entry.GetProperty("title").GetString()).ShouldBe([first, second], ignoreOrder: true, session.Body);
    }

    [Then("the answer lists the document {string} alone")]
    public void ListsOneDocument(string title)
    {
        using var answer = JsonDocument.Parse(session.Body);
        answer.RootElement.EnumerateArray().Select(entry => entry.GetProperty("title").GetString()).ShouldBe([title], session.Body);
    }

    [Then("the answer lists no documents")]
    public void ListsNoDocuments()
    {
        using var answer = JsonDocument.Parse(session.Body);
        answer.RootElement.GetArrayLength().ShouldBe(0, session.Body);
    }

    [Then("the answer is the document {string} of the type {string}, in the state {string}")]
    public void IsTheDocument(string title, string documentType, string state)
    {
        using var answer = JsonDocument.Parse(session.Body);
        answer.RootElement.GetProperty("id").GetGuid().ShouldBe(DocumentId(title), session.Body);
        answer.RootElement.GetProperty("title").GetString().ShouldBe(title, session.Body);
        answer.RootElement.GetProperty("documentType").GetString().ShouldBe(documentType, session.Body);
        answer.RootElement.GetProperty("state").GetString().ShouldBe(state, session.Body);
    }

    [Then("the answer lists the kinds the routes know, among them {string} and {string}")]
    public void ListsTheKindsAmong(string first, string second)
    {
        using var answer = JsonDocument.Parse(session.Body);
        var listed = answer.RootElement.GetProperty("kinds").EnumerateArray().Select(kind => kind.GetString()).ToList();
        listed.ShouldBe([.. DocumentDefinitionKinds.All().Select(option => option.Name)], ignoreOrder: true, session.Body);
        listed.ShouldContain(first, session.Body);
        listed.ShouldContain(second, session.Body);
    }

    [Then("the answer is of the kind {string} and lists {string} at {string}, {string} at {string} and {string} at {string}, every one in force")]
    public void ListsThreeLevels(string kind, string first, string firstLevel, string second, string secondLevel, string third, string thirdLevel)
    {
        using var answer = JsonDocument.Parse(session.Body);
        answer.RootElement.GetProperty("kind").GetString().ShouldBe(kind, session.Body);
        Listed(answer).ShouldBe([(first, firstLevel, true), (second, secondLevel, true), (third, thirdLevel, true)], ignoreOrder: true, session.Body);
    }

    [Then("the answer lists {string} at {string}, every one in force")]
    public void ListsOne(string code, string level)
    {
        using var answer = JsonDocument.Parse(session.Body);
        Listed(answer).ShouldBe([(code, level, true)], session.Body);
    }

    [Then("the workflow {string} at {string} is not in force and at {string} is in force")]
    public void Replaced(string code, string replacedLevel, string inForceLevel)
    {
        using var answer = JsonDocument.Parse(session.Body);
        Listed(answer).ShouldBe([(code, replacedLevel, false), (code, inForceLevel, true)], ignoreOrder: true, session.Body);
    }

    [Then("the answer lists no definitions")]
    public void ListsNone()
    {
        using var answer = JsonDocument.Parse(session.Body);
        answer.RootElement.GetProperty("definitions").GetArrayLength().ShouldBe(0, session.Body);
    }

    [Then("the answer is the workflow {string} held by the organization")]
    public void HeldByTheOrganization(string code)
    {
        using var answer = JsonDocument.Parse(session.Body);
        answer.RootElement.GetProperty("code").GetString().ShouldBe(code, session.Body);
        answer.RootElement.GetProperty("organizationId").GetGuid().ShouldBe(_store.OrganizationId, session.Body);
        answer.RootElement.GetProperty("tenantId").GetGuid().ShouldBe(_store.TenantId, session.Body);
    }

    [Then("the answer is the workflow {string} held by the tenant alone")]
    public void HeldByTheTenant(string code)
    {
        using var answer = JsonDocument.Parse(session.Body);
        answer.RootElement.GetProperty("code").GetString().ShouldBe(code, session.Body);
        answer.RootElement.GetProperty("tenantId").GetGuid().ShouldBe(_store.TenantId, session.Body);
        (!answer.RootElement.TryGetProperty("organizationId", out var held) || held.ValueKind == JsonValueKind.Null).ShouldBeTrue(session.Body);
    }

    [Then("the answer lists the requirements {string} Open and {string} Satisfied")]
    public void ListsTwoRequirements(string open, string satisfied)
    {
        using var answer = JsonDocument.Parse(session.Body);
        Requirements(answer).ShouldBe([(open, "Open"), (satisfied, "Satisfied")], ignoreOrder: true, session.Body);
    }

    [Then("the answer lists the requirements {string} Open")]
    public void ListsOneRequirement(string open)
    {
        using var answer = JsonDocument.Parse(session.Body);
        Requirements(answer).ShouldBe([(open, "Open")], session.Body);
    }

    [Then("the history lists the step {string} by {string}")]
    public void HistoryLists(string outcome, string by)
    {
        using var answer = JsonDocument.Parse(session.Body);
        answer.RootElement.EnumerateArray().Select(step => (step.GetProperty("outcome").GetString(), step.GetProperty("by").GetString()))
            .ShouldBe([(outcome, by)], session.Body);
    }

    [Then("the answer is the step {string} by {string} with the comment {string}")]
    public void TheStepRecorded(string outcome, string by, string comment)
    {
        using var answer = JsonDocument.Parse(session.Body);
        answer.RootElement.GetProperty("outcome").GetString().ShouldBe(outcome, session.Body);
        answer.RootElement.GetProperty("by").GetString().ShouldBe(by, session.Body);
        answer.RootElement.GetProperty("byUserId").GetGuid().ShouldBe(session.IdOf(by), session.Body);
        answer.RootElement.GetProperty("comment").GetString().ShouldBe(comment, session.Body);
    }

    [Then("the reminders listed are {string} to {string}")]
    public void RemindersTo(string reminder, string recipient)
    {
        using var answer = JsonDocument.Parse(session.Body);
        answer.RootElement.EnumerateArray().Select(entry => (entry.GetProperty("ruleName").GetString(), entry.GetProperty("recipients")[0].GetString()))
            .ShouldBe([(reminder, recipient)], session.Body);
    }

    [Then("the reminders listed are {string} and {string} in that order")]
    public void RemindersInOrder(string first, string second)
    {
        using var answer = JsonDocument.Parse(session.Body);
        answer.RootElement.EnumerateArray().Select(entry => entry.GetProperty("ruleName").GetString()).ShouldBe([first, second], session.Body);
    }

    [Then("the reminders listed are {string}")]
    public void RemindersAre(string reminder)
    {
        using var answer = JsonDocument.Parse(session.Body);
        answer.RootElement.EnumerateArray().Select(entry => entry.GetProperty("ruleName").GetString()).ShouldBe([reminder], session.Body);
    }

    private static List<(string? Code, string? Level, bool InForce)> Listed(JsonDocument answer) =>
        [.. answer.RootElement.GetProperty("definitions").EnumerateArray().Select(entry => (
            entry.GetProperty("definition").GetProperty("code").GetString(), entry.GetProperty("level").GetString(), entry.GetProperty("inForce").GetBoolean()))];

    private static List<(string? Name, string? Status)> Requirements(JsonDocument answer) =>
        [.. answer.RootElement.EnumerateArray().Select(entry => (entry.GetProperty("expectedDocumentType").GetString(), entry.GetProperty("status").GetString()))];

    private static string BodyOf(string verb, string route) => verb != "POST"
        ? string.Empty
        : route.StartsWith("definitions/", StringComparison.Ordinal) ? """{"code":"x","name":"X"}""" : """{"outcome":"Requested"}""";

    private static string Stated(string route) => route.Replace("{any}", Guid.CreateVersion7().ToString("D"), StringComparison.Ordinal);

    private void Define(string workflow, Guid? tenant, Guid? organization) =>
        _store.Workflows.Held.Add(new WorkflowDefinitionPayload { Id = Guid.CreateVersion7(), Code = workflow, Name = workflow, TenantId = tenant, OrganizationId = organization });

    private void Require(string name, string status) =>
        _store.Requirements.Add(new StatedRequirement(session.RequirementId(name), Guid.CreateVersion7(), name, status));

    private Guid RequirementId(string name) => session.RequirementId(name);

    private Guid DocumentId(string name) => session.DocumentId(name);

    private DateTimeOffset Tick() => _clock = _clock.AddMinutes(1);

    private Task Send(string? user, HttpMethod method, string route, string? json) => session.Send(user, method, route, json);
}
