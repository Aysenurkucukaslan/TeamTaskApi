using System.Data;
using Microsoft.EntityFrameworkCore;
using TeamTaskApi.Data;
using TeamTaskApi.Dtos;
using TeamTaskApi.Models;

namespace TeamTaskApi.Services;

/// <summary>
/// İş yükü raporu sorgusunu veritabanında tek bir toplu SQL sorgusuyla çalıştırır.
/// 10.000+ görevde tüm satırları belleğe çekmeden hızlı sonuç üretmek için tasarlanmıştır.
/// </summary>
public class ReportService
{
    private readonly AppDbContext _db;

    public ReportService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<UserWorkloadReportItem>> GetWorkloadReportAsync()
    {
        var now = DateTime.UtcNow;
        var thirtyDaysAgo = now.AddDays(-30);

        // EF Core SQLite provider'ı DateTime değerlerini "yyyy-MM-dd HH:mm:ss.fffffff" formatında saklar.
        var nowFormatted = now.ToString("yyyy-MM-dd HH:mm:ss.fffffff");
        var thirtyDaysAgoFormatted = thirtyDaysAgo.ToString("yyyy-MM-dd HH:mm:ss.fffffff");

        const string sql = """
            WITH DoneLast30 AS (
                SELECT
                    h.TaskItemId,
                    h.ChangedAt AS DoneAt,
                    (
                        SELECT MAX(p.ChangedAt)
                        FROM TaskStatusHistories p
                        WHERE p.TaskItemId = h.TaskItemId
                          AND p.ToStatus = 2
                          AND p.ChangedAt <= h.ChangedAt
                    ) AS StartedAt
                FROM TaskStatusHistories h
                WHERE h.ToStatus = 3
                  AND h.ChangedAt >= @thirtyDaysAgo
            ),
            CompletionStats AS (
                SELECT
                    t.AssignedUserId AS UserId,
                    COUNT(*) AS CompletedLast30DaysCount,
                    AVG((julianday(d.DoneAt) - julianday(d.StartedAt)) * 24.0) AS AverageCompletionHours
                FROM DoneLast30 d
                INNER JOIN TaskItems t ON t.Id = d.TaskItemId
                WHERE d.StartedAt IS NOT NULL
                GROUP BY t.AssignedUserId
            ),
            TaskCounts AS (
                SELECT
                    t.AssignedUserId AS UserId,
                    SUM(CASE WHEN t.Status IN (1, 2) THEN 1 ELSE 0 END) AS OpenTaskCount,
                    SUM(CASE WHEN t.Status <> 3 AND t.DueDate < @now THEN 1 ELSE 0 END) AS OverdueTaskCount
                FROM TaskItems t
                GROUP BY t.AssignedUserId
            )
            SELECT
                u.Id AS UserId,
                u.Name AS UserName,
                u.Role AS Role,
                COALESCE(tc.OpenTaskCount, 0) AS OpenTaskCount,
                COALESCE(tc.OverdueTaskCount, 0) AS OverdueTaskCount,
                cs.AverageCompletionHours AS AverageCompletionHours,
                COALESCE(cs.CompletedLast30DaysCount, 0) AS CompletedLast30DaysCount
            FROM Users u
            LEFT JOIN TaskCounts tc ON tc.UserId = u.Id
            LEFT JOIN CompletionStats cs ON cs.UserId = u.Id
            ORDER BY u.Id;
            """;

        var results = new List<UserWorkloadReportItem>();
        var connection = _db.Database.GetDbConnection();
        var shouldClose = connection.State != ConnectionState.Open;

        if (shouldClose)
        {
            await connection.OpenAsync();
        }

        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = sql;

            var nowParam = command.CreateParameter();
            nowParam.ParameterName = "@now";
            nowParam.Value = nowFormatted;
            command.Parameters.Add(nowParam);

            var thirtyDaysParam = command.CreateParameter();
            thirtyDaysParam.ParameterName = "@thirtyDaysAgo";
            thirtyDaysParam.Value = thirtyDaysAgoFormatted;
            command.Parameters.Add(thirtyDaysParam);

            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var avgHours = reader.IsDBNull(5)
                    ? (double?)null
                    : Math.Round(reader.GetDouble(5), 2);

                results.Add(new UserWorkloadReportItem(
                    UserId: reader.GetInt32(0),
                    UserName: reader.GetString(1),
                    Role: (UserRole)reader.GetInt32(2),
                    OpenTaskCount: reader.GetInt32(3),
                    OverdueTaskCount: reader.GetInt32(4),
                    AverageCompletionHours: avgHours,
                    CompletedLast30DaysCount: reader.GetInt32(6)));
            }
        }
        finally
        {
            if (shouldClose)
            {
                await connection.CloseAsync();
            }
        }

        return results;
    }
}
