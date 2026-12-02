using FluentAssertions;
using Microsoft.Extensions.Options;
using PeopleHub.Data;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Modules.Attendance;
using PeopleHub.Data.Services;
using Xunit;

namespace PeopleHub.IntegrationTests;

public sealed class ModAttendanceTests : DatabaseTestBase
{
    private sealed class FakeTime : TimeProvider
    {
        private DateTimeOffset _now;
        public FakeTime(DateTimeOffset now) => _now = now;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Set(DateTimeOffset now) => _now = now;
    }

    private readonly TestData _data;

    public ModAttendanceTests(DatabaseFixture fixture) : base(fixture) => _data = new TestData(fixture);

    private AttendanceService NewService(PeopleHubDbContext db, FakeTime time, AttendanceOptions? options = null) =>
        new(db, Options.Create(options ?? new AttendanceOptions()), time);

    private static DateTimeOffset Utc(int y, int m, int d, int h, int min = 0) => new(y, m, d, h, min, 0, TimeSpan.Zero);

    [Fact]
    public async Task CheckIn_then_CheckOut_computes_hours_and_overtime_in_utc()
    {
        Employee emp = await _data.AddEmployeeAsync();
        var time = new FakeTime(Utc(2025, 3, 5, 8)); // Wednesday
        await using var db = NewContext();
        var service = NewService(db, time);

        AttendanceDayDto open = await service.CheckInAsync(emp.Id);
        open.IsOpen.Should().BeTrue();
        open.WorkingHours.Should().BeNull();

        time.Set(Utc(2025, 3, 5, 18, 30));
        AttendanceDayDto closed = await service.CheckOutAsync(emp.Id);

        closed.WorkingHours.Should().Be(10.5m);
        closed.OvertimeHours.Should().Be(2.5m);
        closed.CheckIn!.Value.Offset.Should().Be(TimeSpan.Zero);
        closed.IsWeekend.Should().BeFalse();
    }

    [Fact]
    public async Task Duplicate_open_checkin_is_rejected()
    {
        Employee emp = await _data.AddEmployeeAsync();
        var time = new FakeTime(Utc(2025, 3, 5, 8));
        await using var db = NewContext();
        var service = NewService(db, time);
        await service.CheckInAsync(emp.Id);

        Func<Task> again = () => service.CheckInAsync(emp.Id);

        await again.Should().ThrowAsync<AttendanceAlreadyCheckedInException>();
    }

    [Fact]
    public async Task Checkin_after_completed_day_is_rejected_for_same_day()
    {
        Employee emp = await _data.AddEmployeeAsync();
        var time = new FakeTime(Utc(2025, 3, 5, 8));
        await using var db = NewContext();
        var service = NewService(db, time);
        await service.CheckInAsync(emp.Id);
        time.Set(Utc(2025, 3, 5, 12));
        await service.CheckOutAsync(emp.Id);

        Func<Task> again = () => service.CheckInAsync(emp.Id);

        await again.Should().ThrowAsync<AttendanceAlreadyCheckedInException>();
    }

    [Fact]
    public async Task Checkout_without_open_checkin_is_rejected()
    {
        Employee emp = await _data.AddEmployeeAsync();
        await using var db = NewContext();
        var service = NewService(db, new FakeTime(Utc(2025, 3, 5, 8)));

        Func<Task> act = () => service.CheckOutAsync(emp.Id);

        await act.Should().ThrowAsync<NoOpenCheckInException>();
    }

    [Fact]
    public async Task Overnight_shift_checks_out_on_next_day_and_blocks_new_checkin_until_closed()
    {
        Employee emp = await _data.AddEmployeeAsync();
        var time = new FakeTime(Utc(2025, 3, 5, 22)); // Wednesday night
        await using var db = NewContext();
        var service = NewService(db, time);
        await service.CheckInAsync(emp.Id);

        time.Set(Utc(2025, 3, 6, 0, 30));
        Func<Task> checkInWhileOpen = () => service.CheckInAsync(emp.Id);
        await checkInWhileOpen.Should().ThrowAsync<AttendanceAlreadyCheckedInException>();

        time.Set(Utc(2025, 3, 6, 6));
        AttendanceDayDto closed = await service.CheckOutAsync(emp.Id);

        closed.Date.Should().Be(new DateOnly(2025, 3, 5));
        closed.WorkingHours.Should().Be(8m);
        closed.OvertimeHours.Should().Be(0m);
    }

