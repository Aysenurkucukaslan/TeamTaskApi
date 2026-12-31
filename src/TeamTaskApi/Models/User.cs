/// <summary>
///  Veritabanındaki Users tablosunu ve kullanıcıya atanan görevlerle ilişkisini temsil eder.
/// </summary>

namespace TeamTaskApi.Models;

public class User
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public UserRole Role { get; set; }

    public ICollection<TaskItem> AssignedTasks { get; set; } = new List<TaskItem>();
}
