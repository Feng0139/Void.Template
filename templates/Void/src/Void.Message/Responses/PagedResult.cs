namespace Void.Message.Responses;

public sealed record PagedResult<T>(
    IReadOnlyList<T> Items,
    int PageIndex,
    int PageSize,
    long Total)
{
    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling((double)Total / PageSize);

    public bool HasPrevPage => PageIndex > 1;

    public bool HasNextPage => PageIndex < TotalPages;
}