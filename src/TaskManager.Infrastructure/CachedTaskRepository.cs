namespace TaskManager.Infrastructure;
using TaskManager.Application.Interfaces;
using TaskManager.Core;
using Microsoft.Extensions.Caching.Memory;

public class CachedTaskRepository: ITaskRepository
{
    private readonly ITaskRepository _inner;
    private readonly IMemoryCache _cache;
    private DateTimeOffset CacheDuration = DateTimeOffset.Now.AddMinutes(1);

    public CachedTaskRepository(ITaskRepository inner, IMemoryCache cache)
    {
        _inner = inner;
        _cache = cache;
    }

    public async Task<TaskItem> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var cacheKey = $"task:{id}";
        if (_cache.TryGetValue(cacheKey, out TaskItem? cachedTask)) return cachedTask!;

        var task = await _inner.GetByIdAsync(id, ct);
        _cache.Set(cacheKey, task, CacheDuration);
        return task;
    }

    public async Task<IEnumerable<TaskItem>> GetAllAsync(CancellationToken ct = default)
    {
        var cacheKey = "tasks:all";

        if (_cache.TryGetValue(cacheKey, out IEnumerable<TaskItem>? cachedTasks)) return cachedTasks!;

        var tasks = await _inner.GetAllAsync(ct);
        var list = tasks.ToList();
        _cache.Set(cacheKey, list, CacheDuration);
        return list;
    }

    public async Task<TaskItem> CreateAsync(TaskItem task, CancellationToken ct = default)
    {
        var created = await _inner.CreateAsync(task, ct);
        InvalidateAllTasksCache();
        return created;
    }

    public async Task<TaskItem?> UpdateAsync(TaskItem task, CancellationToken ct = default)
    {
        var updated = await _inner.UpdateAsync(task, ct);
        InvalidateTaskCache(task.Id);
        InvalidateAllTasksCache();
        return updated;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var deleted = await _inner.DeleteAsync(id, ct);
        InvalidateTaskCache(id);
        InvalidateAllTasksCache();
        return deleted;
    }

    private void InvalidateTaskCache(Guid id) => _cache.Remove($"task:{id}");
    private void InvalidateAllTasksCache() => _cache.Remove("tasks:all");
}