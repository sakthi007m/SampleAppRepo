using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Providers;
using PeopleHub.Data.Services;
using Xunit;

namespace PeopleHub.IntegrationTests;

/// <summary>Independent QA edge-case tests for the timesheet feature (complements TimesheetTests).</summary>
public sealed class TimesheetQaTests : DatabaseTestBase
{
    private static readonly DateOnly Week = new(2025, 3, 3); // Monday
    private readonly TestData _data;

    public TimesheetQaTests(DatabaseFixture fixture) : base(fixture) => _data = new TestData(fixture);

    private sealed record Ctx(Employee Owner, Employee Manager, Project Project, Timesheet Sheet);

    private async Task<Project> AddProjectAsync(Guid managerId)
    {
        await using var db = NewContext();
        var p = new Project
        {
            Code = "Q" + Guid.NewGuid().ToString("N")[..8], Name = "QA Project",
            StartDate = new DateOnly(2025, 1, 1), ManagerId = managerId,
        };
        db.Projects.Add(p);
        await db.SaveChangesAsync();
        return p;
    }

    private async Task<ProjectTask> AddTaskAsync(Guid projectId)
    {
        await using var db = NewContext();
        var t = new ProjectTask { ProjectId = projectId, Title = "Task " + Guid.NewGuid().ToString("N")[..6] };
        db.Tasks.Add(t);
        await db.SaveChangesAsync();
        return t;
    }

    private async Task AssignAsync(Guid projectId, Guid employeeId, DateOnly start, DateOnly? end = null)
    {
        await using var db = NewContext();
        db.ProjectAssignments.Add(new ProjectAssignment
        {
            ProjectId = projectId, EmployeeId = employeeId, AllocationPercent = 50, StartDate = start, EndDate = end,
        });
        await db.SaveChangesAsync();
    }

    private async Task<Ctx> ArrangeAsync(DateOnly? assignStart = null, DateOnly? assignEnd = null)
    {
        Employee owner = await _data.AddEmployeeAsync();
        Employee manager = await _data.AddEmployeeAsync();
        Project project = await AddProjectAsync(manager.Id);
        await AssignAsync(project.Id, owner.Id, assignStart ?? new DateOnly(2025, 1, 1), assignEnd);
        await using var db = NewContext();
        Timesheet sheet = await new TimesheetService(db).GetOrCreateDraftAsync(owner.Id, Week);
        return new Ctx(owner, manager, project, sheet);
    }

    private async Task<TimesheetEntry> AddAsync(Ctx c, int day, decimal hours, Guid? taskId = null, string? notes = null, Guid? projectId = null)
    {
        await using var db = NewContext();
        return await new TimesheetService(db).AddOrUpdateEntryAsync(
            c.Sheet.Id, projectId ?? c.Project.Id, taskId, Week.AddDays(day), hours, notes);
    }

    private async Task SubmitAsync(Guid sheetId)
    {
        await using var db = NewContext();
        await new TimesheetService(db).SubmitAsync(sheetId);
    }

    private async Task<Timesheet> ReloadAsync(Guid id)
    {
        await using var db = NewContext();
        return await db.Timesheets.AsNoTracking().SingleAsync(t => t.Id == id);
    }

    private static async Task ShouldThrow<T>(Func<Task> act) where T : Exception => await act.Should().ThrowAsync<T>();

    // ---------- Week start ----------

    [Theory]
    [InlineData(0)] // Sunday after Monday
    [InlineData(2)]
    [InlineData(6)]
    public async Task QA_WeekStart_AnyNonMonday_Rejected(int offset)
    {
        Employee e = await _data.AddEmployeeAsync();
        await using var db = NewContext();
        if (offset == 0)
        {
            // Sunday immediately before the Monday
            await ShouldThrow<InvalidTimesheetException>(() => new TimesheetService(db).GetOrCreateDraftAsync(e.Id, Week.AddDays(-1)));
        }
        else
        {
            await ShouldThrow<InvalidTimesheetException>(() => new TimesheetService(db).GetOrCreateDraftAsync(e.Id, Week.AddDays(offset)));
        }
        await using var verify = NewContext();
        (await verify.Timesheets.AnyAsync(t => t.EmployeeId == e.Id)).Should().BeFalse("no row may be created for an invalid week");
    }

