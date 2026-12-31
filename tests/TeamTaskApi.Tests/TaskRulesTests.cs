/// <summary>
///  Beş iş kuralını ve iş yükü raporunu bellek içi gerçek SQLite veritabanıyla doğrulayan xUnit testleri.
/// </summary>

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TeamTaskApi.Data;
using TeamTaskApi.Dtos;
using TeamTaskApi.Exceptions;
using TeamTaskApi.Models;
using TeamTaskApi.Services;
using Xunit;

namespace TeamTaskApi.Tests;

public sealed class TaskRulesTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AppDbContext _db;
    private readonly TaskService _taskService;
    private readonly ReportService _reportService;

    private readonly User _ayse;   // Yönetici (ID 1)
    private readonly User _mehmet; // Üye (ID 2)
    private readonly User _zeynep; // Üye (ID 3)
    private readonly User _can;    // Üye (ID 4)

    public TaskRulesTests()
    {
        // Her test kendi bellek içi gerçek SQLite veritabanıyla çalışır.
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;

        _db = new AppDbContext(options);
        _db.Database.EnsureCreated();
        SeedData.EnsureDefaultUsersAsync(_db).GetAwaiter().GetResult();

        _taskService = new TaskService(_db);
        _reportService = new ReportService(_db);

        _ayse = _db.Users.AsNoTracking().Single(u => u.Id == 1);
        _mehmet = _db.Users.AsNoTracking().Single(u => u.Id == 2);
        _zeynep = _db.Users.AsNoTracking().Single(u => u.Id == 3);
        _can = _db.Users.AsNoTracking().Single(u => u.Id == 4);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    private Task<TaskDetailResponse> CreateSampleTaskAsync(int assignedUserId, string title = "Örnek Görev") =>
        _taskService.CreateTaskAsync(new CreateTaskRequest
        {
            Title = title,
            AssignedUserId = assignedUserId,
            Priority = TaskPriority.Medium,
            DueDate = DateTime.UtcNow.AddDays(5)
        });

    [Fact]
    public async Task Rule1_ToDoCannotJumpDirectlyToDone()
    {
        var task = await CreateSampleTaskAsync(_mehmet.Id);

        var ex = await Assert.ThrowsAsync<ApiException>(() =>
            _taskService.ChangeStatusAsync(task.Id, TaskItemStatus.Done, _mehmet));

        Assert.Equal(409, ex.StatusCode);
        Assert.Equal("invalid_status_transition", ex.ErrorCode);
    }

    [Fact]
    public async Task Rule1_StatusCannotMoveBackward()
    {
        var task = await CreateSampleTaskAsync(_mehmet.Id);
        await _taskService.ChangeStatusAsync(task.Id, TaskItemStatus.InProgress, _mehmet);

        var ex = await Assert.ThrowsAsync<ApiException>(() =>
            _taskService.ChangeStatusAsync(task.Id, TaskItemStatus.ToDo, _mehmet));

        Assert.Equal(409, ex.StatusCode);
        Assert.Equal("invalid_status_transition", ex.ErrorCode);
    }

    [Fact]
    public async Task Rule2_TaskWithIncompleteSubtaskCannotBeCompleted()
    {
        var task = await CreateSampleTaskAsync(_mehmet.Id);
        var sub1 = await _taskService.AddSubtaskAsync(task.Id, new CreateSubtaskRequest { Title = "Alt görev 1" });
        await _taskService.AddSubtaskAsync(task.Id, new CreateSubtaskRequest { Title = "Alt görev 2" });
        await _taskService.CompleteSubtaskAsync(task.Id, sub1.Id);
        await _taskService.ChangeStatusAsync(task.Id, TaskItemStatus.InProgress, _mehmet);

        var ex = await Assert.ThrowsAsync<ApiException>(() =>
            _taskService.ChangeStatusAsync(task.Id, TaskItemStatus.Done, _mehmet));

        Assert.Equal(409, ex.StatusCode);
        Assert.Equal("incomplete_subtasks", ex.ErrorCode);
    }

    [Fact]
    public async Task Rule2_TaskCanBeCompletedAfterAllSubtasksAreDone()
    {
        var task = await CreateSampleTaskAsync(_mehmet.Id);
        var sub = await _taskService.AddSubtaskAsync(task.Id, new CreateSubtaskRequest { Title = "Alt görev" });
        await _taskService.ChangeStatusAsync(task.Id, TaskItemStatus.InProgress, _mehmet);
        await _taskService.CompleteSubtaskAsync(task.Id, sub.Id);

        var updated = await _taskService.ChangeStatusAsync(task.Id, TaskItemStatus.Done, _mehmet);

        Assert.Equal(TaskItemStatus.Done, updated.Status);
    }

    [Fact]
    public async Task Rule3_UserCannotHaveMoreThanThreeInProgressTasks()
    {
        for (var i = 1; i <= 3; i++)
        {
            var t = await CreateSampleTaskAsync(_mehmet.Id, $"Aktif Görev {i}");
            await _taskService.ChangeStatusAsync(t.Id, TaskItemStatus.InProgress, _mehmet);
        }

        var fourth = await CreateSampleTaskAsync(_mehmet.Id, "Aktif Görev 4");

        var ex = await Assert.ThrowsAsync<ApiException>(() =>
            _taskService.ChangeStatusAsync(fourth.Id, TaskItemStatus.InProgress, _mehmet));

        Assert.Equal(409, ex.StatusCode);
        Assert.Equal("wip_limit_exceeded", ex.ErrorCode);
    }

    [Fact]
    public async Task Rule3_LimitAppliesToManagersToo()
    {
        for (var i = 1; i <= 3; i++)
        {
            var t = await CreateSampleTaskAsync(_ayse.Id, $"Yönetici Görevi {i}");
            await _taskService.ChangeStatusAsync(t.Id, TaskItemStatus.InProgress, _ayse);
        }

        var fourth = await CreateSampleTaskAsync(_ayse.Id, "Yönetici Görevi 4");

        var ex = await Assert.ThrowsAsync<ApiException>(() =>
            _taskService.ChangeStatusAsync(fourth.Id, TaskItemStatus.InProgress, _ayse));

        Assert.Equal(409, ex.StatusCode);
        Assert.Equal("wip_limit_exceeded", ex.ErrorCode);
    }

    [Fact]
    public async Task Rule3_CannotBypassLimitByReassigningInProgressTask()
    {
        for (var i = 1; i <= 3; i++)
        {
            var t = await CreateSampleTaskAsync(_mehmet.Id, $"Mehmet Görev {i}");
            await _taskService.ChangeStatusAsync(t.Id, TaskItemStatus.InProgress, _mehmet);
        }

        var zeynepTask = await CreateSampleTaskAsync(_zeynep.Id, "Zeynep Aktif Görev");
        await _taskService.ChangeStatusAsync(zeynepTask.Id, TaskItemStatus.InProgress, _zeynep);

        var ex = await Assert.ThrowsAsync<ApiException>(() =>
            _taskService.UpdateTaskAsync(zeynepTask.Id, new UpdateTaskRequest
            {
                Title = zeynepTask.Title,
                AssignedUserId = _mehmet.Id,
                Priority = zeynepTask.Priority,
                DueDate = zeynepTask.DueDate
            }));

        Assert.Equal(409, ex.StatusCode);
        Assert.Equal("wip_limit_exceeded", ex.ErrorCode);
    }

    [Fact]
    public async Task Rule4_OtherMemberCannotChangeStatusOfSomeoneElsesTask()
    {
        var task = await CreateSampleTaskAsync(_mehmet.Id);

        var ex = await Assert.ThrowsAsync<ApiException>(() =>
            _taskService.ChangeStatusAsync(task.Id, TaskItemStatus.InProgress, _zeynep));

        Assert.Equal(403, ex.StatusCode);
        Assert.Equal("forbidden_status_change", ex.ErrorCode);
    }

    [Fact]
    public async Task Rule4_ManagerCanChangeStatusOfMembersTask()
    {
        var task = await CreateSampleTaskAsync(_mehmet.Id);

        var updated = await _taskService.ChangeStatusAsync(task.Id, TaskItemStatus.InProgress, _ayse);

        Assert.Equal(TaskItemStatus.InProgress, updated.Status);
    }

    [Fact]
    public async Task Rule5_EveryStatusChangeIsRecordedInHistory()
    {
        var task = await CreateSampleTaskAsync(_mehmet.Id);
        await _taskService.ChangeStatusAsync(task.Id, TaskItemStatus.InProgress, _mehmet);
        await _taskService.ChangeStatusAsync(task.Id, TaskItemStatus.Done, _ayse);

        var history = await _taskService.GetStatusHistoryAsync(task.Id);

        Assert.Equal(2, history.Count);
        Assert.Equal(TaskItemStatus.ToDo, history[0].FromStatus);
        Assert.Equal(TaskItemStatus.InProgress, history[0].ToStatus);
        Assert.Equal(_mehmet.Id, history[0].ChangedByUserId);
        Assert.Equal(TaskItemStatus.InProgress, history[1].FromStatus);
        Assert.Equal(TaskItemStatus.Done, history[1].ToStatus);
        Assert.Equal(_ayse.Id, history[1].ChangedByUserId);
    }

    [Fact]
    public async Task WorkloadReport_IncludesUsersWithZeroTasksAndCalculatesStats()
    {
        var openTask = await CreateSampleTaskAsync(_mehmet.Id, "Açık Görev");
        Assert.Equal(TaskItemStatus.ToDo, openTask.Status);

        var overdueTask = await _taskService.CreateTaskAsync(new CreateTaskRequest
        {
            Title = "Geciken Görev",
            AssignedUserId = _mehmet.Id,
            Priority = TaskPriority.High,
            DueDate = DateTime.UtcNow.AddDays(-2)
        });
        await _taskService.ChangeStatusAsync(overdueTask.Id, TaskItemStatus.InProgress, _mehmet);

        var doneTask = await CreateSampleTaskAsync(_zeynep.Id, "Biten Görev");
        var startedAt = DateTime.UtcNow.AddHours(-10);
        var doneAt = DateTime.UtcNow.AddHours(-2);
        var entity = await _db.TaskItems.FirstAsync(t => t.Id == doneTask.Id);
        entity.Status = TaskItemStatus.Done;
        _db.TaskStatusHistories.AddRange(
            new TaskStatusHistory
            {
                TaskItemId = doneTask.Id,
                FromStatus = TaskItemStatus.ToDo,
                ToStatus = TaskItemStatus.InProgress,
                ChangedByUserId = _zeynep.Id,
                ChangedAt = startedAt
            },
            new TaskStatusHistory
            {
                TaskItemId = doneTask.Id,
                FromStatus = TaskItemStatus.InProgress,
                ToStatus = TaskItemStatus.Done,
                ChangedByUserId = _zeynep.Id,
                ChangedAt = doneAt
            });
        await _db.SaveChangesAsync();

        var report = await _reportService.GetWorkloadReportAsync();

        Assert.Equal(4, report.Count);

        var mehmetStats = report.Single(r => r.UserId == _mehmet.Id);
        Assert.Equal(2, mehmetStats.OpenTaskCount);
        Assert.Equal(1, mehmetStats.OverdueTaskCount);
        Assert.Null(mehmetStats.AverageCompletionHours);

        var zeynepStats = report.Single(r => r.UserId == _zeynep.Id);
        Assert.Equal(0, zeynepStats.OpenTaskCount);
        Assert.Equal(0, zeynepStats.OverdueTaskCount);
        Assert.Equal(1, zeynepStats.CompletedLast30DaysCount);
        Assert.NotNull(zeynepStats.AverageCompletionHours);
        Assert.InRange(zeynepStats.AverageCompletionHours!.Value, 7.9, 8.1);

        var canStats = report.Single(r => r.UserId == _can.Id);
        Assert.Equal(0, canStats.OpenTaskCount);
        Assert.Equal(0, canStats.OverdueTaskCount);
        Assert.Null(canStats.AverageCompletionHours);
    }
}
