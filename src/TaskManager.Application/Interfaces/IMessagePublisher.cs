using TaskManager.Core;

namespace TaskManager.Application.Interfaces;

public interface IMessagePublisher
{
    Task PublishTaskAsync(TaskItem task, CancellationToken ct = default);
}
