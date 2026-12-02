using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Modules.Recruitment;
using PeopleHub.Data.Services;
using Xunit;

namespace PeopleHub.IntegrationTests;

public sealed class ModRecruitmentTests : DatabaseTestBase
{
    private readonly TestData _data;

    public ModRecruitmentTests(DatabaseFixture fixture) : base(fixture) => _data = new TestData(fixture);

    private async Task<JobOpeningView> NewOpenOpeningAsync(int positions = 1, bool withDesignation = true)
    {
        Department dept = await _data.AddDepartmentAsync();
        Designation designation = await _data.AddDesignationAsync();
        await using var db = NewContext();
        var service = new JobOpeningService(db);
        JobOpeningView draft = await service.CreateAsync(
            new JobOpeningInput("Engineer " + Guid.NewGuid().ToString("N")[..6], null, dept.Id, withDesignation ? designation.Id : null, positions));
        return await service.OpenAsync(draft.Id);
    }

    private async Task<CandidateView> NewCandidateAsync(string? email = null)
    {
        await using var db = NewContext();
        return await new CandidateService(db).CreateAsync(
            new CandidateInput("Ada", "Lovelace", email ?? $"cand-{Guid.NewGuid():N}@Example.test", "555", null));
    }

    private async Task<ApplicationView> NewApplicationAsync(Guid openingId, Guid candidateId, ApplicationStatus stage = ApplicationStatus.Applied)
    {
        await using var db = NewContext();
        var service = new ApplicationService(db);
        ApplicationView app = await service.ApplyAsync(openingId, candidateId);
        ApplicationStatus[] path = { ApplicationStatus.Screening, ApplicationStatus.Interviewing, ApplicationStatus.Offered };
        foreach (ApplicationStatus next in path)
        {
            if (app.Status == stage) break;
            app = await service.AdvanceAsync(app.Id, next);
        }
        return app;
    }

    private async Task<OfferAcceptanceResult> AcceptAsync(Guid applicationId, AcceptOfferInput? input = null)
    {
        await using var db = NewContext();
        return await new ApplicationService(db).AcceptOfferAsync(applicationId, input ?? new AcceptOfferInput(null, null, null, null));
    }

    // ---- stage workflow ----

    [Fact]
    public async Task Advance_WalksTheFullPipeline()
    {
        var opening = await NewOpenOpeningAsync();
        var candidate = await NewCandidateAsync();
        var app = await NewApplicationAsync(opening.Id, candidate.Id);
        app.Status.Should().Be(ApplicationStatus.Applied);

        await using var db = NewContext();
        var service = new ApplicationService(db);
        (await service.AdvanceAsync(app.Id, ApplicationStatus.Screening)).Status.Should().Be(ApplicationStatus.Screening);
        (await service.AdvanceAsync(app.Id, ApplicationStatus.Interviewing)).Status.Should().Be(ApplicationStatus.Interviewing);
        (await service.AdvanceAsync(app.Id, ApplicationStatus.Offered)).Status.Should().Be(ApplicationStatus.Offered);
    }

    [Theory]
    [InlineData(ApplicationStatus.Applied, ApplicationStatus.Offered)]
    [InlineData(ApplicationStatus.Applied, ApplicationStatus.Interviewing)]
    [InlineData(ApplicationStatus.Screening, ApplicationStatus.Offered)]
    [InlineData(ApplicationStatus.Applied, ApplicationStatus.Applied)]
    public async Task Advance_SkippingOrRepeatingAStage_Throws(ApplicationStatus from, ApplicationStatus to)
    {
        var opening = await NewOpenOpeningAsync();
        var candidate = await NewCandidateAsync();
        var app = await NewApplicationAsync(opening.Id, candidate.Id, from);

        await using var db = NewContext();
        var act = () => new ApplicationService(db).AdvanceAsync(app.Id, to);
        await act.Should().ThrowAsync<InvalidStateTransitionException>();
    }

