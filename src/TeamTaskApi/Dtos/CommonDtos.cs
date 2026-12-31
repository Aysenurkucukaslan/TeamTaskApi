/// <summary>
///  Tüm endpoint'lerde ortak kullanılan hata cevabı (ErrorResponse) ve sayfalama (PagedResponse) modellerini içerir.
/// </summary>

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
