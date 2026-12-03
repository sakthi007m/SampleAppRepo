using System.Net;
using System.Net.Sockets;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PeopleHub.Api.Infrastructure;
using PeopleHub.Data;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Modules.Benefits;
using PeopleHub.Data.Modules.Helpdesk;
using PeopleHub.Data.Modules.Offboarding;
using PeopleHub.Data.Modules.Surveys;
using PeopleHub.Data.Modules.Webhooks;
using Xunit;

namespace PeopleHub.IntegrationTests;

/// <summary>Service-level tests for the Phase 4 new modules: Benefits, Helpdesk, Surveys,
/// Offboarding (auto-created on employee termination) and Webhooks (real delivery to a local
/// listener). Org chart has no new entities and is covered at the HTTP level instead.</summary>
public sealed class Phase4ModulesTests : DatabaseTestBase, IAsyncDisposable
{
    private readonly TestData _data;
    private readonly ServiceProvider _services;

    public Phase4ModulesTests(DatabaseFixture fixture) : base(fixture)
    {
        _data = new TestData(fixture);
        var collection = new ServiceCollection();
        collection.AddPeopleHubData(fixture.ConnectionString);
        _services = collection.BuildServiceProvider();
    }

    public async ValueTask DisposeAsync() => await _services.DisposeAsync();

    private T Resolve<T>() where T : notnull => _services.GetRequiredService<T>();

    [Fact]
    public async Task Benefits_EnrollAndTerminate_RoundTrips()
    {
        var service = Resolve<IBenefitsService>();
        var employee = await _data.AddEmployeeAsync();

        var plan = await service.CreatePlanAsync(new BenefitPlanInput(
            "Gold Health " + Guid.NewGuid(), BenefitPlanType.Health, "Comprehensive plan", 300m, 50m, true));
        var dependent = await service.AddDependentAsync(new DependentInput(employee.Id, "Jamie", "Doe", "Spouse", new DateOnly(1990, 1, 1)));

        var enrollment = await service.EnrollAsync(new BenefitEnrollmentInput(employee.Id, plan.Id, dependent.Id, new DateOnly(2026, 1, 1)));
        enrollment.Status.Should().Be(BenefitEnrollmentStatus.Active);

        var terminated = await service.TerminateEnrollmentAsync(enrollment.Id, new DateOnly(2026, 6, 30));
        terminated.Status.Should().Be(BenefitEnrollmentStatus.Terminated);
        terminated.EffectiveTo.Should().Be(new DateOnly(2026, 6, 30));

        (await service.ListEnrollmentsAsync(employee.Id)).Should().ContainSingle(e => e.Id == enrollment.Id);
    }

    [Fact]
    public async Task Benefits_DuplicatePlanName_Conflicts()
    {
        var service = Resolve<IBenefitsService>();
        string name = "Dental " + Guid.NewGuid();
        await service.CreatePlanAsync(new BenefitPlanInput(name, BenefitPlanType.Dental, null, 50m, 10m, true));

        var duplicate = () => service.CreatePlanAsync(new BenefitPlanInput(name, BenefitPlanType.Dental, null, 60m, 15m, true));
        await duplicate.Should().ThrowAsync<DuplicateBenefitPlanNameException>();
    }

    [Fact]
    public async Task Helpdesk_CreateAssignResolve_AndComment()
    {
        var service = Resolve<IHelpdeskService>();
        var requester = await _data.AddEmployeeAsync();
        var assignee = await _data.AddEmployeeAsync();

        var created = await service.CreateAsync(new CreateHelpdeskCaseInput(requester.Id, "Laptop won't start", null, "Hardware", HelpdeskCasePriority.High));
        created.Status.Should().Be(HelpdeskCaseStatus.Open);

        var assigned = await service.AssignAsync(created.Id, assignee.Id, CancellationToken.None);
        assigned.AssigneeId.Should().Be(assignee.Id);
        assigned.Status.Should().Be(HelpdeskCaseStatus.InProgress, "assigning an Open case should move it along");

        var comment = await service.AddCommentAsync(created.Id, assignee.Id, "Ordered a replacement.");
        (await service.ListCommentsAsync(created.Id)).Should().ContainSingle(c => c.Id == comment.Id);

        var resolved = await service.UpdateStatusAsync(created.Id, HelpdeskCaseStatus.Resolved);
        resolved.ResolvedAt.Should().NotBeNull();

        var page = await service.ListAsync(HelpdeskCaseStatus.Resolved, requester.Id, 1, 25, CancellationToken.None);
        page.Items.Should().ContainSingle(c => c.Id == created.Id);
    }

    [Fact]
    public async Task Surveys_SubmitResponse_ComputesEnps_AndRejectsDuplicateResponse()
    {
        var service = Resolve<ISurveyService>();
        var promoter = await _data.AddEmployeeAsync();
        var detractor = await _data.AddEmployeeAsync();

        var survey = await service.CreateAsync(new CreateSurveyInput(
            "Quarterly pulse " + Guid.NewGuid(), null, null, null,
            new[] { new SurveyQuestionInput("How likely are you to recommend us?", SurveyQuestionType.Enps) }));
        await service.OpenAsync(survey.Id);
        Guid questionId = survey.Questions.Single().Id;

        await service.SubmitResponseAsync(survey.Id, new SubmitSurveyResponseInput(
            promoter.Id, new[] { new SurveyAnswerInput(questionId, null, 10) }));
        await service.SubmitResponseAsync(survey.Id, new SubmitSurveyResponseInput(
            detractor.Id, new[] { new SurveyAnswerInput(questionId, null, 2) }));

        var duplicate = () => service.SubmitResponseAsync(survey.Id, new SubmitSurveyResponseInput(
            promoter.Id, new[] { new SurveyAnswerInput(questionId, null, 9) }));
        await duplicate.Should().ThrowAsync<DuplicateSurveyResponseException>();

        var enps = await service.GetEnpsAsync(survey.Id);
        enps.ResponseCount.Should().Be(2);
        enps.Promoters.Should().Be(1);
        enps.Detractors.Should().Be(1);
        enps.Score.Should().Be(0.0, "one promoter and one detractor out of two responses nets to 0");
    }

