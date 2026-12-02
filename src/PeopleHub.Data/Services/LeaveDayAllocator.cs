using PeopleHub.Data;

namespace PeopleHub.Data.Services;

/// <summary>Splits a leave request's days across the calendar years it spans.</summary>
public static class LeaveDayAllocator
{
    /// <summary>Number of Monday-Friday days in the inclusive range.</summary>
    public static int CountWorkingDays(DateOnly start, DateOnly end) => CountWorkingDays(start, end, null);

    /// <summary>Number of Monday-Friday days in the inclusive range that are not in <paramref name="holidays"/>.</summary>
    public static int CountWorkingDays(DateOnly start, DateOnly end, IReadOnlySet<DateOnly>? holidays)
    {
        int count = 0;
        for (DateOnly d = start; d <= end; d = d.AddDays(1))
        {
            if (d.DayOfWeek != DayOfWeek.Saturday && d.DayOfWeek != DayOfWeek.Sunday && holidays?.Contains(d) != true)
            {
                count++;
            }
        }
        return count;
    }

    /// <summary>Loads the holiday dates in the inclusive range for use with the holiday-aware overloads.</summary>
    public static async Task<IReadOnlySet<DateOnly>> LoadHolidaysAsync(
        PeopleHubDbContext db, DateOnly start, DateOnly end, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(db);
        List<DateOnly> dates = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToListAsync(
            db.Holidays.Where(h => h.Date >= start && h.Date <= end).Select(h => h.Date), cancellationToken);
        return dates.ToHashSet();
    }

    /// <summary>
    /// Allocates <paramref name="totalDays"/> to each year proportionally to its working days in the range
    /// (calendar days if the range has none). Shares are rounded to 2 places; the last year takes the remainder
    /// so the shares always sum to the total. A single-year range gets everything.
    /// </summary>
    public static IReadOnlyList<(int Year, decimal Days)> Allocate(DateOnly start, DateOnly end, decimal totalDays) =>
        Allocate(start, end, totalDays, null);

    /// <summary>Allocate, weighting each year by working days that exclude <paramref name="holidays"/>.</summary>
    public static IReadOnlyList<(int Year, decimal Days)> Allocate(
        DateOnly start, DateOnly end, decimal totalDays, IReadOnlySet<DateOnly>? holidays)
    {
        if (start.Year == end.Year)
        {
            return new[] { (start.Year, totalDays) };
        }

        var weights = new List<(int Year, int Weight)>();
        for (int year = start.Year; year <= end.Year; year++)
        {
            DateOnly from = year == start.Year ? start : new DateOnly(year, 1, 1);
            DateOnly to = year == end.Year ? end : new DateOnly(year, 12, 31);
            weights.Add((year, CountWorkingDays(from, to, holidays)));
        }

        if (weights.Sum(w => w.Weight) == 0)
        {
            weights = weights.Select(w =>
            {
                DateOnly from = w.Year == start.Year ? start : new DateOnly(w.Year, 1, 1);
                DateOnly to = w.Year == end.Year ? end : new DateOnly(w.Year, 12, 31);
                return (w.Year, to.DayNumber - from.DayNumber + 1);
            }).ToList();
        }

        int totalWeight = weights.Sum(w => w.Weight);
        var result = new List<(int Year, decimal Days)>();
        decimal allocated = 0m;
        for (int i = 0; i < weights.Count; i++)
        {
            decimal share = i == weights.Count - 1
                ? totalDays - allocated
                : decimal.Round(totalDays * weights[i].Weight / totalWeight, 2);
            allocated += share;
            if (share > 0m)
            {
                result.Add((weights[i].Year, share));
            }
        }
        return result;
    }
}
