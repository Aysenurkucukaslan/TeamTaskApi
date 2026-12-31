using TeamTaskApi.Models;

namespace TeamTaskApi.Dtos;

public record UserResponse(
    int Id,
    string Name,
    UserRole Role);
