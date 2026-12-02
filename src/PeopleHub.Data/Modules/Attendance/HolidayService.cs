using Microsoft.EntityFrameworkCore;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Providers;
using PeopleHub.Data.Services;

namespace PeopleHub.Data.Modules.Attendance;

public interface IHolidayService
{
    Task<IReadOnlyList<HolidayDto>> ListAsync(int? year, CancellationToken ct = default);
    Task<HolidayDto> GetAsync(Guid id, CancellationToken ct = default);
    Task<HolidayDto> CreateAsync(HolidayInput input, CancellationToken ct = default);
    Task<HolidayDto> UpdateAsync(Guid id, HolidayInput input, CancellationToken ct = default);
    Task DeleteAsync(Guid id, CancellationToken ct = default);
}

public sealed class HolidayService : IHolidayService
{
    private readonly PeopleHubDbContext _db;

    public HolidayService(PeopleHubDbContext db) => _db = db ?? throw new ArgumentNullException(nameof(db));

    public async Task<IReadOnlyList<HolidayDto>> ListAsync(int? year, CancellationToken ct = default)
    {
        IQueryable<Holiday> query = _db.Holidays.AsNoTracking();
        if (year is int y)
        {
            if (y < 1900 || y > 9999) throw new InvalidAttendanceException("Year must be between 1900 and 9999.");
            var first = new DateOnly(y, 1, 1);
            var last = new DateOnly(y, 12, 31);
            query = query.Where(h => h.Date >= first && h.Date <= last);
        }
        List<Holiday> rows = await query.OrderBy(h => h.Date).ToListAsync(ct);
        return rows.Select(ToDto).ToList();
    }

    public async Task<HolidayDto> GetAsync(Guid id, CancellationToken ct = default) =>
        ToDto(await _db.Holidays.AsNoTracking().FirstOrDefaultAsync(h => h.Id == id, ct)
            ?? throw new EntityNotFoundException(nameof(Holiday), id));

    public async Task<HolidayDto> CreateAsync(HolidayInput input, CancellationToken ct = default)
    {
        Validate(input);
        if (await _db.Holidays.AnyAsync(h => h.Date == input.Date, ct))
        {
            throw new DuplicateHolidayException(input.Date);
        }
        var holiday = new Holiday { Date = input.Date, Name = input.Name.Trim(), Location = Clean(input.Location) };
        _db.Holidays.Add(holiday);
        await SaveAsync(input.Date, ct);
        return ToDto(holiday);
    }

    public async Task<HolidayDto> UpdateAsync(Guid id, HolidayInput input, CancellationToken ct = default)
    {
        Validate(input);
        Holiday holiday = await _db.Holidays.FirstOrDefaultAsync(h => h.Id == id, ct)
            ?? throw new EntityNotFoundException(nameof(Holiday), id);
        if (holiday.Date != input.Date && await _db.Holidays.AnyAsync(h => h.Date == input.Date, ct))
        {
            throw new DuplicateHolidayException(input.Date);
        }
        holiday.Date = input.Date;
        holiday.Name = input.Name.Trim();
        holiday.Location = Clean(input.Location);
        await SaveAsync(input.Date, ct);
        return ToDto(holiday);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        Holiday holiday = await _db.Holidays.FirstOrDefaultAsync(h => h.Id == id, ct)
            ?? throw new EntityNotFoundException(nameof(Holiday), id);
        _db.Holidays.Remove(holiday);
        await _db.SaveChangesAsync(ct);
    }

    // Two concurrent creates for one date race past the AnyAsync check; the unique index decides.
    private async Task SaveAsync(DateOnly date, CancellationToken ct)
    {
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (DbErrorClassifier.IsUniqueViolation(ex))
        {
            throw new DuplicateHolidayException(date);
        }
    }

    private static void Validate(HolidayInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (string.IsNullOrWhiteSpace(input.Name) || input.Name.Trim().Length > 200)
        {
            throw new InvalidAttendanceException("Holiday name is required and may be at most 200 characters.");
        }
        if (input.Location is not null && input.Location.Trim().Length > 100)
        {
            throw new InvalidAttendanceException("Holiday location may be at most 100 characters.");
        }
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static HolidayDto ToDto(Holiday h) => new(h.Id, h.Date, h.Name, h.Location);
}
