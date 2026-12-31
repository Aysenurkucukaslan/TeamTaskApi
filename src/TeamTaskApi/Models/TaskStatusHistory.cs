/// <summary>
/// Görevlerin durum geçiş geçmişini saklar.
/// </summary>   

namespace TeamTaskApi.Models;

public class TaskStatusHistory
{
    public int Id { get; set; }
    public int TaskItemId { get; set; }
    public TaskItem TaskItem { get; set; } = null!;
    public TaskItemStatus FromStatus { get; set; }
    public TaskItemStatus ToStatus { get; set; }
    public int ChangedByUserId { get; set; }
    public User ChangedByUser { get; set; } = null!;
    public DateTime ChangedAt { get; set; }
}
