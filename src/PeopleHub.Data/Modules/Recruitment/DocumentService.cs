using Microsoft.EntityFrameworkCore;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Services;

namespace PeopleHub.Data.Modules.Recruitment;

public interface IDocumentService
{
    Task<DocumentView> AddForCandidateAsync(Guid candidateId, DocumentInput input, CancellationToken ct = default);
    Task<DocumentView> AddForEmployeeAsync(Guid employeeId, DocumentInput input, CancellationToken ct = default);
    Task<IReadOnlyList<DocumentView>> ListForCandidateAsync(Guid candidateId, CancellationToken ct = default);
    Task<IReadOnlyList<DocumentView>> ListForEmployeeAsync(Guid employeeId, CancellationToken ct = default);
    Task DeleteAsync(Guid documentId, CancellationToken ct = default);
}

/// <summary>Document metadata only; the file itself lives in external storage referenced by StorageReference.</summary>
public sealed class DocumentService : IDocumentService
{
    private readonly PeopleHubDbContext _db;

    public DocumentService(PeopleHubDbContext db)
    {
        _db = db;
    }

    public async Task<DocumentView> AddForCandidateAsync(Guid candidateId, DocumentInput input, CancellationToken ct = default)
    {
        if (!await _db.Candidates.AnyAsync(c => c.Id == candidateId, ct))
        {
            throw new EntityNotFoundException(nameof(Candidate), candidateId);
        }
        return await AddAsync(new PersonDocument { CandidateId = candidateId }, input, ct);
    }

    public async Task<DocumentView> AddForEmployeeAsync(Guid employeeId, DocumentInput input, CancellationToken ct = default)
    {
        if (!await _db.Employees.AnyAsync(e => e.Id == employeeId, ct))
        {
            throw new EntityNotFoundException(nameof(Employee), employeeId);
        }
        return await AddAsync(new PersonDocument { EmployeeId = employeeId }, input, ct);
    }

    public async Task<IReadOnlyList<DocumentView>> ListForCandidateAsync(Guid candidateId, CancellationToken ct = default)
    {
        if (!await _db.Candidates.AsNoTracking().AnyAsync(c => c.Id == candidateId, ct))
        {
            throw new EntityNotFoundException(nameof(Candidate), candidateId);
        }
        return await ListAsync(_db.PersonDocuments.AsNoTracking().Where(d => d.CandidateId == candidateId), ct);
    }

    public async Task<IReadOnlyList<DocumentView>> ListForEmployeeAsync(Guid employeeId, CancellationToken ct = default)
    {
        if (!await _db.Employees.AsNoTracking().AnyAsync(e => e.Id == employeeId, ct))
        {
            throw new EntityNotFoundException(nameof(Employee), employeeId);
        }
        return await ListAsync(_db.PersonDocuments.AsNoTracking().Where(d => d.EmployeeId == employeeId), ct);
    }

    public async Task DeleteAsync(Guid documentId, CancellationToken ct = default)
    {
        PersonDocument document = await _db.PersonDocuments.FirstOrDefaultAsync(d => d.Id == documentId, ct)
            ?? throw new EntityNotFoundException(nameof(PersonDocument), documentId);
        _db.PersonDocuments.Remove(document);
        await _db.SaveChangesAsync(ct);
    }

    private async Task<DocumentView> AddAsync(PersonDocument document, DocumentInput input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        document.DocumentType = Required(input.DocumentType, "Document type", 50);
        document.FileName = Required(input.FileName, "File name", 260);
        document.StorageReference = Required(input.StorageReference, "Storage reference", 500);
        document.ContentType = string.IsNullOrWhiteSpace(input.ContentType) ? null : input.ContentType.Trim();
        if (document.ContentType is { Length: > 100 })
        {
            throw new InvalidRecruitmentException("Content type must be at most 100 characters.");
        }
        if (input.SizeBytes is < 0)
        {
            throw new InvalidRecruitmentException("Size cannot be negative.");
        }
        document.SizeBytes = input.SizeBytes;
        if (input.UploadedById is Guid uploader)
        {
            if (!await _db.Employees.AnyAsync(e => e.Id == uploader, ct))
            {
                throw new EntityNotFoundException(nameof(Employee), uploader);
            }
            document.UploadedById = uploader;
        }

        _db.PersonDocuments.Add(document);
        await _db.SaveChangesAsync(ct);
        return ToView(document);
    }

    private static Task<IReadOnlyList<DocumentView>> ListAsync(IQueryable<PersonDocument> query, CancellationToken ct) =>
        query.OrderByDescending(d => d.CreatedAt).ThenBy(d => d.Id).ToListAsync(ct)
            .ContinueWith(t => (IReadOnlyList<DocumentView>)t.Result.Select(ToView).ToList(), ct);

    private static string Required(string? value, string name, int max)
    {
        string trimmed = (value ?? string.Empty).Trim();
        if (trimmed.Length == 0) throw new InvalidRecruitmentException($"{name} is required.");
        if (trimmed.Length > max) throw new InvalidRecruitmentException($"{name} must be at most {max} characters.");
        return trimmed;
    }

    private static DocumentView ToView(PersonDocument d) =>
        new(d.Id, d.CandidateId, d.EmployeeId, d.DocumentType, d.FileName, d.StorageReference, d.ContentType, d.SizeBytes, d.UploadedById, d.CreatedAt);
}
