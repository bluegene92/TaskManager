using TaskManager.Application.Interfaces;
using TaskManager.Core;

namespace TaskManager.Infrastructure;

public class TaskService : ITaskService
{
    private readonly ITaskRepository _taskRepository;
    private readonly IMessagePublisher _messagePublisher;

    public TaskService(ITaskRepository taskRepository, IMessagePublisher messagePublisher)
    {
        _taskRepository = taskRepository;
        _messagePublisher = messagePublisher;
    }

    public async Task<TaskItem> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        return await _taskRepository.GetByIdAsync(id, ct);
    }

    public async Task<IEnumerable<TaskItem>> GetAllAsync(CancellationToken ct = default)
    {
        return await _taskRepository.GetAllAsync(ct);
    }

    public async Task<TaskItem> CreateAsync(TaskItem task, CancellationToken ct = default)
    {
        var created = await _taskRepository.CreateAsync(task, ct);
        await _messagePublisher.PublishTaskAsync(created, ct);
        return created;
    }

    public async Task<TaskItem?> UpdateAsync(TaskItem task, CancellationToken ct = default)
    {
        return await _taskRepository.UpdateAsync(task, ct);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        return await _taskRepository.DeleteAsync(id, ct);
    }
}
