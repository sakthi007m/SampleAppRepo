using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using PeopleHub.Api.Auth;
using PeopleHub.Api.Endpoints;
using Microsoft.Extensions.Options;
using PeopleHub.Data;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Modules.Attendance;
using PeopleHub.Data.Services;
using Xunit;

namespace PeopleHub.IntegrationTests;

public sealed class ModAttendanceCorrectionTests : DatabaseTestBase
{
    private sealed class FakeTime : TimeProvider
    {
        private DateTimeOffset _now;
        public FakeTime(DateTimeOffset now) => _now = now;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Set(DateTimeOffset now) => _now = now;
    }

    private readonly TestData _data;

    public ModAttendanceCorrectionTests(DatabaseFixture fixture) : base(fixture) => _data = new TestData(fixture);

    private static DateTimeOffset Utc(int y, int m, int d, int h, int min = 0) => new(y, m, d, h, min, 0, TimeSpan.Zero);

    private static AttendanceService Svc(PeopleHubDbContext db, FakeTime time) =>
        new(db, Options.Create(new AttendanceOptions()), time);

    private static readonly DateOnly Day = new(2025, 3, 5); // Wednesday

    [Fact]
    public async Task Approved_correction_updates_existing_record_and_keeps_history()
    {
        Employee emp = await _data.AddEmployeeAsync();
        Employee boss = await _data.AddEmployeeAsync();
        var time = new FakeTime(Utc(2025, 3, 5, 9));
        await using var db = NewContext();
        var svc = Svc(db, time);
        await svc.CheckInAsync(emp.Id);

        time.Set(Utc(2025, 3, 6, 9));
        AttendanceCorrectionDto request = await svc.RequestCorrectionAsync(
            new AttendanceCorrectionRequestInput(emp.Id, Day, null, Utc(2025, 3, 5, 17, 30), "Forgot to check out"));
        request.Status.Should().Be(AttendanceCorrectionStatus.Pending);
        request.AttendanceRecordId.Should().NotBeNull();

        AttendanceCorrectionDto approved = await svc.ApproveCorrectionAsync(request.Id, boss.Id, "ok");

        approved.Status.Should().Be(AttendanceCorrectionStatus.Approved);
        approved.ReviewerId.Should().Be(boss.Id);
        approved.ReviewedAt.Should().NotBeNull();
        AttendanceDayDto day = (await svc.GetDailyAsync(emp.Id, Day))!;
        day.IsOpen.Should().BeFalse();
        day.WorkingHours.Should().Be(8.5m);
        (await svc.GetCorrectionsAsync(emp.Id, null, 1, 10)).TotalCount.Should().Be(1);
    }

    [Fact]
    public async Task Approval_creates_a_record_when_none_exists()
    {
        Employee emp = await _data.AddEmployeeAsync();
        Employee boss = await _data.AddEmployeeAsync();
        await using var db = NewContext();
        var svc = Svc(db, new FakeTime(Utc(2025, 3, 6, 9)));
        AttendanceCorrectionDto request = await svc.RequestCorrectionAsync(
            new AttendanceCorrectionRequestInput(emp.Id, Day, Utc(2025, 3, 5, 9), Utc(2025, 3, 5, 17), "Was offline"));
        request.AttendanceRecordId.Should().BeNull();

        AttendanceCorrectionDto approved = await svc.ApproveCorrectionAsync(request.Id, boss.Id, null);

        approved.AttendanceRecordId.Should().NotBeNull();
        (await svc.GetDailyAsync(emp.Id, Day))!.WorkingHours.Should().Be(8m);
    }

