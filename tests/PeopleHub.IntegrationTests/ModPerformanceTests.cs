using FluentAssertions;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Modules.Performance;
using PeopleHub.Data.Services;
using Xunit;

namespace PeopleHub.IntegrationTests;

public sealed class ModPerformanceTests : DatabaseTestBase, IDisposable
{
    private static readonly DateOnly Start = new(2025, 1, 1);
    private static readonly DateOnly End = new(2025, 6, 30);
    private readonly ModExpensesHost _host;

    public ModPerformanceTests(DatabaseFixture fixture) : base(fixture)
    {
        _host = new ModExpensesHost(fixture);
    }

    public void Dispose() => _host.Dispose();

    private sealed record Team(Employee Manager, Employee Report, Employee Stranger);

    private async Task<Team> ArrangeAsync()
    {
        Employee manager = await _host.AddManagerAsync();
        Employee report = await _host.AddEmployeeAsync(manager.Id);
        Employee stranger = await _host.AddEmployeeAsync();
        return new Team(manager, report, stranger);
    }

    private static PerformanceActor As(Employee e, bool privileged = false) => new(e.Id, privileged);

    private Task<GoalDto> CreateGoalAsync(PerformanceActor actor, Guid employeeId, string title = "Ship v2") =>
        _host.RunAsync<IGoalService, GoalDto>(s => s.CreateAsync(actor, employeeId, title, "desc", null));

    private Task<ReviewDto> CreateReviewAsync(PerformanceActor actor, Guid employeeId, DateOnly? start = null, DateOnly? end = null) =>
        _host.RunAsync<IReviewService, ReviewDto>(s => s.CreateAsync(actor, employeeId, start ?? Start, end ?? End));

    [Fact]
    public async Task Goals_can_be_created_by_self_manager_and_hr_but_not_strangers()
    {
        Team t = await ArrangeAsync();

        (await CreateGoalAsync(As(t.Report), t.Report.Id)).EmployeeId.Should().Be(t.Report.Id);
        (await CreateGoalAsync(As(t.Manager), t.Report.Id)).EmployeeId.Should().Be(t.Report.Id);
        (await CreateGoalAsync(As(t.Stranger, privileged: true), t.Report.Id)).EmployeeId.Should().Be(t.Report.Id);

        Func<Task> stranger = () => CreateGoalAsync(As(t.Stranger), t.Report.Id);
        await stranger.Should().ThrowAsync<PerformanceAccessDeniedException>();
    }

    [Fact]
    public async Task Goal_reads_and_lists_are_restricted_to_self_manager_and_privileged()
    {
        Team t = await ArrangeAsync();
        GoalDto goal = await CreateGoalAsync(As(t.Report), t.Report.Id);

        (await _host.RunAsync<IGoalService, GoalDto>(s => s.GetAsync(As(t.Manager), goal.Id))).Id.Should().Be(goal.Id);
        Func<Task> getAsStranger = () => _host.RunAsync<IGoalService, GoalDto>(s => s.GetAsync(As(t.Stranger), goal.Id));
        Func<Task> listAsStranger = () => _host.RunAsync<IGoalService, PagedResult<GoalDto>>(s => s.ListForEmployeeAsync(As(t.Stranger), t.Report.Id, null, 1, 10));
        Func<Task> listPeerAsEmployee = () => _host.RunAsync<IGoalService, PagedResult<GoalDto>>(s => s.ListForEmployeeAsync(As(t.Report), t.Manager.Id, null, 1, 10));

        await getAsStranger.Should().ThrowAsync<PerformanceAccessDeniedException>();
        await listAsStranger.Should().ThrowAsync<PerformanceAccessDeniedException>();
        await listPeerAsEmployee.Should().ThrowAsync<PerformanceAccessDeniedException>();
    }

