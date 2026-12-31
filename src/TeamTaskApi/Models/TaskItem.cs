namespace TeamTaskApi.Models;

/// <summary>
/// System.Threading.Tasks.Task ile isim çakışması yaşamamak için TaskItem olarak adlandırıldı.
/// </summary>
public class TaskItem
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int AssignedUserId { get; set; }
    public User AssignedUser { get; set; } = null!;
    public TaskPriority Priority { get; set; } = TaskPriority.Medium;
    public DateTime DueDate { get; set; }
    public TaskItemStatus Status { get; set; } = TaskItemStatus.ToDo;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public ICollection<Subtask> Subtasks { get; set; } = new List<Subtask>();
    public ICollection<TaskStatusHistory> StatusHistory { get; set; } = new List<TaskStatusHistory>();
}
