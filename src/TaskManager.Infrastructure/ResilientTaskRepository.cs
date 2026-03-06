using TaskManager.Application.Interfaces;
using TaskManager.Core;
using Polly;

namespace TaskManager.Infrastructure;

public class ResilientTaskRepository: ITaskRepository
{
    private readonly ITaskRepository _inner;
    private readonly ResiliencePipeline _pipeline; // Retry + Circuit Breaker wrapper

    public ResilientTaskRepository(ITaskRepository inner, ResiliencePipeline pipeline)
    {
        _inner = inner;
        _pipeline = pipeline;
    }

    public async Task<TaskItem> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        return await _pipeline.ExecuteAsync(ct => new ValueTask<TaskItem>(_inner.GetByIdAsync(id, ct)), ct);
    }

    public async Task<IEnumerable<TaskItem>> GetAllAsync(CancellationToken ct = default)
    {
        return await _pipeline.ExecuteAsync(ct => new ValueTask<IEnumerable<TaskItem>>(_inner.GetAllAsync(ct)), ct);
    }

    public async Task<TaskItem> CreateAsync(TaskItem task, CancellationToken ct = default)
    {
        return await _pipeline.ExecuteAsync(ct => new ValueTask<TaskItem>(_inner.CreateAsync(task, ct)), ct);
    }

    public async Task<TaskItem?> UpdateAsync(TaskItem task, CancellationToken ct = default)
    {
        return await _pipeline.ExecuteAsync(ct => new ValueTask<TaskItem?>(_inner.UpdateAsync(task, ct)), ct);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        return await _pipeline.ExecuteAsync(ct => new ValueTask<bool>(_inner.DeleteAsync(id, ct)), ct);
    }
}