    [Fact]
    public async Task Weekend_hours_are_all_overtime_and_weekend_days_are_configurable()
    {
        Employee emp = await _data.AddEmployeeAsync();
        var time = new FakeTime(Utc(2025, 3, 8, 9)); // Saturday
        await using var db = NewContext();
        var service = NewService(db, time);
        await service.CheckInAsync(emp.Id);
        time.Set(Utc(2025, 3, 8, 13));

        AttendanceDayDto saturday = await service.CheckOutAsync(emp.Id);
        saturday.IsWeekend.Should().BeTrue();
        saturday.OvertimeHours.Should().Be(4m);

        Employee other = await _data.AddEmployeeAsync();
        await using var db2 = NewContext();
        var friday = NewService(db2, new FakeTime(Utc(2025, 3, 7, 9)),
            new AttendanceOptions { WeekendDays = new List<DayOfWeek> { DayOfWeek.Friday } });
        await friday.CheckInAsync(other.Id);
        AttendanceDayDto day = (await friday.GetDailyAsync(other.Id, new DateOnly(2025, 3, 7)))!;
        day.IsWeekend.Should().BeTrue();
    }

    [Fact]
    public async Task Standard_hours_are_configurable()
    {
        Employee emp = await _data.AddEmployeeAsync();
        var time = new FakeTime(Utc(2025, 3, 5, 8));
        await using var db = NewContext();
        var service = NewService(db, time, new AttendanceOptions { StandardHours = 6m });
        await service.CheckInAsync(emp.Id);
        time.Set(Utc(2025, 3, 5, 16));

        AttendanceDayDto closed = await service.CheckOutAsync(emp.Id);

        closed.OvertimeHours.Should().Be(2m);
    }

    [Fact]
    public async Task Inactive_or_missing_employee_cannot_check_in()
    {
        Employee terminated = await _data.AddEmployeeAsync(status: EmployeeStatus.Terminated);
        await using var db = NewContext();
        var service = NewService(db, new FakeTime(Utc(2025, 3, 5, 8)));

        await ((Func<Task>)(() => service.CheckInAsync(terminated.Id))).Should().ThrowAsync<EmployeeNotActiveException>();
        await ((Func<Task>)(() => service.CheckInAsync(Guid.NewGuid()))).Should().ThrowAsync<EntityNotFoundException>();
    }

