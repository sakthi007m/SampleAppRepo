using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Providers;
using PeopleHub.Data.Services;
using Xunit;

namespace PeopleHub.IntegrationTests;

public sealed class TimesheetTests : DatabaseTestBase
{
    private static readonly DateOnly Week = new(2025, 3, 3); // a Monday
    private readonly TestData _data;

    public TimesheetTests(DatabaseFixture fixture) : base(fixture) => _data = new TestData(fixture);

    private sealed record Setup(Employee Owner, Employee Manager, Project Project, ProjectTask Task, Timesheet Sheet);

    private async Task<Project> AddProjectAsync(Guid managerId, string? code = null)
    {
        await using var db = NewContext();
        var project = new Project
        {
            Code = code ?? "P" + Guid.NewGuid().ToString("N")[..8],
            Name = "Project",
            StartDate = new DateOnly(2025, 1, 1),
            ManagerId = managerId,
        };
        db.Projects.Add(project);
        await db.SaveChangesAsync();
        return project;
    }

    private async Task<ProjectTask> AddTaskAsync(Guid projectId)
    {
        await using var db = NewContext();
        var task = new ProjectTask { ProjectId = projectId, Title = "Task" };
        db.Tasks.Add(task);
        await db.SaveChangesAsync();
        return task;
    }

    private async Task AssignAsync(Guid projectId, Guid employeeId)
    {
        await using var db = NewContext();
        db.ProjectAssignments.Add(new ProjectAssignment
        {
            ProjectId = projectId,
            EmployeeId = employeeId,
            AllocationPercent = 100,
            StartDate = new DateOnly(2025, 1, 1),
        });
        await db.SaveChangesAsync();
    }

    private async Task<Setup> ArrangeAsync()
    {
        Employee owner = await _data.AddEmployeeAsync();
        Employee manager = await _data.AddEmployeeAsync();
        Project project = await AddProjectAsync(manager.Id);
        ProjectTask task = await AddTaskAsync(project.Id);
        await AssignAsync(project.Id, owner.Id);
        await using var db = NewContext();
        Timesheet sheet = await new TimesheetService(db).GetOrCreateDraftAsync(owner.Id, Week);
        return new Setup(owner, manager, project, task, sheet);
    }

    private async Task<TimesheetEntry> AddEntryAsync(Setup s, int dayOffset, decimal hours, Guid? taskId = null)
    {
        await using var db = NewContext();
        return await new TimesheetService(db).AddOrUpdateEntryAsync(
            s.Sheet.Id, s.Project.Id, taskId, Week.AddDays(dayOffset), hours, null);
    }

    private async Task<Timesheet> ReloadAsync(Guid id)
    {
        await using var db = NewContext();
        return await db.Timesheets.AsNoTracking().SingleAsync(t => t.Id == id);
    }

    [Fact]
    public async Task GetOrCreateDraft_NonMonday_Rejected()
    {
        Employee emp = await _data.AddEmployeeAsync();
        await using var db = NewContext();
        Func<Task> act = () => new TimesheetService(db).GetOrCreateDraftAsync(emp.Id, Week.AddDays(1));
        await act.Should().ThrowAsync<InvalidTimesheetException>();
    }

    [Fact]
    public async Task GetOrCreateDraft_IsIdempotent_AndInactiveEmployeeRefused()
    {
        Employee emp = await _data.AddEmployeeAsync();
        await using var db1 = NewContext();
        await using var db2 = NewContext();
        Timesheet first = await new TimesheetService(db1).GetOrCreateDraftAsync(emp.Id, Week);
        Timesheet second = await new TimesheetService(db2).GetOrCreateDraftAsync(emp.Id, Week);
        second.Id.Should().Be(first.Id);
        first.Status.Should().Be(TimesheetStatus.Draft);

        Employee gone = await _data.AddEmployeeAsync(status: EmployeeStatus.Terminated);
        await using var db3 = NewContext();
        Func<Task> act = () => new TimesheetService(db3).GetOrCreateDraftAsync(gone.Id, Week);
        await act.Should().ThrowAsync<EmployeeNotActiveException>();
    }

    [Fact]
    public async Task GetOrCreateDraft_ConcurrentCalls_YieldOneTimesheet()
    {
        Employee emp = await _data.AddEmployeeAsync();
        Task<Timesheet>[] calls = Enumerable.Range(0, 6).Select(async _ =>
        {
            await using var db = NewContext();
            return await new TimesheetService(db).GetOrCreateDraftAsync(emp.Id, Week);
        }).ToArray();

        Timesheet[] results = await Task.WhenAll(calls);
        results.Select(r => r.Id).Distinct().Should().HaveCount(1);
        await using var verify = NewContext();
        (await verify.Timesheets.CountAsync(t => t.EmployeeId == emp.Id)).Should().Be(1);
    }

