using Microsoft.EntityFrameworkCore;
using TeamTaskApi.Data;
using TeamTaskApi.Exceptions;
using TeamTaskApi.Services;

namespace TeamTaskApi.Middleware;

/// <summary>
/// Tüm /api/* isteklerinde X-User-Id header'ını okur, veritabanında doğrular ve
/// Scoped CurrentUserAccessor üzerine yazar.
/// </summary>
public class CurrentUserMiddleware
{
    public const string HeaderName = "X-User-Id";
    private readonly RequestDelegate _next;

    public CurrentUserMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, AppDbContext db, ICurrentUserAccessor currentUserAccessor)
    {
        if (!context.Request.Path.StartsWithSegments("/api"))
        {
            await _next(context);
            return;
        }

        if (!context.Request.Headers.TryGetValue(HeaderName, out var headerValues) ||
            string.IsNullOrWhiteSpace(headerValues.FirstOrDefault()))
        {
            throw ApiException.Unauthorized(
                "missing_user_header",
                $"Bu istek için '{HeaderName}' başlığı (header) zorunludur.");
        }

        var rawValue = headerValues.First()!.Trim();
        if (!int.TryParse(rawValue, out var userId) || userId <= 0)
        {
            throw ApiException.Unauthorized(
                "invalid_user_header",
                $"'{HeaderName}' başlığı pozitif bir tam sayı olmalıdır.");
        }

        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
        if (user is null)
        {
            throw ApiException.Unauthorized(
                "user_not_found",
                $"ID'si {userId} olan kullanıcı bulunamadı.");
        }

        currentUserAccessor.CurrentUser = user;
        await _next(context);
    }
}
