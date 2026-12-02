using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Modules.Expenses;
using PeopleHub.Data.Services;
using Xunit;

namespace PeopleHub.IntegrationTests;

public sealed class ModExpensesSchemaTests : DatabaseTestBase, IDisposable
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow);
    private readonly ModExpensesHost _host;

    public ModExpensesSchemaTests(DatabaseFixture fixture) : base(fixture)
    {
        _host = new ModExpensesHost(fixture);
    }

    public void Dispose() => _host.Dispose();

    private async Task<(Employee Manager, Employee Claimant, ExpenseDto Expense)> SubmittedAsync()
    {
        Employee manager = await _host.AddManagerAsync();
        Employee claimant = await _host.AddEmployeeAsync(manager.Id);
        ExpenseDto expense = await _host.RunAsync<IExpenseService, ExpenseDto>(s =>
            s.SubmitAsync(new SubmitExpenseCommand(claimant.Id, "Travel", 40m, "USD", Today, "Taxi", "https://receipts.test/1")));
        return (manager, claimant, expense);
    }

    [Fact]
    public async Task Receipt_is_stored_in_its_own_column_and_description_stays_clean()
    {
        (_, _, ExpenseDto expense) = await SubmittedAsync();

        Expense row = await _host.QueryAsync(db => db.Expenses.AsNoTracking().SingleAsync(e => e.Id == expense.Id));
        row.ReceiptReference.Should().Be("https://receipts.test/1");
        row.Description.Should().Be("Taxi");
    }

    [Fact]
    public async Task Receipt_embedded_in_a_legacy_description_is_still_read()
    {
        Employee employee = await _host.AddEmployeeAsync();
        Guid id = Guid.NewGuid();
        await _host.QueryAsync(async db =>
        {
            db.Expenses.Add(new Expense
            {
                Id = id, EmployeeId = employee.Id, Category = "Travel", Amount = 20m, Currency = "USD",
                ExpenseDate = Today, Status = ExpenseStatus.Submitted, Description = "Bus\n[receipt] https://old.test/r",
            });
            await db.SaveChangesAsync();
            return 0;
        });

        ExpenseDto dto = await _host.RunAsync<IExpenseService, ExpenseDto>(s => s.GetAsync(id));

        dto.ReceiptReference.Should().Be("https://old.test/r");
        dto.Description.Should().Be("Bus");
    }

    [Fact]
    public async Task Reject_stores_the_reason_and_history_lists_each_step_in_order()
    {
        (Employee manager, _, ExpenseDto expense) = await SubmittedAsync();

        ExpenseDto rejected = await _host.RunAsync<IExpenseService, ExpenseDto>(s => s.RejectAsync(expense.Id, manager.Id, "  Not a business trip  "));

        rejected.RejectionReason.Should().Be("Not a business trip");
        IReadOnlyList<ExpenseHistoryEntry> history = await _host.RunAsync<IExpenseService, IReadOnlyList<ExpenseHistoryEntry>>(s => s.GetHistoryAsync(expense.Id));
        history.Select(h => h.Action).Should().Equal("Submitted", "Rejected");
        history[1].ActorId.Should().Be(manager.Id);
        history[1].Reason.Should().Be("Not a business trip");
    }

    [Fact]
    public async Task Reimburse_records_who_and_when_and_the_idempotency_key_row()
    {
        (Employee manager, _, ExpenseDto expense) = await SubmittedAsync();
        await _host.RunAsync<IExpenseService, ExpenseDto>(s => s.ApproveAsync(expense.Id, manager.Id));

        ExpenseReimbursementResult first = await _host.RunAsync<IExpenseService, ExpenseReimbursementResult>(s => s.ReimburseAsync(expense.Id, manager.Id, "k-1"));
        ExpenseReimbursementResult replay = await _host.RunAsync<IExpenseService, ExpenseReimbursementResult>(s => s.ReimburseAsync(expense.Id, manager.Id, "k-1"));

        first.Replayed.Should().BeFalse();
        replay.Replayed.Should().BeTrue();
        first.Expense.ReimbursedById.Should().Be(manager.Id);
        first.Expense.ReimbursedAt.Should().NotBeNull();
        replay.Expense.ReimbursedAt.Should().Be(first.Expense.ReimbursedAt);

        List<ExpenseIdempotencyKey> keys = await _host.QueryAsync(db => db.ExpenseIdempotencyKeys.AsNoTracking().Where(k => k.ExpenseId == expense.Id).ToListAsync());
        keys.Should().ContainSingle(k => k.Key == "k-1" && k.Operation == "Reimburse");
        IReadOnlyList<ExpenseHistoryEntry> history = await _host.RunAsync<IExpenseService, IReadOnlyList<ExpenseHistoryEntry>>(s => s.GetHistoryAsync(expense.Id));
        history.Select(h => h.Action).Should().Equal("Submitted", "Approved", "Reimbursed");
    }

    [Fact]
    public async Task History_of_an_unknown_expense_is_not_found()
    {
        Func<Task> act = () => _host.RunAsync<IExpenseService, IReadOnlyList<ExpenseHistoryEntry>>(s => s.GetHistoryAsync(Guid.NewGuid()));
        await act.Should().ThrowAsync<EntityNotFoundException>();
    }
}
