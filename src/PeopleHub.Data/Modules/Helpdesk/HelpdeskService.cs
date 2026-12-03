using Microsoft.EntityFrameworkCore;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Services;

namespace PeopleHub.Data.Modules.Helpdesk;

public interface IHelpdeskService
{
    Task<PagedResult<HelpdeskCaseDto>> ListAsync(HelpdeskCaseStatus? status, Guid? requesterId, int page, int pageSize, CancellationToken ct = default);
    Task<HelpdeskCaseDto> GetAsync(Guid id, CancellationToken ct = default);
    Task<HelpdeskCaseDto> CreateAsync(CreateHelpdeskCaseInput input, CancellationToken ct = default);
    Task<HelpdeskCaseDto> AssignAsync(Guid id, Guid assigneeId, CancellationToken ct = default);
    Task<HelpdeskCaseDto> UpdateStatusAsync(Guid id, HelpdeskCaseStatus status, CancellationToken ct = default);
    Task<IReadOnlyList<HelpdeskCaseCommentDto>> ListCommentsAsync(Guid caseId, CancellationToken ct = default);
    Task<HelpdeskCaseCommentDto> AddCommentAsync(Guid caseId, Guid authorId, string body, CancellationToken ct = default);
}

public sealed class HelpdeskService : IHelpdeskService
{
    private readonly PeopleHubDbContext _db;

    public HelpdeskService(PeopleHubDbContext db) => _db = db ?? throw new ArgumentNullException(nameof(db));

    public async Task<PagedResult<HelpdeskCaseDto>> ListAsync(
        HelpdeskCaseStatus? status, Guid? requesterId, int page, int pageSize, CancellationToken ct = default)
    {
        Paging.Validate(page, pageSize);
        IQueryable<HelpdeskCase> query = _db.HelpdeskCases.AsNoTracking();
        if (status is HelpdeskCaseStatus s) query = query.Where(c => c.Status == s);
        if (requesterId is Guid r) query = query.Where(c => c.RequesterId == r);

        query = query.OrderByDescending(c => c.CreatedAt);
        int total = await query.CountAsync(ct);
        List<HelpdeskCase> rows = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new PagedResult<HelpdeskCaseDto>(rows.Select(ToDto).ToList(), page, pageSize, total);
    }

    public async Task<HelpdeskCaseDto> GetAsync(Guid id, CancellationToken ct = default) =>
        ToDto(await _db.HelpdeskCases.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new EntityNotFoundException(nameof(HelpdeskCase), id));

    public async Task<HelpdeskCaseDto> CreateAsync(CreateHelpdeskCaseInput input, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (string.IsNullOrWhiteSpace(input.Subject) || input.Subject.Trim().Length > 250)
        {
            throw new PeopleHubDomainException("Subject is required and may be at most 250 characters.");
        }
        if (string.IsNullOrWhiteSpace(input.Category) || input.Category.Trim().Length > 100)
        {
            throw new PeopleHubDomainException("Category is required and may be at most 100 characters.");
        }
        if (!await _db.Employees.AnyAsync(e => e.Id == input.RequesterId, ct))
        {
            throw new EntityNotFoundException(nameof(Employee), input.RequesterId);
        }

        var helpdeskCase = new HelpdeskCase
        {
            RequesterId = input.RequesterId, Subject = input.Subject.Trim(),
            Description = string.IsNullOrWhiteSpace(input.Description) ? null : input.Description.Trim(),
            Category = input.Category.Trim(), Priority = input.Priority, Status = HelpdeskCaseStatus.Open,
        };
        _db.HelpdeskCases.Add(helpdeskCase);
        await _db.SaveChangesAsync(ct);
        return ToDto(helpdeskCase);
    }

    public async Task<HelpdeskCaseDto> AssignAsync(Guid id, Guid assigneeId, CancellationToken ct = default)
    {
        HelpdeskCase helpdeskCase = await _db.HelpdeskCases.FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new EntityNotFoundException(nameof(HelpdeskCase), id);
        if (!await _db.Employees.AnyAsync(e => e.Id == assigneeId, ct))
        {
            throw new EntityNotFoundException(nameof(Employee), assigneeId);
        }
        helpdeskCase.AssigneeId = assigneeId;
        if (helpdeskCase.Status == HelpdeskCaseStatus.Open)
        {
            helpdeskCase.Status = HelpdeskCaseStatus.InProgress;
        }
        await _db.SaveChangesAsync(ct);
        return ToDto(helpdeskCase);
    }

    public async Task<HelpdeskCaseDto> UpdateStatusAsync(Guid id, HelpdeskCaseStatus status, CancellationToken ct = default)
    {
        HelpdeskCase helpdeskCase = await _db.HelpdeskCases.FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new EntityNotFoundException(nameof(HelpdeskCase), id);
        helpdeskCase.Status = status;
        helpdeskCase.ResolvedAt = status is HelpdeskCaseStatus.Resolved or HelpdeskCaseStatus.Closed
            ? (helpdeskCase.ResolvedAt ?? DateTimeOffset.UtcNow)
            : null;
        await _db.SaveChangesAsync(ct);
        return ToDto(helpdeskCase);
    }

    public async Task<IReadOnlyList<HelpdeskCaseCommentDto>> ListCommentsAsync(Guid caseId, CancellationToken ct = default)
    {
        List<HelpdeskCaseComment> rows = await _db.HelpdeskCaseComments.AsNoTracking()
            .Where(c => c.CaseId == caseId).OrderBy(c => c.CreatedAt).ToListAsync(ct);
        return rows.Select(ToDto).ToList();
    }

    public async Task<HelpdeskCaseCommentDto> AddCommentAsync(Guid caseId, Guid authorId, string body, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(body) || body.Trim().Length > 4000)
        {
            throw new PeopleHubDomainException("Comment body is required and may be at most 4000 characters.");
        }
        if (!await _db.HelpdeskCases.AnyAsync(c => c.Id == caseId, ct))
        {
            throw new EntityNotFoundException(nameof(HelpdeskCase), caseId);
        }
        if (!await _db.Employees.AnyAsync(e => e.Id == authorId, ct))
        {
            throw new EntityNotFoundException(nameof(Employee), authorId);
        }

        var comment = new HelpdeskCaseComment { CaseId = caseId, AuthorId = authorId, Body = body.Trim() };
        _db.HelpdeskCaseComments.Add(comment);
        await _db.SaveChangesAsync(ct);
        return ToDto(comment);
    }

    private static HelpdeskCaseDto ToDto(HelpdeskCase c) => new(
        c.Id, c.RequesterId, c.AssigneeId, c.Subject, c.Description, c.Category, c.Priority, c.Status, c.ResolvedAt, c.CreatedAt);

    private static HelpdeskCaseCommentDto ToDto(HelpdeskCaseComment c) => new(c.Id, c.CaseId, c.AuthorId, c.Body, c.CreatedAt);
}