    [Fact]
    public async Task Advance_ToHired_IsRefused_AndRejectedIsTerminal()
    {
        var opening = await NewOpenOpeningAsync();
        var app = await NewApplicationAsync(opening.Id, (await NewCandidateAsync()).Id, ApplicationStatus.Offered);

        await using var db = NewContext();
        var service = new ApplicationService(db);
        await service.Invoking(s => s.AdvanceAsync(app.Id, ApplicationStatus.Hired)).Should().ThrowAsync<InvalidRecruitmentException>();

        (await service.AdvanceAsync(app.Id, ApplicationStatus.Rejected)).Status.Should().Be(ApplicationStatus.Rejected);
        await service.Invoking(s => s.AdvanceAsync(app.Id, ApplicationStatus.Screening)).Should().ThrowAsync<InvalidStateTransitionException>();
    }

    [Fact]
    public async Task Apply_RequiresOpenOpening_AndRejectsDuplicates()
    {
        Department dept = await _data.AddDepartmentAsync();
        await using var db = NewContext();
        var openings = new JobOpeningService(db);
        var draft = await openings.CreateAsync(new JobOpeningInput("Draft role", null, dept.Id, null, 1));
        var candidate = await NewCandidateAsync();

        var apps = new ApplicationService(db);
        await apps.Invoking(s => s.ApplyAsync(draft.Id, candidate.Id)).Should().ThrowAsync<InvalidStateTransitionException>();

        await openings.OpenAsync(draft.Id);
        await apps.ApplyAsync(draft.Id, candidate.Id);
        await apps.Invoking(s => s.ApplyAsync(draft.Id, candidate.Id)).Should().ThrowAsync<DuplicateApplicationException>();

        var closed = await openings.CloseAsync(draft.Id);
        closed.Status.Should().Be(JobOpeningStatus.Closed);
        closed.ClosedOn.Should().NotBeNull();
        await openings.Invoking(s => s.UpdateAsync(draft.Id, new JobOpeningInput("x", null, dept.Id, null, 1)))
            .Should().ThrowAsync<InvalidStateTransitionException>();
    }

    [Fact]
    public async Task Candidate_EmailUniqueness_IsCaseInsensitive()
    {
        await NewCandidateAsync("Mixed.Case@Example.test");
        await using var db = NewContext();
        var act = () => new CandidateService(db).CreateAsync(new CandidateInput("B", "C", " mixed.CASE@example.test ", null, null));
        await act.Should().ThrowAsync<DuplicateCandidateException>();
    }

    [Fact]
    public async Task Lists_FilterAndPage()
    {
        var opening = await NewOpenOpeningAsync();
        for (int i = 0; i < 3; i++)
        {
            await NewApplicationAsync(opening.Id, (await NewCandidateAsync()).Id);
        }

        await using var db = NewContext();
        var apps = new ApplicationService(db);
        var page1 = await apps.ListAsync(new ApplicationFilter(JobOpeningId: opening.Id), 1, 2);
        page1.TotalCount.Should().Be(3);
        page1.Items.Should().HaveCount(2);
        (await apps.ListAsync(new ApplicationFilter(JobOpeningId: opening.Id), 2, 2)).Items.Should().HaveCount(1);
        (await apps.ListAsync(new ApplicationFilter(Status: ApplicationStatus.Hired), 1, 10)).TotalCount.Should().Be(0);

        var openings = await new JobOpeningService(db).ListAsync(new JobOpeningFilter(Status: JobOpeningStatus.Open), 1, 10);
        openings.Items.Should().ContainSingle(o => o.Id == opening.Id);
        await apps.Invoking(s => s.ListAsync(new ApplicationFilter(), 0, 10)).Should().ThrowAsync<ArgumentOutOfRangeException>();
    }

    // ---- interviews ----

    private async Task<(Guid ApplicationId, Employee Interviewer)> ScreeningApplicationAsync()
    {
        var opening = await NewOpenOpeningAsync();
        var app = await NewApplicationAsync(opening.Id, (await NewCandidateAsync()).Id, ApplicationStatus.Screening);
        return (app.Id, await _data.AddEmployeeAsync());
    }

