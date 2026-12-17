namespace TuitionCenter.BAL.Common;

/// <summary>Page number and size taken from the query string, already clamped to safe values.</summary>
public readonly record struct Paging(int Page, int PageSize)
{
    /// <summary>Rows to skip in the database query.</summary>
    public int Skip => (Page - 1) * PageSize;

    /// <summary>Page defaults to 1; size defaults to <paramref name="defaultSize"/> and is kept between 1 and <paramref name="maxSize"/>.</summary>
    /// <param name="page">Page number, starting at 1 (optional).</param>
    /// <param name="pageSize">Rows per page (optional).</param>
    /// <param name="defaultSize">The page size when none is given.</param>
    /// <param name="maxSize">The largest page size allowed.</param>
    /// <returns>The page number and page size to use.</returns>
    public static Paging From(int? page, int? pageSize, int defaultSize = 20, int maxSize = 100) =>
        new(Math.Max(page ?? 1, 1), Math.Clamp(pageSize ?? defaultSize, 1, maxSize));
}
