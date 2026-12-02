namespace PeopleHub.Data.Services;

/// <summary>One page of a list query; Page is 1-based.</summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);

internal static class Paging
{
    public const int MaxPageSize = 200;

    public static void Validate(int page, int pageSize)
    {
        if (page < 1) throw new ArgumentOutOfRangeException(nameof(page), page, "Page must be at least 1.");
        if (pageSize < 1 || pageSize > MaxPageSize)
        {
            throw new ArgumentOutOfRangeException(nameof(pageSize), pageSize, $"Page size must be between 1 and {MaxPageSize}.");
        }
    }
}