    [Fact]
    public async Task QA_WeekStart_NonMondayCheckedBeforeEmployeeLookup()
    {
        await using var db = NewContext();
        await ShouldThrow<InvalidTimesheetException>(() => new TimesheetService(db).GetOrCreateDraftAsync(Guid.NewGuid(), Week.AddDays(1)));
    }

    [Fact]
    public async Task QA_GetOrCreate_UnknownEmployee_Fails_AndDifferentWeeksAreDistinctSheets()
    {
        await using var db = NewContext();
        await ShouldThrow<EntityNotFoundException>(() => new TimesheetService(db).GetOrCreateDraftAsync(Guid.NewGuid(), Week));

        Employee e = await _data.AddEmployeeAsync();
        await using var a = NewContext();
        await using var b = NewContext();
        Timesheet w1 = await new TimesheetService(a).GetOrCreateDraftAsync(e.Id, Week);
        Timesheet w2 = await new TimesheetService(b).GetOrCreateDraftAsync(e.Id, Week.AddDays(7));
        w1.Id.Should().NotBe(w2.Id);
    }

    // ---------- Hours validation ----------

    [Theory]
    [InlineData("0.01")]
    [InlineData("24")]
    [InlineData("24.00")]
    [InlineData("0.5")]
    public async Task QA_Hours_ValidBoundaries_Accepted(string hours)
    {
        Ctx c = await ArrangeAsync();
        TimesheetEntry e = await AddAsync(c, 0, decimal.Parse(hours, System.Globalization.CultureInfo.InvariantCulture));
        await using var db = NewContext();
        (await db.TimesheetEntries.AsNoTracking().SingleAsync(x => x.Id == e.Id)).Hours
            .Should().Be(decimal.Parse(hours, System.Globalization.CultureInfo.InvariantCulture));
    }

    [Theory]
    [InlineData("0.001")]
    [InlineData("0.005")]
    [InlineData("8.123")]
    [InlineData("-0.01")]
    [InlineData("24.001")]
    [InlineData("100")]
    [InlineData("-24")]
    public async Task QA_Hours_InvalidValues_RejectedAndNothingPersisted(string hours)
    {
        Ctx c = await ArrangeAsync();
        decimal h = decimal.Parse(hours, System.Globalization.CultureInfo.InvariantCulture);
        await using var db = NewContext();
        await ShouldThrow<InvalidTimesheetException>(() =>
            new TimesheetService(db).AddOrUpdateEntryAsync(c.Sheet.Id, c.Project.Id, null, Week, h, null));
        await using var verify = NewContext();
        (await verify.TimesheetEntries.CountAsync(x => x.TimesheetId == c.Sheet.Id)).Should().Be(0);
    }

    [Fact]
    public async Task QA_Notes_Length1000Accepted_1001Rejected()
    {
        Ctx c = await ArrangeAsync();
        await AddAsync(c, 0, 1m, notes: new string('n', 1000));
        await using var db = NewContext();
        await ShouldThrow<InvalidTimesheetException>(() =>
            new TimesheetService(db).AddOrUpdateEntryAsync(c.Sheet.Id, c.Project.Id, null, Week.AddDays(1), 1m, new string('n', 1001)));
    }

    [Fact]
    public async Task QA_Notes_UpdateToNull_ClearsNotes()
    {
        Ctx c = await ArrangeAsync();
        TimesheetEntry first = await AddAsync(c, 0, 2m, notes: "hello");
        TimesheetEntry second = await AddAsync(c, 0, 3m, notes: null);
        second.Id.Should().Be(first.Id);
        await using var db = NewContext();
        TimesheetEntry stored = await db.TimesheetEntries.AsNoTracking().SingleAsync(x => x.Id == first.Id);
        stored.Notes.Should().BeNull();
        stored.Hours.Should().Be(3m);
    }

    // ---------- Date window ----------

    [Fact]
    public async Task QA_WorkDate_SundayOfWeekAccepted_NextMondayRejected()
    {
        Ctx c = await ArrangeAsync();
        await AddAsync(c, 6, 1m); // Sunday inclusive
        await using var db = NewContext();
        await ShouldThrow<InvalidTimesheetException>(() =>
            new TimesheetService(db).AddOrUpdateEntryAsync(c.Sheet.Id, c.Project.Id, null, Week.AddDays(7), 1m, null));
    }

    // ---------- Assignment rule ----------