    [Fact]
    public async Task Schedule_OverlappingSlotForSameInterviewer_Throws_ButAdjacentAndOtherInterviewersWork()
    {
        var (appId, interviewer) = await ScreeningApplicationAsync();
        Employee other = await _data.AddEmployeeAsync();
        DateTimeOffset at = DateTimeOffset.UtcNow.AddDays(2);

        await using var db = NewContext();
        var service = new InterviewService(db);
        var first = await service.ScheduleAsync(appId, interviewer.Id, at);
        first.Status.Should().Be(InterviewStatus.Scheduled);

        await service.Invoking(s => s.ScheduleAsync(appId, interviewer.Id, at.AddMinutes(30))).Should().ThrowAsync<InterviewOverlapException>();
        await service.Invoking(s => s.ScheduleAsync(appId, interviewer.Id, at.AddMinutes(-59))).Should().ThrowAsync<InterviewOverlapException>();
        await service.ScheduleAsync(appId, interviewer.Id, at.AddMinutes(RecruitmentRules.InterviewSlotMinutes));
        await service.ScheduleAsync(appId, other.Id, at.AddMinutes(30));
    }

    [Fact]
    public async Task Schedule_CancelledInterviewFreesTheSlot()
    {
        var (appId, interviewer) = await ScreeningApplicationAsync();
        DateTimeOffset at = DateTimeOffset.UtcNow.AddDays(3);

        await using var db = NewContext();
        var service = new InterviewService(db);
        var first = await service.ScheduleAsync(appId, interviewer.Id, at);
        (await service.CancelAsync(first.Id)).Status.Should().Be(InterviewStatus.Cancelled);
        await service.ScheduleAsync(appId, interviewer.Id, at);
        await service.Invoking(s => s.CancelAsync(first.Id)).Should().ThrowAsync<InvalidStateTransitionException>();
    }

    [Fact]
    public async Task Schedule_ValidatesTimeStageAndInterviewer()
    {
        var (appId, interviewer) = await ScreeningApplicationAsync();
        var opening = await NewOpenOpeningAsync();
        var freshApp = await NewApplicationAsync(opening.Id, (await NewCandidateAsync()).Id);
        Employee inactive = await _data.AddEmployeeAsync(status: EmployeeStatus.Terminated);

        await using var db = NewContext();
        var service = new InterviewService(db);
        DateTimeOffset future = DateTimeOffset.UtcNow.AddDays(1);
        await service.Invoking(s => s.ScheduleAsync(appId, interviewer.Id, DateTimeOffset.UtcNow.AddMinutes(-5))).Should().ThrowAsync<InvalidRecruitmentException>();
        await service.Invoking(s => s.ScheduleAsync(freshApp.Id, interviewer.Id, future)).Should().ThrowAsync<InvalidStateTransitionException>();
        await service.Invoking(s => s.ScheduleAsync(appId, inactive.Id, future)).Should().ThrowAsync<EmployeeNotActiveException>();
        await service.Invoking(s => s.ScheduleAsync(appId, Guid.NewGuid(), future)).Should().ThrowAsync<EntityNotFoundException>();
    }

    [Fact]
    public async Task Schedule_ConcurrentBookingsOfTheSameSlot_AllowExactlyOne()
    {
        var (appId, interviewer) = await ScreeningApplicationAsync();
        DateTimeOffset at = DateTimeOffset.UtcNow.AddDays(4);

        Task<bool>[] attempts = Enumerable.Range(0, 4).Select(async _ =>
        {
            await using var db = NewContext();
            try
            {
                await new InterviewService(db).ScheduleAsync(appId, interviewer.Id, at);
                return true;
            }
            catch (InterviewOverlapException)
            {
                return false;
            }
        }).ToArray();
        bool[] results = await Task.WhenAll(attempts);

        results.Count(r => r).Should().Be(1);
        await using var verify = NewContext();
        (await verify.Interviews.CountAsync(i => i.InterviewerId == interviewer.Id)).Should().Be(1);
    }

