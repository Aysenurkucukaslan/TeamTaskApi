/// <summary>
/// // İş yükü raporunda her kullanıcı için dönülecek özet alanları tanımlar.
/// </summary>

using TeamTaskApi.Models;

namespace TeamTaskApi.Dtos;

public record UserWorkloadReportItem(
    int UserId,
    string UserName,
    UserRole Role,
    int OpenTaskCount,
    int OverdueTaskCount,
    double? AverageCompletionHours,
    int CompletedLast30DaysCount);
