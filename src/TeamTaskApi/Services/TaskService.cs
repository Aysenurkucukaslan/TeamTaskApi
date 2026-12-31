using Microsoft.EntityFrameworkCore;
using TeamTaskApi.Data;
using TeamTaskApi.Dtos;
using TeamTaskApi.Exceptions;
using TeamTaskApi.Models;

namespace TeamTaskApi.Services;

/// <summary>
/// Tüm görev işlemleri ve 5 iş kuralının tek merkezi (Single Source of Truth).
/// Controller katmanı HTTP ile ilgilenir; kurallar yalnızca burada uygulanır.
/// </summary>
public class TaskService
{
    public const int MaxInProgressTasksPerUser = 3;
    private const int MaxPageSize = 100;

    private readonly AppDbContext _db;

    public TaskService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<PagedResponse<TaskSummaryResponse>> GetTasksAsync(
        TaskItemStatus? status,
        int? assignedUserId,
        int page = 1,
        int pageSize = 20)
    {
        if (page < 1)
        {
            throw ApiException.BadRequest("invalid_page", "Sayfa numarası en az 1 olmalıdır.");
        }

        if (pageSize < 1 || pageSize > MaxPageSize)
        {
            throw ApiException.BadRequest(
                "invalid_page_size",
                $"Sayfa boyutu 1 ile {MaxPageSize} arasında olmalıdır.");
        }

        var query = _db.TaskItems.AsNoTracking();

        if (status.HasValue)
        {
            query = query.Where(t => t.Status == status.Value);
        }

        if (assignedUserId.HasValue)
        {
            query = query.Where(t => t.AssignedUserId == assignedUserId.Value);
        }

        var totalCount = await query.CountAsync();
        var totalPages = totalCount == 0 ? 0 : (int)Math.Ceiling(totalCount / (double)pageSize);

        var items = await query
            .OrderByDescending(t => t.CreatedAt)
            .ThenByDescending(t => t.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(t => new TaskSummaryResponse(
                t.Id,
                t.Title,
                t.AssignedUserId,
                t.AssignedUser.Name,
                t.Priority,
                t.DueDate,
                t.Status,
                t.Subtasks.Count,
                t.Subtasks.Count(s => s.IsCompleted),
                t.CreatedAt,
                t.UpdatedAt))
            .ToListAsync();

        return new PagedResponse<TaskSummaryResponse>(items, page, pageSize, totalCount, totalPages);
    }

    public async Task<TaskDetailResponse> GetTaskByIdAsync(int id)
    {
        var task = await _db.TaskItems
            .AsNoTracking()
            .Include(t => t.AssignedUser)
            .Include(t => t.Subtasks)
            .FirstOrDefaultAsync(t => t.Id == id);

        if (task is null)
        {
            throw ApiException.NotFound("task_not_found", $"ID'si {id} olan görev bulunamadı.");
        }

        return MapToDetail(task);
    }

    public async Task<TaskDetailResponse> CreateTaskAsync(CreateTaskRequest request)
    {
        var assignedUser = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == request.AssignedUserId);
        if (assignedUser is null)
        {
            throw ApiException.BadRequest(
                "assigned_user_not_found",
                $"Görev atanmak istenen kullanıcı bulunamadı (ID: {request.AssignedUserId}).");
        }

        var now = DateTime.UtcNow;
        var task = new TaskItem
        {
            Title = request.Title.Trim(),
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            AssignedUserId = request.AssignedUserId,
            Priority = request.Priority,
            DueDate = NormalizeToUtc(request.DueDate),
            // Yeni görev her zaman To Do durumunda başlar
            Status = TaskItemStatus.ToDo,
            CreatedAt = now,
            UpdatedAt = now
        };

        _db.TaskItems.Add(task);
        await _db.SaveChangesAsync();

        return MapToDetail(task, assignedUser.Name);
    }

    public async Task<TaskDetailResponse> UpdateTaskAsync(int id, UpdateTaskRequest request)
    {
        var task = await _db.TaskItems
            .Include(t => t.Subtasks)
            .FirstOrDefaultAsync(t => t.Id == id);

        if (task is null)
        {
            throw ApiException.NotFound("task_not_found", $"ID'si {id} olan görev bulunamadı.");
        }

        var newAssignee = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == request.AssignedUserId);
        if (newAssignee is null)
        {
            throw ApiException.BadRequest(
                "assigned_user_not_found",
                $"Görev atanmak istenen kullanıcı bulunamadı (ID: {request.AssignedUserId}).");
        }