    [Fact]
    public async Task QA_Assignment_BoundaryDays_InclusiveStartAndEnd()
    {
        DateOnly wed = Week.AddDays(2), fri = Week.AddDays(4);
        Ctx c = await ArrangeAsync(assignStart: wed, assignEnd: fri);
        await AddAsync(c, 2, 1m); // start day ok
        await AddAsync(c, 4, 1m); // end day ok
        await using var db = NewContext();
        var svc = new TimesheetService(db);
        await ShouldThrow<ProjectAssignmentRequiredException>(() => svc.AddOrUpdateEntryAsync(c.Sheet.Id, c.Project.Id, null, Week.AddDays(1), 1m, null)); // day before start
        await ShouldThrow<ProjectAssignmentRequiredException>(() => svc.AddOrUpdateEntryAsync(c.Sheet.Id, c.Project.Id, null, Week.AddDays(5), 1m, null)); // day after end
    }

    [Fact]
    public async Task QA_Assignment_BelongsToAnotherEmployee_NotSufficient()
    {
        Ctx c = await ArrangeAsync();
        Employee other = await _data.AddEmployeeAsync();
        Project onlyOther = await AddProjectAsync(c.Manager.Id);
        await AssignAsync(onlyOther.Id, other.Id, new DateOnly(2025, 1, 1));
        await using var db = NewContext();
        await ShouldThrow<ProjectAssignmentRequiredException>(() =>
            new TimesheetService(db).AddOrUpdateEntryAsync(c.Sheet.Id, onlyOther.Id, null, Week, 1m, null));
    }

    [Fact]
    public async Task QA_Project_Unknown_NotFound()
    {
        Ctx c = await ArrangeAsync();
        await using var db = NewContext();
        await ShouldThrow<EntityNotFoundException>(() =>
            new TimesheetService(db).AddOrUpdateEntryAsync(c.Sheet.Id, Guid.NewGuid(), null, Week, 1m, null));
    }

    [Fact]
    public async Task QA_Task_Unknown_Rejected_AndSheetUnknown_NotFound()
    {
        Ctx c = await ArrangeAsync();
        await using var db = NewContext();
        var svc = new TimesheetService(db);
        await ShouldThrow<InvalidTimesheetException>(() => svc.AddOrUpdateEntryAsync(c.Sheet.Id, c.Project.Id, Guid.NewGuid(), Week, 1m, null));
        await ShouldThrow<EntityNotFoundException>(() => svc.AddOrUpdateEntryAsync(Guid.NewGuid(), c.Project.Id, null, Week, 1m, null));
        await ShouldThrow<EntityNotFoundException>(() => svc.SubmitAsync(Guid.NewGuid()));
        await ShouldThrow<EntityNotFoundException>(() => svc.ApproveAsync(Guid.NewGuid(), c.Manager.Id));
        await ShouldThrow<EntityNotFoundException>(() => svc.RejectAsync(Guid.NewGuid(), c.Manager.Id, "x"));
    }

    // ---------- Daily cap ----------

    [Fact]
    public async Task QA_DailyCap_AcrossProjects_Enforced_AndDaysAreIndependent()
    {
        Ctx c = await ArrangeAsync();
        Project second = await AddProjectAsync(c.Manager.Id);
        await AssignAsync(second.Id, c.Owner.Id, new DateOnly(2025, 1, 1));
        await AddAsync(c, 0, 20m);
        await using (var db = NewContext())
        {
            await ShouldThrow<DailyHoursExceededException>(() =>
                new TimesheetService(db).AddOrUpdateEntryAsync(c.Sheet.Id, second.Id, null, Week, 4.01m, null));
        }
        await AddAsync(c, 0, 4m, projectId: second.Id); // exactly 24
        await AddAsync(c, 1, 24m);                       // other day unaffected
    }

    [Fact]
    public async Task QA_DailyCap_UpdateLoweringHours_AndFailedUpdateKeepsOldValue()
    {
        Ctx c = await ArrangeAsync();
        ProjectTask t = await AddTaskAsync(c.Project.Id);
        TimesheetEntry big = await AddAsync(c, 0, 20m);
        await AddAsync(c, 0, 4m, t.Id);
        await using (var db = NewContext())
        {
            await ShouldThrow<DailyHoursExceededException>(() =>
                new TimesheetService(db).AddOrUpdateEntryAsync(c.Sheet.Id, c.Project.Id, null, Week, 20.01m, null));
        }
        await using (var db = NewContext())
        {
            (await db.TimesheetEntries.AsNoTracking().SingleAsync(x => x.Id == big.Id)).Hours.Should().Be(20m);
        }
        await AddAsync(c, 0, 1m); // lower it
        await AddAsync(c, 0, 23m, t.Id); // now 1 + 23 = 24
    }