    [Fact]
    public async Task AddEntry_ValidatesHoursDateAndTask()
    {
        Setup s = await ArrangeAsync();
        await using var db = NewContext();
        var svc = new TimesheetService(db);

        foreach (decimal bad in new[] { 0m, -1m, 24.01m })
        {
            await ((Func<Task>)(() => svc.AddOrUpdateEntryAsync(s.Sheet.Id, s.Project.Id, null, Week, bad, null)))
                .Should().ThrowAsync<InvalidTimesheetException>();
        }
        await ((Func<Task>)(() => svc.AddOrUpdateEntryAsync(s.Sheet.Id, s.Project.Id, null, Week.AddDays(7), 1m, null)))
            .Should().ThrowAsync<InvalidTimesheetException>();
        await ((Func<Task>)(() => svc.AddOrUpdateEntryAsync(s.Sheet.Id, s.Project.Id, null, Week.AddDays(-1), 1m, null)))
            .Should().ThrowAsync<InvalidTimesheetException>();

        Project other = await AddProjectAsync(s.Manager.Id);
        ProjectTask foreignTask = await AddTaskAsync(other.Id);
        await ((Func<Task>)(() => svc.AddOrUpdateEntryAsync(s.Sheet.Id, s.Project.Id, foreignTask.Id, Week, 1m, null)))
            .Should().ThrowAsync<InvalidTimesheetException>();
    }

    [Fact]
    public async Task AddEntry_RequiresProjectAssignment()
    {
        Setup s = await ArrangeAsync();
        Project unassigned = await AddProjectAsync(s.Manager.Id);
        await using var db = NewContext();
        Func<Task> act = () => new TimesheetService(db).AddOrUpdateEntryAsync(s.Sheet.Id, unassigned.Id, null, Week, 1m, null);
        await act.Should().ThrowAsync<ProjectAssignmentRequiredException>();
    }

    [Fact]
    public async Task AddEntry_SameKeyUpdates_AndDailyTotalCappedAt24()
    {
        Setup s = await ArrangeAsync();
        TimesheetEntry first = await AddEntryAsync(s, 0, 8m);
        TimesheetEntry updated = await AddEntryAsync(s, 0, 10m);
        updated.Id.Should().Be(first.Id);

        await AddEntryAsync(s, 0, 14m, s.Task.Id); // 10 + 14 = 24 exactly
        await using var db = NewContext();
        Func<Task> act = () => new TimesheetService(db).AddOrUpdateEntryAsync(s.Sheet.Id, s.Project.Id, null, Week, 10.5m, null);
        await act.Should().ThrowAsync<DailyHoursExceededException>();

        await using var verify = NewContext();
        (await verify.TimesheetEntries.Where(e => e.TimesheetId == s.Sheet.Id).SumAsync(e => e.Hours)).Should().Be(24m);
    }

    [Fact]
    public async Task Submit_RequiresEntries_ThenLocksEditing()
    {
        Setup s = await ArrangeAsync();
        await using (var db = NewContext())
        {
            Func<Task> empty = () => new TimesheetService(db).SubmitAsync(s.Sheet.Id);
            await empty.Should().ThrowAsync<InvalidTimesheetException>();
        }

        TimesheetEntry entry = await AddEntryAsync(s, 1, 4m);
        await using (var db = NewContext())
        {
            Timesheet submitted = await new TimesheetService(db).SubmitAsync(s.Sheet.Id);
            submitted.Status.Should().Be(TimesheetStatus.Submitted);
            submitted.SubmittedAt.Should().NotBeNull();
        }

        await using var db2 = NewContext();
        var svc = new TimesheetService(db2);
        await ((Func<Task>)(() => svc.AddOrUpdateEntryAsync(s.Sheet.Id, s.Project.Id, null, Week, 1m, null)))
            .Should().ThrowAsync<InvalidStateTransitionException>();
        await ((Func<Task>)(() => svc.RemoveEntryAsync(s.Sheet.Id, entry.Id)))
            .Should().ThrowAsync<InvalidStateTransitionException>();
    }

