using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Modules.Expenses;
using PeopleHub.Data.Services;
using Xunit;

namespace PeopleHub.IntegrationTests;

public sealed class ModExpensesTests : DatabaseTestBase, IDisposable
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow);
    private readonly ModExpensesHost _host;

    public ModExpensesTests(DatabaseFixture fixture) : base(fixture)
    {
        _host = new ModExpensesHost(fixture);
    }

    public void Dispose() => _host.Dispose();

    private static SubmitExpenseCommand Claim(Guid employeeId, decimal amount = 40m, string? receipt = null, string currency = "usd") =>
        new(employeeId, "Travel", amount, currency, Today, "Taxi to client", receipt);

    private Task<ExpenseDto> SubmitAsync(SubmitExpenseCommand command) =>
        _host.RunAsync<IExpenseService, ExpenseDto>(s => s.SubmitAsync(command));

    private Task<ExpenseDto> ApproveAsync(Guid expenseId, Guid approverId) =>
        _host.RunAsync<IExpenseService, ExpenseDto>(s => s.ApproveAsync(expenseId, approverId));

    private async Task<(Employee Manager, Employee Claimant, ExpenseDto Expense)> SubmittedAsync(decimal amount = 40m)
    {
        Employee manager = await _host.AddManagerAsync();
        Employee claimant = await _host.AddEmployeeAsync(manager.Id);
        ExpenseDto expense = await SubmitAsync(Claim(claimant.Id, amount, receipt: amount > 75m ? "https://receipts.test/1" : null));
        return (manager, claimant, expense);
    }

    [Fact]
    public async Task Submit_stores_normalized_claim_with_receipt_and_notifies_manager()
    {
        Employee manager = await _host.AddManagerAsync();
        Employee claimant = await _host.AddEmployeeAsync(manager.Id);

        ExpenseDto expense = await SubmitAsync(Claim(claimant.Id, 120.50m, "https://receipts.test/abc"));

        expense.Status.Should().Be(ExpenseStatus.Submitted);
        expense.Currency.Should().Be("USD");
        expense.Description.Should().Be("Taxi to client");
        expense.ReceiptReference.Should().Be("https://receipts.test/abc");

        ExpenseDto reloaded = await _host.RunAsync<IExpenseService, ExpenseDto>(s => s.GetAsync(expense.Id));
        reloaded.ReceiptReference.Should().Be("https://receipts.test/abc");
        reloaded.Description.Should().Be("Taxi to client");

        List<Notification> notes = await _host.QueryAsync(db => db.Notifications.AsNoTracking().ToListAsync());
        notes.Should().ContainSingle(n => n.RecipientId == manager.Id && n.Type == "expense.submitted");
        notes[0].Payload.Should().Contain(expense.Id.ToString());
    }

    [Theory]
    [InlineData(0, "USD", "Travel")]
    [InlineData(-5, "USD", "Travel")]
    [InlineData(10.123, "USD", "Travel")]
    [InlineData(10, "US", "Travel")]
    [InlineData(10, "U1D", "Travel")]
    [InlineData(10, "USD", "  ")]
    public async Task Submit_rejects_invalid_amount_currency_or_category(double amount, string currency, string category)
    {
        Employee employee = await _host.AddEmployeeAsync();
        var command = new SubmitExpenseCommand(employee.Id, category, (decimal)amount, currency, Today, null, null);

        Func<Task> act = () => SubmitAsync(command);

        await act.Should().ThrowAsync<InvalidExpenseException>();
    }

    [Fact]
    public async Task Submit_requires_receipt_only_above_threshold()
    {
        Employee employee = await _host.AddEmployeeAsync();

        (await SubmitAsync(Claim(employee.Id, 75m))).Status.Should().Be(ExpenseStatus.Submitted);

        Func<Task> act = () => SubmitAsync(Claim(employee.Id, 75.01m));
        (await act.Should().ThrowAsync<InvalidExpenseException>()).Which.Message.Should().Contain("receipt");

        (await SubmitAsync(Claim(employee.Id, 75.01m, "RCPT-1"))).ReceiptReference.Should().Be("RCPT-1");
    }

    [Fact]
    public async Task Submit_uses_configurable_receipt_threshold()
    {
        using var strict = new ModExpensesHost(Fixture, o => o.ReceiptRequiredAbove = 10m);
        Employee employee = await _host.AddEmployeeAsync();

        Func<Task> act = () => strict.RunAsync<IExpenseService, ExpenseDto>(s => s.SubmitAsync(Claim(employee.Id, 11m)));

        await act.Should().ThrowAsync<InvalidExpenseException>();
    }

    [Fact]
    public async Task Submit_rejects_malformed_receipt_url_and_inactive_employee()
    {
        Employee employee = await _host.AddEmployeeAsync();
        Employee gone = await _host.AddEmployeeAsync(status: EmployeeStatus.Terminated);

        Func<Task> badUrl = () => SubmitAsync(Claim(employee.Id, 20m, "http://"));
        Func<Task> inactive = () => SubmitAsync(Claim(gone.Id));

        await badUrl.Should().ThrowAsync<InvalidExpenseException>();
        await inactive.Should().ThrowAsync<EmployeeNotActiveException>();
    }

    [Fact]
    public async Task Submit_succeeds_even_when_notification_delivery_fails()
    {
        _host.Channel.Throw = true;
        Employee manager = await _host.AddManagerAsync();
        Employee claimant = await _host.AddEmployeeAsync(manager.Id);

        ExpenseDto expense = await SubmitAsync(Claim(claimant.Id));

        expense.Status.Should().Be(ExpenseStatus.Submitted);
        _host.Channel.Deliveries.Should().HaveCount(1);
    }

    [Fact]
    public async Task Approve_by_eligible_manager_sets_approver_and_notifies_claimant()
    {
        (Employee manager, Employee claimant, ExpenseDto expense) = await SubmittedAsync();

        ExpenseDto approved = await ApproveAsync(expense.Id, manager.Id);

        approved.Status.Should().Be(ExpenseStatus.Approved);
        approved.ApprovedById.Should().Be(manager.Id);
        List<Notification> notes = await _host.QueryAsync(db => db.Notifications.AsNoTracking().Where(n => n.RecipientId == claimant.Id).ToListAsync());
        notes.Should().ContainSingle(n => n.Type == "expense.approved");
    }

    [Fact]
    public async Task Approve_is_refused_for_claimant_non_manager_and_inactive_approver()
    {
        (Employee manager, Employee claimant, ExpenseDto expense) = await SubmittedAsync();
        Employee peer = await _host.AddEmployeeAsync();
        Employee formerManager = await _host.AddManagerAsync();
        await _host.QueryAsync(async db =>
        {
            Employee e = await db.Employees.FirstAsync(x => x.Id == formerManager.Id);
            e.Status = EmployeeStatus.Terminated;
            await db.SaveChangesAsync();
            return true;
        });

        Func<Task> byClaimant = () => ApproveAsync(expense.Id, claimant.Id);
        Func<Task> byPeer = () => ApproveAsync(expense.Id, peer.Id);
        Func<Task> byInactive = () => ApproveAsync(expense.Id, formerManager.Id);

        await byClaimant.Should().ThrowAsync<ExpenseSelfApprovalException>();
        await byPeer.Should().ThrowAsync<ExpenseApproverNotEligibleException>();
        await byInactive.Should().ThrowAsync<EmployeeNotActiveException>();
        (await _host.RunAsync<IExpenseService, ExpenseDto>(s => s.GetAsync(expense.Id))).Status.Should().Be(ExpenseStatus.Submitted);
        manager.Id.Should().NotBe(Guid.Empty);
    }

    [Fact]
    public async Task Manager_who_is_also_claimant_cannot_approve_own_claim()
    {
        Employee manager = await _host.AddManagerAsync();
        ExpenseDto own = await SubmitAsync(Claim(manager.Id));

        Func<Task> act = () => ApproveAsync(own.Id, manager.Id);

        await act.Should().ThrowAsync<ExpenseSelfApprovalException>();
    }

    [Fact]
    public async Task Reject_requires_reason_and_blocks_later_approval()
    {
        (Employee manager, Employee claimant, ExpenseDto expense) = await SubmittedAsync();

        Func<Task> noReason = () => _host.RunAsync<IExpenseService, ExpenseDto>(s => s.RejectAsync(expense.Id, manager.Id, "  "));
        await noReason.Should().ThrowAsync<InvalidExpenseException>();

        ExpenseDto rejected = await _host.RunAsync<IExpenseService, ExpenseDto>(s => s.RejectAsync(expense.Id, manager.Id, "Missing project code"));
        rejected.Status.Should().Be(ExpenseStatus.Rejected);

        Func<Task> approveAfter = () => ApproveAsync(expense.Id, manager.Id);
        await approveAfter.Should().ThrowAsync<InvalidStateTransitionException>();

        Notification note = await _host.QueryAsync(db => db.Notifications.AsNoTracking().SingleAsync(n => n.RecipientId == claimant.Id && n.Type == "expense.rejected"));
        note.Message.Should().Contain("Missing project code");
    }

    [Fact]
    public async Task Two_concurrent_approvals_have_exactly_one_winner()
    {
        (Employee manager, _, ExpenseDto expense) = await SubmittedAsync();
        Employee second = await _host.AddManagerAsync();

        Task<ExpenseDto>[] attempts =
        {
            Task.Run(() => ApproveAsync(expense.Id, manager.Id)),
            Task.Run(() => ApproveAsync(expense.Id, second.Id)),
        };
        await Task.WhenAll(attempts.Select(a => a.ContinueWith(_ => { })));

        attempts.Count(a => a.IsCompletedSuccessfully).Should().Be(1);
        Exception loser = attempts.Single(a => a.IsFaulted).Exception!.GetBaseException();
        loser.Should().BeOfType<InvalidStateTransitionException>();

        ExpenseDto final = await _host.RunAsync<IExpenseService, ExpenseDto>(s => s.GetAsync(expense.Id));
        final.Status.Should().Be(ExpenseStatus.Approved);
        final.ApprovedById.Should().Be(attempts.Single(a => a.IsCompletedSuccessfully).Result.ApprovedById);
        int approvedNotes = await _host.QueryAsync(db => db.Notifications.CountAsync(n => n.Type == "expense.approved"));
        approvedNotes.Should().Be(1);
    }

    [Fact]
    public async Task Reimburse_requires_approved_expense()
    {
        (Employee manager, _, ExpenseDto expense) = await SubmittedAsync();

        Func<Task> act = () => _host.RunAsync<IExpenseService, ExpenseReimbursementResult>(s => s.ReimburseAsync(expense.Id, manager.Id, "k1"));

        await act.Should().ThrowAsync<InvalidStateTransitionException>();
    }

    [Fact]
    public async Task Reimburse_twice_is_refused_without_key_and_replayed_with_same_key()
    {
        (Employee manager, _, ExpenseDto expense) = await SubmittedAsync();
        await ApproveAsync(expense.Id, manager.Id);

        ExpenseReimbursementResult first = await _host.RunAsync<IExpenseService, ExpenseReimbursementResult>(s => s.ReimburseAsync(expense.Id, manager.Id, "key-1"));
        ExpenseReimbursementResult replay = await _host.RunAsync<IExpenseService, ExpenseReimbursementResult>(s => s.ReimburseAsync(expense.Id, manager.Id, "key-1"));

        first.Replayed.Should().BeFalse();
        first.Expense.Status.Should().Be(ExpenseStatus.Reimbursed);
        replay.Replayed.Should().BeTrue();
        replay.Expense.Should().Be(first.Expense);

        Func<Task> noKey = () => _host.RunAsync<IExpenseService, ExpenseReimbursementResult>(s => s.ReimburseAsync(expense.Id, manager.Id, null));
        Func<Task> otherKey = () => _host.RunAsync<IExpenseService, ExpenseReimbursementResult>(s => s.ReimburseAsync(expense.Id, manager.Id, "key-2"));
        await noKey.Should().ThrowAsync<InvalidStateTransitionException>();
        await otherKey.Should().ThrowAsync<InvalidStateTransitionException>();
    }

    [Fact]
    public async Task Concurrent_reimbursements_with_same_key_pay_once()
    {
        (Employee manager, _, ExpenseDto expense) = await SubmittedAsync();
        await ApproveAsync(expense.Id, manager.Id);

        Task<ExpenseReimbursementResult>[] calls = Enumerable.Range(0, 2)
            .Select(_ => Task.Run(() => _host.RunAsync<IExpenseService, ExpenseReimbursementResult>(s => s.ReimburseAsync(expense.Id, manager.Id, "same-key"))))
            .ToArray();
        ExpenseReimbursementResult[] results = await Task.WhenAll(calls);

        results.Count(r => !r.Replayed).Should().Be(1);
        results.Count(r => r.Replayed).Should().Be(1);
        int keyRows = await _host.QueryAsync(db => db.ExpenseIdempotencyKeys.CountAsync(k => k.ExpenseId == expense.Id && k.Key == "same-key"));
        keyRows.Should().Be(1);
    }

    [Fact]
    public async Task Reimburse_by_claimant_or_non_manager_is_refused()
    {
        (Employee manager, Employee claimant, ExpenseDto expense) = await SubmittedAsync();
        await ApproveAsync(expense.Id, manager.Id);
        Employee peer = await _host.AddEmployeeAsync();

        Func<Task> byClaimant = () => _host.RunAsync<IExpenseService, ExpenseReimbursementResult>(s => s.ReimburseAsync(expense.Id, claimant.Id, null));
        Func<Task> byPeer = () => _host.RunAsync<IExpenseService, ExpenseReimbursementResult>(s => s.ReimburseAsync(expense.Id, peer.Id, null));

        await byClaimant.Should().ThrowAsync<ExpenseSelfApprovalException>();
        await byPeer.Should().ThrowAsync<ExpenseApproverNotEligibleException>();
    }

    [Fact]
    public async Task List_filters_and_pages_and_reports_total_per_currency()
    {
        Employee manager = await _host.AddManagerAsync();
        Employee a = await _host.AddEmployeeAsync(manager.Id);
        Employee b = await _host.AddEmployeeAsync(manager.Id);
        ExpenseDto a1 = await SubmitAsync(Claim(a.Id, 10m));
        await SubmitAsync(Claim(a.Id, 20m));
        await SubmitAsync(Claim(a.Id, 30m, currency: "EUR"));
        await SubmitAsync(new SubmitExpenseCommand(b.Id, "Meals", 5m, "USD", Today, null, null));
        await ApproveAsync(a1.Id, manager.Id);

        PagedResult<ExpenseDto> mine = await _host.RunAsync<IExpenseService, PagedResult<ExpenseDto>>(s => s.ListAsync(new ExpenseFilter(EmployeeId: a.Id), 1, 2));
        PagedResult<ExpenseDto> approved = await _host.RunAsync<IExpenseService, PagedResult<ExpenseDto>>(s => s.ListAsync(new ExpenseFilter(Status: ExpenseStatus.Approved), 1, 10));
        PagedResult<ExpenseDto> meals = await _host.RunAsync<IExpenseService, PagedResult<ExpenseDto>>(s => s.ListAsync(new ExpenseFilter(Category: "Meals"), 1, 10));

        mine.TotalCount.Should().Be(3);
        mine.Items.Should().HaveCount(2);
        approved.Items.Should().ContainSingle(e => e.Id == a1.Id);
        meals.Items.Should().ContainSingle(e => e.EmployeeId == b.Id);

        ExpenseEmployeeReport report = await _host.RunAsync<IExpenseService, ExpenseEmployeeReport>(s => s.GetEmployeeReportAsync(a.Id, null, null));
        report.Totals.Should().Contain(t => t.Currency == "USD" && t.Status == ExpenseStatus.Approved && t.Total == 10m);
        report.Totals.Should().Contain(t => t.Currency == "USD" && t.Status == ExpenseStatus.Submitted && t.Total == 20m);
        report.Totals.Should().Contain(t => t.Currency == "EUR" && t.Total == 30m);

        ExpenseSummaryReport summary = await _host.RunAsync<IExpenseService, ExpenseSummaryReport>(s => s.GetSummaryAsync(null, null));
        summary.ByCategory.Should().Contain(c => c.Category == "Travel" && c.Currency == "USD" && c.Count == 2 && c.Total == 30m);
        summary.ByCategory.Should().Contain(c => c.Category == "Meals" && c.Total == 5m);

        Func<Task> badPage = () => _host.RunAsync<IExpenseService, PagedResult<ExpenseDto>>(s => s.ListAsync(new ExpenseFilter(), 0, 10));
        await badPage.Should().ThrowAsync<ArgumentOutOfRangeException>();
    }
}
