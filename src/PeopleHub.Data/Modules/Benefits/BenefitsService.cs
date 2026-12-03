using Microsoft.EntityFrameworkCore;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Providers;
using PeopleHub.Data.Services;

namespace PeopleHub.Data.Modules.Benefits;

public interface IBenefitsService
{
    Task<IReadOnlyList<BenefitPlanDto>> ListPlansAsync(bool activeOnly, CancellationToken ct = default);
    Task<BenefitPlanDto> CreatePlanAsync(BenefitPlanInput input, CancellationToken ct = default);
    Task<BenefitPlanDto> UpdatePlanAsync(Guid id, BenefitPlanInput input, CancellationToken ct = default);

    Task<IReadOnlyList<DependentDto>> ListDependentsAsync(Guid employeeId, CancellationToken ct = default);
    Task<DependentDto> AddDependentAsync(DependentInput input, CancellationToken ct = default);
    Task DeleteDependentAsync(Guid id, CancellationToken ct = default);

    Task<IReadOnlyList<BenefitEnrollmentDto>> ListEnrollmentsAsync(Guid employeeId, CancellationToken ct = default);
    Task<BenefitEnrollmentDto> EnrollAsync(BenefitEnrollmentInput input, CancellationToken ct = default);
    Task<BenefitEnrollmentDto> TerminateEnrollmentAsync(Guid id, DateOnly effectiveTo, CancellationToken ct = default);
}

public sealed class BenefitsService : IBenefitsService
{
    private readonly PeopleHubDbContext _db;

    public BenefitsService(PeopleHubDbContext db) => _db = db ?? throw new ArgumentNullException(nameof(db));

    public async Task<IReadOnlyList<BenefitPlanDto>> ListPlansAsync(bool activeOnly, CancellationToken ct = default)
    {
        IQueryable<BenefitPlan> query = _db.BenefitPlans.AsNoTracking();
        if (activeOnly)
        {
            query = query.Where(p => p.IsActive);
        }
        List<BenefitPlan> rows = await query.OrderBy(p => p.Name).ToListAsync(ct);
        return rows.Select(ToDto).ToList();
    }

    public async Task<BenefitPlanDto> CreatePlanAsync(BenefitPlanInput input, CancellationToken ct = default)
    {
        ValidatePlan(input);
        var plan = new BenefitPlan
        {
            Name = input.Name.Trim(), PlanType = input.PlanType, Description = input.Description?.Trim(),
            EmployerCostPerMonth = input.EmployerCostPerMonth, EmployeeCostPerMonth = input.EmployeeCostPerMonth,
            IsActive = input.IsActive,
        };
        _db.BenefitPlans.Add(plan);
        await SavePlanAsync(input.Name, ct);
        return ToDto(plan);
    }

    public async Task<BenefitPlanDto> UpdatePlanAsync(Guid id, BenefitPlanInput input, CancellationToken ct = default)
    {
        ValidatePlan(input);
        BenefitPlan plan = await _db.BenefitPlans.FirstOrDefaultAsync(p => p.Id == id, ct)
            ?? throw new EntityNotFoundException(nameof(BenefitPlan), id);
        plan.Name = input.Name.Trim();
        plan.PlanType = input.PlanType;
        plan.Description = input.Description?.Trim();
        plan.EmployerCostPerMonth = input.EmployerCostPerMonth;
        plan.EmployeeCostPerMonth = input.EmployeeCostPerMonth;
        plan.IsActive = input.IsActive;
        await SavePlanAsync(input.Name, ct);
        return ToDto(plan);
    }

    public async Task<IReadOnlyList<DependentDto>> ListDependentsAsync(Guid employeeId, CancellationToken ct = default)
    {
        List<Dependent> rows = await _db.Dependents.AsNoTracking()
            .Where(d => d.EmployeeId == employeeId).OrderBy(d => d.FirstName).ToListAsync(ct);
        return rows.Select(ToDto).ToList();
    }

    public async Task<DependentDto> AddDependentAsync(DependentInput input, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (string.IsNullOrWhiteSpace(input.FirstName) || string.IsNullOrWhiteSpace(input.LastName))
        {
            throw new PeopleHubDomainException("Dependent first and last name are required.");
        }
        if (string.IsNullOrWhiteSpace(input.Relationship))
        {
            throw new PeopleHubDomainException("Dependent relationship is required.");
        }
        if (!await _db.Employees.AnyAsync(e => e.Id == input.EmployeeId, ct))
        {
            throw new EntityNotFoundException(nameof(Employee), input.EmployeeId);
        }
        var dependent = new Dependent
        {
            EmployeeId = input.EmployeeId, FirstName = input.FirstName.Trim(), LastName = input.LastName.Trim(),
            Relationship = input.Relationship.Trim(), DateOfBirth = input.DateOfBirth,
        };
        _db.Dependents.Add(dependent);
        await _db.SaveChangesAsync(ct);
        return ToDto(dependent);
    }

