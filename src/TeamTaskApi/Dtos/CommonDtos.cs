namespace TeamTaskApi.Dtos;

public record ErrorResponse(
    string Code,
    string Message,
    int Status,
    DateTime Timestamp);

public record PagedResponse<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);
