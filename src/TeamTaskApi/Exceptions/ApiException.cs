namespace TeamTaskApi.Exceptions;

/// <summary>
/// İş kuralı ve API hatalarını uygun HTTP durum kodu ve kısa hata kodu ile bildirmek için kullanılır.
/// </summary>
public class ApiException : Exception
{
    public int StatusCode { get; }
    public string ErrorCode { get; }

    public ApiException(int statusCode, string errorCode, string message) : base(message)
    {
        StatusCode = statusCode;
        ErrorCode = errorCode;
    }

    public static ApiException BadRequest(string errorCode, string message) =>
        new(StatusCodes.Status400BadRequest, errorCode, message);

    public static ApiException Unauthorized(string errorCode, string message) =>
        new(StatusCodes.Status401Unauthorized, errorCode, message);

    public static ApiException Forbidden(string errorCode, string message) =>
        new(StatusCodes.Status403Forbidden, errorCode, message);

    public static ApiException NotFound(string errorCode, string message) =>
        new(StatusCodes.Status404NotFound, errorCode, message);

    public static ApiException Conflict(string errorCode, string message) =>
        new(StatusCodes.Status409Conflict, errorCode, message);
}