    [Fact]
    public async Task Complete_ValidatesScore_AndReject_CancelsScheduledInterviews()
    {
        var (appId, interviewer) = await ScreeningApplicationAsync();
        await using var db = NewContext();
        var interviews = new InterviewService(db);
        var scheduled = await interviews.ScheduleAsync(appId, interviewer.Id, DateTimeOffset.UtcNow.AddDays(1));
        var toComplete = await interviews.ScheduleAsync(appId, interviewer.Id, DateTimeOffset.UtcNow.AddDays(2));

        await interviews.Invoking(s => s.CompleteAsync(toComplete.Id, 11, null)).Should().ThrowAsync<InvalidRecruitmentException>();
        var done = await interviews.CompleteAsync(toComplete.Id, 8, "Strong");
        done.Status.Should().Be(InterviewStatus.Completed);
        done.Score.Should().Be(8);

        await new ApplicationService(db).AdvanceAsync(appId, ApplicationStatus.Rejected);
        (await interviews.GetAsync(scheduled.Id)).Status.Should().Be(InterviewStatus.Cancelled);
        (await interviews.GetAsync(toComplete.Id)).Status.Should().Be(InterviewStatus.Completed);
    }

    // ---- offer acceptance -> employee ----

    [Fact]
    public async Task AcceptOffer_CreatesActiveEmployee_NormalizesEmailAndCode()
    {
        var opening = await NewOpenOpeningAsync();
        var candidate = await NewCandidateAsync("New.Hire@Example.TEST");
        var app = await NewApplicationAsync(opening.Id, candidate.Id, ApplicationStatus.Offered);

        var result = await AcceptAsync(app.Id, new AcceptOfferInput(null, null, new DateOnly(2030, 1, 15), "nh-001"));

        result.Created.Should().BeTrue();
        result.Application.Status.Should().Be(ApplicationStatus.Hired);
        await using var db = NewContext();
        Employee employee = await db.Employees.AsNoTracking().SingleAsync(e => e.Id == result.Employee.Id);
        employee.Email.Should().Be("new.hire@example.test");
        employee.Code.Should().Be("NH-001");
        employee.Status.Should().Be(EmployeeStatus.Active);
        employee.HireDate.Should().Be(new DateOnly(2030, 1, 15));
        employee.DepartmentId.Should().Be(opening.DepartmentId);
        employee.DesignationId.Should().Be(opening.DesignationId!.Value);
    }

    [Fact]
    public async Task AcceptOffer_IsIdempotent()
    {
        var opening = await NewOpenOpeningAsync();
        var app = await NewApplicationAsync(opening.Id, (await NewCandidateAsync()).Id, ApplicationStatus.Offered);

        var first = await AcceptAsync(app.Id);
        var second = await AcceptAsync(app.Id);

        first.Created.Should().BeTrue();
        second.Created.Should().BeFalse();
        second.Employee.Id.Should().Be(first.Employee.Id);
        await using var db = NewContext();
        (await db.Employees.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task AcceptOffer_Concurrent_CreatesExactlyOneEmployee()
    {
        var opening = await NewOpenOpeningAsync();
        var app = await NewApplicationAsync(opening.Id, (await NewCandidateAsync()).Id, ApplicationStatus.Offered);

        OfferAcceptanceResult[] results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => AcceptAsync(app.Id)));

        results.Count(r => r.Created).Should().Be(1);
        results.Select(r => r.Employee.Id).Distinct().Should().HaveCount(1);
        await using var db = NewContext();
        (await db.Employees.CountAsync()).Should().Be(1);
        (await db.JobApplications.AsNoTracking().SingleAsync(a => a.Id == app.Id)).Status.Should().Be(ApplicationStatus.Hired);
    }

    [Fact]
    public async Task AcceptOffer_WhenEmployeeEmailExists_ThrowsAndLeavesApplicationOffered()
    {
        var opening = await NewOpenOpeningAsync();
        var candidate = await NewCandidateAsync("taken@example.test");
        var app = await NewApplicationAsync(opening.Id, candidate.Id, ApplicationStatus.Offered);
        await _data.AddEmployeeAsync(email: "taken@example.test");

        var act = () => AcceptAsync(app.Id);
        await act.Should().ThrowAsync<DuplicateEmployeeException>();

        await using var db = NewContext();
        (await db.JobApplications.AsNoTracking().SingleAsync(a => a.Id == app.Id)).Status.Should().Be(ApplicationStatus.Offered);
    }

