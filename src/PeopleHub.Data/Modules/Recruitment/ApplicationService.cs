using System.Data;
using Microsoft.EntityFrameworkCore;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Providers;
using PeopleHub.Data.Services;

namespace PeopleHub.Data.Modules.Recruitment;

public interface IApplicationService
{
    /// <summary>Creates an Applied application; the opening must be Open and the pair must be new.</summary>
    Task<ApplicationView> ApplyAsync(Guid jobOpeningId, Guid candidateId, CancellationToken ct = default);
    Task<ApplicationView> GetAsync(Guid id, CancellationToken ct = default);
    Task<PagedResult<ApplicationView>> ListAsync(ApplicationFilter filter, int page = 1, int pageSize = 25, CancellationToken ct = default);

    /// <summary>
    /// Moves the application to a validated next stage (Screening, Interviewing, Offered, Rejected, Withdrawn).
    /// Hired is reachable only through <see cref="AcceptOfferAsync(Guid, AcceptOfferInput, CancellationToken)"/>.
    /// Rejecting or withdrawing cancels scheduled interviews and open offers.
    /// </summary>
    Task<ApplicationView> AdvanceAsync(Guid id, ApplicationStatus target, CancellationToken ct = default);

    /// <summary>Candidate-side exit from any open stage; same effects as moving to Withdrawn.</summary>
    Task<ApplicationView> WithdrawAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Offered to Hired and candidate to Employee (plus onboarding checklist) in one transaction. Works without an offer
    /// row; if an Extended offer exists it is accepted too (and must not be expired). Idempotent: an already Hired
    /// application returns the linked employee with Created = false. Concurrent calls serialize on the job opening row.
    /// </summary>
    Task<OfferAcceptanceResult> AcceptOfferAsync(Guid id, AcceptOfferInput input, CancellationToken ct = default);

    /// <summary>As above, for a specific offer that must belong to the application, be Extended and be unexpired.</summary>
    Task<OfferAcceptanceResult> AcceptOfferAsync(Guid id, AcceptOfferInput input, Guid? offerId, CancellationToken ct);
}

public sealed class ApplicationService : IApplicationService
{
    private readonly PeopleHubDbContext _db;
    private readonly TimeProvider _time;

    public ApplicationService(PeopleHubDbContext db, TimeProvider? timeProvider = null)
    {
        _db = db;
        _time = timeProvider ?? TimeProvider.System;
    }

    public async Task<ApplicationView> ApplyAsync(Guid jobOpeningId, Guid candidateId, CancellationToken ct = default)
    {
        JobOpeningStatus? openingStatus = await _db.JobOpenings.AsNoTracking()
            .Where(o => o.Id == jobOpeningId).Select(o => (JobOpeningStatus?)o.Status).FirstOrDefaultAsync(ct);
        if (openingStatus is null) throw new EntityNotFoundException(nameof(JobOpening), jobOpeningId);
        if (openingStatus != JobOpeningStatus.Open)
        {
            throw new InvalidStateTransitionException($"Job opening '{jobOpeningId}' is {openingStatus}; applications are accepted only while Open.");
        }
        if (!await _db.Candidates.AnyAsync(c => c.Id == candidateId, ct))
        {
            throw new EntityNotFoundException(nameof(Candidate), candidateId);
        }
        if (await _db.JobApplications.AnyAsync(a => a.JobOpeningId == jobOpeningId && a.CandidateId == candidateId, ct))
        {
            throw new DuplicateApplicationException(jobOpeningId, candidateId);
        }

        var application = new JobApplication
        {
            JobOpeningId = jobOpeningId,
            CandidateId = candidateId,
            AppliedAt = _time.GetUtcNow(),
            Status = ApplicationStatus.Applied,
        };
        _db.JobApplications.Add(application);
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (DbErrorClassifier.IsUniqueViolation(ex))
        {
            throw new DuplicateApplicationException(jobOpeningId, candidateId);
        }
        return await GetAsync(application.Id, ct);
    }

