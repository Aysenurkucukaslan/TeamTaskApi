using System.Text.Json;
using TeamTaskApi.Dtos;
using TeamTaskApi.Exceptions;

namespace TeamTaskApi.Middleware;

/// <summary>
/// Uygulama genelinde fırlatılan tüm hataları tutarlı bir JSON hata cevabına dönüştürür.
/// </summary>
public class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (ApiException ex)
        {
            await WriteErrorAsync(context, ex.StatusCode, ex.ErrorCode, ex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Beklenmeyen bir sunucu hatası oluştu.");
            await WriteErrorAsync(
                context,
                StatusCodes.Status500InternalServerError,
                "internal_server_error",
                "Sunucu tarafında beklenmeyen bir hata oluştu.");
        }
    }

    private static async Task WriteErrorAsync(HttpContext context, int statusCode, string code, string message)
    {
        if (context.Response.HasStarted)
        {
            return;
        }

        context.Response.ContentType = "application/json; charset=utf-8";
        context.Response.StatusCode = statusCode;

        var payload = new ErrorResponse(code, message, statusCode, DateTime.UtcNow);
        await context.Response.WriteAsync(JsonSerializer.Serialize(payload, JsonOptions));
    }
}