    public async Task DeleteDependentAsync(Guid id, CancellationToken ct = default)
    {
        Dependent dependent = await _db.Dependents.FirstOrDefaultAsync(d => d.Id == id, ct)
            ?? throw new EntityNotFoundException(nameof(Dependent), id);
        _db.Dependents.Remove(dependent);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<BenefitEnrollmentDto>> ListEnrollmentsAsync(Guid employeeId, CancellationToken ct = default)
    {
        List<BenefitEnrollment> rows = await _db.BenefitEnrollments.AsNoTracking()
            .Where(e => e.EmployeeId == employeeId).OrderByDescending(e => e.EffectiveFrom).ToListAsync(ct);
        return rows.Select(ToDto).ToList();
    }

    public async Task<BenefitEnrollmentDto> EnrollAsync(BenefitEnrollmentInput input, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (!await _db.Employees.AnyAsync(e => e.Id == input.EmployeeId, ct))
        {
            throw new EntityNotFoundException(nameof(Employee), input.EmployeeId);
        }
        BenefitPlan plan = await _db.BenefitPlans.AsNoTracking().FirstOrDefaultAsync(p => p.Id == input.BenefitPlanId, ct)
            ?? throw new EntityNotFoundException(nameof(BenefitPlan), input.BenefitPlanId);
        if (!plan.IsActive)
        {
            throw new PeopleHubDomainException($"Benefit plan '{plan.Name}' is not active.");
        }
        if (input.DependentId is Guid dependentId
            && !await _db.Dependents.AnyAsync(d => d.Id == dependentId && d.EmployeeId == input.EmployeeId, ct))
        {
            throw new EntityNotFoundException(nameof(Dependent), dependentId);
        }

        var enrollment = new BenefitEnrollment
        {
            EmployeeId = input.EmployeeId, BenefitPlanId = input.BenefitPlanId, DependentId = input.DependentId,
            EffectiveFrom = input.EffectiveFrom, Status = BenefitEnrollmentStatus.Active,
        };
        _db.BenefitEnrollments.Add(enrollment);
        await _db.SaveChangesAsync(ct);
        return ToDto(enrollment);
    }

    public async Task<BenefitEnrollmentDto> TerminateEnrollmentAsync(Guid id, DateOnly effectiveTo, CancellationToken ct = default)
    {
        BenefitEnrollment enrollment = await _db.BenefitEnrollments.FirstOrDefaultAsync(e => e.Id == id, ct)
            ?? throw new EntityNotFoundException(nameof(BenefitEnrollment), id);
        if (effectiveTo < enrollment.EffectiveFrom)
        {
            throw new PeopleHubDomainException("effectiveTo must not be before the enrollment's effectiveFrom.");
        }
        enrollment.EffectiveTo = effectiveTo;
        enrollment.Status = BenefitEnrollmentStatus.Terminated;
        await _db.SaveChangesAsync(ct);
        return ToDto(enrollment);
    }

    private async Task SavePlanAsync(string name, CancellationToken ct)
    {
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (DbErrorClassifier.IsUniqueViolation(ex))
        {
            throw new DuplicateBenefitPlanNameException(name);
        }
    }

    private static void ValidatePlan(BenefitPlanInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (string.IsNullOrWhiteSpace(input.Name) || input.Name.Trim().Length > 150)
        {
            throw new PeopleHubDomainException("Benefit plan name is required and may be at most 150 characters.");
        }
        if (input.EmployerCostPerMonth < 0 || input.EmployeeCostPerMonth < 0)
        {
            throw new PeopleHubDomainException("Benefit plan costs must be zero or greater.");
        }
    }

    private static BenefitPlanDto ToDto(BenefitPlan p) =>
        new(p.Id, p.Name, p.PlanType, p.Description, p.EmployerCostPerMonth, p.EmployeeCostPerMonth, p.IsActive);

    private static DependentDto ToDto(Dependent d) => new(d.Id, d.EmployeeId, d.FirstName, d.LastName, d.Relationship, d.DateOfBirth);

    private static BenefitEnrollmentDto ToDto(BenefitEnrollment e) =>
        new(e.Id, e.EmployeeId, e.BenefitPlanId, e.DependentId, e.EffectiveFrom, e.EffectiveTo, e.Status);
}
