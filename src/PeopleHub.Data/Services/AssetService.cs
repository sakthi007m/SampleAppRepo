using System.Data;
using Microsoft.EntityFrameworkCore;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Providers;

namespace PeopleHub.Data.Services;

public interface IAssetService
{
    /// <summary>Assigns an Available asset to an employee. Throws AssetAlreadyAssignedException if one is active.</summary>
    Task<AssetAssignment> AssignAsync(Guid assetId, Guid employeeId, string? notes = null, CancellationToken cancellationToken = default);

    /// <summary>Closes the asset's active assignment and marks the asset Available.</summary>
    Task<AssetAssignment> ReturnAsync(Guid assetId, CancellationToken cancellationToken = default);

    /// <summary>Creates an Available asset. The tag is stored upper-case and must be unique.</summary>
    Task<Asset> CreateAsync(string tag, string name, string? category, string? serialNumber, DateOnly? purchaseDate,
        decimal purchaseCost, CancellationToken cancellationToken = default);

    /// <summary>Updates descriptive fields (the tag is immutable). Retired assets cannot be edited.</summary>
    Task<Asset> UpdateAsync(Guid assetId, string name, string? category, string? serialNumber, DateOnly? purchaseDate,
        decimal purchaseCost, CancellationToken cancellationToken = default);

    /// <summary>Retires an Available or InRepair asset.</summary>
    Task<Asset> RetireAsync(Guid assetId, CancellationToken cancellationToken = default);

    Task<Asset> GetAsync(Guid assetId, CancellationToken cancellationToken = default);

    Task<PagedResult<Asset>> ListAsync(AssetStatus? status, string? search, int page = 1, int pageSize = 50,
        CancellationToken cancellationToken = default);

    Task<PagedResult<AssetAssignment>> ListAssignmentsAsync(Guid? assetId, Guid? employeeId, bool activeOnly,
        int page = 1, int pageSize = 50, CancellationToken cancellationToken = default);
}

public sealed class AssetService : IAssetService
{
    private readonly PeopleHubDbContext _db;