    [Fact]
    public async Task Team_goal_list_only_contains_direct_reports()
    {
        Team t = await ArrangeAsync();
        await CreateGoalAsync(As(t.Report), t.Report.Id, "Report goal");
        await CreateGoalAsync(As(t.Stranger), t.Stranger.Id, "Stranger goal");

        PagedResult<GoalDto> managerView = await _host.RunAsync<IGoalService, PagedResult<GoalDto>>(s => s.ListTeamAsync(As(t.Manager), null, 1, 10));
        PagedResult<GoalDto> hrView = await _host.RunAsync<IGoalService, PagedResult<GoalDto>>(s => s.ListTeamAsync(As(t.Manager, privileged: true), null, 1, 10));

        managerView.Items.Should().ContainSingle(g => g.Title == "Report goal");
        managerView.TotalCount.Should().Be(1);
        hrView.TotalCount.Should().Be(2);
    }

    [Fact]
    public async Task Goal_progress_status_and_validation_rules()
    {
        Team t = await ArrangeAsync();
        GoalDto goal = await CreateGoalAsync(As(t.Report), t.Report.Id);
        PerformanceActor actor = As(t.Report);

        GoalDto progressed = await _host.RunAsync<IGoalService, GoalDto>(s => s.UpdateProgressAsync(actor, goal.Id, 40m));
        progressed.ProgressPercent.Should().Be(40m);
        progressed.Status.Should().Be(GoalStatus.InProgress);

        Func<Task> over = () => _host.RunAsync<IGoalService, GoalDto>(s => s.UpdateProgressAsync(actor, goal.Id, 101m));
        await over.Should().ThrowAsync<InvalidPerformanceException>();

        GoalDto done = await _host.RunAsync<IGoalService, GoalDto>(s => s.SetStatusAsync(actor, goal.Id, GoalStatus.Completed));
        done.ProgressPercent.Should().Be(100m);

        Func<Task> reopen = () => _host.RunAsync<IGoalService, GoalDto>(s => s.SetStatusAsync(actor, goal.Id, GoalStatus.InProgress));
        Func<Task> editDone = () => _host.RunAsync<IGoalService, GoalDto>(s => s.UpdateProgressAsync(actor, goal.Id, 10m));
        Func<Task> emptyTitle = () => CreateGoalAsync(actor, t.Report.Id, " ");
        await reopen.Should().ThrowAsync<InvalidStateTransitionException>();
        await editDone.Should().ThrowAsync<InvalidStateTransitionException>();
        await emptyTitle.Should().ThrowAsync<InvalidPerformanceException>();
    }

    [Fact]
    public async Task Goal_update_and_delete_respect_access()
    {
        Team t = await ArrangeAsync();
        GoalDto goal = await CreateGoalAsync(As(t.Report), t.Report.Id);

        GoalDto updated = await _host.RunAsync<IGoalService, GoalDto>(s => s.UpdateAsync(As(t.Manager), goal.Id, "New title", null, new DateOnly(2026, 1, 1)));
        updated.Title.Should().Be("New title");
        updated.DueDate.Should().Be(new DateOnly(2026, 1, 1));

        Func<Task> strangerDelete = () => _host.RunAsync<IGoalService>(s => s.DeleteAsync(As(t.Stranger), goal.Id));
        await strangerDelete.Should().ThrowAsync<PerformanceAccessDeniedException>();

        await _host.RunAsync<IGoalService>(s => s.DeleteAsync(As(t.Report), goal.Id));
        Func<Task> gone = () => _host.RunAsync<IGoalService, GoalDto>(s => s.GetAsync(As(t.Report), goal.Id));
        await gone.Should().ThrowAsync<EntityNotFoundException>();
    }

    [Fact]
    public async Task Review_creation_is_limited_to_manager_or_privileged_and_not_self()
    {
        Team t = await ArrangeAsync();

        Func<Task> self = () => CreateReviewAsync(As(t.Report), t.Report.Id);
        Func<Task> stranger = () => CreateReviewAsync(As(t.Stranger), t.Report.Id);
        Func<Task> selfPrivileged = () => CreateReviewAsync(As(t.Report, privileged: true), t.Report.Id);
        Func<Task> badPeriod = () => CreateReviewAsync(As(t.Manager), t.Report.Id, End, Start);

        await self.Should().ThrowAsync<PerformanceAccessDeniedException>();
        await stranger.Should().ThrowAsync<PerformanceAccessDeniedException>();
        await selfPrivileged.Should().ThrowAsync<PerformanceAccessDeniedException>();
        await badPeriod.Should().ThrowAsync<InvalidPerformanceException>();

        ReviewDto review = await CreateReviewAsync(As(t.Manager), t.Report.Id);
        review.Status.Should().Be(ReviewStatus.Draft);
        review.ReviewerId.Should().Be(t.Manager.Id);

        Func<Task> overlap = () => CreateReviewAsync(As(t.Manager), t.Report.Id, new DateOnly(2025, 6, 1), new DateOnly(2025, 12, 31));
        await overlap.Should().ThrowAsync<DuplicateReviewPeriodException>();
        (await CreateReviewAsync(As(t.Manager), t.Report.Id, new DateOnly(2025, 7, 1), new DateOnly(2025, 12, 31))).Should().NotBeNull();
    }

