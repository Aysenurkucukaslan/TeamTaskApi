
/// <summary>
/// Görev CRUD, alt görev, durum değiştirme ve geçmiş endpoint'lerini yönetir; kurallar TaskService içindedir.
/// </summary>

using Microsoft.AspNetCore.Mvc;
using TeamTaskApi.Dtos;
using TeamTaskApi.Models;
using TeamTaskApi.Services;

namespace TeamTaskApi.Controllers;

[ApiController]
[Route("api/tasks")]
public class TasksController : ControllerBase
{
    private readonly TaskService _taskService;
    private readonly ICurrentUserAccessor _currentUserAccessor;

    public TasksController(TaskService taskService, ICurrentUserAccessor currentUserAccessor)
    {
        _taskService = taskService;
        _currentUserAccessor = currentUserAccessor;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResponse<TaskSummaryResponse>>> GetTasks(
        [FromQuery] TaskItemStatus? status,
        [FromQuery] int? assignedUserId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        var result = await _taskService.GetTasksAsync(status, assignedUserId, page, pageSize);
        return Ok(result);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<TaskDetailResponse>> GetTaskById(int id)
    {
        var task = await _taskService.GetTaskByIdAsync(id);
        return Ok(task);
    }

    [HttpPost]
    public async Task<ActionResult<TaskDetailResponse>> CreateTask([FromBody] CreateTaskRequest request)
    {
        var created = await _taskService.CreateTaskAsync(request);
        return CreatedAtAction(nameof(GetTaskById), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<TaskDetailResponse>> UpdateTask(int id, [FromBody] UpdateTaskRequest request)
    {
        var updated = await _taskService.UpdateTaskAsync(id, request);
        return Ok(updated);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteTask(int id)
    {
        await _taskService.DeleteTaskAsync(id);
        return NoContent();
    }

    [HttpPatch("{id:int}/status")]
    public async Task<ActionResult<TaskDetailResponse>> ChangeStatus(int id, [FromBody] ChangeTaskStatusRequest request)
    {
        var actingUser = _currentUserAccessor.GetRequiredUser();
        var updated = await _taskService.ChangeStatusAsync(id, request.NewStatus, actingUser);
        return Ok(updated);
    }

    [HttpGet("{id:int}/history")]
    public async Task<ActionResult<IReadOnlyList<TaskStatusHistoryResponse>>> GetHistory(int id)
    {
        var history = await _taskService.GetStatusHistoryAsync(id);
        return Ok(history);
    }

    [HttpPost("{id:int}/subtasks")]
    public async Task<ActionResult<SubtaskResponse>> AddSubtask(int id, [FromBody] CreateSubtaskRequest request)
    {
        var created = await _taskService.AddSubtaskAsync(id, request);
        return Created($"/api/tasks/{id}", created);
    }

    [HttpPatch("{id:int}/subtasks/{subtaskId:int}/complete")]
    public async Task<ActionResult<SubtaskResponse>> CompleteSubtask(int id, int subtaskId)
    {
        var completed = await _taskService.CompleteSubtaskAsync(id, subtaskId);
        return Ok(completed);
    }
}
