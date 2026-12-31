using Microsoft.EntityFrameworkCore;
using TeamTaskApi.Models;

namespace TeamTaskApi.Data;

/// <summary>
/// Varsayılan kullanıcıları ve görevleri veritabanına ekler.
/// </summary>
public static class SeedData
{
    public static async Task EnsureDefaultUsersAsync(AppDbContext db)
    {
        var defaultUsers = new[]
        {
            new User { Id = 1, Name = "Ayşe", Role = UserRole.Manager },
            new User { Id = 2, Name = "Mehmet", Role = UserRole.Member },
            new User { Id = 3, Name = "Zeynep", Role = UserRole.Member },
            new User { Id = 4, Name = "Can", Role = UserRole.Member }
        };

        var existingIds = await db.Users.Select(u => u.Id).ToListAsync();
        var missingUsers = defaultUsers.Where(u => !existingIds.Contains(u.Id)).ToList();

        if (missingUsers.Count > 0)
        {
            db.Users.AddRange(missingUsers);
            await db.SaveChangesAsync();
        }
    }

    /// <summary>
    /// Rapor performans testi için varsayılan 10.000 adet görev ve durum geçmişi üretir.
    /// Dokümanda belirtildiği üzere örnek verinin 3 aktif görev sınırına uyması gerekmez.
    /// </summary>
    public static async Task<int> SeedBulkTasksAsync(AppDbContext db, int count = 10_000)
    {
        await EnsureDefaultUsersAsync(db);

        var userIds = await db.Users.Select(u => u.Id).ToListAsync();
        if (userIds.Count == 0)
        {
            return 0;
        }

        var random = new Random(42);
        var now = DateTime.UtcNow;
        var priorities = Enum.GetValues<TaskPriority>();

        const int batchSize = 1000; //Bellek kullanımını düşük tutmak için 1000'lik batch'ler halinde eklendi
        var totalInserted = 0;

        await using var transaction = await db.Database.BeginTransactionAsync();

        for (var offset = 0; offset < count; offset += batchSize)
        {
            var currentBatchSize = Math.Min(batchSize, count - offset);
            var tasks = new List<TaskItem>(currentBatchSize);
            var histories = new List<TaskStatusHistory>(currentBatchSize * 2);

            for (var i = 0; i < currentBatchSize; i++)
            {
                var taskNumber = offset + i + 1;
                var assignedUserId = userIds[random.Next(userIds.Count)];
                var priority = priorities[random.Next(priorities.Length)];

                // %35 ToDo, %25 InProgress, %40 Done dağılımı
                var roll = random.Next(100);
                var status = roll < 35
                    ? TaskItemStatus.ToDo
                    : roll < 60
                        ? TaskItemStatus.InProgress
                        : TaskItemStatus.Done;

                var createdAt = now.AddDays(-random.Next(1, 90)).AddMinutes(-random.Next(0, 1440));
                var dueDate = now.AddDays(random.Next(-20, 30));

                var task = new TaskItem
                {
                    Title = $"Örnek Görev #{taskNumber}",
                    Description = "İş yükü raporu performans testi için otomatik oluşturulmuş görev.",
                    AssignedUserId = assignedUserId,
                    Priority = priority,
                    DueDate = dueDate,
                    Status = status,
                    CreatedAt = createdAt,
                    UpdatedAt = createdAt
                };

                if (status == TaskItemStatus.InProgress)
                {
                    var startedAt = createdAt.AddHours(random.Next(1, 48));
                    if (startedAt > now) startedAt = now.AddMinutes(-random.Next(10, 120));
                    task.UpdatedAt = startedAt;

                    histories.Add(new TaskStatusHistory
                    {
                        TaskItem = task,
                        FromStatus = TaskItemStatus.ToDo,
                        ToStatus = TaskItemStatus.InProgress,
                        ChangedByUserId = assignedUserId,
                        ChangedAt = startedAt
                    });
                }
                else if (status == TaskItemStatus.Done)
                {
                    // Tamamlananların bir kısmı son 30 günde, bir kısmı 30 günden önce tamamlanmış olsun
                    var daysAgoDone = random.Next(100) < 65 ? random.Next(0, 29) : random.Next(31, 75);
                    var doneAt = now.AddDays(-daysAgoDone).AddMinutes(-random.Next(1, 600));
                    var durationHours = random.Next(2, 120);
                    var startedAt = doneAt.AddHours(-durationHours);

                    task.CreatedAt = startedAt.AddHours(-random.Next(1, 24));
                    task.UpdatedAt = doneAt;

                    histories.Add(new TaskStatusHistory
                    {
                        TaskItem = task,
                        FromStatus = TaskItemStatus.ToDo,
                        ToStatus = TaskItemStatus.InProgress,
                        ChangedByUserId = assignedUserId,
                        ChangedAt = startedAt
                    });

                    histories.Add(new TaskStatusHistory
                    {
                        TaskItem = task,
                        FromStatus = TaskItemStatus.InProgress,
                        ToStatus = TaskItemStatus.Done,
                        ChangedByUserId = assignedUserId,
                        ChangedAt = doneAt
                    });
                }

                tasks.Add(task);
            }

            db.TaskItems.AddRange(tasks);
            db.TaskStatusHistories.AddRange(histories);
            await db.SaveChangesAsync();

            // Bellek kullanımını düşük tutmak için ChangeTracker'ı her batch sonunda temizle
            db.ChangeTracker.Clear();
            totalInserted += currentBatchSize;
        }

        await transaction.CommitAsync();
        return totalInserted;
    }
}
