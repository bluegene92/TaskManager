using TaskManager.Application.Interfaces;
using TaskManager.Core;
using TaskManager.Api.DTOs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

namespace TaskManager.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class TasksController : ControllerBase
{
    private readonly ITaskService _taskService;
    private readonly ILogger<TasksController> _logger;

    public TasksController(ITaskService taskService, ILogger<TasksController> logger)
    {
        _taskService = taskService;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> GetAllTasks([FromQuery] CancellationToken ct = default) 
    {
        var tasks = await _taskService.GetAllAsync(ct);
        return Ok(tasks);
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetTaskById([FromRoute] Guid id, [FromQuery] CancellationToken ct = default)
    {
        var task = await _taskService.GetByIdAsync(id, ct);
        return Ok(task);
    }

    [HttpPost]
    public async Task<IActionResult> CreateTask([FromBody] CreateTaskDto task, [FromQuery] CancellationToken ct = default)
    {
        var taskItem = new TaskItem
        {
            Title = task.Title,
            Description = task.Description,
            IsCompleted = false,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            CreatedByUserId = User.Identity?.Name ?? "Unknown",
        };
        
        var newTask = await _taskService.CreateAsync(taskItem, ct);
        return CreatedAtAction(nameof(GetTaskById), new { id = newTask.Id }, newTask);
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateTask([FromRoute] Guid id, [FromBody] UpdateTaskDto task, [FromQuery] CancellationToken ct = default) 
    {

        var existingTask = await _taskService.GetByIdAsync(id, ct);
        if (existingTask == null) return NotFound();

        var taskItem = new TaskItem
        {
            Id = id,
            Title = task.Title ?? existingTask.Title,
            Description = task.Description ?? existingTask.Description,
            IsCompleted = task.IsCompleted ?? existingTask.IsCompleted,
            UpdatedAt = DateTime.UtcNow,
            CreatedByUserId = User.Identity?.Name ?? "Unknown",
        };

        var updatedTask = await _taskService.UpdateAsync(taskItem, ct);
        if (updatedTask == null) return NotFound();
        return Ok(updatedTask);
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteTask([FromRoute] Guid id, [FromQuery] CancellationToken ct = default)
    {
        var deleted = await _taskService.DeleteAsync(id, ct);
        if (!deleted) return NotFound();
        return NoContent();
    }
}