    public async Task<ApplicationView> GetAsync(Guid id, CancellationToken ct = default) =>
        await Views(_db, _db.JobApplications.AsNoTracking().Where(a => a.Id == id)).FirstOrDefaultAsync(ct)
            ?? throw new EntityNotFoundException(nameof(JobApplication), id);

    public async Task<PagedResult<ApplicationView>> ListAsync(
        ApplicationFilter filter, int page = 1, int pageSize = 25, CancellationToken ct = default)
    {
        Paging.Validate(page, pageSize);
        IQueryable<JobApplication> source = _db.JobApplications.AsNoTracking();
        if (filter.JobOpeningId is Guid opening) source = source.Where(a => a.JobOpeningId == opening);
        if (filter.CandidateId is Guid candidate) source = source.Where(a => a.CandidateId == candidate);
        if (filter.Status is ApplicationStatus status) source = source.Where(a => a.Status == status);

        int total = await source.CountAsync(ct);
        List<ApplicationView> rows = await Views(_db, source)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(ct);
        return new PagedResult<ApplicationView>(rows, page, pageSize, total);
    }

    public async Task<ApplicationView> AdvanceAsync(Guid id, ApplicationStatus target, CancellationToken ct = default)
    {
        if (target == ApplicationStatus.Hired)
        {
            throw new InvalidRecruitmentException("An application becomes Hired only by accepting the offer.");
        }

        await TransactionRunner.ExecuteAsync(_db, "AdvanceApplication", IsolationLevel.ReadCommitted, async token =>
        {
            JobApplication app = await LockApplicationAsync(id, token);
            if (!RecruitmentRules.CanTransition(app.Status, target))
            {
                IReadOnlyList<ApplicationStatus> next = RecruitmentRules.NextStages(app.Status);
                throw new InvalidStateTransitionException(
                    $"Application '{id}' cannot move from {app.Status} to {target}; allowed next stages: " +
                    $"{(next.Count == 0 ? "none" : string.Join(", ", next))}.");
            }

            app.Status = target;
            if (target is ApplicationStatus.Rejected or ApplicationStatus.Withdrawn)
            {
                await CloseDependentsAsync(id, token);
            }
            await _db.SaveChangesAsync(token);
            return true;
        }, ct);

        return await GetAsync(id, ct);
    }

    public Task<ApplicationView> WithdrawAsync(Guid id, CancellationToken ct = default) =>
        AdvanceAsync(id, ApplicationStatus.Withdrawn, ct);

    public Task<OfferAcceptanceResult> AcceptOfferAsync(Guid id, AcceptOfferInput input, CancellationToken ct = default) =>
        AcceptOfferAsync(id, input, null, ct);

    public async Task<OfferAcceptanceResult> AcceptOfferAsync(Guid id, AcceptOfferInput input, Guid? offerId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        try
        {
            return await TransactionRunner.ExecuteAsync(_db, "AcceptOffer", IsolationLevel.ReadCommitted,
                token => AcceptOfferCoreAsync(id, input, offerId, token), ct);
        }
        catch (DbUpdateException ex) when (DbErrorClassifier.IsUniqueViolation(ex))
        {
            throw new DuplicateEmployeeException("email or code", "provided");
        }
    }

