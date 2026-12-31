using System.ComponentModel.DataAnnotations;
using TeamTaskApi.Models;

namespace TeamTaskApi.Dtos;

public class CreateTaskRequest
{
    [Required(ErrorMessage = "Başlık zorunludur.")]
    [MaxLength(200, ErrorMessage = "Başlık en fazla 200 karakter olabilir.")]
    public string Title { get; set; } = string.Empty;

    [MaxLength(2000, ErrorMessage = "Açıklama en fazla 2000 karakter olabilir.")]
    public string? Description { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Geçerli bir atanan kullanıcı ID'si girilmelidir.")]
    public int AssignedUserId { get; set; }

    public TaskPriority Priority { get; set; } = TaskPriority.Medium;

    public DateTime DueDate { get; set; }
}

public class UpdateTaskRequest
{
    [Required(ErrorMessage = "Başlık zorunludur.")]
    [MaxLength(200, ErrorMessage = "Başlık en fazla 200 karakter olabilir.")]
    public string Title { get; set; } = string.Empty;

    [MaxLength(2000, ErrorMessage = "Açıklama en fazla 2000 karakter olabilir.")]
    public string? Description { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Geçerli bir atanan kullanıcı ID'si girilmelidir.")]
    public int AssignedUserId { get; set; }

    public TaskPriority Priority { get; set; } = TaskPriority.Medium;

    public DateTime DueDate { get; set; }
}

public class ChangeTaskStatusRequest
{
    public TaskItemStatus NewStatus { get; set; }
}

public class CreateSubtaskRequest
{
    [Required(ErrorMessage = "Alt görev başlığı zorunludur.")]
    [MaxLength(200, ErrorMessage = "Alt görev başlığı en fazla 200 karakter olabilir.")]
    public string Title { get; set; } = string.Empty;
}

public record SubtaskResponse(
    int Id,
    int TaskItemId,
    string Title,
    bool IsCompleted,
    DateTime? CompletedAt,
    DateTime CreatedAt);

public record TaskStatusHistoryResponse(
    int Id,
    int TaskItemId,
    TaskItemStatus FromStatus,
    TaskItemStatus ToStatus,
    int ChangedByUserId,
    string ChangedByUserName,
    DateTime ChangedAt);

public record TaskSummaryResponse(
    int Id,
    string Title,
    int AssignedUserId,
    string AssignedUserName,
    TaskPriority Priority,
    DateTime DueDate,
    TaskItemStatus Status,
    int SubtaskCount,
    int CompletedSubtaskCount,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public record TaskDetailResponse(
    int Id,
    string Title,
    string? Description,
    int AssignedUserId,
    string AssignedUserName,
    TaskPriority Priority,
    DateTime DueDate,
    TaskItemStatus Status,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    IReadOnlyList<SubtaskResponse> Subtasks);