    [Fact]
    public async Task QA_DailyCap_Concurrent_NeverExceeds24()
    {
        Ctx c = await ArrangeAsync();
        var tasks = new List<ProjectTask>();
        for (int i = 0; i < 4; i++) tasks.Add(await AddTaskAsync(c.Project.Id));

        Task<Exception?>[] calls = tasks.Select(async t =>
        {
            try
            {
                await AddAsync(c, 3, 10m, t.Id);
                return (Exception?)null;
            }
            catch (Exception ex) { return ex; }
        }).ToArray();
        Exception?[] results = await Task.WhenAll(calls);

        await using var verify = NewContext();
        decimal total = await verify.TimesheetEntries.Where(e => e.TimesheetId == c.Sheet.Id).SumAsync(e => e.Hours);
        total.Should().BeLessThanOrEqualTo(24m);
        results.Count(r => r is null).Should().BeGreaterThanOrEqualTo(1);
        results.Where(r => r is not null).Should().OnlyContain(r => r is DailyHoursExceededException || r is ConcurrencyRetryExhaustedException,
            "losers must fail with a domain error, not a raw DB error");
    }

    [Fact]
    public async Task QA_ConcurrentSameKey_DoesNotCreateDuplicateEntries()
    {
        Ctx c = await ArrangeAsync();
        Task<Exception?>[] calls = Enumerable.Range(1, 5).Select(async i =>
        {
            try { await AddAsync(c, 2, i, null); return (Exception?)null; }
            catch (Exception ex) { return ex; }
        }).ToArray();
        Exception?[] results = await Task.WhenAll(calls);

        await using var verify = NewContext();
        (await verify.TimesheetEntries.CountAsync(e => e.TimesheetId == c.Sheet.Id && e.WorkDate == Week.AddDays(2)))
            .Should().Be(1, "same project/task/day must be a single entry. Errors: " + string.Join("; ", results.Where(r => r is not null).Select(r => r!.GetType().Name)));
    }

    // ---------- Remove ----------

    [Fact]
    public async Task QA_RemoveEntry_UnknownOrForeignSheet_NotFound_AndTwiceFails()
    {
        Ctx a = await ArrangeAsync();
        Ctx b = await ArrangeAsync();
        TimesheetEntry ea = await AddAsync(a, 0, 1m);
        await using (var db = NewContext())
        {
            await ShouldThrow<EntityNotFoundException>(() => new TimesheetService(db).RemoveEntryAsync(b.Sheet.Id, ea.Id));
            await ShouldThrow<EntityNotFoundException>(() => new TimesheetService(db).RemoveEntryAsync(a.Sheet.Id, Guid.NewGuid()));
        }
        await using (var db = NewContext())
        {
            await new TimesheetService(db).RemoveEntryAsync(a.Sheet.Id, ea.Id);
        }
        await using (var db = NewContext())
        {
            await ShouldThrow<EntityNotFoundException>(() => new TimesheetService(db).RemoveEntryAsync(a.Sheet.Id, ea.Id));
        }
        await using var verify = NewContext();
        (await verify.TimesheetEntries.AnyAsync(x => x.Id == ea.Id)).Should().BeFalse();
    }

    [Fact]
    public async Task QA_RemoveLastEntry_ThenSubmit_Refused()
    {
        Ctx c = await ArrangeAsync();
        TimesheetEntry e = await AddAsync(c, 0, 1m);
        await using (var db = NewContext()) await new TimesheetService(db).RemoveEntryAsync(c.Sheet.Id, e.Id);
        await using var db2 = NewContext();
        await ShouldThrow<InvalidTimesheetException>(() => new TimesheetService(db2).SubmitAsync(c.Sheet.Id));
        (await ReloadAsync(c.Sheet.Id)).Status.Should().Be(TimesheetStatus.Draft);
    }

    // ---------- State machine ----------

