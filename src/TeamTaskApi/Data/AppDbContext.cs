/// <summary>
///  Tablolar, foreign key ilişkileri, silme davranışları ve indeksler burada tanımlanır.
/// </summary>

using Microsoft.EntityFrameworkCore;
using TeamTaskApi.Models;

namespace TeamTaskApi.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<TaskItem> TaskItems => Set<TaskItem>();
    public DbSet<Subtask> Subtasks => Set<Subtask>();
    public DbSet<TaskStatusHistory> TaskStatusHistories => Set<TaskStatusHistory>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>(entity =>
        {
            entity.ToTable("Users");
            entity.HasKey(u => u.Id);
            entity.Property(u => u.Name).IsRequired().HasMaxLength(100);
            entity.Property(u => u.Role).IsRequired();
        });

        modelBuilder.Entity<TaskItem>(entity =>
        {
            //3 aktif görev kontrolü ve filtreleme için
            entity.ToTable("TaskItems");
            entity.HasKey(t => t.Id);
            entity.Property(t => t.Title).IsRequired().HasMaxLength(200);
            entity.Property(t => t.Description).HasMaxLength(2000);
            entity.Property(t => t.Priority).IsRequired();
            entity.Property(t => t.Status).IsRequired();
            entity.Property(t => t.DueDate).IsRequired();
            entity.Property(t => t.CreatedAt).IsRequired();
            entity.Property(t => t.UpdatedAt).IsRequired();

            entity.HasOne(t => t.AssignedUser)
                .WithMany(u => u.AssignedTasks)
                .HasForeignKey(t => t.AssignedUserId)
                .OnDelete(DeleteBehavior.Restrict);

            //  3 In Progress kontrolü ve kullanıcı durum filtresi için
            entity.HasIndex(t => new { t.AssignedUserId, t.Status, t.DueDate })
                .HasDatabaseName("IX_TaskItems_AssignedUserId_Status_DueDate");

            // Yalnızca duruma göre görev listesi filtresi ve geciken görev taraması için
            entity.HasIndex(t => new { t.Status, t.DueDate })
                .HasDatabaseName("IX_TaskItems_Status_DueDate");
        });

        modelBuilder.Entity<Subtask>(entity =>
        {
            entity.ToTable("Subtasks");
            entity.HasKey(s => s.Id);
            entity.Property(s => s.Title).IsRequired().HasMaxLength(200);
            entity.Property(s => s.IsCompleted).IsRequired();
            entity.Property(s => s.CreatedAt).IsRequired();

            entity.HasOne(s => s.TaskItem)
                .WithMany(t => t.Subtasks)
                .HasForeignKey(s => s.TaskItemId)
                .OnDelete(DeleteBehavior.Cascade); //Ana görev silinince alt görevlerin de temizlenmesi için

            // Bir görevin tamamlanmamış alt görevi var mı diye kontrol etmek için
            entity.HasIndex(s => new { s.TaskItemId, s.IsCompleted })
                .HasDatabaseName("IX_Subtasks_TaskItemId_IsCompleted");
        });

        modelBuilder.Entity<TaskStatusHistory>(entity =>
        {
            entity.ToTable("TaskStatusHistories");
            entity.HasKey(h => h.Id);
            entity.Property(h => h.FromStatus).IsRequired();
            entity.Property(h => h.ToStatus).IsRequired();
            entity.Property(h => h.ChangedAt).IsRequired();

            entity.HasOne(h => h.TaskItem)
                .WithMany(t => t.StatusHistory)
                .HasForeignKey(h => h.TaskItemId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(h => h.ChangedByUser)
                .WithMany()
                .HasForeignKey(h => h.ChangedByUserId)
                .OnDelete(DeleteBehavior.Restrict); //Görevi olan bir kullanıcının yanlışlıkla silinmemesi için

            // Bir görevin geçmişini ve son InProgress/Done zamanını hızlı bulmak için
            entity.HasIndex(h => new { h.TaskItemId, h.ToStatus, h.ChangedAt })
                .HasDatabaseName("IX_TaskStatusHistories_TaskItemId_ToStatus_ChangedAt");

            // Son 30 günde Done'a geçen kayıtları filtrelemek için
            entity.HasIndex(h => new { h.ToStatus, h.ChangedAt })
                .HasDatabaseName("IX_TaskStatusHistories_ToStatus_ChangedAt");
        });
    }
}