    [Fact]
    public async Task Review_flow_hides_draft_manager_feedback_from_employee_until_finalized()
    {
        Team t = await ArrangeAsync();
        ReviewDto review = await CreateReviewAsync(As(t.Manager), t.Report.Id);

        ReviewDto afterSelf = await _host.RunAsync<IReviewService, ReviewDto>(s => s.SubmitSelfAssessmentAsync(As(t.Report), review.Id, "I delivered the migration."));
        afterSelf.SelfAssessment.Should().Be("I delivered the migration.");

        Func<Task> employeeWritesFeedback = () => _host.RunAsync<IReviewService, ReviewDto>(s => s.SetManagerFeedbackAsync(As(t.Report), review.Id, "great", 9m));
        Func<Task> managerWritesSelf = () => _host.RunAsync<IReviewService, ReviewDto>(s => s.SubmitSelfAssessmentAsync(As(t.Manager), review.Id, "x"));
        await employeeWritesFeedback.Should().ThrowAsync<PerformanceAccessDeniedException>();
        await managerWritesSelf.Should().ThrowAsync<PerformanceAccessDeniedException>();

        ReviewDto withFeedback = await _host.RunAsync<IReviewService, ReviewDto>(s => s.SetManagerFeedbackAsync(As(t.Manager), review.Id, "Solid half year.", 8.5m));
        withFeedback.ManagerFeedback.Should().Be("Solid half year.");
        withFeedback.Rating.Should().Be(8.5m);
        withFeedback.SelfAssessment.Should().Be("I delivered the migration.");

        ReviewDto employeeView = await _host.RunAsync<IReviewService, ReviewDto>(s => s.GetAsync(As(t.Report), review.Id));
        employeeView.ManagerFeedback.Should().BeNull();
        employeeView.Rating.Should().BeNull();
        employeeView.SelfAssessment.Should().NotBeNull();
        PagedResult<ReviewDto> employeeHistory = await _host.RunAsync<IReviewService, PagedResult<ReviewDto>>(s => s.ListHistoryAsync(As(t.Report), t.Report.Id, 1, 10));
        employeeHistory.Items.Single().ManagerFeedback.Should().BeNull();

        ReviewDto finalized = await _host.RunAsync<IReviewService, ReviewDto>(s => s.FinalizeAsync(As(t.Manager), review.Id));
        finalized.Status.Should().Be(ReviewStatus.Submitted);
        ReviewDto afterFinal = await _host.RunAsync<IReviewService, ReviewDto>(s => s.GetAsync(As(t.Report), review.Id));
        afterFinal.ManagerFeedback.Should().Be("Solid half year.");
        afterFinal.Rating.Should().Be(8.5m);

        ReviewDto acknowledged = await _host.RunAsync<IReviewService, ReviewDto>(s => s.AcknowledgeAsync(As(t.Report), review.Id));
        acknowledged.Status.Should().Be(ReviewStatus.Acknowledged);
    }