    [Fact]
    public async Task QA_Submit_Twice_And_SubmitApproved_Refused()
    {
        Ctx c = await ArrangeAsync();
        await AddAsync(c, 0, 8m);
        await SubmitAsync(c.Sheet.Id);
        await using (var db = NewContext())
        {
            await ShouldThrow<InvalidStateTransitionException>(() => new TimesheetService(db).SubmitAsync(c.Sheet.Id));
        }
        await using (var db = NewContext()) await new TimesheetService(db).ApproveAsync(c.Sheet.Id, c.Manager.Id);
        await using (var db = NewContext())
        {
            await ShouldThrow<InvalidStateTransitionException>(() => new TimesheetService(db).SubmitAsync(c.Sheet.Id));
        }
        (await ReloadAsync(c.Sheet.Id)).Status.Should().Be(TimesheetStatus.Approved);
    }

    [Fact]
    public async Task QA_Approved_IsFrozen_AllMutationsRefused_RejectRefused()
    {
        Ctx c = await ArrangeAsync();
        TimesheetEntry e = await AddAsync(c, 0, 8m);
        await SubmitAsync(c.Sheet.Id);
        await using (var db = NewContext()) await new TimesheetService(db).ApproveAsync(c.Sheet.Id, c.Manager.Id);

        await using var db2 = NewContext();
        var svc = new TimesheetService(db2);
        await ShouldThrow<InvalidStateTransitionException>(() => svc.AddOrUpdateEntryAsync(c.Sheet.Id, c.Project.Id, null, Week, 9m, null));
        await ShouldThrow<InvalidStateTransitionException>(() => svc.RemoveEntryAsync(c.Sheet.Id, e.Id));
        await ShouldThrow<InvalidStateTransitionException>(() => svc.ApproveAsync(c.Sheet.Id, c.Manager.Id));
        await ShouldThrow<InvalidStateTransitionException>(() => svc.RejectAsync(c.Sheet.Id, c.Manager.Id, "too late"));

        Timesheet stored = await ReloadAsync(c.Sheet.Id);
        stored.RejectedById.Should().BeNull();
        stored.RejectionReason.Should().BeNull();
        await using var verify = NewContext();
        (await verify.TimesheetEntries.AsNoTracking().SingleAsync(x => x.Id == e.Id)).Hours.Should().Be(8m);
    }

    [Fact]
    public async Task QA_Draft_CannotBeApprovedOrRejected()
    {
        Ctx c = await ArrangeAsync();
        await AddAsync(c, 0, 1m);
        await using var db = NewContext();
        var svc = new TimesheetService(db);
        await ShouldThrow<InvalidStateTransitionException>(() => svc.ApproveAsync(c.Sheet.Id, c.Manager.Id));
        await ShouldThrow<InvalidStateTransitionException>(() => svc.RejectAsync(c.Sheet.Id, c.Manager.Id, "r"));
    }

    [Fact]
    public async Task QA_Rejected_CannotBeApprovedOrRejectedAgain_UntilResubmitted()
    {
        Ctx c = await ArrangeAsync();
        await AddAsync(c, 0, 1m);
        await SubmitAsync(c.Sheet.Id);
        await using (var db = NewContext()) await new TimesheetService(db).RejectAsync(c.Sheet.Id, c.Manager.Id, "fix");
        await using var db2 = NewContext();
        var svc = new TimesheetService(db2);
        await ShouldThrow<InvalidStateTransitionException>(() => svc.ApproveAsync(c.Sheet.Id, c.Manager.Id));
        await ShouldThrow<InvalidStateTransitionException>(() => svc.RejectAsync(c.Sheet.Id, c.Manager.Id, "again"));
    }

    [Fact]
    public async Task QA_Resubmit_ClearsRejectionFields_AndCanThenBeApproved_ByDifferentApprover()
    {
        Ctx c = await ArrangeAsync();
        Employee second = await _data.AddEmployeeAsync();
        await AddAsync(c, 0, 1m);
        await SubmitAsync(c.Sheet.Id);
        await using (var db = NewContext()) await new TimesheetService(db).RejectAsync(c.Sheet.Id, c.Manager.Id, "fix it");
        Timesheet rejected = await ReloadAsync(c.Sheet.Id);
        rejected.RejectedById.Should().Be(c.Manager.Id);

        await SubmitAsync(c.Sheet.Id);
        Timesheet resub = await ReloadAsync(c.Sheet.Id);
        resub.Status.Should().Be(TimesheetStatus.Submitted);
        resub.RejectedById.Should().BeNull();
        resub.RejectionReason.Should().BeNull();
        resub.ApprovedById.Should().BeNull();
        resub.SubmittedAt.Should().BeOnOrAfter(rejected.SubmittedAt!.Value);

        await using (var db = NewContext()) await new TimesheetService(db).ApproveAsync(c.Sheet.Id, second.Id);
        Timesheet done = await ReloadAsync(c.Sheet.Id);
        done.Status.Should().Be(TimesheetStatus.Approved);
        done.ApprovedById.Should().Be(second.Id);
        done.RejectedById.Should().BeNull();
    }

