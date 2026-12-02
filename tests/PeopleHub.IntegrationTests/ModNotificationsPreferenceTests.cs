using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Modules.Notifications;
using Xunit;

namespace PeopleHub.IntegrationTests;

public sealed class ModNotificationsPreferenceTests : DatabaseTestBase, IDisposable
{
    private readonly ModExpensesHost _host;

    public ModNotificationsPreferenceTests(DatabaseFixture fixture) : base(fixture)
    {
        _host = new ModExpensesHost(fixture);
    }

    public void Dispose() => _host.Dispose();

    private Task<NotificationPreferenceDto> SetAsync(Guid employeeId, string type, bool inApp, bool email = false, bool push = false) =>
        _host.RunAsync<INotificationPreferenceService, NotificationPreferenceDto>(s =>
            s.UpsertAsync(employeeId, new NotificationPreferenceDto(type, inApp, email, push)));

    private Task<NotificationPreferenceDto> ResolveAsync(Guid employeeId, string type) =>
        _host.RunAsync<INotificationPreferenceService, NotificationPreferenceDto>(s => s.ResolveAsync(employeeId, type));

    [Fact]
    public async Task Without_preferences_in_app_is_on_and_email_and_push_are_off()
    {
        Employee e = await _host.AddEmployeeAsync();

        NotificationPreferenceDto effective = await ResolveAsync(e.Id, "expense.submitted");

        effective.Should().Be(new NotificationPreferenceDto("*", true, false, false));
    }

    [Fact]
    public async Task Upsert_replaces_the_row_and_the_longest_matching_prefix_wins()
    {
        Employee e = await _host.AddEmployeeAsync();
        await SetAsync(e.Id, "*", inApp: false);
        await SetAsync(e.Id, "expense.", inApp: true, email: true);
        await SetAsync(e.Id, "expense.rejected", inApp: false, push: true);
        await SetAsync(e.Id, "expense.", inApp: true, email: false);

        (await ResolveAsync(e.Id, "leave.approved")).InAppEnabled.Should().BeFalse();
        (await ResolveAsync(e.Id, "expense.submitted")).Should().Be(new NotificationPreferenceDto("expense.", true, false, false));
        (await ResolveAsync(e.Id, "expense.rejected")).PushEnabled.Should().BeTrue();

        IReadOnlyList<NotificationPreferenceDto> all = await _host.RunAsync<INotificationPreferenceService, IReadOnlyList<NotificationPreferenceDto>>(s => s.ListAsync(e.Id));
        all.Should().HaveCount(3);
    }

    [Fact]
    public async Task Concurrent_first_upserts_for_the_same_type_leave_one_row()
    {
        Employee e = await _host.AddEmployeeAsync();

        await Task.WhenAll(
            Task.Run(() => SetAsync(e.Id, "task.", inApp: true, email: true)),
            Task.Run(() => SetAsync(e.Id, "task.", inApp: false, email: true)));

        int rows = await _host.QueryAsync(db => db.NotificationPreferences.CountAsync(p => p.EmployeeId == e.Id && p.Type == "task."));
        rows.Should().Be(1);
    }

    [Fact]
    public async Task Upsert_validates_type_and_employee()
    {
        Employee e = await _host.AddEmployeeAsync();

        Func<Task> blank = () => SetAsync(e.Id, "  ", true);
        Func<Task> unknown = () => SetAsync(Guid.NewGuid(), "x.", true);

        await blank.Should().ThrowAsync<InvalidNotificationException>();
        await unknown.Should().ThrowAsync<PeopleHub.Data.Services.EntityNotFoundException>();
    }

    [Fact]
    public async Task Publisher_skips_storing_when_in_app_is_off_and_only_uses_enabled_channels()
    {
        Employee e = await _host.AddEmployeeAsync();
        await SetAsync(e.Id, "test.", inApp: false);
        var request = new NotificationRequest(e.Id, "test.event", "Hi");

        bool stored = await _host.RunAsync<INotificationPublisher, bool>(p => p.PublishAsync(request));

        stored.Should().BeFalse();
        (await _host.QueryAsync(db => db.Notifications.CountAsync(n => n.RecipientId == e.Id))).Should().Be(0);
        _host.Channel.Deliveries.Should().NotContain(d => d.RecipientId == e.Id);
    }

    [Fact]
    public async Task Publisher_delivers_email_kind_channels_only_when_email_is_enabled()
    {
        Employee off = await _host.AddEmployeeAsync();
        Employee on = await _host.AddEmployeeAsync();
        await SetAsync(on.Id, "*", inApp: true, email: true);
        _host.Channel.Kind = NotificationChannelKind.Email;

        await _host.RunAsync<INotificationPublisher, bool>(p => p.PublishAsync(new NotificationRequest(off.Id, "test.event", "Hi")));
        await _host.RunAsync<INotificationPublisher, bool>(p => p.PublishAsync(new NotificationRequest(on.Id, "test.event", "Hi")));

        _host.Channel.Deliveries.Should().ContainSingle(d => d.RecipientId == on.Id);
        _host.Channel.Deliveries.Should().NotContain(d => d.RecipientId == off.Id);
    }
}