    [Fact]
    public async Task Surveys_ResponseToUnopenedSurvey_IsRejected()
    {
        var service = Resolve<ISurveyService>();
        var employee = await _data.AddEmployeeAsync();
        var survey = await service.CreateAsync(new CreateSurveyInput(
            "Draft survey " + Guid.NewGuid(), null, null, null,
            new[] { new SurveyQuestionInput("Comments?", SurveyQuestionType.Text) }));

        var submit = () => service.SubmitResponseAsync(survey.Id, new SubmitSurveyResponseInput(employee.Id, new List<SurveyAnswerInput>()));
        await submit.Should().ThrowAsync<SurveyNotOpenException>();
    }

    [Fact]
    public async Task Offboarding_AutoCreatedChecklist_TasksCanBeCompleted()
    {
        var offboarding = Resolve<IOffboardingService>();
        var employee = await _data.AddEmployeeAsync();

        // Simulate what the terminate endpoint does: build and persist the default checklist directly
        // (the endpoint itself is covered by its own HTTP-level behaviour, not re-tested here).
        await using (var db = Fixture.CreateContext())
        {
            (OffboardingChecklist checklist, List<OffboardingTask> tasks) =
                OffboardingService.BuildDefaultChecklist(employee.Id, new DateOnly(2026, 6, 1), null);
            db.OffboardingChecklists.Add(checklist);
            db.OffboardingTasks.AddRange(tasks);
            await db.SaveChangesAsync();
        }

        var checklists = await offboarding.ListChecklistsAsync(employee.Id);
        checklists.Should().ContainSingle();
        checklists[0].Tasks.Should().NotBeEmpty();

        var firstTask = checklists[0].Tasks[0];
        var completed = await offboarding.CompleteTaskAsync(firstTask.Id);
        completed.Status.Should().Be(OnboardingTaskStatus.Completed);
        completed.CompletedAt.Should().NotBeNull();

        var alreadyDone = () => offboarding.CompleteTaskAsync(firstTask.Id);
        await alreadyDone.Should().ThrowAsync<PeopleHub.Data.Services.InvalidStateTransitionException>();
    }

    [Fact]
    public async Task Webhooks_PublishedEvent_IsSignedAndDeliveredToSubscriber()
    {
        int port = GetFreePort();
        using var listener = new HttpListener();
        listener.Prefixes.Add($"http://127.0.0.1:{port}/");
        listener.Start();

        string? receivedBody = null;
        string? receivedSignature = null;
        var received = new TaskCompletionSource();
        _ = Task.Run(async () =>
        {
            HttpListenerContext context = await listener.GetContextAsync();
            using var reader = new StreamReader(context.Request.InputStream);
            receivedBody = await reader.ReadToEndAsync();
            receivedSignature = context.Request.Headers["X-PeopleHub-Signature"];
            context.Response.StatusCode = 200;
            context.Response.Close();
            received.TrySetResult();
        });

        var worker = new WebhookDeliveryBackgroundService(
            Resolve<WebhookChannel>(), Resolve<IServiceScopeFactory>(), Resolve<IHttpClientFactory>(),
            NullLogger<WebhookDeliveryBackgroundService>.Instance);
        await worker.StartAsync(CancellationToken.None);
        try
        {
            var webhookService = Resolve<IWebhookService>();
            var subscription = await webhookService.CreateSubscriptionAsync(
                new WebhookSubscriptionInput("expense.approved", $"http://127.0.0.1:{port}/", true));

            var publisher = Resolve<IDomainEventPublisher>();
            await publisher.PublishAsync("expense.approved", new { expenseId = Guid.NewGuid(), amount = 123.45m });

            await received.Task.WaitAsync(TimeSpan.FromSeconds(10));

            receivedBody.Should().Contain("123.45");
            receivedSignature.Should().NotBeNullOrEmpty();

            var logs = await webhookService.ListDeliveryLogsAsync(subscription.Id);
            logs.Should().ContainSingle(l => l.Success && l.StatusCode == 200);
        }
        finally
        {
            await worker.StopAsync(CancellationToken.None);
            listener.Stop();
        }
    }

    [Fact]
    public async Task Webhooks_UnmatchedEventType_IsNotDelivered()
    {
        var webhookService = Resolve<IWebhookService>();
        var subscription = await webhookService.CreateSubscriptionAsync(
            new WebhookSubscriptionInput("leave.approved", "http://127.0.0.1:9/unused", true));

        var worker = new WebhookDeliveryBackgroundService(
            Resolve<WebhookChannel>(), Resolve<IServiceScopeFactory>(), Resolve<IHttpClientFactory>(),
            NullLogger<WebhookDeliveryBackgroundService>.Instance);
        await worker.StartAsync(CancellationToken.None);
        try
        {
            var publisher = Resolve<IDomainEventPublisher>();
            await publisher.PublishAsync("expense.approved", new { ok = true });
            await Task.Delay(TimeSpan.FromSeconds(1));

            (await webhookService.ListDeliveryLogsAsync(subscription.Id)).Should().BeEmpty(
                "the subscription only listens for 'leave.approved'");
        }
        finally
        {
            await worker.StopAsync(CancellationToken.None);
        }
    }

    private static int GetFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }
}