    [Fact]
    public async Task QA_Reject_EditThenRemoveAll_ResubmitRefused_StaysRejected()
    {
        Ctx c = await ArrangeAsync();
        TimesheetEntry e = await AddAsync(c, 0, 1m);
        await SubmitAsync(c.Sheet.Id);
        await using (var db = NewContext()) await new TimesheetService(db).RejectAsync(c.Sheet.Id, c.Manager.Id, "no");
        await using (var db = NewContext()) await new TimesheetService(db).RemoveEntryAsync(c.Sheet.Id, e.Id);
        await using var db2 = NewContext();
        await ShouldThrow<InvalidTimesheetException>(() => new TimesheetService(db2).SubmitAsync(c.Sheet.Id));
        Timesheet stored = await ReloadAsync(c.Sheet.Id);
        stored.Status.Should().Be(TimesheetStatus.Rejected);
        stored.RejectionReason.Should().Be("no", "failed resubmit must roll back and keep rejection info");
    }

    // ---------- Review rules ----------

    [Fact]
    public async Task QA_SelfReject_Refused_AndSheetUnchanged()
    {
        Ctx c = await ArrangeAsync();
        await AddAsync(c, 0, 1m);
        await SubmitAsync(c.Sheet.Id);
        await using var db = NewContext();
        await ShouldThrow<SelfApprovalNotAllowedException>(() => new TimesheetService(db).RejectAsync(c.Sheet.Id, c.Owner.Id, "self"));
        Timesheet stored = await ReloadAsync(c.Sheet.Id);
        stored.Status.Should().Be(TimesheetStatus.Submitted);
        stored.RejectedById.Should().BeNull();
    }

    [Theory]
    [InlineData(EmployeeStatus.Terminated)]
    [InlineData(EmployeeStatus.OnLeave)]
    public async Task QA_NonActiveApprover_Refused_ForApproveAndReject(EmployeeStatus status)
    {
        Ctx c = await ArrangeAsync();
        Employee approver = await _data.AddEmployeeAsync(status: status);
        await AddAsync(c, 0, 1m);
        await SubmitAsync(c.Sheet.Id);
        await using var db = NewContext();
        var svc = new TimesheetService(db);
        await ShouldThrow<EmployeeNotActiveException>(() => svc.ApproveAsync(c.Sheet.Id, approver.Id));
        await ShouldThrow<EmployeeNotActiveException>(() => svc.RejectAsync(c.Sheet.Id, approver.Id, "x"));
        (await ReloadAsync(c.Sheet.Id)).Status.Should().Be(TimesheetStatus.Submitted);
    }

    [Fact]
    public async Task QA_Reject_Reason_Length1000Ok_1001Rejected_AndStoredVerbatim()
    {
        Ctx c = await ArrangeAsync();
        await AddAsync(c, 0, 1m);
        await SubmitAsync(c.Sheet.Id);
        await using (var db = NewContext())
        {
            await ShouldThrow<InvalidTimesheetException>(() => new TimesheetService(db).RejectAsync(c.Sheet.Id, c.Manager.Id, new string('r', 1001)));
            await ShouldThrow<InvalidTimesheetException>(() => new TimesheetService(db).RejectAsync(c.Sheet.Id, c.Manager.Id, null!));
            await ShouldThrow<InvalidTimesheetException>(() => new TimesheetService(db).RejectAsync(c.Sheet.Id, c.Manager.Id, ""));
        }
        (await ReloadAsync(c.Sheet.Id)).Status.Should().Be(TimesheetStatus.Submitted);
        await using (var db = NewContext()) await new TimesheetService(db).RejectAsync(c.Sheet.Id, c.Manager.Id, new string('r', 1000));
        (await ReloadAsync(c.Sheet.Id)).RejectionReason!.Length.Should().Be(1000);
    }