    [Fact]
    public async Task AcceptOffer_RequiresOfferedStage_Designation_AndFreePosition()
    {
        var opening = await NewOpenOpeningAsync();
        var early = await NewApplicationAsync(opening.Id, (await NewCandidateAsync()).Id, ApplicationStatus.Screening);
        await ((Func<Task>)(() => AcceptAsync(early.Id))).Should().ThrowAsync<InvalidStateTransitionException>();

        var noDesignation = await NewOpenOpeningAsync(withDesignation: false);
        var offered = await NewApplicationAsync(noDesignation.Id, (await NewCandidateAsync()).Id, ApplicationStatus.Offered);
        await ((Func<Task>)(() => AcceptAsync(offered.Id))).Should().ThrowAsync<InvalidRecruitmentException>();
        Designation designation = await _data.AddDesignationAsync();
        (await AcceptAsync(offered.Id, new AcceptOfferInput(designation.Id, null, null, null))).Created.Should().BeTrue();

        var second = await NewApplicationAsync(noDesignation.Id, (await NewCandidateAsync()).Id, ApplicationStatus.Offered);
        await ((Func<Task>)(() => AcceptAsync(second.Id, new AcceptOfferInput(designation.Id, null, null, null))))
            .Should().ThrowAsync<InvalidStateTransitionException>("the single position is already filled");
    }

    // ---- phase 2: withdrawn, durations, link, offers, onboarding, documents ----

    private static OfferInput NewOffer(Guid applicationId, int expiresInDays = 10) =>
        new(applicationId, 90000m, "usd", DateOnly.FromDateTime(DateTime.UtcNow).AddDays(30),
            DateOnly.FromDateTime(DateTime.UtcNow).AddDays(expiresInDays));

    [Fact]
    public async Task Withdraw_IsTerminal_CancelsInterviewsAndOpenOffers()
    {
        var opening = await NewOpenOpeningAsync();
        var app = await NewApplicationAsync(opening.Id, (await NewCandidateAsync()).Id, ApplicationStatus.Interviewing);
        var interviewer = await _data.AddEmployeeAsync();

        await using var db = NewContext();
        var interview = await new InterviewService(db).ScheduleAsync(app.Id, interviewer.Id, DateTimeOffset.UtcNow.AddDays(1));
        var offer = await new OfferService(db, new ApplicationService(db)).CreateAsync(NewOffer(app.Id));

        var apps = new ApplicationService(db);
        (await apps.WithdrawAsync(app.Id)).Status.Should().Be(ApplicationStatus.Withdrawn);
        (await new InterviewService(db).GetAsync(interview.Id)).Status.Should().Be(InterviewStatus.Cancelled);
        (await new OfferService(db, apps).GetAsync(offer.Id)).Status.Should().Be(OfferStatus.Withdrawn);
        await apps.Invoking(s => s.AdvanceAsync(app.Id, ApplicationStatus.Screening)).Should().ThrowAsync<InvalidStateTransitionException>();
        await apps.Invoking(s => s.WithdrawAsync(app.Id)).Should().ThrowAsync<InvalidStateTransitionException>();
    }

