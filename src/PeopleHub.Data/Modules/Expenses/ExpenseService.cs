using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Modules.Notifications;
using PeopleHub.Data.Modules.Webhooks;
using PeopleHub.Data.Providers;
using PeopleHub.Data.Services;

namespace PeopleHub.Data.Modules.Expenses;

public sealed record ExpenseReimbursementResult(ExpenseDto Expense, bool Replayed);

public interface IExpenseService
{
    Task<ExpenseDto> SubmitAsync(SubmitExpenseCommand command, CancellationToken cancellationToken = default);

    Task<ExpenseDto> GetAsync(Guid expenseId, CancellationToken cancellationToken = default);

    /// <summary>Approval trail of the expense, oldest first.</summary>
    Task<IReadOnlyList<ExpenseHistoryEntry>> GetHistoryAsync(Guid expenseId, CancellationToken cancellationToken = default);

    Task<ExpenseDto> ApproveAsync(Guid expenseId, Guid approverId, CancellationToken cancellationToken = default);

    Task<ExpenseDto> RejectAsync(Guid expenseId, Guid approverId, string reason, CancellationToken cancellationToken = default);

    /// <summary>
    /// Approved to Reimbursed. With an idempotency key, repeating the call for an already reimbursed expense returns the same
    /// result (Replayed = true); without a matching key a second reimbursement is refused.
    /// </summary>
    Task<ExpenseReimbursementResult> ReimburseAsync(Guid expenseId, Guid actorId, string? idempotencyKey, CancellationToken cancellationToken = default);

    Task<PagedResult<ExpenseDto>> ListAsync(ExpenseFilter filter, int page, int pageSize, CancellationToken cancellationToken = default);

    Task<ExpenseEmployeeReport> GetEmployeeReportAsync(Guid employeeId, DateOnly? from, DateOnly? to, CancellationToken cancellationToken = default);

    Task<ExpenseSummaryReport> GetSummaryAsync(DateOnly? from, DateOnly? to, CancellationToken cancellationToken = default);
}

public sealed class ExpenseService : IExpenseService
{
    private const string ReceiptMarker = "\n[receipt] ";
    private const string ReimburseOperation = "Reimburse";
    private const int MaxDescriptionColumn = 1000;
    private const int MaxReceiptLength = 500;
    private const int MaxCategoryLength = 100;
    private const int MaxReasonLength = 500;
    private const int MaxIdempotencyKeyLength = 100;

    private readonly PeopleHubDbContext _db;
    private readonly INotificationPublisher _notifications;
    private readonly IDomainEventPublisher _domainEvents;
    private readonly ExpenseOptions _options;