    /// <summary>
    /// Takes the job opening row lock with a no-op update (state is unchanged), then loads the application tracked so the
    /// real change goes through SaveChanges and is audited. Concurrent callers for the same opening queue behind the lock.
    /// </summary>
    private async Task<JobApplication> LockApplicationAsync(Guid id, CancellationToken ct)
    {
        _db.ChangeTracker.Clear();
        Guid? openingId = await _db.JobApplications.AsNoTracking()
            .Where(a => a.Id == id).Select(a => (Guid?)a.JobOpeningId).FirstOrDefaultAsync(ct);
        if (openingId is null) throw new EntityNotFoundException(nameof(JobApplication), id);

        DateTimeOffset now = _time.GetUtcNow();
        await _db.JobOpenings.Where(o => o.Id == openingId)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.UpdatedAt, now), ct);
        return await _db.JobApplications.FirstOrDefaultAsync(a => a.Id == id, ct)
            ?? throw new EntityNotFoundException(nameof(JobApplication), id);
    }

    private async Task CloseDependentsAsync(Guid applicationId, CancellationToken ct)
    {
        List<Interview> interviews = await _db.Interviews
            .Where(i => i.JobApplicationId == applicationId && i.Status == InterviewStatus.Scheduled).ToListAsync(ct);
        foreach (Interview interview in interviews) interview.Status = InterviewStatus.Cancelled;

        List<Offer> offers = await _db.Offers
            .Where(o => o.JobApplicationId == applicationId && (o.Status == OfferStatus.Draft || o.Status == OfferStatus.Extended))
            .ToListAsync(ct);
        foreach (Offer offer in offers) offer.Status = OfferStatus.Withdrawn;
    }

    private async Task<OfferAcceptanceResult> AcceptOfferCoreAsync(Guid id, AcceptOfferInput input, Guid? offerId, CancellationToken ct)
    {
        JobApplication application = await LockApplicationAsync(id, ct);
        DateTimeOffset now = _time.GetUtcNow();
        DateOnly today = DateOnly.FromDateTime(now.UtcDateTime);
        Guid openingId = application.JobOpeningId;
        Guid candidateId = application.CandidateId;

        var info = await (
            from c in _db.Candidates.AsNoTracking()
            from o in _db.JobOpenings.AsNoTracking()
            where c.Id == candidateId && o.Id == openingId
            select new
            {
                o.Positions, o.DesignationId, o.DepartmentId,
                c.FirstName, c.LastName, c.Email, c.Phone,
            }).FirstAsync(ct);

        if (application.Status == ApplicationStatus.Hired)
        {
            ConvertedEmployeeView existing = await FindConvertedEmployeeAsync(application, info.Email, ct);
            Guid? acceptedOffer = await _db.Offers.AsNoTracking()
                .Where(o => o.JobApplicationId == id && o.Status == OfferStatus.Accepted)
                .Select(o => (Guid?)o.Id).FirstOrDefaultAsync(ct);
            Guid? existingChecklist = await _db.OnboardingChecklists.AsNoTracking()
                .Where(c => c.EmployeeId == existing.Id).OrderBy(c => c.CreatedAt).Select(c => (Guid?)c.Id).FirstOrDefaultAsync(ct);
            return new OfferAcceptanceResult(await GetAsync(id, ct), existing, Created: false, acceptedOffer, existingChecklist);
        }
        if (application.Status != ApplicationStatus.Offered)
        {
            throw new InvalidStateTransitionException($"Application '{id}' is {application.Status}; only an Offered application can accept the offer.");
        }

        Offer? offer = await ResolveOfferAsync(id, offerId, today, ct);

        int hiredSoFar = await _db.JobApplications.CountAsync(a => a.JobOpeningId == openingId && a.Status == ApplicationStatus.Hired, ct);
        if (hiredSoFar >= info.Positions)
        {
            throw new InvalidStateTransitionException($"Job opening '{openingId}' has already filled its {info.Positions} position(s).");
        }

        Guid designationId = input.DesignationId ?? info.DesignationId
            ?? throw new InvalidRecruitmentException("A designation is required: the job opening has none and none was supplied.");
        if (!await _db.Designations.AnyAsync(d => d.Id == designationId, ct))
        {
            throw new EntityNotFoundException(nameof(Designation), designationId);
        }
        if (input.ManagerId is Guid managerId)
        {
            await EmployeeGuard.EnsureActiveAsync(_db, managerId, ct);
        }

        string code = (string.IsNullOrWhiteSpace(input.EmployeeCode)
            ? "HIRE-" + id.ToString("N")[..10]
            : input.EmployeeCode.Trim()).ToUpperInvariant();
        if (code.Length > 30)
        {
            throw new InvalidRecruitmentException("Employee code must be at most 30 characters.");
        }
        string email = info.Email.ToLowerInvariant();
        if (await _db.Employees.AnyAsync(e => e.Email == email, ct))
        {
            throw new DuplicateEmployeeException("email", info.Email);
        }
        if (await _db.Employees.AnyAsync(e => e.Code == code, ct))
        {
            throw new DuplicateEmployeeException("code", code);
        }

        DateOnly hireDate = input.HireDate ?? offer?.StartDate ?? today;
        var employee = new Employee
        {
            Code = code,
            FirstName = info.FirstName,
            LastName = info.LastName,
            Email = info.Email,
            Phone = info.Phone,
            HireDate = hireDate,
            DepartmentId = info.DepartmentId,
            DesignationId = designationId,
            ManagerId = input.ManagerId,
            Status = EmployeeStatus.Active,
        };
        _db.Employees.Add(employee);

        application.Status = ApplicationStatus.Hired;
        application.EmployeeId = employee.Id;
        await CloseDependentsAsync(id, ct);
        if (offer is not null) offer.Status = OfferStatus.Accepted;

        (OnboardingChecklist checklist, List<OnboardingTask> tasks) =
            OnboardingService.BuildDefaultChecklist(employee.Id, id, hireDate, input.ManagerId);
        _db.OnboardingChecklists.Add(checklist);
        _db.OnboardingTasks.AddRange(tasks);
        await _db.SaveChangesAsync(ct);

        var view = new ConvertedEmployeeView(employee.Id, employee.Code, employee.Email, employee.FirstName, employee.LastName, employee.HireDate);
        return new OfferAcceptanceResult(await GetAsync(id, ct), view, Created: true, offer?.Id, checklist.Id);
    }

    private async Task<Offer?> ResolveOfferAsync(Guid applicationId, Guid? offerId, DateOnly today, CancellationToken ct)
    {
        Offer? offer;
        if (offerId is Guid requested)
        {
            offer = await _db.Offers.FirstOrDefaultAsync(o => o.Id == requested, ct)
                ?? throw new EntityNotFoundException(nameof(Offer), requested);
            if (offer.JobApplicationId != applicationId)
            {
                throw new InvalidRecruitmentException($"Offer '{requested}' does not belong to application '{applicationId}'.");
            }
            if (offer.Status != OfferStatus.Extended)
            {
                throw new InvalidStateTransitionException($"Offer '{requested}' is {offer.Status}; only an Extended offer can be accepted.");
            }
        }
        else
        {
            offer = await _db.Offers.Where(o => o.JobApplicationId == applicationId && o.Status == OfferStatus.Extended)
                .OrderByDescending(o => o.CreatedAt).FirstOrDefaultAsync(ct);
            if (offer is null) return null;
        }

        if (offer.ExpiresOn < today)
        {
            throw new OfferExpiredException(offer.Id, offer.ExpiresOn);
        }
        return offer;
    }

    private async Task<ConvertedEmployeeView> FindConvertedEmployeeAsync(JobApplication application, string candidateEmail, CancellationToken ct)
    {
        Employee? employee = null;
        if (application.EmployeeId is Guid linked)
        {
            employee = await _db.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.Id == linked, ct);
        }
        if (employee is null)
        {
            // Rows converted before the link column existed are matched on email, then back-filled.
            string email = candidateEmail.ToLowerInvariant();
            employee = await _db.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.Email == email, ct)
                ?? throw new InvalidStateTransitionException($"Application '{application.Id}' is Hired but no employee with email '{candidateEmail}' exists.");
            application.EmployeeId = employee.Id;
            await _db.SaveChangesAsync(ct);
        }
        return new ConvertedEmployeeView(employee.Id, employee.Code, employee.Email, employee.FirstName, employee.LastName, employee.HireDate);
    }

    // Filters and ordering must be applied to the source applications; a constructor projection cannot be filtered afterwards.
    private static IQueryable<ApplicationView> Views(PeopleHubDbContext db, IQueryable<JobApplication> source) =>
        from a in source
        join c in db.Candidates on a.CandidateId equals c.Id
        join o in db.JobOpenings on a.JobOpeningId equals o.Id
        orderby a.AppliedAt descending, a.Id
        select new ApplicationView(
            a.Id, a.JobOpeningId, o.Title, a.CandidateId, c.FirstName + " " + c.LastName, c.Email, a.AppliedAt, a.Status, a.EmployeeId);
}