    [Fact]
    public async Task Reject_requires_note_and_leaves_record_unchanged()
    {
        Employee emp = await _data.AddEmployeeAsync();
        Employee boss = await _data.AddEmployeeAsync();
        await using var db = NewContext();
        var svc = Svc(db, new FakeTime(Utc(2025, 3, 6, 9)));
        AttendanceCorrectionDto request = await svc.RequestCorrectionAsync(
            new AttendanceCorrectionRequestInput(emp.Id, Day, Utc(2025, 3, 5, 9), null, "Late"));

        await ((Func<Task>)(() => svc.RejectCorrectionAsync(request.Id, boss.Id, " "))).Should().ThrowAsync<InvalidAttendanceException>();
        AttendanceCorrectionDto rejected = await svc.RejectCorrectionAsync(request.Id, boss.Id, "No evidence");

        rejected.Status.Should().Be(AttendanceCorrectionStatus.Rejected);
        rejected.ReviewNote.Should().Be("No evidence");
        (await svc.GetDailyAsync(emp.Id, Day)).Should().BeNull();
        await ((Func<Task>)(() => svc.ApproveCorrectionAsync(request.Id, boss.Id, null))).Should().ThrowAsync<InvalidStateTransitionException>();
    }

    [Fact]
    public async Task Requester_cannot_review_own_correction_and_validation_applies()
    {
        Employee emp = await _data.AddEmployeeAsync();
        await using var db = NewContext();
        var svc = Svc(db, new FakeTime(Utc(2025, 3, 6, 9)));
        AttendanceCorrectionDto request = await svc.RequestCorrectionAsync(
            new AttendanceCorrectionRequestInput(emp.Id, Day, Utc(2025, 3, 5, 9), null, "x"));

        await ((Func<Task>)(() => svc.ApproveCorrectionAsync(request.Id, emp.Id, null))).Should().ThrowAsync<CorrectionSelfReviewNotAllowedException>();
        await ((Func<Task>)(() => svc.RequestCorrectionAsync(new AttendanceCorrectionRequestInput(emp.Id, Day, Utc(2025, 3, 5, 9), null, "dup"))))
            .Should().ThrowAsync<InvalidStateTransitionException>();
        await ((Func<Task>)(() => svc.RequestCorrectionAsync(new AttendanceCorrectionRequestInput(emp.Id, Day.AddDays(10), Utc(2025, 3, 15, 9), null, "future"))))
            .Should().ThrowAsync<InvalidAttendanceException>();
        await ((Func<Task>)(() => svc.RequestCorrectionAsync(new AttendanceCorrectionRequestInput(emp.Id, Day.AddDays(-1), null, null, "none"))))
            .Should().ThrowAsync<InvalidAttendanceException>();
    }

