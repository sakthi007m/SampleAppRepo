using PeopleHub.Data.Entities;
using PeopleHub.Data.Services;

namespace PeopleHub.Data.Modules.Expenses;

/// <summary>Expense rules that operators may tune.</summary>
public sealed class ExpenseOptions
{
    /// <summary>Claims with an amount above this value must carry a receipt reference.</summary>
    public decimal ReceiptRequiredAbove { get; set; } = 75m;

    public decimal MaxAmount { get; set; } = 1_000_000m;

    /// <summary>Designation level from which an employee counts as manager-or-above (also true for anyone with direct reports).</summary>
    public int ManagerMinDesignationLevel { get; set; } = 4;
}

public sealed record SubmitExpenseCommand(
    Guid EmployeeId,
    string Category,
    decimal Amount,
    string Currency,
    DateOnly ExpenseDate,
    string? Description,
    string? ReceiptReference);

public sealed record ExpenseDto(
    Guid Id,
    Guid EmployeeId,
    string Category,
    decimal Amount,
    string Currency,
    DateOnly ExpenseDate,
    string? Description,
    string? ReceiptReference,
    ExpenseStatus Status,
    Guid? ApprovedById,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    string? RejectionReason = null,
    DateTimeOffset? ReimbursedAt = null,
    Guid? ReimbursedById = null);

/// <summary>One step of an expense's approval trail (Submitted, Approved, Rejected, Reimbursed).</summary>
public sealed record ExpenseHistoryEntry(Guid Id, Guid ActorId, string Action, string? Reason, DateTimeOffset CreatedAt);

public sealed record ExpenseFilter(
    Guid? EmployeeId = null,
    ExpenseStatus? Status = null,
    string? Category = null,
    DateOnly? From = null,
    DateOnly? To = null);

/// <summary>Count and total for one status in one currency. Currencies are never summed together.</summary>
public sealed record ExpenseTotal(string Currency, ExpenseStatus Status, int Count, decimal Total);

public sealed record ExpenseCategoryTotal(string Category, string Currency, int Count, decimal Total);

public sealed record ExpenseEmployeeReport(Guid EmployeeId, DateOnly? From, DateOnly? To, IReadOnlyList<ExpenseTotal> Totals);

public sealed record ExpenseSummaryReport(
    DateOnly? From, DateOnly? To, IReadOnlyList<ExpenseTotal> ByStatus, IReadOnlyList<ExpenseCategoryTotal> ByCategory);

/// <summary>Claim input (amount, currency, category, date, receipt) violates a business rule.</summary>
public class InvalidExpenseException : PeopleHubDomainException
{
    public InvalidExpenseException(string message) : base(message) { }
}

/// <summary>The claimant tried to review or reimburse their own expense. Maps to 409.</summary>
public class ExpenseSelfApprovalException : InvalidStateTransitionException
{
    public ExpenseSelfApprovalException(Guid expenseId, Guid employeeId)
        : base($"Employee '{employeeId}' cannot review or reimburse their own expense '{expenseId}'.") { }
}

/// <summary>The acting employee is not an active manager-or-above. Maps to 403.</summary>
public class ExpenseApproverNotEligibleException : UnauthorizedAccessException
{
    public ExpenseApproverNotEligibleException(Guid approverId)
        : base($"Employee '{approverId}' is not a manager or above and cannot review or reimburse expenses.") { }
}
