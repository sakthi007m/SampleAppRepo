using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Modules.Performance;
using PeopleHub.Data.Services;
using Xunit;

namespace PeopleHub.IntegrationTests;

public sealed class ModPerformanceCycleTests : DatabaseTestBase, IDisposable
{
    private readonly ModExpensesHost _host;

    public ModPerformanceCycleTests(DatabaseFixture fixture) : base(fixture)
    {
        _host = new ModExpensesHost(fixture);
    }

    public void Dispose() => _host.Dispose();

    private static PerformanceActor As(Employee e, bool privileged = false) => new(e.Id, privileged);

    private static ReviewCycleInput Cycle(string name) =>
        new(name, new DateOnly(2026, 1, 1), new DateOnly(2026, 6, 30), new DateOnly(2026, 7, 10), new DateOnly(2026, 7, 31));

    private async Task<(Employee Manager, Employee Report, Employee Hr)> ArrangeAsync()
    {
        Employee manager = await _host.AddManagerAsync();
        Employee report = await _host.AddEmployeeAsync(manager.Id);
        Employee hr = await _host.AddEmployeeAsync();
        return (manager, report, hr);
    }

    private Task<ReviewCycleDto> CreateCycleAsync(Employee hr, string name) =>
        _host.RunAsync<IReviewCycleService, ReviewCycleDto>(s => s.CreateAsync(As(hr, true), Cycle(name)));

    [Fact]
    public async Task Cycles_can_only_be_written_by_privileged_actors_and_read_by_anyone()
    {
        (Employee manager, _, Employee hr) = await ArrangeAsync();

        Func<Task> byManager = () => _host.RunAsync<IReviewCycleService, ReviewCycleDto>(s => s.CreateAsync(As(manager), Cycle("H1")));
        await byManager.Should().ThrowAsync<PerformanceAccessDeniedException>();

        ReviewCycleDto created = await CreateCycleAsync(hr, "2026 H1");
        ReviewCycleDto read = await _host.RunAsync<IReviewCycleService, ReviewCycleDto>(s => s.GetAsync(created.Id));
        PagedResult<ReviewCycleDto> list = await _host.RunAsync<IReviewCycleService, PagedResult<ReviewCycleDto>>(s => s.ListAsync(1, 10));

        read.Name.Should().Be("2026 H1");
        list.Items.Should().ContainSingle(c => c.Id == created.Id);
    }

    [Fact]
    public async Task Cycle_validates_dates_and_unique_name()
    {
        (_, _, Employee hr) = await ArrangeAsync();
        await CreateCycleAsync(hr, "Dup");

        Func<Task> duplicate = () => CreateCycleAsync(hr, "Dup");
        Func<Task> badDates = () => _host.RunAsync<IReviewCycleService, ReviewCycleDto>(s =>
            s.CreateAsync(As(hr, true), Cycle("Bad") with { PeriodEnd = new DateOnly(2025, 1, 1) }));
        Func<Task> badDue = () => _host.RunAsync<IReviewCycleService, ReviewCycleDto>(s =>
            s.CreateAsync(As(hr, true), Cycle("Bad2") with { ManagerReviewDueOn = new DateOnly(2026, 7, 1) }));

        await duplicate.Should().ThrowAsync<ReviewCycleConflictException>();
        await badDates.Should().ThrowAsync<InvalidPerformanceException>();
        await badDue.Should().ThrowAsync<InvalidPerformanceException>();
    }

    [Fact]
    public async Task Cycle_update_detects_a_stale_version()
    {
        (_, _, Employee hr) = await ArrangeAsync();
        ReviewCycleDto created = await CreateCycleAsync(hr, "Versioned");

        ReviewCycleDto updated = await _host.RunAsync<IReviewCycleService, ReviewCycleDto>(s =>
            s.UpdateAsync(As(hr, true), created.Id, Cycle("Versioned renamed"), created.Version));
        Func<Task> stale = () => _host.RunAsync<IReviewCycleService, ReviewCycleDto>(s =>
            s.UpdateAsync(As(hr, true), created.Id, Cycle("Again"), created.Version));

        updated.Name.Should().Be("Versioned renamed");
        updated.Version.Should().NotBe(created.Version);
        await stale.Should().ThrowAsync<PerformanceVersionConflictException>();
    }