    [Fact]
    public async Task Concurrent_approvals_apply_once()
    {
        Employee emp = await _data.AddEmployeeAsync();
        Employee boss = await _data.AddEmployeeAsync();
        var time = new FakeTime(Utc(2025, 3, 6, 9));
        AttendanceCorrectionDto request;
        await using (var db = NewContext())
        {
            request = await Svc(db, time).RequestCorrectionAsync(
                new AttendanceCorrectionRequestInput(emp.Id, Day, Utc(2025, 3, 5, 9), Utc(2025, 3, 5, 17), "x"));
        }

        async Task<Exception?> TryAsync()
        {
            await using var db = NewContext();
            try { await Svc(db, time).ApproveCorrectionAsync(request.Id, boss.Id, null); return null; }
            catch (Exception ex) { return ex; }
        }

        Exception?[] results = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(TryAsync)));

        results.Count(r => r is null).Should().Be(1);
        await using var verify = NewContext();
        verify.Attendance.Count(a => a.EmployeeId == emp.Id).Should().Be(1);
    }

    [Fact]
    public async Task Direct_correction_writes_an_approved_correction_row()
    {
        Employee emp = await _data.AddEmployeeAsync();
        Employee boss = await _data.AddEmployeeAsync();
        var time = new FakeTime(Utc(2025, 3, 5, 9));
        await using var db = NewContext();
        var svc = Svc(db, time);
        AttendanceDayDto open = await svc.CheckInAsync(emp.Id);

        await svc.CorrectAsync(open.Id, new AttendanceCorrection(null, Utc(2025, 3, 5, 18), null, "Manager fix", boss.Id));

        PagedResult<AttendanceCorrectionDto> history = await svc.GetCorrectionsAsync(emp.Id, AttendanceCorrectionStatus.Approved, 1, 10);
        history.Items.Should().ContainSingle(c => c.ReviewerId == boss.Id && c.AttendanceRecordId == open.Id && c.Reason == "Manager fix");
    }

    [Fact]
    public async Task Holiday_crud_enforces_unique_date_and_year_filter()
    {
        await using var db = NewContext();
        var holidays = new HolidayService(db);
        HolidayDto created = await holidays.CreateAsync(new HolidayInput(new DateOnly(2025, 12, 25), " Christmas ", null));
        await holidays.CreateAsync(new HolidayInput(new DateOnly(2026, 1, 1), "New Year", "HQ"));

        created.Name.Should().Be("Christmas");
        await ((Func<Task>)(() => holidays.CreateAsync(new HolidayInput(new DateOnly(2025, 12, 25), "Dup", null)))).Should().ThrowAsync<DuplicateHolidayException>();
        (await holidays.ListAsync(2025)).Should().ContainSingle();
        (await holidays.ListAsync(null)).Should().HaveCount(2);

        HolidayDto updated = await holidays.UpdateAsync(created.Id, new HolidayInput(new DateOnly(2025, 12, 24), "Xmas Eve", null));
        updated.Date.Should().Be(new DateOnly(2025, 12, 24));
        await ((Func<Task>)(() => holidays.UpdateAsync(created.Id, new HolidayInput(new DateOnly(2026, 1, 1), "Clash", null)))).Should().ThrowAsync<DuplicateHolidayException>();
        await holidays.DeleteAsync(created.Id);
        await ((Func<Task>)(() => holidays.GetAsync(created.Id))).Should().ThrowAsync<EntityNotFoundException>();
    }

    [Fact]
    public async Task Holiday_hours_count_as_overtime()
    {
        Employee emp = await _data.AddEmployeeAsync();
        await using var db = NewContext();
        await new HolidayService(db).CreateAsync(new HolidayInput(Day, "Founders Day", null));
        var time = new FakeTime(Utc(2025, 3, 5, 9)); // Wednesday, a holiday
        var svc = Svc(db, time);
        await svc.CheckInAsync(emp.Id);
        time.Set(Utc(2025, 3, 5, 14));

        AttendanceDayDto day = await svc.CheckOutAsync(emp.Id);

        day.IsHoliday.Should().BeTrue();
        day.IsWeekend.Should().BeFalse();
        day.OvertimeHours.Should().Be(5m);
        (await svc.GetMonthlySummaryAsync(emp.Id, 2025, 3)).HolidaysWorked.Should().Be(1);
    }

    [Fact]
    public void Leave_working_days_exclude_holidays()
    {
        var holidays = new HashSet<DateOnly> { new(2025, 3, 5), new(2025, 3, 8) }; // Wed holiday, Sat already weekend
        LeaveDayAllocator.CountWorkingDays(new DateOnly(2025, 3, 3), new DateOnly(2025, 3, 7)).Should().Be(5);
        LeaveDayAllocator.CountWorkingDays(new DateOnly(2025, 3, 3), new DateOnly(2025, 3, 7), holidays).Should().Be(4);
        LeaveDayAllocator.Allocate(new DateOnly(2025, 12, 29), new DateOnly(2026, 1, 2), 3m, new HashSet<DateOnly> { new(2026, 1, 1), new(2026, 1, 2) })
            .Should().Equal((2025, 3m));
    }

    [Fact]
    public async Task Leave_request_spanning_a_holiday_counts_fewer_days_and_rejects_all_holiday_ranges()
    {
        Employee emp = await _data.AddEmployeeAsync();
        Employee boss = await _data.AddEmployeeAsync();
        LeaveType type = await _data.AddLeaveTypeAsync();
        await _data.AddBalanceAsync(emp.Id, type.Id, 2025, 10m);
        await using var db = NewContext();
        await new HolidayService(db).CreateAsync(new HolidayInput(new DateOnly(2025, 3, 5), "Holiday", null));
        var leave = new LeaveService(db);

        LeaveRequest request = await leave.RequestAsync(emp.Id, type.Id, new DateOnly(2025, 3, 3), new DateOnly(2025, 3, 7), null);
        request.Days.Should().Be(4m);

        LeaveRequest approved = await leave.ApproveAsync(request.Id, boss.Id);
        await using var verify = NewContext();
        verify.LeaveBalances.Single(b => b.EmployeeId == emp.Id).Used.Should().Be(4m);

        Func<Task> onlyHoliday = () => leave.RequestAsync(emp.Id, type.Id, new DateOnly(2025, 3, 5), new DateOnly(2025, 3, 5), null);
        await onlyHoliday.Should().ThrowAsync<InvalidLeaveRequestException>();
        approved.Status.Should().Be(LeaveRequestStatus.Approved);
    }

    [Fact]
    public async Task Cross_year_leave_split_ignores_holiday_days()
    {
        Employee emp = await _data.AddEmployeeAsync();
        Employee boss = await _data.AddEmployeeAsync();
        LeaveType type = await _data.AddLeaveTypeAsync();
        await _data.AddBalanceAsync(emp.Id, type.Id, 2025, 10m);
        await _data.AddBalanceAsync(emp.Id, type.Id, 2026, 10m);
        await using var db = NewContext();
        var holidays = new HolidayService(db);
        await holidays.CreateAsync(new HolidayInput(new DateOnly(2026, 1, 1), "New Year", null));
        await holidays.CreateAsync(new HolidayInput(new DateOnly(2026, 1, 2), "Bridge", null));
        var leave = new LeaveService(db);

        // Mon 29 Dec 2025 - Fri 2 Jan 2026: 3 days in 2025, the 2026 days are holidays.
        LeaveRequest request = await leave.RequestAsync(emp.Id, type.Id, new DateOnly(2025, 12, 29), new DateOnly(2026, 1, 2), null);
        request.Days.Should().Be(3m);
        await leave.ApproveAsync(request.Id, boss.Id);

        await using var verify = NewContext();
        verify.LeaveBalances.Single(b => b.Year == 2025 && b.EmployeeId == emp.Id).Used.Should().Be(3m);
        verify.LeaveBalances.Single(b => b.Year == 2026 && b.EmployeeId == emp.Id).Used.Should().Be(0m);
    }

    private static DefaultHttpContext Http(bool authEnabled, Guid? claimEmployee)
    {
        var services = new ServiceCollection().AddSingleton(new AuthOptions { Enabled = authEnabled }).BuildServiceProvider();
        var http = new DefaultHttpContext { RequestServices = services };
        if (claimEmployee is Guid id)
        {
            http.User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("employee_id", id.ToString()) }, "test"));
        }
        return http;
    }

    [Fact]
    public void Reviewer_comes_from_claim_and_mismatching_body_is_refused()
    {
        Guid me = Guid.NewGuid();
        Guid other = Guid.NewGuid();

        AttendanceReviewer.Resolve(Http(true, me), null).Should().Be(me);
        AttendanceReviewer.Resolve(Http(true, me), me).Should().Be(me);
        ((Action)(() => AttendanceReviewer.Resolve(Http(true, me), other))).Should().Throw<UnauthorizedAccessException>();
    }

    [Fact]
    public void Without_claim_body_is_used_only_when_auth_is_disabled()
    {
        Guid body = Guid.NewGuid();

        AttendanceReviewer.Resolve(Http(false, null), body).Should().Be(body);
        ((Action)(() => AttendanceReviewer.Resolve(Http(true, null), body))).Should().Throw<UnauthorizedAccessException>();
        ((Action)(() => AttendanceReviewer.Resolve(Http(false, null), null))).Should().Throw<InvalidAttendanceException>();
    }

    [Fact]
    public async Task Requester_cannot_reject_own_correction()
    {
        Employee emp = await _data.AddEmployeeAsync();
        await using var db = NewContext();
        var svc = Svc(db, new FakeTime(Utc(2025, 3, 6, 9)));
        AttendanceCorrectionDto request = await svc.RequestCorrectionAsync(
            new AttendanceCorrectionRequestInput(emp.Id, Day, Utc(2025, 3, 5, 9), null, "x"));

        await ((Func<Task>)(() => svc.RejectCorrectionAsync(request.Id, emp.Id, "no"))).Should().ThrowAsync<CorrectionSelfReviewNotAllowedException>();
    }
}
