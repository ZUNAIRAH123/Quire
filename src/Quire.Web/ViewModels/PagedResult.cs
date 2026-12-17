namespace Quire.Web.ViewModels;

/// <summary>One page of a longer list, plus what the page links need to know.</summary>
public record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount) : IPagedResult
{
    public int TotalPages => Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));
}

public interface IPagedResult
{
    int Page { get; }
    int TotalPages { get; }
    int TotalCount { get; }
}
