using PeopleHub.Data.Entities;
using PeopleHub.Data.Services;

namespace PeopleHub.Data.Modules.Benefits;

public sealed record BenefitPlanDto(
    Guid Id, string Name, BenefitPlanType PlanType, string? Description,
    decimal EmployerCostPerMonth, decimal EmployeeCostPerMonth, bool IsActive);

public sealed record BenefitPlanInput(
    string Name, BenefitPlanType PlanType, string? Description,
    decimal EmployerCostPerMonth, decimal EmployeeCostPerMonth, bool IsActive);

public sealed record DependentDto(Guid Id, Guid EmployeeId, string FirstName, string LastName, string Relationship, DateOnly? DateOfBirth);

public sealed record DependentInput(Guid EmployeeId, string FirstName, string LastName, string Relationship, DateOnly? DateOfBirth);

public sealed record BenefitEnrollmentDto(
    Guid Id, Guid EmployeeId, Guid BenefitPlanId, Guid? DependentId,
    DateOnly EffectiveFrom, DateOnly? EffectiveTo, BenefitEnrollmentStatus Status);

public sealed record BenefitEnrollmentInput(Guid EmployeeId, Guid BenefitPlanId, Guid? DependentId, DateOnly EffectiveFrom);

/// <summary>Another plan already uses the name (maps to 409).</summary>
public class DuplicateBenefitPlanNameException : InvalidStateTransitionException
{
    public DuplicateBenefitPlanNameException(string name) : base($"A benefit plan named '{name}' already exists.") { }
}