    [Fact]
    public async Task Cycle_review_takes_its_period_and_is_unique_per_employee_and_cycle()
    {
        (Employee manager, Employee report, Employee hr) = await ArrangeAsync();
        ReviewCycleDto cycle = await CreateCycleAsync(hr, "Unique per employee");

        ReviewDto review = await _host.RunAsync<IReviewService, ReviewDto>(s => s.CreateForCycleAsync(As(manager), report.Id, cycle.Id));
        Func<Task> duplicate = () => _host.RunAsync<IReviewService, ReviewDto>(s => s.CreateForCycleAsync(As(manager), report.Id, cycle.Id));
        Func<Task> unknown = () => _host.RunAsync<IReviewService, ReviewDto>(s => s.CreateForCycleAsync(As(manager), report.Id, Guid.NewGuid()));
        Func<Task> deleteUsed = () => _host.RunAsync<IReviewCycleService>(s => s.DeleteAsync(As(hr, true), cycle.Id));

        review.CycleId.Should().Be(cycle.Id);
        review.PeriodStart.Should().Be(cycle.PeriodStart);
        review.PeriodEnd.Should().Be(cycle.PeriodEnd);
        await duplicate.Should().ThrowAsync<DuplicateReviewCycleException>();
        await unknown.Should().ThrowAsync<EntityNotFoundException>();
        await deleteUsed.Should().ThrowAsync<ReviewCycleConflictException>();
    }

    [Fact]
    public async Task Unused_cycle_can_be_deleted()
    {
        (_, _, Employee hr) = await ArrangeAsync();
        ReviewCycleDto cycle = await CreateCycleAsync(hr, "Disposable");

        await _host.RunAsync<IReviewCycleService>(s => s.DeleteAsync(As(hr, true), cycle.Id));

        Func<Task> read = () => _host.RunAsync<IReviewCycleService, ReviewCycleDto>(s => s.GetAsync(cycle.Id));
        await read.Should().ThrowAsync<EntityNotFoundException>();
    }

    [Fact]
    public async Task Review_texts_use_their_own_columns_and_timestamps()
    {
        (Employee manager, Employee report, _) = await ArrangeAsync();
        ReviewDto review = await _host.RunAsync<IReviewService, ReviewDto>(s => s.CreateAsync(As(manager), report.Id, new DateOnly(2026, 1, 1), new DateOnly(2026, 3, 31)));

        await _host.RunAsync<IReviewService, ReviewDto>(s => s.SubmitSelfAssessmentAsync(As(report), review.Id, "Mine"));
        await _host.RunAsync<IReviewService, ReviewDto>(s => s.SetManagerFeedbackAsync(As(manager), review.Id, "Theirs", 7m));
        ReviewDto finalized = await _host.RunAsync<IReviewService, ReviewDto>(s => s.FinalizeAsync(As(manager), review.Id));
        ReviewDto acknowledged = await _host.RunAsync<IReviewService, ReviewDto>(s => s.AcknowledgeAsync(As(report), review.Id));

        PerformanceReview row = await _host.QueryAsync(db => db.PerformanceReviews.AsNoTracking().SingleAsync(r => r.Id == review.Id));
        row.SelfAssessment.Should().Be("Mine");
        row.ManagerFeedback.Should().Be("Theirs");
        row.Comments.Should().BeNull();
        row.SelfAssessedAt.Should().NotBeNull();
        finalized.FinalizedAt.Should().NotBeNull();
        acknowledged.AcknowledgedAt.Should().NotBeNull();
    }