    [Fact]
    public async Task Simultaneous_checkins_allow_exactly_one()
    {
        Employee emp = await _data.AddEmployeeAsync();
        var time = new FakeTime(Utc(2025, 3, 5, 8));

        async Task<Exception?> TryCheckInAsync()
        {
            await using var db = NewContext();
            try
            {
                await NewService(db, time).CheckInAsync(emp.Id);
                return null;
            }
            catch (Exception ex)
            {
                return ex;
            }
        }

        Exception?[] results = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => Task.Run(TryCheckInAsync)));

        results.Count(r => r is null).Should().Be(1);
        results.Where(r => r is not null).Should().AllBeAssignableTo<InvalidStateTransitionException>();
        await using var verify = NewContext();
        verify.Attendance.Count(a => a.EmployeeId == emp.Id).Should().Be(1);
    }

    [Fact]
    public async Task Simultaneous_checkouts_close_the_record_once()
    {
        Employee emp = await _data.AddEmployeeAsync();
        var time = new FakeTime(Utc(2025, 3, 5, 8));
        await using (var db = NewContext()) await NewService(db, time).CheckInAsync(emp.Id);
        time.Set(Utc(2025, 3, 5, 17));

        async Task<Exception?> TryCheckOutAsync()
        {
            await using var db = NewContext();
            try
            {
                await NewService(db, time).CheckOutAsync(emp.Id);
                return null;
            }
            catch (Exception ex)
            {
                return ex;
            }
        }

        Exception?[] results = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(TryCheckOutAsync)));

        results.Count(r => r is null).Should().Be(1);
        results.Where(r => r is not null).Should().AllBeAssignableTo<PeopleHubDomainException>();
    }

    [Fact]
    public async Task Monthly_summary_and_history_are_computed()
    {
        Employee emp = await _data.AddEmployeeAsync();
        var time = new FakeTime(Utc(2025, 3, 3, 8));
        await using var db = NewContext();
        var service = NewService(db, time);
        foreach (int day in new[] { 3, 4, 8 }) // Mon, Tue, Sat
        {
            time.Set(Utc(2025, 3, day, 8));
            await service.CheckInAsync(emp.Id);
            time.Set(Utc(2025, 3, day, 18));
            await service.CheckOutAsync(emp.Id);
        }

        AttendanceMonthlySummaryDto summary = await service.GetMonthlySummaryAsync(emp.Id, 2025, 3);
        summary.DaysRecorded.Should().Be(3);
        summary.WeekendDaysWorked.Should().Be(1);
        summary.TotalHours.Should().Be(30m);
        summary.OvertimeHours.Should().Be(14m); // 2 + 2 + 10
        summary.AverageHoursPerDay.Should().Be(10m);

        PagedResult<AttendanceDayDto> page = await service.GetHistoryAsync(emp.Id, null, null, 1, 2);
        page.TotalCount.Should().Be(3);
        page.Items.Select(i => i.Date.Day).Should().Equal(8, 4);

        Func<Task> badMonth = () => service.GetMonthlySummaryAsync(emp.Id, 2025, 13);
        await badMonth.Should().ThrowAsync<InvalidAttendanceException>();
    }

    [Fact]
    public async Task Correction_updates_record_and_validates_input()
    {
        Employee emp = await _data.AddEmployeeAsync();
        var time = new FakeTime(Utc(2025, 3, 5, 9));
        await using var db = NewContext();
        var service = NewService(db, time);
        AttendanceDayDto open = await service.CheckInAsync(emp.Id);

        AttendanceDayDto fixedDay = await service.CorrectAsync(open.Id,
            new AttendanceCorrection(null, Utc(2025, 3, 5, 17), AttendanceStatus.Remote, "Forgot to check out"));
        fixedDay.WorkingHours.Should().Be(8m);
        fixedDay.Status.Should().Be(AttendanceStatus.Remote);

        await ((Func<Task>)(() => service.CorrectAsync(open.Id, new AttendanceCorrection(null, Utc(2025, 3, 5, 1), null, "x"))))
            .Should().ThrowAsync<InvalidAttendanceException>();
        await ((Func<Task>)(() => service.CorrectAsync(open.Id, new AttendanceCorrection(null, null, AttendanceStatus.Absent, " "))))
            .Should().ThrowAsync<InvalidAttendanceException>();
        await ((Func<Task>)(() => service.CorrectAsync(Guid.NewGuid(), new AttendanceCorrection(null, null, AttendanceStatus.Absent, "x"))))
            .Should().ThrowAsync<EntityNotFoundException>();
    }

    [Fact]
    public async Task Report_filters_by_department_and_range_and_pages()
    {
        Department deptA = await _data.AddDepartmentAsync();
        Department deptB = await _data.AddDepartmentAsync();
        Employee a1 = await _data.AddEmployeeAsync(deptA.Id);
        Employee a2 = await _data.AddEmployeeAsync(deptA.Id);
        Employee b1 = await _data.AddEmployeeAsync(deptB.Id);
        var time = new FakeTime(Utc(2025, 3, 5, 8));
        await using var db = NewContext();
        var service = NewService(db, time);
        foreach (Employee e in new[] { a1, a2, b1 })
        {
            await service.CheckInAsync(e.Id);
        }

        var day = new DateOnly(2025, 3, 5);
        PagedResult<AttendanceReportRow> all = await service.GetReportAsync(day, day, null, 1, 10);
        all.TotalCount.Should().Be(3);

        PagedResult<AttendanceReportRow> filtered = await service.GetReportAsync(day, day, deptA.Id, 1, 1);
        filtered.TotalCount.Should().Be(2);
        filtered.Items.Should().HaveCount(1);

        PagedResult<AttendanceReportRow> outside = await service.GetReportAsync(day.AddDays(1), day.AddDays(2), null, 1, 10);
        outside.TotalCount.Should().Be(0);

        await ((Func<Task>)(() => service.GetReportAsync(day.AddDays(1), day, null, 1, 10))).Should().ThrowAsync<InvalidAttendanceException>();
        (await service.GetReportAllAsync(day, day, deptB.Id)).Should().ContainSingle(r => r.EmployeeId == b1.Id);
    }
}
