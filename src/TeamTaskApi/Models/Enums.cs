/// <summary>
///  Uygulama genelinde kullanılan sabit seçenekleri (kullanıcı rolü, görev durumu, öncelik) tanımlar.
/// </summary>

namespace TeamTaskApi.Models;

public enum UserRole //kullanıcı rolü
{
    Member = 1,
    Manager = 2
}

public enum TaskItemStatus //görev durumu
{
    ToDo = 1,
    InProgress = 2,
    Done = 3
}

public enum TaskPriority //öncelik durumu
{
    Low = 1,
    Medium = 2,
    High = 3
}