    public ExpenseService(
        PeopleHubDbContext db, INotificationPublisher notifications, IDomainEventPublisher domainEvents, IOptions<ExpenseOptions> options)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _notifications = notifications ?? throw new ArgumentNullException(nameof(notifications));
        _domainEvents = domainEvents ?? throw new ArgumentNullException(nameof(domainEvents));
        _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
    }

    public async Task<ExpenseDto> SubmitAsync(SubmitExpenseCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        string currency = ValidateClaim(command, out string category, out string? receipt);
        string? description = string.IsNullOrWhiteSpace(command.Description) ? null : command.Description.Trim();
        if (description is not null && description.Length > MaxDescriptionColumn)
        {
            throw new InvalidExpenseException(
                $"Description may be at most {MaxDescriptionColumn} characters; got {description.Length}.");
        }

        (Expense expense, Guid? managerId) = await TransactionRunner.ExecuteAsync(
            _db, nameof(SubmitAsync), IsolationLevel.ReadCommitted, async ct =>
            {
                await EmployeeGuard.EnsureActiveAsync(_db, command.EmployeeId, ct);
                Guid? manager = await _db.Employees.AsNoTracking()
                    .Where(e => e.Id == command.EmployeeId).Select(e => e.ManagerId).FirstAsync(ct);

                var claim = new Expense
                {
                    EmployeeId = command.EmployeeId,
                    Category = category,
                    Description = description,
                    ReceiptReference = receipt,
                    Amount = command.Amount,
                    Currency = currency,
                    ExpenseDate = command.ExpenseDate,
                    Status = ExpenseStatus.Submitted,
                };
                _db.Expenses.Add(claim);
                AddEvent(claim.Id, command.EmployeeId, "Submitted", null);
                await _db.SaveChangesAsync(ct);
                return (claim, manager);
            }, cancellationToken);

        if (managerId is Guid recipient)
        {
            await PublishAsync(recipient, "expense.submitted", "Expense claim awaiting review", expense, null, cancellationToken);
        }
        await PublishWebhookAsync("expense.submitted", expense, cancellationToken);
        return ToDto(expense);
    }

    public async Task<ExpenseDto> GetAsync(Guid expenseId, CancellationToken cancellationToken = default)
    {
        Expense expense = await _db.Expenses.AsNoTracking().FirstOrDefaultAsync(e => e.Id == expenseId, cancellationToken)
            ?? throw new EntityNotFoundException(nameof(Expense), expenseId);
        return ToDto(expense);
    }

    public async Task<IReadOnlyList<ExpenseHistoryEntry>> GetHistoryAsync(Guid expenseId, CancellationToken cancellationToken = default)
    {
        if (!await _db.Expenses.AnyAsync(e => e.Id == expenseId, cancellationToken))
        {
            throw new EntityNotFoundException(nameof(Expense), expenseId);
        }
        List<ExpenseApprovalEvent> events = await _db.ExpenseApprovalEvents.AsNoTracking()
            .Where(e => e.ExpenseId == expenseId)
            .OrderBy(e => e.CreatedAt).ThenBy(e => e.Id)
            .ToListAsync(cancellationToken);
        return events.Select(e => new ExpenseHistoryEntry(e.Id, e.ActorId, e.Action, e.Reason, e.CreatedAt)).ToList();
    }

    public async Task<ExpenseDto> ApproveAsync(Guid expenseId, Guid approverId, CancellationToken cancellationToken = default)
    {
        Expense expense = await ReviewAsync(nameof(ApproveAsync), expenseId, approverId, ExpenseStatus.Approved, null, cancellationToken);
        await PublishAsync(expense.EmployeeId, "expense.approved", "Expense claim approved", expense, null, cancellationToken);
        await PublishWebhookAsync("expense.approved", expense, cancellationToken);
        return ToDto(expense);
    }

    public async Task<ExpenseDto> RejectAsync(Guid expenseId, Guid approverId, string reason, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new InvalidExpenseException("A rejection reason is required.");
        }
        if (reason.Trim().Length > MaxReasonLength)
        {
            throw new InvalidExpenseException($"Rejection reason may be at most {MaxReasonLength} characters; got {reason.Trim().Length}.");
        }

        Expense expense = await ReviewAsync(nameof(RejectAsync), expenseId, approverId, ExpenseStatus.Rejected, reason.Trim(), cancellationToken);
        await PublishAsync(expense.EmployeeId, "expense.rejected", "Expense claim rejected", expense, reason.Trim(), cancellationToken);
        await PublishWebhookAsync("expense.rejected", expense, cancellationToken);
        return ToDto(expense);
    }

    private Task<Expense> ReviewAsync(string operation, Guid expenseId, Guid approverId, ExpenseStatus target, string? reason, CancellationToken cancellationToken)
    {
        return TransactionRunner.ExecuteAsync(_db, operation, IsolationLevel.ReadCommitted, async ct =>
        {
            Expense expense = await LoadAsync(expenseId, ct);
            await EnsureEligibleReviewerAsync(expense, approverId, ct);

            if (expense.Status != ExpenseStatus.Submitted)
            {
                throw new InvalidStateTransitionException(
                    $"Expense '{expenseId}' is {expense.Status}; only Submitted expenses can be approved or rejected.");
            }

            expense.Status = target;
            expense.ApprovedById = approverId;
            expense.RejectionReason = reason;
            expense.UpdatedAt = DateTimeOffset.UtcNow;
            AddEvent(expense.Id, approverId, target.ToString(), reason);
            await _db.SaveChangesAsync(ct);
            return expense;
        }, cancellationToken);
    }

    public async Task<ExpenseReimbursementResult> ReimburseAsync(
        Guid expenseId, Guid actorId, string? idempotencyKey, CancellationToken cancellationToken = default)
    {
        string? key = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim();
        if (key is not null && key.Length > MaxIdempotencyKeyLength)
        {
            throw new InvalidExpenseException($"Idempotency key may be at most {MaxIdempotencyKeyLength} characters; got {key.Length}.");
        }

        ExpenseReimbursementResult result;
        try
        {
            result = await ReimburseOnceAsync(expenseId, actorId, key, cancellationToken);
        }
        catch (DbUpdateException ex) when (key is not null && DbErrorClassifier.IsUniqueViolation(ex))
        {
            // A concurrent request with the same key inserted it first; the rolled-back retry now sees the key and replays.
            _db.ChangeTracker.Clear();
            result = await ReimburseOnceAsync(expenseId, actorId, key, cancellationToken);
        }
        if (!result.Replayed)
        {
            await PublishWebhookAsync("expense.reimbursed", result.Expense, cancellationToken);
        }
        return result;
    }

    private Task<ExpenseReimbursementResult> ReimburseOnceAsync(Guid expenseId, Guid actorId, string? key, CancellationToken cancellationToken)
    {
        return TransactionRunner.ExecuteAsync(_db, nameof(ReimburseAsync), IsolationLevel.ReadCommitted, async ct =>
        {
            Expense expense = await LoadAsync(expenseId, ct);
            await EnsureEligibleReviewerAsync(expense, actorId, ct);

            if (expense.Status == ExpenseStatus.Reimbursed)
            {
                if (key is not null && await HasReimbursementKeyAsync(expenseId, key, ct))
                {
                    return new ExpenseReimbursementResult(ToDto(expense), Replayed: true);
                }
                throw new InvalidStateTransitionException($"Expense '{expenseId}' has already been reimbursed.");
            }
            if (expense.Status != ExpenseStatus.Approved)
            {
                throw new InvalidStateTransitionException(
                    $"Expense '{expenseId}' is {expense.Status}; only Approved expenses can be reimbursed.");
            }

            expense.Status = ExpenseStatus.Reimbursed;
            expense.ReimbursedAt = DateTimeOffset.UtcNow;
            expense.ReimbursedById = actorId;
            expense.UpdatedAt = expense.ReimbursedAt.Value;
            AddEvent(expense.Id, actorId, "Reimbursed", null);
            if (key is not null)
            {
                _db.ExpenseIdempotencyKeys.Add(new ExpenseIdempotencyKey { ExpenseId = expenseId, Key = key, Operation = ReimburseOperation });
            }
            await _db.SaveChangesAsync(ct);

            // Reload so the first response carries the stored (rounded) timestamps, identical to later replays.
            Expense stored = await _db.Expenses.AsNoTracking().FirstAsync(e => e.Id == expenseId, ct);
            return new ExpenseReimbursementResult(ToDto(stored), Replayed: false);
        }, cancellationToken);
    }

    public async Task<PagedResult<ExpenseDto>> ListAsync(ExpenseFilter filter, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        Paging.Validate(page, pageSize);

        IQueryable<Expense> query = ApplyFilter(_db.Expenses.AsNoTracking(), filter);
        int total = await query.CountAsync(cancellationToken);
        List<Expense> rows = await query
            .OrderByDescending(e => e.ExpenseDate).ThenByDescending(e => e.CreatedAt).ThenBy(e => e.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(cancellationToken);
        return new PagedResult<ExpenseDto>(rows.Select(ToDto).ToList(), page, pageSize, total);
    }

    public async Task<ExpenseEmployeeReport> GetEmployeeReportAsync(Guid employeeId, DateOnly? from, DateOnly? to, CancellationToken cancellationToken = default)
    {
        if (!await _db.Employees.AnyAsync(e => e.Id == employeeId, cancellationToken))
        {
            throw new EntityNotFoundException(nameof(Employee), employeeId);
        }

        IReadOnlyList<ExpenseTotal> totals = await TotalsAsync(new ExpenseFilter(EmployeeId: employeeId, From: from, To: to), cancellationToken);
        return new ExpenseEmployeeReport(employeeId, from, to, totals);
    }

    public async Task<ExpenseSummaryReport> GetSummaryAsync(DateOnly? from, DateOnly? to, CancellationToken cancellationToken = default)
    {
        var filter = new ExpenseFilter(From: from, To: to);
        IReadOnlyList<ExpenseTotal> byStatus = await TotalsAsync(filter, cancellationToken);

        var grouped = await ApplyFilter(_db.Expenses.AsNoTracking(), filter)
            .GroupBy(e => new { e.Category, e.Currency })
            .Select(g => new { g.Key.Category, g.Key.Currency, Count = g.Count(), Total = g.Sum(e => e.Amount) })
            .ToListAsync(cancellationToken);
        List<ExpenseCategoryTotal> byCategory = grouped
            .Select(g => new ExpenseCategoryTotal(g.Category, g.Currency, g.Count, g.Total))
            .OrderBy(g => g.Category, StringComparer.Ordinal).ThenBy(g => g.Currency, StringComparer.Ordinal)
            .ToList();
        return new ExpenseSummaryReport(from, to, byStatus, byCategory);
    }

    private async Task<IReadOnlyList<ExpenseTotal>> TotalsAsync(ExpenseFilter filter, CancellationToken ct)
    {
        var grouped = await ApplyFilter(_db.Expenses.AsNoTracking(), filter)
            .GroupBy(e => new { e.Currency, e.Status })
            .Select(g => new { g.Key.Currency, g.Key.Status, Count = g.Count(), Total = g.Sum(e => e.Amount) })
            .ToListAsync(ct);
        return grouped
            .Select(g => new ExpenseTotal(g.Currency, g.Status, g.Count, g.Total))
            .OrderBy(g => g.Currency, StringComparer.Ordinal).ThenBy(g => g.Status)
            .ToList();
    }

    private static IQueryable<Expense> ApplyFilter(IQueryable<Expense> query, ExpenseFilter filter)
    {
        if (filter.EmployeeId is Guid employeeId) query = query.Where(e => e.EmployeeId == employeeId);
        if (filter.Status is ExpenseStatus status) query = query.Where(e => e.Status == status);
        if (!string.IsNullOrWhiteSpace(filter.Category))
        {
            string category = filter.Category.Trim();
            query = query.Where(e => e.Category == category);
        }
        if (filter.From is DateOnly from) query = query.Where(e => e.ExpenseDate >= from);
        if (filter.To is DateOnly to) query = query.Where(e => e.ExpenseDate <= to);
        return query;
    }

    private async Task<Expense> LoadAsync(Guid expenseId, CancellationToken ct)
    {
        return await _db.Expenses.FirstOrDefaultAsync(e => e.Id == expenseId, ct)
            ?? throw new EntityNotFoundException(nameof(Expense), expenseId);
    }

    private Task<bool> HasReimbursementKeyAsync(Guid expenseId, string key, CancellationToken ct) =>
        _db.ExpenseIdempotencyKeys.AsNoTracking()
            .AnyAsync(k => k.ExpenseId == expenseId && k.Key == key && k.Operation == ReimburseOperation, ct);

    private void AddEvent(Guid expenseId, Guid actorId, string action, string? reason) =>
        _db.ExpenseApprovalEvents.Add(new ExpenseApprovalEvent { ExpenseId = expenseId, ActorId = actorId, Action = action, Reason = reason });

    private async Task EnsureEligibleReviewerAsync(Expense expense, Guid reviewerId, CancellationToken ct)
    {
        var info = await _db.Employees.AsNoTracking()
            .Where(e => e.Id == reviewerId)
            .Select(e => new
            {
                e.Status,
                Level = _db.Designations.Where(d => d.Id == e.DesignationId).Select(d => d.Level).FirstOrDefault(),
                HasReports = _db.Employees.Any(r => r.ManagerId == e.Id),
            })
            .FirstOrDefaultAsync(ct)
            ?? throw new EntityNotFoundException(nameof(Employee), reviewerId);

        if (info.Status != EmployeeStatus.Active)
        {
            throw new EmployeeNotActiveException(reviewerId, info.Status.ToString());
        }
        if (reviewerId == expense.EmployeeId)
        {
            throw new ExpenseSelfApprovalException(expense.Id, reviewerId);
        }
        if (!info.HasReports && info.Level < _options.ManagerMinDesignationLevel)
        {
            throw new ExpenseApproverNotEligibleException(reviewerId);
        }
    }

    private string ValidateClaim(SubmitExpenseCommand command, out string category, out string? receipt)
    {
        if (command.Amount <= 0m || command.Amount > _options.MaxAmount)
        {
            throw new InvalidExpenseException($"Amount must be greater than 0 and at most {_options.MaxAmount}; got {command.Amount}.");
        }
        if (decimal.Round(command.Amount, 2) != command.Amount)
        {
            throw new InvalidExpenseException($"Amount may have at most 2 decimal places; got {command.Amount}.");
        }

        string currency = (command.Currency ?? string.Empty).Trim().ToUpperInvariant();
        if (currency.Length != 3 || !currency.All(c => c is >= 'A' and <= 'Z'))
        {
            throw new InvalidExpenseException($"Currency must be a 3-letter ISO 4217 code; got '{command.Currency}'.");
        }

        category = (command.Category ?? string.Empty).Trim();
        if (category.Length == 0 || category.Length > MaxCategoryLength)
        {
            throw new InvalidExpenseException($"Category is required and may be at most {MaxCategoryLength} characters.");
        }

        if (command.ExpenseDate > DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)))
        {
            throw new InvalidExpenseException($"Expense date {command.ExpenseDate:yyyy-MM-dd} is in the future.");
        }

        receipt = string.IsNullOrWhiteSpace(command.ReceiptReference) ? null : command.ReceiptReference.Trim();
        if (receipt is not null)
        {
            if (receipt.Length > MaxReceiptLength || receipt.Contains('\n') || receipt.Contains('\r'))
            {
                throw new InvalidExpenseException($"Receipt reference must be a single line of at most {MaxReceiptLength} characters.");
            }
            if (receipt.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                && !(Uri.TryCreate(receipt, UriKind.Absolute, out Uri? uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)))
            {
                throw new InvalidExpenseException("Receipt reference looks like a URL but is not a valid http(s) address.");
            }
        }
        else if (command.Amount > _options.ReceiptRequiredAbove)
        {
            throw new InvalidExpenseException(
                $"A receipt reference is required for claims above {_options.ReceiptRequiredAbove}; got amount {command.Amount}.");
        }

        return currency;
    }

    private Task PublishAsync(Guid recipientId, string type, string title, Expense expense, string? reason, CancellationToken ct)
    {
        string message = reason is null ? $"Expense claim '{expense.Category}' is {expense.Status}." : $"Expense claim '{expense.Category}' was rejected: {reason}";
        var payload = new Dictionary<string, object?>
        {
            ["expenseId"] = expense.Id,
            ["status"] = expense.Status.ToString(),
            ["category"] = expense.Category,
        };
        return _notifications.PublishAsync(new NotificationRequest(recipientId, type, title, message, payload), ct);
    }

    private Task PublishWebhookAsync(string eventType, Expense expense, CancellationToken ct) => _domainEvents.PublishAsync(
        eventType,
        new { expenseId = expense.Id, employeeId = expense.EmployeeId, category = expense.Category, amount = expense.Amount, status = expense.Status.ToString() },
        ct);

    private Task PublishWebhookAsync(string eventType, ExpenseDto expense, CancellationToken ct) => _domainEvents.PublishAsync(
        eventType,
        new { expenseId = expense.Id, employeeId = expense.EmployeeId, category = expense.Category, amount = expense.Amount, status = expense.Status.ToString() },
        ct);

    private static ExpenseDto ToDto(Expense e)
    {
        string? description = e.Description;
        string? receipt = e.ReceiptReference;
        // Rows written before the receipt_reference column existed carry the receipt inside the description.
        if (receipt is null && description is not null)
        {
            int marker = description.LastIndexOf(ReceiptMarker, StringComparison.Ordinal);
            if (marker >= 0)
            {
                receipt = description[(marker + ReceiptMarker.Length)..];
                description = marker == 0 ? null : description[..marker];
            }
        }
        return new ExpenseDto(e.Id, e.EmployeeId, e.Category, e.Amount, e.Currency, e.ExpenseDate, description, receipt,
            e.Status, e.ApprovedById, e.CreatedAt, e.UpdatedAt, e.RejectionReason, e.ReimbursedAt, e.ReimbursedById);
    }
}