    [Fact]
    public async Task Legacy_json_comments_are_read_and_migrated_on_first_write()
    {
        (Employee manager, Employee report, _) = await ArrangeAsync();
        Guid id = Guid.NewGuid();
        await _host.QueryAsync(async db =>
        {
            db.PerformanceReviews.Add(new PerformanceReview
            {
                Id = id, EmployeeId = report.Id, ReviewerId = manager.Id,
                PeriodStart = new DateOnly(2025, 1, 1), PeriodEnd = new DateOnly(2025, 6, 30),
                Comments = "{\"SelfAssessment\":\"old self\",\"ManagerFeedback\":\"old feedback\"}",
            });
            await db.SaveChangesAsync();
            return 0;
        });

        ReviewDto before = await _host.RunAsync<IReviewService, ReviewDto>(s => s.GetAsync(As(manager), id));
        before.SelfAssessment.Should().Be("old self");
        before.ManagerFeedback.Should().Be("old feedback");

        ReviewDto finalized = await _host.RunAsync<IReviewService, ReviewDto>(s => s.FinalizeAsync(As(manager), id));

        finalized.ManagerFeedback.Should().Be("old feedback");
        PerformanceReview row = await _host.QueryAsync(db => db.PerformanceReviews.AsNoTracking().SingleAsync(r => r.Id == id));
        row.ManagerFeedback.Should().Be("old feedback");
        row.SelfAssessment.Should().Be("old self");
        row.Comments.Should().BeNull();
    }

    [Fact]
    public async Task Review_changes_with_a_stale_version_conflict()
    {
        (Employee manager, Employee report, _) = await ArrangeAsync();
        ReviewDto review = await _host.RunAsync<IReviewService, ReviewDto>(s => s.CreateAsync(As(manager), report.Id, new DateOnly(2026, 1, 1), new DateOnly(2026, 3, 31)));
        ReviewDto afterSelf = await _host.RunAsync<IReviewService, ReviewDto>(s => s.SubmitSelfAssessmentAsync(As(report), review.Id, "v1", review.Version));

        Func<Task> stale = () => _host.RunAsync<IReviewService, ReviewDto>(s => s.SetManagerFeedbackAsync(As(manager), review.Id, "late", null, review.Version));
        ReviewDto fresh = await _host.RunAsync<IReviewService, ReviewDto>(s => s.SetManagerFeedbackAsync(As(manager), review.Id, "ok", null, afterSelf.Version));

        await stale.Should().ThrowAsync<PerformanceVersionConflictException>();
        fresh.ManagerFeedback.Should().Be("ok");
    }

    [Fact]
    public async Task Goal_changes_with_a_stale_version_conflict_and_concurrent_updates_both_apply()
    {
        (Employee manager, Employee report, _) = await ArrangeAsync();
        GoalDto goal = await _host.RunAsync<IGoalService, GoalDto>(s => s.CreateAsync(As(report), report.Id, "Goal", null, null));
        goal.Version.Should().NotBeNullOrEmpty();

        GoalDto updated = await _host.RunAsync<IGoalService, GoalDto>(s => s.UpdateProgressAsync(As(report), goal.Id, 20m, goal.Version));
        Func<Task> stale = () => _host.RunAsync<IGoalService, GoalDto>(s => s.UpdateAsync(As(manager), goal.Id, "New title", null, null, goal.Version));

        updated.Version.Should().NotBe(goal.Version);
        await stale.Should().ThrowAsync<PerformanceVersionConflictException>();

        Task<GoalDto> progress = Task.Run(() => _host.RunAsync<IGoalService, GoalDto>(s => s.UpdateProgressAsync(As(report), goal.Id, 60m)));
        Task<GoalDto> title = Task.Run(() => _host.RunAsync<IGoalService, GoalDto>(s => s.UpdateAsync(As(manager), goal.Id, "Renamed", null, null)));
        await Task.WhenAll(progress, title);

        GoalDto final = await _host.RunAsync<IGoalService, GoalDto>(s => s.GetAsync(As(report), goal.Id));
        final.ProgressPercent.Should().Be(60m);
        final.Title.Should().Be("Renamed");
    }
}