    [Fact]
    public async Task QA_ApproverStateCheckedBeforeSelfApproval_OnDraft()
    {
        // Characterization of validation order: a Draft sheet reviewed by its owner reports the state error.
        Ctx c = await ArrangeAsync();
        await using var db = NewContext();
        await ShouldThrow<InvalidStateTransitionException>(() => new TimesheetService(db).ApproveAsync(c.Sheet.Id, c.Owner.Id));
    }

    // ---------- Concurrency ----------

    [Fact]
    public async Task QA_ConcurrentApproveVsReject_ExactlyOneWins_AndStateIsConsistent()
    {
        for (int round = 0; round < 3; round++)
        {
            Ctx c = await ArrangeAsync();
            Employee m2 = await _data.AddEmployeeAsync();
            await AddAsync(c, 0, 8m);
            await SubmitAsync(c.Sheet.Id);

            Task<Exception?> approve = Task.Run(async () =>
            {
                try { await using var db = NewContext(); await new TimesheetService(db).ApproveAsync(c.Sheet.Id, c.Manager.Id); return (Exception?)null; }
                catch (Exception ex) { return ex; }
            });
            Task<Exception?> reject = Task.Run(async () =>
            {
                try { await using var db = NewContext(); await new TimesheetService(db).RejectAsync(c.Sheet.Id, m2.Id, "conflict"); return (Exception?)null; }
                catch (Exception ex) { return ex; }
            });
            Exception?[] r = await Task.WhenAll(approve, reject);

            r.Count(x => x is null).Should().Be(1, "exactly one review may win; errors: " + string.Join(" | ", r.Select(x => x?.GetType().Name ?? "ok")));
            r.Single(x => x is not null).Should().BeOfType<InvalidStateTransitionException>();

            Timesheet s = await ReloadAsync(c.Sheet.Id);
            if (r[0] is null)
            {
                s.Status.Should().Be(TimesheetStatus.Approved);
                s.ApprovedById.Should().Be(c.Manager.Id);
                s.RejectedById.Should().BeNull();
                s.RejectionReason.Should().BeNull();
            }
            else
            {
                s.Status.Should().Be(TimesheetStatus.Rejected);
                s.RejectedById.Should().Be(m2.Id);
                s.ApprovedById.Should().BeNull();
            }
        }
    }

    [Fact]
    public async Task QA_ConcurrentDoubleApprove_OneSucceeds_OtherGetsStateError()
    {
        Ctx c = await ArrangeAsync();
        Employee m2 = await _data.AddEmployeeAsync();
        await AddAsync(c, 0, 8m);
        await SubmitAsync(c.Sheet.Id);
        Task<Exception?> Run(Guid approver) => Task.Run(async () =>
        {
            try { await using var db = NewContext(); await new TimesheetService(db).ApproveAsync(c.Sheet.Id, approver); return (Exception?)null; }
            catch (Exception ex) { return ex; }
        });
        Exception?[] r = await Task.WhenAll(Run(c.Manager.Id), Run(m2.Id));
        r.Count(x => x is null).Should().Be(1);
        r.Single(x => x is not null).Should().BeOfType<InvalidStateTransitionException>();
        Timesheet s = await ReloadAsync(c.Sheet.Id);
        new[] { c.Manager.Id, m2.Id }.Should().Contain(s.ApprovedById!.Value);
    }

    [Fact]
    public async Task QA_ConcurrentSubmitVsAddEntry_NoEntryLostOrAddedAfterLock_AndNoRawDbError()
    {
        Ctx c = await ArrangeAsync();
        await AddAsync(c, 0, 1m);
        Task<Exception?> submit = Task.Run(async () =>
        {
            try { await SubmitAsync(c.Sheet.Id); return (Exception?)null; } catch (Exception ex) { return ex; }
        });
        Task<Exception?> add = Task.Run(async () =>
        {
            try { await AddAsync(c, 1, 2m); return (Exception?)null; } catch (Exception ex) { return ex; }
        });
        Exception?[] r = await Task.WhenAll(submit, add);
        r.Count(x => x is not null && x is not InvalidStateTransitionException && x is not ConcurrencyRetryExhaustedException).Should().Be(0);
        r[0].Should().BeNull("submit has an entry already and must succeed");
        (await ReloadAsync(c.Sheet.Id)).Status.Should().Be(TimesheetStatus.Submitted);
        await using var verify = NewContext();
        int count = await verify.TimesheetEntries.CountAsync(e => e.TimesheetId == c.Sheet.Id);
        count.Should().Be(r[1] is null ? 2 : 1);
    }

