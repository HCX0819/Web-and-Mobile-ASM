using Microsoft.EntityFrameworkCore;

namespace CondoCare.ViewModels.Shared;

// Paging metadata used by the _Pagination partial view.
public interface IPaged
{
    int Page { get; }
    int TotalPages { get; }
    int TotalCount { get; }
}

public class PagedList<T> : IPaged
{
    public List<T> Items { get; init; } = [];
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalCount { get; init; }
    public int TotalPages => Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));

    public static async Task<PagedList<T>> CreateAsync(IQueryable<T> query, int page, int pageSize = 10)
    {
        int count = await query.CountAsync();
        int pages = Math.Max(1, (int)Math.Ceiling(count / (double)pageSize));
        page = Math.Clamp(page, 1, pages);
        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return new PagedList<T> { Items = items, Page = page, PageSize = pageSize, TotalCount = count };
    }
}