    [Fact]
    public async Task Interview_OverlapUsesDuration_AndValidatesRange()
    {
        var opening = await NewOpenOpeningAsync();
        var app = await NewApplicationAsync(opening.Id, (await NewCandidateAsync()).Id, ApplicationStatus.Screening);
        var interviewer = await _data.AddEmployeeAsync();
        DateTimeOffset at = DateTimeOffset.UtcNow.AddDays(3);

        await using var db = NewContext();
        var service = new InterviewService(db);
        var longOne = await service.ScheduleAsync(app.Id, interviewer.Id, at, 120);
        longOne.DurationMinutes.Should().Be(120);

        await service.Invoking(s => s.ScheduleAsync(app.Id, interviewer.Id, at.AddMinutes(90), 30)).Should().ThrowAsync<InterviewOverlapException>();
        await service.Invoking(s => s.ScheduleAsync(app.Id, interviewer.Id, at.AddMinutes(-30), 30)).Should().NotThrowAsync();
        await service.Invoking(s => s.ScheduleAsync(app.Id, interviewer.Id, at.AddMinutes(-45), 20)).Should().ThrowAsync<InterviewOverlapException>("ends 5 minutes into the previous booking");
        await service.Invoking(s => s.ScheduleAsync(app.Id, interviewer.Id, at.AddMinutes(120), 15)).Should().NotThrowAsync();
        await service.Invoking(s => s.ScheduleAsync(app.Id, interviewer.Id, at.AddDays(1), 4)).Should().ThrowAsync<InvalidRecruitmentException>();
        await service.Invoking(s => s.ScheduleAsync(app.Id, interviewer.Id, at.AddDays(1), 481)).Should().ThrowAsync<InvalidRecruitmentException>();
    }

    [Fact]
    public async Task AcceptOffer_LinksEmployee_CreatesOnboarding_AndIsIdempotentViaLink()
    {
        var opening = await NewOpenOpeningAsync();
        var manager = await _data.AddEmployeeAsync();
        var app = await NewApplicationAsync(opening.Id, (await NewCandidateAsync()).Id, ApplicationStatus.Offered);

        var first = await AcceptAsync(app.Id, new AcceptOfferInput(null, manager.Id, new DateOnly(2031, 3, 3), null));
        first.Application.EmployeeId.Should().Be(first.Employee.Id);
        first.OnboardingChecklistId.Should().NotBeNull();

        await using var db = NewContext();
        var tasks = await db.OnboardingTasks.AsNoTracking().Where(t => t.ChecklistId == first.OnboardingChecklistId).ToListAsync();
        tasks.Should().HaveCount(5);
        tasks.Should().OnlyContain(t => t.Status == OnboardingTaskStatus.Pending && t.AssigneeId == manager.Id);
        tasks.Min(t => t.DueDate).Should().Be(new DateOnly(2031, 3, 3));
        tasks.Max(t => t.DueDate).Should().Be(new DateOnly(2031, 4, 2));

        var second = await AcceptAsync(app.Id);
        second.Created.Should().BeFalse();
        second.OnboardingChecklistId.Should().Be(first.OnboardingChecklistId);
        (await db.OnboardingChecklists.CountAsync(c => c.EmployeeId == first.Employee.Id)).Should().Be(1);
    }

    [Fact]
    public async Task AcceptOffer_LegacyHiredRow_FallsBackToEmailAndBackfillsLink()
    {
        var opening = await NewOpenOpeningAsync();
        var candidate = await NewCandidateAsync("legacy@example.test");
        var app = await NewApplicationAsync(opening.Id, candidate.Id, ApplicationStatus.Offered);
        var employee = await _data.AddEmployeeAsync(email: "legacy@example.test");
        await using (var db = NewContext())
        {
            var row = await db.JobApplications.SingleAsync(a => a.Id == app.Id);
            row.Status = ApplicationStatus.Hired;
            await db.SaveChangesAsync();
        }

        var result = await AcceptAsync(app.Id);

        result.Created.Should().BeFalse();
        result.Employee.Id.Should().Be(employee.Id);
        await using var verify = NewContext();
        (await verify.JobApplications.AsNoTracking().SingleAsync(a => a.Id == app.Id)).EmployeeId.Should().Be(employee.Id);
    }