    // ---------- Summary ----------

    [Fact]
    public async Task QA_WeeklySummary_EmptySheet_IsZero_AndSumsDecimalsExactly()
    {
        Ctx c = await ArrangeAsync();
        await using (var db = NewContext())
        {
            TimesheetWeeklySummary empty = await new TimesheetService(db).GetWeeklySummaryAsync(c.Sheet.Id);
            empty.TotalHours.Should().Be(0m);
            empty.HoursByProject.Should().BeEmpty();
        }
        ProjectTask t = await AddTaskAsync(c.Project.Id);
        await AddAsync(c, 0, 0.1m);
        await AddAsync(c, 0, 0.2m, t.Id);
        await AddAsync(c, 1, 0.01m);
        await using var db2 = NewContext();
        TimesheetWeeklySummary s = await new TimesheetService(db2).GetWeeklySummaryAsync(c.Sheet.Id);
        s.TotalHours.Should().Be(0.31m);
        s.HoursByProject.Should().ContainSingle().Which.Hours.Should().Be(0.31m);
    }

    // ---------- Database constraints ----------

    [Theory]
    [InlineData("24.01")]
    [InlineData("-1")]
    [InlineData("99.99")]
    public async Task QA_Database_RejectsOutOfRangeHours(string hours)
    {
        Ctx c = await ArrangeAsync();
        await using var db = NewContext();
        db.TimesheetEntries.Add(new TimesheetEntry
        {
            TimesheetId = c.Sheet.Id, ProjectId = c.Project.Id, WorkDate = Week,
            Hours = decimal.Parse(hours, System.Globalization.CultureInfo.InvariantCulture),
        });
        var ex = await ((Func<Task>)(() => db.SaveChangesAsync())).Should().ThrowAsync<DbUpdateException>();
        AssertDbError(ex.Which, DbErrorKind.CheckViolation);
    }

    [Theory]
    [InlineData("0.01")]
    [InlineData("24")]
    public async Task QA_Database_AcceptsBoundaryHours(string hours)
    {
        Ctx c = await ArrangeAsync();
        await using var db = NewContext();
        db.TimesheetEntries.Add(new TimesheetEntry
        {
            TimesheetId = c.Sheet.Id, ProjectId = c.Project.Id, WorkDate = Week,
            Hours = decimal.Parse(hours, System.Globalization.CultureInfo.InvariantCulture),
        });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task QA_Database_DuplicateEmployeeWeek_UniqueViolation()
    {
        Ctx c = await ArrangeAsync();
        await using var db = NewContext();
        db.Timesheets.Add(new Timesheet { EmployeeId = c.Owner.Id, WeekStartDate = Week, Status = TimesheetStatus.Draft });
        var ex = await ((Func<Task>)(() => db.SaveChangesAsync())).Should().ThrowAsync<DbUpdateException>();
        AssertDbError(ex.Which, DbErrorKind.UniqueViolation);
    }

    [Fact]
    public async Task QA_Database_RejectedByMustReferenceEmployee()
    {
        Ctx c = await ArrangeAsync();
        await using var db = NewContext();
        Timesheet s = await db.Timesheets.SingleAsync(t => t.Id == c.Sheet.Id);
        s.RejectedById = Guid.NewGuid();
        var ex = await ((Func<Task>)(() => db.SaveChangesAsync())).Should().ThrowAsync<DbUpdateException>();
        AssertDbError(ex.Which, DbErrorKind.ForeignKeyViolation);
    }

    [Fact]
    public async Task QA_Database_EntryWithForeignTaskId_FkViolationForMissingTask()
    {
        Ctx c = await ArrangeAsync();
        await using var db = NewContext();
        db.TimesheetEntries.Add(new TimesheetEntry
        {
            TimesheetId = c.Sheet.Id, ProjectId = c.Project.Id, TaskId = Guid.NewGuid(), WorkDate = Week, Hours = 1m,
        });
        var ex = await ((Func<Task>)(() => db.SaveChangesAsync())).Should().ThrowAsync<DbUpdateException>();
        AssertDbError(ex.Which, DbErrorKind.ForeignKeyViolation);
    }
}