        // Kural 3: In Progress durumundaki görev başka bir kullanıcıya atanırken 3 görev sınırı aşılamaz.
        if (task.Status == TaskItemStatus.InProgress && task.AssignedUserId != request.AssignedUserId)
        {
            await EnsureUserUnderInProgressLimitAsync(newAssignee, excludeTaskId: task.Id);
        }

        task.Title = request.Title.Trim();
        task.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        task.AssignedUserId = request.AssignedUserId;
        task.Priority = request.Priority;
        task.DueDate = NormalizeToUtc(request.DueDate);
        task.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();

        return MapToDetail(task, newAssignee.Name);
    }

    public async Task DeleteTaskAsync(int id)
    {
        var task = await _db.TaskItems.FirstOrDefaultAsync(t => t.Id == id);
        if (task is null)
        {
            throw ApiException.NotFound("task_not_found", $"ID'si {id} olan görev bulunamadı.");
        }

        _db.TaskItems.Remove(task);
        await _db.SaveChangesAsync();
    }

    public async Task<SubtaskResponse> AddSubtaskAsync(int taskId, CreateSubtaskRequest request)
    {
        var task = await _db.TaskItems.AsNoTracking().FirstOrDefaultAsync(t => t.Id == taskId);
        if (task is null)
        {
            throw ApiException.NotFound("task_not_found", $"ID'si {taskId} olan görev bulunamadı.");
        }

        if (task.Status == TaskItemStatus.Done)
        {
            throw ApiException.Conflict(
                "task_already_done",
                "Tamamlanmış (Done) bir göreve yeni alt görev eklenemez.");
        }

        var subtask = new Subtask
        {
            TaskItemId = taskId,
            Title = request.Title.Trim(),
            IsCompleted = false,
            CreatedAt = DateTime.UtcNow
        };

        _db.Subtasks.Add(subtask);
        await _db.SaveChangesAsync();

        return MapSubtask(subtask);
    }

    public async Task<SubtaskResponse> CompleteSubtaskAsync(int taskId, int subtaskId)
    {
        var subtask = await _db.Subtasks
            .FirstOrDefaultAsync(s => s.Id == subtaskId && s.TaskItemId == taskId);

        if (subtask is null)
        {
            throw ApiException.NotFound(
                "subtask_not_found",
                $"Görev (ID: {taskId}) altında ID'si {subtaskId} olan alt görev bulunamadı.");
        }

        if (!subtask.IsCompleted)
        {
            subtask.IsCompleted = true;
            subtask.CompletedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
        }

        return MapSubtask(subtask);
    }

    public async Task<TaskDetailResponse> ChangeStatusAsync(int taskId, TaskItemStatus newStatus, User actingUser)
    {
        var task = await _db.TaskItems
            .Include(t => t.AssignedUser)
            .Include(t => t.Subtasks)
            .FirstOrDefaultAsync(t => t.Id == taskId);

        if (task is null)
        {
            throw ApiException.NotFound("task_not_found", $"ID'si {taskId} olan görev bulunamadı.");
        }

        // Kural 4: Durumu yalnızca görevin atandığı kişi veya bir yönetici değiştirebilir.
        var isAssignedUser = task.AssignedUserId == actingUser.Id;
        var isManager = actingUser.Role == UserRole.Manager;
        if (!isAssignedUser && !isManager)
        {
            throw ApiException.Forbidden(
                "forbidden_status_change",
                "Bu görevin durumunu yalnızca atanan kişi veya bir yönetici değiştirebilir.");
        }

        // Kural 1: Durum yalnızca To Do -> In Progress -> Done sırasıyla ve birer adım ilerler.
        var isValidTransition =
            (task.Status == TaskItemStatus.ToDo && newStatus == TaskItemStatus.InProgress) ||
            (task.Status == TaskItemStatus.InProgress && newStatus == TaskItemStatus.Done);

        if (!isValidTransition)
        {
            throw ApiException.Conflict(
                "invalid_status_transition",
                $"Geçersiz durum geçişi: '{task.Status}' durumundan '{newStatus}' durumuna geçilemez. Sadece ToDo -> InProgress -> Done sırası izlenebilir.");
        }

        // Kural 2: Tamamlanmamış alt görevi olan görev Done yapılamaz.
        if (newStatus == TaskItemStatus.Done)
        {
            var hasIncompleteSubtasks = await _db.Subtasks
                .AnyAsync(s => s.TaskItemId == task.Id && !s.IsCompleted);

            if (hasIncompleteSubtasks)
            {
                throw ApiException.Conflict(
                    "incomplete_subtasks",
                    "Tamamlanmamış alt görevleri olan bir görev 'Done' durumuna taşınamaz.");
            }
        }

        // Kural 3: Yönetici dahil her kullanıcının aynı anda en fazla 3 In Progress görevi olabilir.
        if (newStatus == TaskItemStatus.InProgress)
        {
            await EnsureUserUnderInProgressLimitAsync(task.AssignedUser, excludeTaskId: task.Id);
        }

        // Kural 5: Her durum değişikliği kaydedilir.
        var now = DateTime.UtcNow;
        var historyEntry = new TaskStatusHistory
        {
            TaskItemId = task.Id,
            FromStatus = task.Status,
            ToStatus = newStatus,
            ChangedByUserId = actingUser.Id,
            ChangedAt = now
        };

        task.Status = newStatus;
        task.UpdatedAt = now;
        _db.TaskStatusHistories.Add(historyEntry);

        // Görev güncellemesi ve tarihçe kaydı aynı SaveChanges (tek transaction) içinde yazılır.
        await _db.SaveChangesAsync();

        return MapToDetail(task);
    }

    public async Task<IReadOnlyList<TaskStatusHistoryResponse>> GetStatusHistoryAsync(int taskId)
    {
        var taskExists = await _db.TaskItems.AsNoTracking().AnyAsync(t => t.Id == taskId);
        if (!taskExists)
        {
            throw ApiException.NotFound("task_not_found", $"ID'si {taskId} olan görev bulunamadı.");
        }

        return await _db.TaskStatusHistories
            .AsNoTracking()
            .Where(h => h.TaskItemId == taskId)
            .OrderBy(h => h.ChangedAt)
            .ThenBy(h => h.Id)
            .Select(h => new TaskStatusHistoryResponse(
                h.Id,
                h.TaskItemId,
                h.FromStatus,
                h.ToStatus,
                h.ChangedByUserId,
                h.ChangedByUser.Name,
                h.ChangedAt))
            .ToListAsync();
    }

    private async Task EnsureUserUnderInProgressLimitAsync(User targetUser, int? excludeTaskId)
    {
        var query = _db.TaskItems
            .AsNoTracking()
            .Where(t => t.AssignedUserId == targetUser.Id && t.Status == TaskItemStatus.InProgress);

        if (excludeTaskId.HasValue)
        {
            query = query.Where(t => t.Id != excludeTaskId.Value);
        }

        var activeCount = await query.CountAsync();
        if (activeCount >= MaxInProgressTasksPerUser)
        {
            throw ApiException.Conflict(
                "wip_limit_exceeded",
                $"{targetUser.Name} adlı kullanıcının zaten {activeCount} adet 'In Progress' görevi var. Maksimum sınır {MaxInProgressTasksPerUser} adettir.");
        }
    }

    private static DateTime NormalizeToUtc(DateTime value) =>
        value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
        };

    private static TaskDetailResponse MapToDetail(TaskItem task, string? assignedUserNameOverride = null) =>
        new(
            task.Id,
            task.Title,
            task.Description,
            task.AssignedUserId,
            assignedUserNameOverride ?? task.AssignedUser.Name,
            task.Priority,
            task.DueDate,
            task.Status,
            task.CreatedAt,
            task.UpdatedAt,
            task.Subtasks
                .OrderBy(s => s.Id)
                .Select(MapSubtask)
                .ToList());

    private static SubtaskResponse MapSubtask(Subtask subtask) =>
        new(
            subtask.Id,
            subtask.TaskItemId,
            subtask.Title,
            subtask.IsCompleted,
            subtask.CompletedAt,
            subtask.CreatedAt);
}
