using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Modules.Notifications;
using PeopleHub.Data.Services;
using Xunit;

namespace PeopleHub.IntegrationTests;

public sealed class ModNotificationsTests : DatabaseTestBase, IDisposable
{
    private readonly ModExpensesHost _host;

    public ModNotificationsTests(DatabaseFixture fixture) : base(fixture)
    {
        _host = new ModExpensesHost(fixture);
    }

    public void Dispose() => _host.Dispose();

    private Task<NotificationDto> CreateAsync(Guid recipientId, string title = "Hello") =>
        _host.RunAsync<INotificationService, NotificationDto>(s => s.CreateAsync(new NotificationRequest(recipientId, "test.event", title, "body")));

    [Fact]
    public async Task Create_list_and_unread_count_are_scoped_to_the_recipient()
    {
        Employee a = await _host.AddEmployeeAsync();
        Employee b = await _host.AddEmployeeAsync();
        for (int i = 0; i < 3; i++) await CreateAsync(a.Id, "A" + i);
        await CreateAsync(b.Id, "B");

        PagedResult<NotificationDto> page = await _host.RunAsync<INotificationService, PagedResult<NotificationDto>>(s => s.ListAsync(a.Id, false, 1, 2));
        int unread = await _host.RunAsync<INotificationService, int>(s => s.GetUnreadCountAsync(a.Id));

        page.TotalCount.Should().Be(3);
        page.Items.Should().HaveCount(2);
        page.Items.Should().OnlyContain(n => n.RecipientId == a.Id && !n.IsRead);
        unread.Should().Be(3);
    }

    [Fact]
    public async Task Mark_read_is_idempotent_and_limited_to_the_recipient()
    {
        Employee a = await _host.AddEmployeeAsync();
        Employee b = await _host.AddEmployeeAsync();
        NotificationDto note = await CreateAsync(a.Id);

        Func<Task> other = () => _host.RunAsync<INotificationService, NotificationDto>(s => s.MarkReadAsync(b.Id, note.Id));
        await other.Should().ThrowAsync<EntityNotFoundException>();

        NotificationDto first = await _host.RunAsync<INotificationService, NotificationDto>(s => s.MarkReadAsync(a.Id, note.Id));
        NotificationDto second = await _host.RunAsync<INotificationService, NotificationDto>(s => s.MarkReadAsync(a.Id, note.Id));

        first.IsRead.Should().BeTrue();
        first.ReadAt.Should().NotBeNull();
        second.ReadAt.Should().Be(first.ReadAt);
        (await _host.RunAsync<INotificationService, int>(s => s.GetUnreadCountAsync(a.Id))).Should().Be(0);
    }

    [Fact]
    public async Task Unread_filter_and_mark_all_read()
    {
        Employee a = await _host.AddEmployeeAsync();
        Employee b = await _host.AddEmployeeAsync();
        NotificationDto first = await CreateAsync(a.Id);
        await CreateAsync(a.Id);
        await CreateAsync(a.Id);
        await CreateAsync(b.Id);
        await _host.RunAsync<INotificationService, NotificationDto>(s => s.MarkReadAsync(a.Id, first.Id));

        PagedResult<NotificationDto> unread = await _host.RunAsync<INotificationService, PagedResult<NotificationDto>>(s => s.ListAsync(a.Id, true, 1, 10));
        int changed = await _host.RunAsync<INotificationService, int>(s => s.MarkAllReadAsync(a.Id));
        int changedAgain = await _host.RunAsync<INotificationService, int>(s => s.MarkAllReadAsync(a.Id));

        unread.TotalCount.Should().Be(2);
        unread.Items.Should().NotContain(n => n.Id == first.Id);
        changed.Should().Be(2);
        changedAgain.Should().Be(0);
        (await _host.RunAsync<INotificationService, int>(s => s.GetUnreadCountAsync(b.Id))).Should().Be(1);
    }

    [Fact]
    public async Task Create_validates_input_and_recipient()
    {
        Employee a = await _host.AddEmployeeAsync();

        Func<Task> noTitle = () => CreateAsync(a.Id, " ");
        Func<Task> missing = () => CreateAsync(Guid.NewGuid());
        Func<Task> badPage = () => _host.RunAsync<INotificationService, PagedResult<NotificationDto>>(s => s.ListAsync(a.Id, false, 1, 0));

        await noTitle.Should().ThrowAsync<InvalidNotificationException>();
        await missing.Should().ThrowAsync<EntityNotFoundException>();
        await badPage.Should().ThrowAsync<ArgumentOutOfRangeException>();
    }

    [Fact]
    public async Task Publisher_stores_notification_delivers_to_channels_and_strips_payroll_payload_keys()
    {
        Employee a = await _host.AddEmployeeAsync();
        var payload = new Dictionary<string, object?>
        {
            ["expenseId"] = Guid.NewGuid(),
            ["netPay"] = 4200m,
            ["base_salary"] = 90000m,
            ["TaxWithheld"] = 12m,
            ["status"] = "Approved",
        };

        bool stored = await _host.RunAsync<INotificationPublisher, bool>(p => p.PublishAsync(new NotificationRequest(a.Id, "test.event", "Hi", null, payload)));

        stored.Should().BeTrue();
        Notification row = await _host.QueryAsync(db => db.Notifications.AsNoTracking().SingleAsync());
        row.Payload.Should().Contain("expenseId").And.Contain("status");
        row.Payload.Should().NotContainEquivalentOf("salary").And.NotContainEquivalentOf("netpay").And.NotContainEquivalentOf("tax").And.NotContain("4200");
        _host.Channel.Deliveries.Should().ContainSingle(d => d.NotificationId == row.Id);
    }

    [Fact]
    public async Task Publisher_never_throws_for_invalid_requests_or_failing_channels()
    {
        Employee a = await _host.AddEmployeeAsync();

        bool missingRecipient = await _host.RunAsync<INotificationPublisher, bool>(p => p.PublishAsync(new NotificationRequest(Guid.NewGuid(), "t", "x")));
        bool invalid = await _host.RunAsync<INotificationPublisher, bool>(p => p.PublishAsync(new NotificationRequest(a.Id, "", "x")));
        bool nullRequest = await _host.RunAsync<INotificationPublisher, bool>(p => p.PublishAsync(null!));
        missingRecipient.Should().BeFalse();
        invalid.Should().BeFalse();
        nullRequest.Should().BeFalse();
        (await _host.QueryAsync(db => db.Notifications.CountAsync())).Should().Be(0);

        _host.Channel.Throw = true;
        bool withBrokenChannel = await _host.RunAsync<INotificationPublisher, bool>(p => p.PublishAsync(new NotificationRequest(a.Id, "t", "x")));
        withBrokenChannel.Should().BeTrue();
        (await _host.QueryAsync(db => db.Notifications.CountAsync())).Should().Be(1);
    }
}
