namespace PeopleHub.Data.Entities;

public class SalaryStructure : AuditableEntity
{
    public Guid EmployeeId { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string Currency { get; set; } = "USD";
    public decimal BaseSalary { get; set; }
    public decimal Allowances { get; set; }
    public decimal Deductions { get; set; }
    public decimal TaxRate { get; set; }
}

public class PayrollRun : AuditableEntity, IVersioned
{
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
    public PayrollRunStatus Status { get; set; } = PayrollRunStatus.Draft;
    public decimal TotalGross { get; set; }
    public decimal TotalNet { get; set; }
    public DateTimeOffset? ProcessedAt { get; set; }
    public uint Version { get; set; }
}

public class Payslip : AuditableEntity, IVersioned
{
    public Guid PayrollRunId { get; set; }
    public Guid EmployeeId { get; set; }
    public decimal Gross { get; set; }
    public decimal Deductions { get; set; }
    public decimal Tax { get; set; }
    public decimal Net { get; set; }
    public PayslipStatus Status { get; set; } = PayslipStatus.Draft;
    public uint Version { get; set; }
}
