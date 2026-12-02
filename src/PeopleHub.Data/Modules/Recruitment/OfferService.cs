using System.Data;
using Microsoft.EntityFrameworkCore;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Services;

namespace PeopleHub.Data.Modules.Recruitment;

public interface IOfferService
{
    /// <summary>Creates a Draft offer. The application must be Interviewing or Offered with no other open (Draft/Extended) offer.</summary>
    Task<OfferView> CreateAsync(OfferInput input, CancellationToken ct = default);
    Task<OfferView> GetAsync(Guid id, CancellationToken ct = default);
    Task<PagedResult<OfferView>> ListAsync(OfferFilter filter, int page = 1, int pageSize = 25, CancellationToken ct = default);

    /// <summary>Draft to Extended; moves an Interviewing application to Offered.</summary>
    Task<OfferView> ExtendAsync(Guid id, CancellationToken ct = default);

    /// <summary>Extended to Accepted and converts the candidate to an employee (see <see cref="IApplicationService"/>).</summary>
    Task<OfferAcceptanceResult> AcceptAsync(Guid id, AcceptOfferInput input, CancellationToken ct = default);

    /// <summary>Extended to Declined; an Offered application becomes Withdrawn.</summary>
    Task<OfferView> DeclineAsync(Guid id, CancellationToken ct = default);

    /// <summary>Draft/Extended to Expired; allowed only after the expiry date.</summary>
    Task<OfferView> ExpireAsync(Guid id, CancellationToken ct = default);

    /// <summary>Employer-side Draft/Extended to Withdrawn.</summary>
    Task<OfferView> WithdrawAsync(Guid id, CancellationToken ct = default);
}

public sealed class OfferService : IOfferService
{
    private readonly PeopleHubDbContext _db;
    private readonly IApplicationService _applications;
    private readonly TimeProvider _time;

    public OfferService(PeopleHubDbContext db, IApplicationService applications, TimeProvider? timeProvider = null)
    {
        _db = db;
        _applications = applications;
        _time = timeProvider ?? TimeProvider.System;
    }

    private DateOnly Today => DateOnly.FromDateTime(_time.GetUtcNow().UtcDateTime);

    public async Task<OfferView> CreateAsync(OfferInput input, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        string currency = (input.Currency ?? string.Empty).Trim().ToUpperInvariant();
        if (currency.Length != 3 || !currency.All(char.IsAsciiLetter))
        {
            throw new InvalidRecruitmentException("Currency must be a 3-letter code.");
        }
        if (input.Salary < 0)
        {
            throw new InvalidRecruitmentException("Salary cannot be negative.");
        }
        if (input.ExpiresOn < Today)
        {
            throw new InvalidRecruitmentException("The offer expiry date cannot be in the past.");
        }
        if (input.StartDate < Today)
        {
            throw new InvalidRecruitmentException("The offer start date cannot be in the past.");
        }

        Guid id = await TransactionRunner.ExecuteAsync(_db, "CreateOffer", IsolationLevel.Serializable, async token =>
        {
            _db.ChangeTracker.Clear();
            ApplicationStatus? status = await _db.JobApplications.AsNoTracking()
                .Where(a => a.Id == input.JobApplicationId).Select(a => (ApplicationStatus?)a.Status).FirstOrDefaultAsync(token);
            if (status is null) throw new EntityNotFoundException(nameof(JobApplication), input.JobApplicationId);
            if (status is not (ApplicationStatus.Interviewing or ApplicationStatus.Offered))
            {
                throw new InvalidStateTransitionException(
                    $"Application '{input.JobApplicationId}' is {status}; offers can be created only in Interviewing or Offered.");
            }
            if (await _db.Offers.AnyAsync(o => o.JobApplicationId == input.JobApplicationId
                    && (o.Status == OfferStatus.Draft || o.Status == OfferStatus.Extended), token))
            {
                throw new InvalidStateTransitionException($"Application '{input.JobApplicationId}' already has an open offer.");
            }

            var offer = new Offer
            {
                JobApplicationId = input.JobApplicationId,
                Salary = input.Salary,
                Currency = currency,
                StartDate = input.StartDate,
                ExpiresOn = input.ExpiresOn,
                Status = OfferStatus.Draft,
            };
            _db.Offers.Add(offer);
            await _db.SaveChangesAsync(token);
            return offer.Id;
        }, ct);
        return await GetAsync(id, ct);
    }

    public async Task<OfferView> GetAsync(Guid id, CancellationToken ct = default) =>
        await _db.Offers.AsNoTracking().Where(o => o.Id == id).Select(ToView).FirstOrDefaultAsync(ct)
            ?? throw new EntityNotFoundException(nameof(Offer), id);