    [Fact]
    public async Task Offer_Workflow_ExtendAcceptConvertsWithOfferStartDate()
    {
        var opening = await NewOpenOpeningAsync();
        var app = await NewApplicationAsync(opening.Id, (await NewCandidateAsync()).Id, ApplicationStatus.Interviewing);

        await using var db = NewContext();
        var apps = new ApplicationService(db);
        var offers = new OfferService(db, apps);
        var offer = await offers.CreateAsync(NewOffer(app.Id));
        offer.Status.Should().Be(OfferStatus.Draft);
        offer.Currency.Should().Be("USD");
        await offers.Invoking(s => s.CreateAsync(NewOffer(app.Id))).Should().ThrowAsync<InvalidStateTransitionException>("one open offer per application");
        await offers.Invoking(s => s.AcceptAsync(offer.Id, new AcceptOfferInput(null, null, null, null))).Should().ThrowAsync<InvalidStateTransitionException>();

        (await offers.ExtendAsync(offer.Id)).Status.Should().Be(OfferStatus.Extended);
        (await apps.GetAsync(app.Id)).Status.Should().Be(ApplicationStatus.Offered);

        var result = await offers.AcceptAsync(offer.Id, new AcceptOfferInput(null, null, null, null));
        result.Created.Should().BeTrue();
        result.OfferId.Should().Be(offer.Id);
        result.Employee.HireDate.Should().Be(offer.StartDate);
        (await offers.GetAsync(offer.Id)).Status.Should().Be(OfferStatus.Accepted);
        await offers.Invoking(s => s.DeclineAsync(offer.Id)).Should().ThrowAsync<InvalidStateTransitionException>();
    }

    [Fact]
    public async Task Offer_Decline_WithdrawsApplication()
    {
        var opening = await NewOpenOpeningAsync();
        var app = await NewApplicationAsync(opening.Id, (await NewCandidateAsync()).Id, ApplicationStatus.Interviewing);

        await using var db = NewContext();
        var apps = new ApplicationService(db);
        var offers = new OfferService(db, apps);
        var offer = await offers.CreateAsync(NewOffer(app.Id));
        await offers.ExtendAsync(offer.Id);

        (await offers.DeclineAsync(offer.Id)).Status.Should().Be(OfferStatus.Declined);
        (await apps.GetAsync(app.Id)).Status.Should().Be(ApplicationStatus.Withdrawn);
    }

    [Fact]
    public async Task Offer_ExpiredCannotBeAccepted_AndExpireRequiresPastDate()
    {
        var opening = await NewOpenOpeningAsync();
        var app = await NewApplicationAsync(opening.Id, (await NewCandidateAsync()).Id, ApplicationStatus.Interviewing);

        await using var db = NewContext();
        var apps = new ApplicationService(db);
        var offers = new OfferService(db, apps);
        var offer = await offers.CreateAsync(NewOffer(app.Id));
        await offers.ExtendAsync(offer.Id);
        await offers.Invoking(s => s.ExpireAsync(offer.Id)).Should().ThrowAsync<InvalidStateTransitionException>();

        await using (var edit = NewContext())
        {
            var row = await edit.Offers.SingleAsync(o => o.Id == offer.Id);
            row.ExpiresOn = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1);
            await edit.SaveChangesAsync();
        }

