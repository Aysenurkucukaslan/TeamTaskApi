/// <summary>
///  Bir ana göreve bağlı alt görevleri (Subtasks) ve tamamlanma durumunu temsil eder.
/// </summary>

namespace TeamTaskApi.Models;

public class Subtask
{
    public int Id { get; set; }
    public int TaskItemId { get; set; }
    public TaskItem TaskItem { get; set; } = null!;
    public string Title { get; set; } = string.Empty;
    public bool IsCompleted { get; set; }
    public DateTime? CompletedAt { get; set; }
    public DateTime CreatedAt { get; set; }
}