    public AssetService(PeopleHubDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public const string OpenAssignmentIndexName = "ux_asset_assignments_asset_open";

    public async Task<AssetAssignment> AssignAsync(Guid assetId, Guid employeeId, string? notes = null, CancellationToken cancellationToken = default)
    {
        try
        {
            return await AssignCoreAsync(assetId, employeeId, notes, cancellationToken);
        }
        catch (Exception ex) when (DbErrorClassifier.IsUniqueViolationOf(ex, OpenAssignmentIndexName))
        {
            throw new AssetAlreadyAssignedException(assetId, "it already has an active assignment.");
        }
    }

    private Task<AssetAssignment> AssignCoreAsync(Guid assetId, Guid employeeId, string? notes, CancellationToken cancellationToken)
    {
        return TransactionRunner.ExecuteAsync(_db, nameof(AssignAsync), IsolationLevel.Serializable, async ct =>
        {
            Asset asset = await _db.Assets.FirstOrDefaultAsync(a => a.Id == assetId, ct)
                ?? throw new EntityNotFoundException(nameof(Asset), assetId);

            await EmployeeGuard.EnsureActiveAsync(_db, employeeId, ct);

            bool hasActive = await _db.AssetAssignments.AnyAsync(a => a.AssetId == assetId && a.ReturnedAt == null, ct);
            if (hasActive)
            {
                throw new AssetAlreadyAssignedException(assetId, "it already has an active assignment.");
            }
            if (asset.Status != AssetStatus.Available)
            {
                throw new AssetAlreadyAssignedException(assetId, $"its status is {asset.Status}.");
            }

            var assignment = new AssetAssignment
            {
                AssetId = assetId,
                EmployeeId = employeeId,
                AssignedAt = DateTimeOffset.UtcNow,
                Notes = notes,
            };
            _db.AssetAssignments.Add(assignment);
            asset.Status = AssetStatus.Assigned;

            await _db.SaveChangesAsync(ct);
            return assignment;
        }, cancellationToken);
    }

    public Task<AssetAssignment> ReturnAsync(Guid assetId, CancellationToken cancellationToken = default)
    {
        return TransactionRunner.ExecuteAsync(_db, nameof(ReturnAsync), IsolationLevel.Serializable, async ct =>
        {
            Asset asset = await _db.Assets.FirstOrDefaultAsync(a => a.Id == assetId, ct)
                ?? throw new EntityNotFoundException(nameof(Asset), assetId);

            AssetAssignment assignment = await _db.AssetAssignments
                .FirstOrDefaultAsync(a => a.AssetId == assetId && a.ReturnedAt == null, ct)
                ?? throw new InvalidStateTransitionException($"Asset '{assetId}' has no active assignment to return.");

            assignment.ReturnedAt = DateTimeOffset.UtcNow;
            asset.Status = AssetStatus.Available;

            await _db.SaveChangesAsync(ct);
            return assignment;
        }, cancellationToken);
    }

    public async Task<Asset> CreateAsync(string tag, string name, string? category, string? serialNumber,
        DateOnly? purchaseDate, decimal purchaseCost, CancellationToken cancellationToken = default)
    {
        string normalizedTag = NormalizeTag(tag);
        ValidateFields(name, category, serialNumber, purchaseCost);

        try
        {
            return await TransactionRunner.ExecuteAsync(_db, nameof(CreateAsync), IsolationLevel.ReadCommitted, async ct =>
            {
                if (await _db.Assets.AnyAsync(a => a.Tag == normalizedTag, ct))
                {
                    throw new DuplicateAssetTagException(normalizedTag);
                }

                var asset = new Asset
                {
                    Tag = normalizedTag,
                    Name = name.Trim(),
                    Category = category,
                    SerialNumber = serialNumber,
                    PurchaseDate = purchaseDate,
                    PurchaseCost = purchaseCost,
                    Status = AssetStatus.Available,
                };
                _db.Assets.Add(asset);
                await _db.SaveChangesAsync(ct);
                return asset;
            }, cancellationToken);
        }
        catch (Exception ex) when (DbErrorClassifier.IsUniqueViolation(ex))
        {
            throw new DuplicateAssetTagException(normalizedTag);
        }
    }

    public Task<Asset> UpdateAsync(Guid assetId, string name, string? category, string? serialNumber,
        DateOnly? purchaseDate, decimal purchaseCost, CancellationToken cancellationToken = default)
    {
        ValidateFields(name, category, serialNumber, purchaseCost);

        return TransactionRunner.ExecuteAsync(_db, nameof(UpdateAsync), IsolationLevel.ReadCommitted, async ct =>
        {
            Asset asset = await _db.Assets.FirstOrDefaultAsync(a => a.Id == assetId, ct)
                ?? throw new EntityNotFoundException(nameof(Asset), assetId);
            if (asset.Status == AssetStatus.Retired)
            {
                throw new InvalidStateTransitionException($"Asset '{assetId}' is Retired and cannot be edited.");
            }

            asset.Name = name.Trim();
            asset.Category = category;
            asset.SerialNumber = serialNumber;
            asset.PurchaseDate = purchaseDate;
            asset.PurchaseCost = purchaseCost;
            await _db.SaveChangesAsync(ct);
            return asset;
        }, cancellationToken);
    }

    public Task<Asset> RetireAsync(Guid assetId, CancellationToken cancellationToken = default)
    {
        return TransactionRunner.ExecuteAsync(_db, nameof(RetireAsync), IsolationLevel.Serializable, async ct =>
        {
            Asset asset = await _db.Assets.FirstOrDefaultAsync(a => a.Id == assetId, ct)
                ?? throw new EntityNotFoundException(nameof(Asset), assetId);
            if (asset.Status != AssetStatus.Available && asset.Status != AssetStatus.InRepair)
            {
                throw new InvalidStateTransitionException(
                    $"Asset '{assetId}' is {asset.Status}; only Available or InRepair assets can be retired.");
            }
            if (await _db.AssetAssignments.AnyAsync(a => a.AssetId == assetId && a.ReturnedAt == null, ct))
            {
                throw new InvalidStateTransitionException($"Asset '{assetId}' has an active assignment; return it before retiring.");
            }

            asset.Status = AssetStatus.Retired;
            await _db.SaveChangesAsync(ct);
            return asset;
        }, cancellationToken);
    }

    public async Task<Asset> GetAsync(Guid assetId, CancellationToken cancellationToken = default)
    {
        return await _db.Assets.AsNoTracking().FirstOrDefaultAsync(a => a.Id == assetId, cancellationToken)
            ?? throw new EntityNotFoundException(nameof(Asset), assetId);
    }

    public async Task<PagedResult<Asset>> ListAsync(AssetStatus? status, string? search, int page = 1, int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        Paging.Validate(page, pageSize);
        IQueryable<Asset> query = _db.Assets.AsNoTracking();
        if (status.HasValue) query = query.Where(a => a.Status == status.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            string term = search.Trim().ToLowerInvariant();
            query = query.Where(a => a.Name.ToLower().Contains(term) || a.Tag.ToLower().Contains(term));
        }

        int total = await query.CountAsync(cancellationToken);
        List<Asset> items = await query.OrderBy(a => a.Tag).Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(cancellationToken);
        return new PagedResult<Asset>(items, page, pageSize, total);
    }

    public async Task<PagedResult<AssetAssignment>> ListAssignmentsAsync(Guid? assetId, Guid? employeeId, bool activeOnly,
        int page = 1, int pageSize = 50, CancellationToken cancellationToken = default)
    {
        Paging.Validate(page, pageSize);
        IQueryable<AssetAssignment> query = _db.AssetAssignments.AsNoTracking();
        if (assetId.HasValue) query = query.Where(a => a.AssetId == assetId.Value);
        if (employeeId.HasValue) query = query.Where(a => a.EmployeeId == employeeId.Value);
        if (activeOnly) query = query.Where(a => a.ReturnedAt == null);

        int total = await query.CountAsync(cancellationToken);
        List<AssetAssignment> items = await query.OrderByDescending(a => a.AssignedAt).ThenBy(a => a.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return new PagedResult<AssetAssignment>(items, page, pageSize, total);
    }

    private static string NormalizeTag(string tag)
    {
        if (string.IsNullOrWhiteSpace(tag) || tag.Trim().Length > 50)
        {
            throw new InvalidAssetException("Asset tag is required and may be at most 50 characters.");
        }
        return tag.Trim().ToUpperInvariant();
    }

    private static void ValidateFields(string name, string? category, string? serialNumber, decimal purchaseCost)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 200)
        {
            throw new InvalidAssetException("Asset name is required and may be at most 200 characters.");
        }
        if (category is not null && category.Length > 100)
        {
            throw new InvalidAssetException("Asset category may be at most 100 characters.");
        }
        if (serialNumber is not null && serialNumber.Length > 100)
        {
            throw new InvalidAssetException("Asset serial number may be at most 100 characters.");
        }
        if (purchaseCost < 0m || decimal.Round(purchaseCost, 2) != purchaseCost)
        {
            throw new InvalidAssetException($"Purchase cost must be non-negative with at most 2 decimals; got {purchaseCost}.");
        }
    }
}