        await ((Func<Task>)(() => AcceptAsync(app.Id))).Should().ThrowAsync<OfferExpiredException>();
        (await offers.ExpireAsync(offer.Id)).Status.Should().Be(OfferStatus.Expired);
        // With no usable offer left, acceptance still works (backward compatible).
        (await AcceptAsync(app.Id)).Created.Should().BeTrue();
    }

    [Fact]
    public async Task Offer_Validation_RejectsBadInput()
    {
        var opening = await NewOpenOpeningAsync();
        var early = await NewApplicationAsync(opening.Id, (await NewCandidateAsync()).Id, ApplicationStatus.Screening);
        var ready = await NewApplicationAsync(opening.Id, (await NewCandidateAsync()).Id, ApplicationStatus.Interviewing);

        await using var db = NewContext();
        var offers = new OfferService(db, new ApplicationService(db));
        await offers.Invoking(s => s.CreateAsync(NewOffer(early.Id))).Should().ThrowAsync<InvalidStateTransitionException>();
        await offers.Invoking(s => s.CreateAsync(NewOffer(ready.Id) with { Salary = -1 })).Should().ThrowAsync<InvalidRecruitmentException>();
        await offers.Invoking(s => s.CreateAsync(NewOffer(ready.Id) with { Currency = "US" })).Should().ThrowAsync<InvalidRecruitmentException>();
        await offers.Invoking(s => s.CreateAsync(NewOffer(ready.Id, -1))).Should().ThrowAsync<InvalidRecruitmentException>();
        await offers.Invoking(s => s.CreateAsync(NewOffer(Guid.NewGuid()))).Should().ThrowAsync<EntityNotFoundException>();
    }

    [Fact]
    public async Task Onboarding_ListCompleteSkip_AndOverdueFilter()
    {
        var opening = await NewOpenOpeningAsync();
        var app = await NewApplicationAsync(opening.Id, (await NewCandidateAsync()).Id, ApplicationStatus.Offered);
        var hired = await AcceptAsync(app.Id, new AcceptOfferInput(null, null, DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-10), null));

        await using var db = NewContext();
        var onboarding = new OnboardingService(db);
        var checklists = await onboarding.ListChecklistsAsync(hired.Employee.Id);
        checklists.Should().ContainSingle().Which.Tasks.Should().HaveCount(5);

        var overdue = await onboarding.ListTasksAsync(new OnboardingTaskFilter(hired.Employee.Id, OverdueOnly: true));
        overdue.TotalCount.Should().Be(4, "three tasks are due on the hire date and one a week later");
        overdue.Items.Should().OnlyContain(t => t.IsOverdue);

        var completed = await onboarding.CompleteTaskAsync(overdue.Items[0].Id);
        completed.Status.Should().Be(OnboardingTaskStatus.Completed);
        completed.CompletedAt.Should().NotBeNull();
        await onboarding.Invoking(s => s.SkipTaskAsync(completed.Id)).Should().ThrowAsync<InvalidStateTransitionException>();
        (await onboarding.SkipTaskAsync(overdue.Items[1].Id)).Status.Should().Be(OnboardingTaskStatus.Skipped);

        (await onboarding.ListTasksAsync(new OnboardingTaskFilter(hired.Employee.Id, OverdueOnly: true))).TotalCount.Should().Be(2);
        await onboarding.Invoking(s => s.CompleteTaskAsync(Guid.NewGuid())).Should().ThrowAsync<EntityNotFoundException>();
        await onboarding.Invoking(s => s.ListChecklistsAsync(Guid.NewGuid())).Should().ThrowAsync<EntityNotFoundException>();
    }

    [Fact]
    public async Task Documents_AddListDelete_ForCandidateAndEmployee()
    {
        var candidate = await NewCandidateAsync();
        var employee = await _data.AddEmployeeAsync();

        await using var db = NewContext();
        var docs = new DocumentService(db);
        var resume = await docs.AddForCandidateAsync(candidate.Id, new DocumentInput(" resume ", "cv.pdf", "s3://bucket/cv.pdf", "application/pdf", 1024, employee.Id));
        resume.DocumentType.Should().Be("resume");
        resume.CandidateId.Should().Be(candidate.Id);
        resume.EmployeeId.Should().BeNull();
        await docs.AddForEmployeeAsync(employee.Id, new DocumentInput("contract", "c.pdf", "ref-1", null, null, null));

        (await docs.ListForCandidateAsync(candidate.Id)).Should().ContainSingle();
        (await docs.ListForEmployeeAsync(employee.Id)).Should().ContainSingle().Which.DocumentType.Should().Be("contract");

        await docs.Invoking(s => s.AddForCandidateAsync(candidate.Id, new DocumentInput("", "f", "r", null, null, null))).Should().ThrowAsync<InvalidRecruitmentException>();
        await docs.Invoking(s => s.AddForCandidateAsync(candidate.Id, new DocumentInput("t", "f", "r", null, -1, null))).Should().ThrowAsync<InvalidRecruitmentException>();
        await docs.Invoking(s => s.AddForCandidateAsync(Guid.NewGuid(), new DocumentInput("t", "f", "r", null, null, null))).Should().ThrowAsync<EntityNotFoundException>();

        await docs.DeleteAsync(resume.Id);
        (await docs.ListForCandidateAsync(candidate.Id)).Should().BeEmpty();
        await docs.Invoking(s => s.DeleteAsync(resume.Id)).Should().ThrowAsync<EntityNotFoundException>();
    }
}
