namespace PeopleHub.Data.Entities;

public class Expense : AuditableEntity, IVersioned
{
    public Guid EmployeeId { get; set; }
    public string Category { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "USD";
    public DateOnly ExpenseDate { get; set; }
    public ExpenseStatus Status { get; set; } = ExpenseStatus.Draft;
    public Guid? ApprovedById { get; set; }
    public string? ReceiptReference { get; set; }
    public string? RejectionReason { get; set; }
    public DateTimeOffset? ReimbursedAt { get; set; }
    public Guid? ReimbursedById { get; set; }
    public uint Version { get; set; }
}

public class Asset : AuditableEntity, IVersioned
{
    public string Tag { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Category { get; set; }
    public string? SerialNumber { get; set; }
    public DateOnly? PurchaseDate { get; set; }
    public decimal PurchaseCost { get; set; }
    public AssetStatus Status { get; set; } = AssetStatus.Available;
    public uint Version { get; set; }
}

public class AssetAssignment : AuditableEntity
{
    public Guid AssetId { get; set; }
    public Guid EmployeeId { get; set; }
    public DateTimeOffset AssignedAt { get; set; }
    public DateTimeOffset? ReturnedAt { get; set; }
    public string? Notes { get; set; }
}

public class Notification : AuditableEntity
{
    public Guid RecipientId { get; set; }
    public string Type { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Message { get; set; }
    public bool IsRead { get; set; }
    public DateTimeOffset? ReadAt { get; set; }

    /// <summary>JSON document stored in a jsonb column.</summary>
    public string? Payload { get; set; }
}

/// <summary>Append-only audit trail; has CreatedAt only (no UpdatedAt).</summary>
public class AuditLog : Entity
{
    /// <summary>Acting employee id. Deliberately not a FK so logs survive any data change.</summary>
    public Guid? ActorId { get; set; }
    public string EntityName { get; set; } = string.Empty;
    public string EntityId { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;

    /// <summary>JSON document stored in a jsonb column.</summary>
    public string? OldValues { get; set; }

    /// <summary>JSON document stored in a jsonb column.</summary>
    public string? NewValues { get; set; }
}
