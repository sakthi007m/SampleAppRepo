namespace PeopleHub.Data.Entities;

public class BenefitPlan : AuditableEntity
{
    public string Name { get; set; } = string.Empty;
    public BenefitPlanType PlanType { get; set; }
    public string? Description { get; set; }
    public decimal EmployerCostPerMonth { get; set; }
    public decimal EmployeeCostPerMonth { get; set; }
    public bool IsActive { get; set; } = true;
}

/// <summary>A spouse/child/other dependent an employee can cover under a BenefitEnrollment.</summary>
public class Dependent : AuditableEntity
{
    public Guid EmployeeId { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Relationship { get; set; } = string.Empty;
    public DateOnly? DateOfBirth { get; set; }
}

/// <summary>DependentId null means employee-only coverage; set means this dependent is covered.</summary>
public class BenefitEnrollment : AuditableEntity
{
    public Guid EmployeeId { get; set; }
    public Guid BenefitPlanId { get; set; }
    public Guid? DependentId { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public BenefitEnrollmentStatus Status { get; set; } = BenefitEnrollmentStatus.Active;
}