    [Fact]
    public async Task Approve_RulesAndHappyPath()
    {
        Setup s = await ArrangeAsync();
        await AddEntryAsync(s, 0, 8m);

        await using (var db = NewContext())
        {
            // Not yet submitted.
            Func<Task> early = () => new TimesheetService(db).ApproveAsync(s.Sheet.Id, s.Manager.Id);
            await early.Should().ThrowAsync<InvalidStateTransitionException>();
        }
        await using (var db = NewContext())
        {
            await new TimesheetService(db).SubmitAsync(s.Sheet.Id);
        }

        Employee inactive = await _data.AddEmployeeAsync(status: EmployeeStatus.Terminated);
        await using (var db = NewContext())
        {
            var svc = new TimesheetService(db);
            await ((Func<Task>)(() => svc.ApproveAsync(s.Sheet.Id, s.Owner.Id))).Should().ThrowAsync<SelfApprovalNotAllowedException>();
            await ((Func<Task>)(() => svc.ApproveAsync(s.Sheet.Id, inactive.Id))).Should().ThrowAsync<EmployeeNotActiveException>();
            await ((Func<Task>)(() => svc.ApproveAsync(s.Sheet.Id, Guid.NewGuid()))).Should().ThrowAsync<EntityNotFoundException>();
        }
        await using (var db = NewContext())
        {
            Timesheet approved = await new TimesheetService(db).ApproveAsync(s.Sheet.Id, s.Manager.Id);
            approved.Status.Should().Be(TimesheetStatus.Approved);
            approved.ApprovedById.Should().Be(s.Manager.Id);
        }
        await using var db3 = NewContext();
        Func<Task> again = () => new TimesheetService(db3).RejectAsync(s.Sheet.Id, s.Manager.Id, "late");
        await again.Should().ThrowAsync<InvalidStateTransitionException>();
    }

    [Fact]
    public async Task Reject_RequiresReason_ThenAllowsEditAndResubmit()
    {
        Setup s = await ArrangeAsync();
        await AddEntryAsync(s, 0, 8m);
        await using (var db = NewContext())
        {
            await new TimesheetService(db).SubmitAsync(s.Sheet.Id);
        }

        await using (var db = NewContext())
        {
            Func<Task> blank = () => new TimesheetService(db).RejectAsync(s.Sheet.Id, s.Manager.Id, "  ");
            await blank.Should().ThrowAsync<InvalidTimesheetException>();
        }
        await using (var db = NewContext())
        {
            Timesheet rejected = await new TimesheetService(db).RejectAsync(s.Sheet.Id, s.Manager.Id, "Wrong project");
            rejected.Status.Should().Be(TimesheetStatus.Rejected);
        }
        Timesheet stored = await ReloadAsync(s.Sheet.Id);
        stored.RejectionReason.Should().Be("Wrong project");
        stored.RejectedById.Should().Be(s.Manager.Id);

        await AddEntryAsync(s, 1, 2m); // Rejected sheets are editable
        await using var db2 = NewContext();
        Timesheet resubmitted = await new TimesheetService(db2).SubmitAsync(s.Sheet.Id);
        resubmitted.Status.Should().Be(TimesheetStatus.Submitted);
        resubmitted.RejectionReason.Should().BeNull();
    }

    [Fact]
    public async Task RemoveEntry_AndWeeklySummary_TotalsPerProject()
    {
        Setup s = await ArrangeAsync();
        Project second = await AddProjectAsync(s.Manager.Id);
        await AssignAsync(second.Id, s.Owner.Id);

        await AddEntryAsync(s, 0, 8m);
        TimesheetEntry toRemove = await AddEntryAsync(s, 1, 3m);
        await AddEntryAsync(s, 2, 1.5m, s.Task.Id);
        await using (var db = NewContext())
        {
            await new TimesheetService(db).AddOrUpdateEntryAsync(s.Sheet.Id, second.Id, null, Week.AddDays(3), 6.25m, "note");
        }

        await using (var db = NewContext())
        {
            await new TimesheetService(db).RemoveEntryAsync(s.Sheet.Id, toRemove.Id);
        }

        await using var db2 = NewContext();
        TimesheetWeeklySummary summary = await new TimesheetService(db2).GetWeeklySummaryAsync(s.Sheet.Id);
        summary.TotalHours.Should().Be(15.75m);
        summary.HoursByProject.Should().HaveCount(2);
        summary.HoursByProject.Single(p => p.ProjectId == s.Project.Id).Hours.Should().Be(9.5m);
        summary.HoursByProject.Single(p => p.ProjectId == second.Id).Hours.Should().Be(6.25m);

        await ((Func<Task>)(() => new TimesheetService(db2).GetWeeklySummaryAsync(Guid.NewGuid())))
            .Should().ThrowAsync<EntityNotFoundException>();
    }

    [Fact]
    public async Task Database_RejectsZeroHoursEntry()
    {
        Setup s = await ArrangeAsync();
        await using var db = NewContext();
        db.TimesheetEntries.Add(new TimesheetEntry
        {
            TimesheetId = s.Sheet.Id, ProjectId = s.Project.Id, WorkDate = Week, Hours = 0m,
        });
        Func<Task> act = () => db.SaveChangesAsync();
        var ex = await act.Should().ThrowAsync<DbUpdateException>();
        AssertDbError(ex.Which, DbErrorKind.CheckViolation);
    }
}