    [Fact]
    public async Task Finalized_review_is_immutable()
    {
        Team t = await ArrangeAsync();
        ReviewDto review = await CreateReviewAsync(As(t.Manager), t.Report.Id);

        Func<Task> noFeedback = () => _host.RunAsync<IReviewService, ReviewDto>(s => s.FinalizeAsync(As(t.Manager), review.Id));
        await noFeedback.Should().ThrowAsync<InvalidPerformanceException>();

        await _host.RunAsync<IReviewService, ReviewDto>(s => s.SetManagerFeedbackAsync(As(t.Manager), review.Id, "Done.", null));
        await _host.RunAsync<IReviewService, ReviewDto>(s => s.FinalizeAsync(As(t.Manager), review.Id));

        Func<Task> editFeedback = () => _host.RunAsync<IReviewService, ReviewDto>(s => s.SetManagerFeedbackAsync(As(t.Manager), review.Id, "Changed", 1m));
        Func<Task> editSelf = () => _host.RunAsync<IReviewService, ReviewDto>(s => s.SubmitSelfAssessmentAsync(As(t.Report), review.Id, "Changed"));
        Func<Task> finalizeAgain = () => _host.RunAsync<IReviewService, ReviewDto>(s => s.FinalizeAsync(As(t.Manager), review.Id));
        await editFeedback.Should().ThrowAsync<ReviewFinalizedException>();
        await editSelf.Should().ThrowAsync<ReviewFinalizedException>();
        await finalizeAgain.Should().ThrowAsync<ReviewFinalizedException>();

        ReviewDto stored = await _host.RunAsync<IReviewService, ReviewDto>(s => s.GetAsync(As(t.Manager), review.Id));
        stored.ManagerFeedback.Should().Be("Done.");
        stored.Rating.Should().BeNull();
    }

    [Fact]
    public async Task Concurrent_finalizations_have_one_winner()
    {
        Team t = await ArrangeAsync();
        ReviewDto review = await CreateReviewAsync(As(t.Manager), t.Report.Id);
        await _host.RunAsync<IReviewService, ReviewDto>(s => s.SetManagerFeedbackAsync(As(t.Manager), review.Id, "Done.", 7m));

        Task<ReviewDto>[] attempts = Enumerable.Range(0, 2)
            .Select(_ => Task.Run(() => _host.RunAsync<IReviewService, ReviewDto>(s => s.FinalizeAsync(As(t.Manager), review.Id))))
            .ToArray();
        await Task.WhenAll(attempts.Select(a => a.ContinueWith(_ => { })));

        attempts.Count(a => a.IsCompletedSuccessfully).Should().Be(1);
        attempts.Single(a => a.IsFaulted).Exception!.GetBaseException().Should().BeOfType<ReviewFinalizedException>();
    }

    [Fact]
    public async Task Review_reads_are_restricted_and_history_is_ordered_newest_first()
    {
        Team t = await ArrangeAsync();
        ReviewDto older = await CreateReviewAsync(As(t.Manager), t.Report.Id, new DateOnly(2024, 1, 1), new DateOnly(2024, 6, 30));
        ReviewDto newer = await CreateReviewAsync(As(t.Manager), t.Report.Id);

        Func<Task> getAsStranger = () => _host.RunAsync<IReviewService, ReviewDto>(s => s.GetAsync(As(t.Stranger), newer.Id));
        Func<Task> historyAsStranger = () => _host.RunAsync<IReviewService, PagedResult<ReviewDto>>(s => s.ListHistoryAsync(As(t.Stranger), t.Report.Id, 1, 10));
        await getAsStranger.Should().ThrowAsync<PerformanceAccessDeniedException>();
        await historyAsStranger.Should().ThrowAsync<PerformanceAccessDeniedException>();

        PagedResult<ReviewDto> history = await _host.RunAsync<IReviewService, PagedResult<ReviewDto>>(s => s.ListHistoryAsync(As(t.Manager), t.Report.Id, 1, 10));
        history.Items.Select(r => r.Id).Should().ContainInOrder(newer.Id, older.Id);

        PagedResult<ReviewDto> team = await _host.RunAsync<IReviewService, PagedResult<ReviewDto>>(s => s.ListTeamAsync(As(t.Manager), ReviewStatus.Draft, 1, 10));
        team.TotalCount.Should().Be(2);
        PagedResult<ReviewDto> strangerTeam = await _host.RunAsync<IReviewService, PagedResult<ReviewDto>>(s => s.ListTeamAsync(As(t.Stranger), null, 1, 10));
        strangerTeam.TotalCount.Should().Be(0);
    }
}