    public async Task<PagedResult<OfferView>> ListAsync(OfferFilter filter, int page = 1, int pageSize = 25, CancellationToken ct = default)
    {
        Paging.Validate(page, pageSize);
        IQueryable<Offer> query = _db.Offers.AsNoTracking();
        if (filter.JobApplicationId is Guid application) query = query.Where(o => o.JobApplicationId == application);
        if (filter.Status is OfferStatus status) query = query.Where(o => o.Status == status);

        int total = await query.CountAsync(ct);
        List<OfferView> rows = await query
            .OrderByDescending(o => o.CreatedAt).ThenBy(o => o.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(ToView).ToListAsync(ct);
        return new PagedResult<OfferView>(rows, page, pageSize, total);
    }

    public async Task<OfferView> ExtendAsync(Guid id, CancellationToken ct = default)
    {
        await ChangeAsync(id, new[] { OfferStatus.Draft }, OfferStatus.Extended, async (offer, token) =>
        {
            if (offer.ExpiresOn < Today) throw new OfferExpiredException(offer.Id, offer.ExpiresOn);
            JobApplication app = await _db.JobApplications.FirstAsync(a => a.Id == offer.JobApplicationId, token);
            if (app.Status == ApplicationStatus.Interviewing) app.Status = ApplicationStatus.Offered;
            else if (app.Status != ApplicationStatus.Offered)
            {
                throw new InvalidStateTransitionException($"Application '{app.Id}' is {app.Status}; an offer can be extended only in Interviewing or Offered.");
            }
        }, ct);
        return await GetAsync(id, ct);
    }

    public async Task<OfferAcceptanceResult> AcceptAsync(Guid id, AcceptOfferInput input, CancellationToken ct = default)
    {
        Guid applicationId = await _db.Offers.AsNoTracking().Where(o => o.Id == id).Select(o => (Guid?)o.JobApplicationId).FirstOrDefaultAsync(ct)
            ?? throw new EntityNotFoundException(nameof(Offer), id);
        return await _applications.AcceptOfferAsync(applicationId, input, id, ct);
    }

    public async Task<OfferView> DeclineAsync(Guid id, CancellationToken ct = default)
    {
        Guid applicationId = Guid.Empty;
        await ChangeAsync(id, new[] { OfferStatus.Extended }, OfferStatus.Declined, (offer, _) =>
        {
            applicationId = offer.JobApplicationId;
            return Task.CompletedTask;
        }, ct);

        ApplicationStatus? status = await _db.JobApplications.AsNoTracking()
            .Where(a => a.Id == applicationId).Select(a => (ApplicationStatus?)a.Status).FirstOrDefaultAsync(ct);
        if (status == ApplicationStatus.Offered)
        {
            await _applications.WithdrawAsync(applicationId, ct);
        }
        return await GetAsync(id, ct);
    }

    public async Task<OfferView> ExpireAsync(Guid id, CancellationToken ct = default)
    {
        await ChangeAsync(id, new[] { OfferStatus.Draft, OfferStatus.Extended }, OfferStatus.Expired, (offer, _) =>
        {
            if (offer.ExpiresOn >= Today)
            {
                throw new InvalidStateTransitionException($"Offer '{offer.Id}' expires on {offer.ExpiresOn:yyyy-MM-dd} and cannot be expired yet.");
            }
            return Task.CompletedTask;
        }, ct);
        return await GetAsync(id, ct);
    }

    public async Task<OfferView> WithdrawAsync(Guid id, CancellationToken ct = default)
    {
        await ChangeAsync(id, new[] { OfferStatus.Draft, OfferStatus.Extended }, OfferStatus.Withdrawn, (_, _) => Task.CompletedTask, ct);
        return await GetAsync(id, ct);
    }

    // Offer has no version column: the conditional no-op update locks the row while its status still matches,
    // then the change is a tracked save so it is audited.
    private async Task ChangeAsync(
        Guid id, OfferStatus[] allowedFrom, OfferStatus target, Func<Offer, CancellationToken, Task> extra, CancellationToken ct)
    {
        await TransactionRunner.ExecuteAsync(_db, "ChangeOffer", IsolationLevel.ReadCommitted, async token =>
        {
            _db.ChangeTracker.Clear();
            DateTimeOffset now = _time.GetUtcNow();
            int locked = await _db.Offers.Where(o => o.Id == id && allowedFrom.Contains(o.Status))
                .ExecuteUpdateAsync(s => s.SetProperty(o => o.UpdatedAt, now), token);
            if (locked == 0)
            {
                OfferStatus? current = await _db.Offers.AsNoTracking()
                    .Where(o => o.Id == id).Select(o => (OfferStatus?)o.Status).FirstOrDefaultAsync(token);
                if (current is null) throw new EntityNotFoundException(nameof(Offer), id);
                throw new InvalidStateTransitionException($"Offer '{id}' is {current}; it cannot become {target}.");
            }

            Offer offer = await _db.Offers.FirstAsync(o => o.Id == id, token);
            await extra(offer, token);
            offer.Status = target;
            await _db.SaveChangesAsync(token);
            return true;
        }, ct);
    }

    private static readonly System.Linq.Expressions.Expression<Func<Offer, OfferView>> ToView =
        o => new OfferView(o.Id, o.JobApplicationId, o.Salary, o.Currency, o.StartDate, o.ExpiresOn, o.Status);
}
