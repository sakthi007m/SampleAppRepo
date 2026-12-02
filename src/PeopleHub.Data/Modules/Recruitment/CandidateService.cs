using Microsoft.EntityFrameworkCore;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Providers;
using PeopleHub.Data.Services;

namespace PeopleHub.Data.Modules.Recruitment;

public interface ICandidateService
{
    Task<CandidateView> CreateAsync(CandidateInput input, CancellationToken ct = default);
    Task<CandidateView> UpdateAsync(Guid id, CandidateInput input, CancellationToken ct = default);
    Task<CandidateView> GetAsync(Guid id, CancellationToken ct = default);
    Task<PagedResult<CandidateView>> ListAsync(string? search, int page = 1, int pageSize = 25, CancellationToken ct = default);

    /// <summary>Deletes a candidate that has no applications.</summary>
    Task DeleteAsync(Guid id, CancellationToken ct = default);
}

public sealed class CandidateService : ICandidateService
{
    private readonly PeopleHubDbContext _db;

    public CandidateService(PeopleHubDbContext db) => _db = db;

    public async Task<CandidateView> CreateAsync(CandidateInput input, CancellationToken ct = default)
    {
        Validate(input);
        string email = NormalizeEmail(input.Email);
        if (await _db.Candidates.AnyAsync(c => c.Email == email, ct))
        {
            throw new DuplicateCandidateException(email);
        }

        var candidate = new Candidate { Email = email };
        Apply(candidate, input);
        _db.Candidates.Add(candidate);
        await SaveAsync(email, ct);
        return ToView(candidate);
    }

    public async Task<CandidateView> UpdateAsync(Guid id, CandidateInput input, CancellationToken ct = default)
    {
        Validate(input);
        Candidate candidate = await _db.Candidates.FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new EntityNotFoundException(nameof(Candidate), id);
        string email = NormalizeEmail(input.Email);
        if (email != candidate.Email && await _db.Candidates.AnyAsync(c => c.Email == email, ct))
        {
            throw new DuplicateCandidateException(email);
        }

        candidate.Email = email;
        Apply(candidate, input);
        await SaveAsync(email, ct);
        return ToView(candidate);
    }

    public async Task<CandidateView> GetAsync(Guid id, CancellationToken ct = default) =>
        ToView(await _db.Candidates.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new EntityNotFoundException(nameof(Candidate), id));

    public async Task<PagedResult<CandidateView>> ListAsync(
        string? search, int page = 1, int pageSize = 25, CancellationToken ct = default)
    {
        Paging.Validate(page, pageSize);
        IQueryable<Candidate> query = _db.Candidates.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            string term = search.Trim().ToLower();
            query = query.Where(c =>
                c.FirstName.ToLower().Contains(term) || c.LastName.ToLower().Contains(term) || c.Email.ToLower().Contains(term));
        }

        int total = await query.CountAsync(ct);
        List<Candidate> rows = await query
            .OrderBy(c => c.LastName).ThenBy(c => c.FirstName).ThenBy(c => c.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(ct);
        return new PagedResult<CandidateView>(rows.Select(ToView).ToList(), page, pageSize, total);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        Candidate candidate = await _db.Candidates.FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new EntityNotFoundException(nameof(Candidate), id);
        if (await _db.JobApplications.AnyAsync(a => a.CandidateId == id, ct))
        {
            throw new InvalidStateTransitionException($"Candidate '{id}' has applications and cannot be deleted.");
        }
        _db.Candidates.Remove(candidate);
        await _db.SaveChangesAsync(ct);
    }

    // Emails are stored lowercase, like employees, so SQL Server and PostgreSQL agree on uniqueness.
    internal static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    private async Task SaveAsync(string email, CancellationToken ct)
    {
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (DbErrorClassifier.IsUniqueViolation(ex))
        {
            throw new DuplicateCandidateException(email);
        }
    }

    private static void Apply(Candidate candidate, CandidateInput input)
    {
        candidate.FirstName = input.FirstName.Trim();
        candidate.LastName = input.LastName.Trim();
        candidate.Phone = string.IsNullOrWhiteSpace(input.Phone) ? null : input.Phone.Trim();
        candidate.ResumeUrl = string.IsNullOrWhiteSpace(input.ResumeUrl) ? null : input.ResumeUrl.Trim();
    }

    private static void Validate(CandidateInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (string.IsNullOrWhiteSpace(input.FirstName) || input.FirstName.Trim().Length > 100)
        {
            throw new InvalidRecruitmentException("Candidate first name is required and must be at most 100 characters.");
        }
        if (string.IsNullOrWhiteSpace(input.LastName) || input.LastName.Trim().Length > 100)
        {
            throw new InvalidRecruitmentException("Candidate last name is required and must be at most 100 characters.");
        }
        string email = input.Email?.Trim() ?? string.Empty;
        if (email.Length == 0 || email.Length > 320 || !email.Contains('@') || email.StartsWith('@') || email.EndsWith('@'))
        {
            throw new InvalidRecruitmentException("Candidate email must be a valid address of at most 320 characters.");
        }
        if (input.Phone is { Length: > 30 })
        {
            throw new InvalidRecruitmentException("Candidate phone must be at most 30 characters.");
        }
        if (input.ResumeUrl is { Length: > 2000 })
        {
            throw new InvalidRecruitmentException("Candidate resume URL must be at most 2000 characters.");
        }
    }

    private static CandidateView ToView(Candidate c) => new(c.Id, c.FirstName, c.LastName, c.Email, c.Phone, c.ResumeUrl);
}
